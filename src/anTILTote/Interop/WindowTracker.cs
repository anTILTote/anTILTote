using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using AnTiltOte.Models;

namespace AnTiltOte.Interop;

public readonly record struct TargetWindowSnapshot(
    IntPtr Handle,
    RectD WindowBoundsPhysical,
    RectD MonitorBoundsPhysical,
    double DpiScale,
    bool HasTargetWindow);

/// <summary>
/// 100% application-agnostic window bounds resolver using standard Win32 geometry APIs only
/// (WindowFromPoint + GetAncestor(GA_ROOT) + DWMWA_EXTENDED_FRAME_BOUNDS + monitor fallback).
/// Never inspects process names, window titles, or memory.
/// </summary>
public static class WindowTracker
{
    public static (int X, int Y) GetCursorPosition()
    {
        return NativeMethods.GetCursorPos(out NativeMethods.POINT pt)
            ? (pt.X, pt.Y)
            : (0, 0);
    }

    public static TargetWindowSnapshot ResolveTargetAtCursor(IReadOnlySet<IntPtr> ignoredHandles)
    {
        (int cx, int cy) = GetCursorPosition();
        return ResolveTargetAtPoint(cx, cy, ignoredHandles);
    }

    public static TargetWindowSnapshot ResolveTargetAtPoint(int screenX, int screenY, IReadOnlySet<IntPtr> ignoredHandles)
    {
        RectD monitorRect = GetMonitorWorkAreaAt(screenX, screenY);

        // 1. Direct topmost hit under pointer
        IntPtr directHit = FindRootWindowAt(screenX, screenY);

        // CRITICAL: If the pointer is directly over the empty Windows Desktop or Taskbar,
        // STOP IMMEDIATELY — never pierce through the desktop wallpaper into background/hidden fullscreen windows!
        if (directHit == IntPtr.Zero || IsShellOrDesktopWindow(directHit))
        {
            return new TargetWindowSnapshot(IntPtr.Zero, default, monitorRect, 1.0, HasTargetWindow: false);
        }

        IntPtr candidate;
        if (ignoredHandles.Contains(directHit))
        {
            // 2. Pointer is over an active anTILTote mask/stamp/controller: pierce ONLY through our own overlays
            // via Z-order EnumWindows, stopping immediately if we hit the Windows Desktop layer behind them!
            candidate = FindTopmostWindowContainingPoint(screenX, screenY, ignoredHandles);
        }
        else
        {
            candidate = IsUsableTargetWindow(directHit) ? directHit : IntPtr.Zero;
        }

        if (candidate != IntPtr.Zero && TryGetWindowBoundsPhysical(candidate, out RectD winRect))
        {
            double dpiScale = GetDpiScaleForWindow(candidate);
            RectD winMonitor = GetMonitorWorkAreaAt((int)winRect.CenterX, (int)winRect.CenterY);
            return new TargetWindowSnapshot(candidate, winRect, winMonitor, dpiScale, HasTargetWindow: true);
        }

        return new TargetWindowSnapshot(IntPtr.Zero, default, monitorRect, 1.0, HasTargetWindow: false);
    }

    private static readonly HashSet<string> ShellWindowClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman",
        "WorkerW",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "DV2ControlHost",
        "NotifyIconOverflowWindow",
        "TopLevelOverflowWindow",
        "Windows.UI.Core.CoreWindow",
        "ApplicationManager_DesktopShellWindow",
        "EdgeUiInputTopWndClass",
        "SysListView32",
        "SHELLDLL_DefView"
    };

    public static bool IsShellOrDesktopWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return true;
        if (hwnd == NativeMethods.GetShellWindow() || hwnd == NativeMethods.GetDesktopWindow()) return true;

        StringBuilder sb = new(128);
        int len = NativeMethods.GetClassName(hwnd, sb, sb.Capacity);
        if (len > 0 && ShellWindowClasses.Contains(sb.ToString()))
        {
            return true;
        }
        return false;
    }

    private static bool IsGhostOrToolOverlay(IntPtr hwnd)
    {
        nint ex = NativeMethods.GetWindowExStyle(hwnd);
        if ((ex & NativeMethods.WsExTransparent) != 0) return true;
        if ((ex & NativeMethods.WsExToolWindow) != 0) return true;
        if (NativeMethods.GetWindowTextLength(hwnd) <= 0) return true;
        return false;
    }

    private static IntPtr FindTopmostWindowContainingPoint(int screenX, int screenY, IReadOnlySet<IntPtr> ignoredHandles)
    {
        IntPtr found = IntPtr.Zero;

        NativeMethods.EnumWindows((hwnd, _) =>
        {
            if (hwnd == IntPtr.Zero || ignoredHandles.Contains(hwnd))
            {
                return true;
            }
            // Hit the Windows Desktop wall in Z-order: stop immediately so we never pierce behind wallpaper!
            if (IsShellOrDesktopWindow(hwnd))
            {
                return false;
            }
            if (IsWindowCloaked(hwnd) || IsGhostOrToolOverlay(hwnd))
            {
                return true;
            }
            if (TryGetWindowBoundsPhysical(hwnd, out RectD rect) && rect.Contains(screenX, screenY))
            {
                found = hwnd;
                return false; // Stop at the highest Z-order matching real window under pointer
            }
            return true;
        }, IntPtr.Zero);

        return found;
    }

    public static bool IsWindowCloaked(IntPtr hwnd)
    {
        int hr = NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DwmwaCloaked, out int cloaked, sizeof(int));
        return hr == 0 && cloaked != 0;
    }

    /// <summary>
    /// 100% agnostic geometry-based multi-window discovery for Panic Mode (Alt+Shift+A):
    /// Given an anchor window, finds all visible, non-cloaked top-level windows with similar dimensions
    /// (±28% width/height tolerance) — ideal for tiled multi-window grids without ever inspecting titles or processes.
    /// </summary>
    public static IReadOnlyList<IntPtr> FindSimilarSizedVisibleWindows(IntPtr anchorHwnd, IReadOnlySet<IntPtr> ignoredHandles)
    {
        List<IntPtr> results = [];
        if (anchorHwnd == IntPtr.Zero || !TryGetWindowBoundsPhysical(anchorHwnd, out RectD anchorRect))
        {
            return results;
        }

        IntPtr shell = NativeMethods.GetShellWindow();
        IntPtr desktop = NativeMethods.GetDesktopWindow();
        results.Add(anchorHwnd);

        double minW = anchorRect.Width * 0.72;
        double maxW = anchorRect.Width * 1.28;
        double minH = anchorRect.Height * 0.72;
        double maxH = anchorRect.Height * 1.28;

        NativeMethods.EnumWindows((hwnd, _) =>
        {
            if (hwnd == IntPtr.Zero || hwnd == anchorHwnd || hwnd == shell || hwnd == desktop)
            {
                return true;
            }
            if (ignoredHandles.Contains(hwnd) || IsWindowCloaked(hwnd))
            {
                return true;
            }
            if (TryGetWindowBoundsPhysical(hwnd, out RectD r))
            {
                // Avoid covering full-screen desktop/browser walls when anchor is a smaller tiled window
                if (r.Width >= minW && r.Width <= maxW && r.Height >= minH && r.Height <= maxH)
                {
                    results.Add(hwnd);
                }
            }
            return results.Count < 16;
        }, IntPtr.Zero);

        return results;
    }

    public static bool TryGetWindowBoundsPhysical(IntPtr hwnd, out RectD bounds)
    {
        bounds = default;
        if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd) || !NativeMethods.IsWindowVisible(hwnd) || NativeMethods.IsIconic(hwnd))
        {
            return false;
        }

        int hr = NativeMethods.DwmGetWindowAttribute(
            hwnd,
            NativeMethods.DwmwaExtendedFrameBounds,
            out NativeMethods.RECT dwmRect,
            Marshal.SizeOf<NativeMethods.RECT>());

        NativeMethods.RECT r = hr == 0 ? dwmRect : default;
        if (hr != 0 || r.Width <= 0 || r.Height <= 0)
        {
            if (!NativeMethods.GetWindowRect(hwnd, out r))
            {
                return false;
            }
        }

        if (r.Width < 180 || r.Height < 110)
        {
            return false;
        }

        bounds = new RectD(r.Left, r.Top, r.Width, r.Height);
        return bounds.IsValid;
    }

    public static RectD GetMonitorWorkAreaAt(int screenX, int screenY)
    {
        IntPtr monitor = NativeMethods.MonitorFromPoint(
            new NativeMethods.POINT { X = screenX, Y = screenY },
            NativeMethods.MonitorDefaultToNearest);

        if (monitor != IntPtr.Zero)
        {
            NativeMethods.MONITORINFO info = new() { cbSize = Marshal.SizeOf<NativeMethods.MONITORINFO>() };
            if (NativeMethods.GetMonitorInfo(monitor, ref info))
            {
                NativeMethods.RECT work = info.rcWork;
                if (work.Width > 0 && work.Height > 0)
                {
                    return new RectD(work.Left, work.Top, work.Width, work.Height);
                }
            }
        }

        return new RectD(0, 0, 1920, 1080);
    }

    public static double GetDpiScaleForWindow(IntPtr hwnd)
    {
        try
        {
            uint dpi = hwnd != IntPtr.Zero ? NativeMethods.GetDpiForWindow(hwnd) : 96u;
            if (dpi >= 72 && dpi <= 480)
            {
                return dpi / 96.0;
            }
        }
        catch
        {
            // Older fallback
        }
        return 1.0;
    }

    public static void SetOverlayWindowStyles(IntPtr hwnd, bool clickThrough)
    {
        if (hwnd == IntPtr.Zero) return;
        nint style = NativeMethods.GetWindowExStyle(hwnd);
        style |= NativeMethods.WsExToolWindow | NativeMethods.WsExNoActivate;
        if (clickThrough)
        {
            style |= NativeMethods.WsExTransparent;
        }
        else
        {
            style &= ~NativeMethods.WsExTransparent;
        }
        NativeMethods.SetWindowExStyle(hwnd, style);
    }

    private static IntPtr FindRootWindowAt(int x, int y)
    {
        IntPtr hwnd = NativeMethods.WindowFromPoint(new NativeMethods.POINT { X = x, Y = y });
        if (hwnd == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        IntPtr root = NativeMethods.GetAncestor(hwnd, NativeMethods.GaRoot);
        return root != IntPtr.Zero ? root : hwnd;
    }

    // Universal, room-agnostic card-table window title keywords & currency/blind notations with strict boundaries
    // (covers Table/Mesa/Blinds/Hold'em/NLH(E)/PLO/Omaha/Bounty/PKO/Rush&Cash/Spin/SNG/Replayer, ₮/T$ stakes,
    //  " - SB/BB (Ante)" blind headers, and standalone desktop "Poker" client windows while excluding web browsers!)
    private static readonly Regex UniversalTableTitleRegex = new(
        @"\b(Table|Mesa|Blinds|Buy-?in|Hold'?em|NLHE?|PLO[456]?|Omaha|Bounty|PKO|Tourney|Tournament|Torneio|Freeroll|Replayer|SNG|AoF)\b|\bRush\s*&\s*Cash\b|\bSpin\s*&\s*(Go|Gold)\b|\bSit\s*&\s*Go\b|\bAll-?In\s+or\s+Fold\b|\bAnte\s+\d+|\u20AE\s*\d|\bT\$\s*\d|\s[-–]\s*\d+(?:[.,]\d+)?\s*/\s*\d+(?:[.,]\d+)?\s*\(\d+(?:[.,]\d+)?\)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex BrowserWindowSuffixRegex = new(
        @"[-–—]\s*(Google Chrome|Microsoft Edge|Mozilla Firefox|Brave|Opera|Vivaldi|Chromium)\s*$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Pure, room-agnostic title filter shared synchronously by Board (Alt+A), River Vault (Alt+S),
    /// Combo Mode (Alt+C), and Zica Stamps (Alt+Z).
    /// - "*" in userFilterSpec allows any non-desktop window.
    /// - Custom comma/semicolon keywords in userFilterSpec match any listed keyword (case-insensitive).
    /// - When userFilterSpec is empty and onlyGameTables is true (default), matches universal card-table terms
    ///   plus standalone desktop "Poker" client windows (while blocking web browsers unless showing a Replayer).
    /// </summary>
    public static bool MatchesTableWindowTitle(string? title, bool onlyGameTables, string? userFilterSpec)
    {
        string safeTitle = title ?? string.Empty;
        string trimmedSpec = (userFilterSpec ?? string.Empty).Trim();

        if (trimmedSpec == "*")
        {
            return true;
        }

        if (!string.IsNullOrEmpty(trimmedSpec))
        {
            if (string.IsNullOrWhiteSpace(safeTitle)) return false;
            string[] tokens = trimmedSpec.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (tokens.Length == 0) return !onlyGameTables || MatchesBuiltInTableHeuristics(safeTitle);

            foreach (string token in tokens)
            {
                if (token == "*" || safeTitle.Contains(token, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        if (!onlyGameTables)
        {
            return true;
        }

        return MatchesBuiltInTableHeuristics(safeTitle);
    }

    private static bool MatchesBuiltInTableHeuristics(string title)
    {
        if (string.IsNullOrWhiteSpace(title)) return false;

        if (UniversalTableTitleRegex.IsMatch(title))
        {
            return true;
        }

        // Frameless desktop clients often expose only a short generic title containing "Poker" without blinds/table in Win32 text.
        // Allow those desktop windows while keeping standard web browser tabs (Chrome/Edge/Firefox/Brave/Opera) blocked!
        if (title.Contains("poker", StringComparison.OrdinalIgnoreCase) && !BrowserWindowSuffixRegex.IsMatch(title))
        {
            return true;
        }

        return false;
    }

    public static bool MatchesOptionalWindowFilter(IntPtr hwnd, bool onlyGameTables, string? userFilterSpec)
    {
        if (!onlyGameTables && string.IsNullOrWhiteSpace(userFilterSpec)) return true;
        if (string.Equals(userFilterSpec?.Trim(), "*", StringComparison.Ordinal)) return true;
        if (hwnd == IntPtr.Zero) return false;

        int len = NativeMethods.GetWindowTextLength(hwnd);
        if (len <= 0) return false;

        StringBuilder sb = new(Math.Min(len + 2, 512));
        NativeMethods.GetWindowText(hwnd, sb, sb.Capacity);
        return MatchesTableWindowTitle(sb.ToString(), onlyGameTables, userFilterSpec);
    }

    public static bool IsWindowStillActiveAt(IntPtr hwnd, RectD expectedBounds, double maxDriftPx = 140.0)
    {
        if (hwnd == IntPtr.Zero) return true; // Non-attached demo overlay
        if (!TryGetWindowBoundsPhysical(hwnd, out RectD cur)) return false; // Closed, hidden, minimized, or cloaked
        double drift = double.Hypot(cur.CenterX - expectedBounds.CenterX, cur.CenterY - expectedBounds.CenterY);
        return drift <= maxDriftPx;
    }

    private static bool IsUsableTargetWindow(IntPtr hwnd) =>
        !IsShellOrDesktopWindow(hwnd) && !IsWindowCloaked(hwnd) && !IsGhostOrToolOverlay(hwnd) && TryGetWindowBoundsPhysical(hwnd, out _);
}
