using System.Windows;
using System.Windows.Threading;
using AnTiltOte.Audio;
using AnTiltOte.Engine;
using AnTiltOte.Interop;
using AnTiltOte.Models;
using AnTiltOte.UI;

namespace AnTiltOte.Services;

/// <summary>
/// Manages multiple simultaneous 60fps mask overlays across arbitrary windows/monitors,
/// proportional window-relative learning (rx, ry, rw, rh), live drag/resize saving,
/// and the instant test dose ("Tomar 1 Dose de Teste").
/// </summary>
public sealed class OverlayManager : IDisposable
{
    private readonly ConfigStore _store;
    private readonly SoundEngine _sound;
    private readonly List<MaskOverlayWindow> _active = [];
    private readonly List<ZicaStampWindow> _activeStamps = [];
    private readonly Dictionary<IntPtr, DispatcherTimer> _pendingComboVaultTimers = [];
    private readonly Func<IntPtr> _getControllerHandle;

    private int _phraseSequence;
    private int _stampSequence;
    private bool _isAdjustModeActive;
    private IntPtr _lastTargetHandle;

    public AppConfig Config { get; }
    public DailyStats Stats { get; }
    public bool IsAdjustModeActive => _isAdjustModeActive;
    public int ActiveMaskCount => _active.Count;

    public event Action<string>? StatusMessage;
    public event Action? StatsChanged;
    public event Action<bool>? AdjustModeChanged;
    public event Action? ConfigChanged;

    public OverlayManager(
        AppConfig config,
        DailyStats stats,
        ConfigStore store,
        SoundEngine sound,
        Func<IntPtr> getControllerHandle)
    {
        Config = config;
        Stats = stats;
        _store = store;
        _sound = sound;
        _getControllerHandle = getControllerHandle;
    }

    private bool TryResolveAllowedTargetWindow(out TargetWindowSnapshot target, out int cx, out int cy)
    {
        HashSet<IntPtr> ignored = BuildIgnoredHandleSet();
        (cx, cy) = WindowTracker.GetCursorPosition();
        target = WindowTracker.ResolveTargetAtPoint(cx, cy, ignored);

        if (!target.HasTargetWindow)
        {
            return false;
        }

        if (!WindowTracker.MatchesOptionalWindowFilter(target.Handle, Config.OnlyGameTableWindows, Config.WindowTitleFilter))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Computes calibrated Combo Mode timing for the delayed "COFRE DO RIVER" giant slow-roll card shield:
    /// Fires right as the main board animation enters its final third (~58% of board duration) when the
    /// slow-roll giant river peel begins, and stays sealed through the entire peel (~3.2s+ synced with reveal).
    /// </summary>
    public static (double DelaySeconds, double VaultDurationSeconds) ComputeComboVaultTiming(double boardDurationSeconds)
    {
        double clampedBoard = Math.Clamp(boardDurationSeconds, 2.0, 25.0);
        double delay = Math.Round(Math.Clamp(clampedBoard * 0.58, 1.2, 12.0), 2);
        double duration = Math.Round(Math.Clamp((clampedBoard - delay) + 0.65, 3.0, 12.0), 2);
        return (delay, duration);
    }

    private void CancelPendingComboVault(IntPtr hwnd)
    {
        if (_pendingComboVaultTimers.Remove(hwnd, out DispatcherTimer? timer))
        {
            timer.Stop();
        }
    }

    private void CancelAllPendingComboVaults()
    {
        foreach (DispatcherTimer timer in _pendingComboVaultTimers.Values)
        {
            timer.Stop();
        }
        _pendingComboVaultTimers.Clear();
    }

    /// <summary>
    /// Alt+A: Strict 1-Board-Mask-Per-Window cursor-guided dose with ZERO-GAP seamless replacement!
    /// When re-triggered on the same table while a mask is already showing, the new mask renders at full opacity
    /// ON TOP first and only then removes the previous mask behind it — 0ms exposed board!
    /// </summary>
    public void ApplyDoseAtCursor()
    {
        if (!TryResolveAllowedTargetWindow(out TargetWindowSnapshot target, out _, out _))
        {
            return;
        }

        _lastTargetHandle = target.Handle;
        RectD maskRect = ProportionalLayoutEngine.ComputeMaskPhysicalRect(
            target.WindowBoundsPhysical,
            Config.CurrentZone,
            target.MonitorBoundsPhysical,
            target.DpiScale);

        List<MaskOverlayWindow> previousBoards = _active
            .Where(o => o.TargetWindowHandle == target.Handle && !o.IsGiantCardShield)
            .ToList();

        bool seamlessSwap = previousBoards.Count > 0;
        MaskOverlayWindow fresh = SpawnOverlay(
            target.Handle,
            maskRect,
            target.DpiScale,
            isDemo: false,
            startInAdjust: false,
            countDose: true,
            isGiantCardShield: false,
            targetBounds: target.WindowBoundsPhysical,
            instantOpaque: seamlessSwap);

        ClosePreviousAfterPainted(fresh, previousBoards);
    }

    /// <summary>
    /// Alt+S: Dedicated independent "COFRE DO RIVER" shield strictly covering the giant slow-reveal river card!
    /// </summary>
    public void ApplyGiantCardShieldAtCursor()
    {
        if (!TryResolveAllowedTargetWindow(out TargetWindowSnapshot target, out _, out _))
        {
            return;
        }

        _lastTargetHandle = target.Handle;
        CancelPendingComboVault(target.Handle);

        RectD shieldRect = ProportionalLayoutEngine.ComputeMaskPhysicalRect(
            target.WindowBoundsPhysical,
            Config.CurrentVaultZone,
            target.MonitorBoundsPhysical,
            target.DpiScale);

        List<MaskOverlayWindow> previousVaults = _active
            .Where(o => o.TargetWindowHandle == target.Handle && o.IsGiantCardShield)
            .ToList();

        MaskOverlayWindow fresh = SpawnOverlay(
            target.Handle,
            shieldRect,
            target.DpiScale,
            isDemo: false,
            startInAdjust: false,
            countDose: true,
            isGiantCardShield: true,
            targetBounds: target.WindowBoundsPhysical,
            instantOpaque: previousVaults.Count > 0);

        ClosePreviousAfterPainted(fresh, previousVaults);
    }

    /// <summary>
    /// Alt+C (Combo Mode): 1-key full-table protection!
    /// 1) Launches the Board mask at the user's configured size/preset (with zero-gap swap if already open),
    /// 2) Stamps Hero + hovered Villain % bubbles immediately, AND
    /// 3) Schedules the dedicated "COFRE DO RIVER" giant slow-roll shield to drop in automatically near the
    ///    final third (~58%) of the board animation — cancelling cleanly if the board or table closes early!
    /// </summary>
    public void ApplyComboAtCursor()
    {
        if (!TryResolveAllowedTargetWindow(out TargetWindowSnapshot target, out int cx, out int cy))
        {
            return;
        }

        _lastTargetHandle = target.Handle;
        CancelPendingComboVault(target.Handle);

        // 1. Honor user's exact configured Board preset / custom size (zero-gap swap over any previous board!)
        RectD boardRect = ProportionalLayoutEngine.ComputeMaskPhysicalRect(
            target.WindowBoundsPhysical,
            Config.CurrentZone,
            target.MonitorBoundsPhysical,
            target.DpiScale);

        List<MaskOverlayWindow> previousMasks = _active
            .Where(o => o.TargetWindowHandle == target.Handle)
            .ToList();

        MaskOverlayWindow boardMask = SpawnOverlay(
            target.Handle,
            boardRect,
            target.DpiScale,
            isDemo: false,
            startInAdjust: false,
            countDose: true,
            isGiantCardShield: false,
            targetBounds: target.WindowBoundsPhysical,
            instantOpaque: previousMasks.Count > 0);

        ClosePreviousAfterPainted(boardMask, previousMasks);

        // 2. Schedule "COFRE DO RIVER" to slam down right at the final third (~58%) when giant slow-roll pops!
        (double vaultDelay, double vaultDuration) = ComputeComboVaultTiming(Config.DurationSeconds);
        IntPtr tableHwnd = target.Handle;
        RectD tableBounds = target.WindowBoundsPhysical;
        RectD tableMonitor = target.MonitorBoundsPhysical;
        double tableDpi = target.DpiScale;

        DispatcherTimer vaultTimer = new() { Interval = TimeSpan.FromSeconds(vaultDelay) };
        vaultTimer.Tick += (_, _) =>
        {
            vaultTimer.Stop();
            _pendingComboVaultTimers.Remove(tableHwnd);

            // Abort cleanly if user already closed the board mask or minimized/closed the table!
            if (!_active.Contains(boardMask) || !WindowTracker.IsWindowStillActiveAt(tableHwnd, tableBounds))
            {
                return;
            }

            RectD vaultRect = ProportionalLayoutEngine.ComputeMaskPhysicalRect(
                tableBounds,
                Config.CurrentVaultZone,
                tableMonitor,
                tableDpi);

            List<MaskOverlayWindow> oldVaults = _active
                .Where(o => o.TargetWindowHandle == tableHwnd && o.IsGiantCardShield)
                .ToList();

            MaskOverlayWindow vault = SpawnOverlay(
                tableHwnd,
                vaultRect,
                tableDpi,
                isDemo: false,
                startInAdjust: false,
                countDose: false,
                isGiantCardShield: true,
                targetBounds: tableBounds,
                instantOpaque: oldVaults.Count > 0,
                durationOverrideSeconds: vaultDuration);

            ClosePreviousAfterPainted(vault, oldVaults);
        };
        _pendingComboVaultTimers[tableHwnd] = vaultTimer;
        vaultTimer.Start();

        // 3. Stamp Hero's % bubble automatically
        ZicaSpawnResult heroSpawn = ZicaSnapEngine.ResolveForSeatId(
            "seat-hero",
            target.WindowBoundsPhysical,
            target.MonitorBoundsPhysical,
            target.DpiScale,
            Config.ZicaAnchors);
        if (heroSpawn.SnappedToFence && heroSpawn.PhysicalRect.IsValid)
        {
            SpawnZicaAtResolvedSpot(target, heroSpawn);
        }

        // 4. If cursor is inside a villain's green seat zone (different from Hero), stamp THAT villain too!
        double relX = (cx - target.WindowBoundsPhysical.Left) / target.WindowBoundsPhysical.Width;
        double relY = (cy - target.WindowBoundsPhysical.Top) / target.WindowBoundsPhysical.Height;
        ZicaSeatZone? hoveredSeat = ZicaSnapEngine.FindSeatZone(relX, relY);
        if (hoveredSeat is not null && !string.Equals(hoveredSeat.Id, "seat-hero", StringComparison.OrdinalIgnoreCase))
        {
            ZicaSpawnResult villainSpawn = ZicaSnapEngine.ResolveForSeatId(
                hoveredSeat.Id,
                target.WindowBoundsPhysical,
                target.MonitorBoundsPhysical,
                target.DpiScale,
                Config.ZicaAnchors);
            if (villainSpawn.SnappedToFence && villainSpawn.PhysicalRect.IsValid)
            {
                SpawnZicaAtResolvedSpot(target, villainSpawn);
            }
        }
    }

    private static void ClosePreviousAfterPainted(MaskOverlayWindow fresh, List<MaskOverlayWindow> previous)
    {
        if (previous.Count == 0) return;
        // Close old overlays ONLY AFTER the new opaque overlay has rendered its first frame (0ms board exposure!)
        fresh.Dispatcher.BeginInvoke(DispatcherPriority.Render, () =>
        {
            foreach (MaskOverlayWindow old in previous)
            {
                old.TriggerRevealExit(immediate: true);
            }
        });
    }

    /// <summary>
    /// Alt+Z: Rapid-fire "Carimbo Zica" strictly inside the 8 calibrated green seat trigger zones!
    /// Never spawns stray stickers outside the 8 green seat zones.
    /// </summary>
    public void ApplyZicaStampAtCursor()
    {
        if (!TryResolveAllowedTargetWindow(out TargetWindowSnapshot target, out int cx, out int cy))
        {
            return;
        }

        ZicaSpawnResult spawn = ZicaSnapEngine.ResolveSpawnRect(
            cx,
            cy,
            target.WindowBoundsPhysical,
            hasTargetWindow: true,
            target.MonitorBoundsPhysical,
            target.DpiScale,
            Config.ZicaWidthDip,
            Config.ZicaHeightDip,
            Config.ZicaAnchors,
            useBuiltInPriors: true,
            strictSeatZonesOnly: true);

        // Strictly inside the 8 green seat zones — outside them, spawn NOTHING!
        if (!spawn.SnappedToFence || !spawn.PhysicalRect.IsValid)
        {
            return;
        }

        SpawnZicaAtResolvedSpot(target, spawn);
    }

    private void SpawnZicaAtResolvedSpot(TargetWindowSnapshot target, ZicaSpawnResult spawn)
    {
        double dpi = target.DpiScale;

        // If any existing stamp in THIS SAME seat zone sits at an outdated position or size (e.g. adjusted on another table),
        // close it immediately so only the fresh calibrated stack appears (never touching other seats!).
        if (!string.IsNullOrWhiteSpace(spawn.MatchedAnchorId))
        {
            foreach (ZicaStampWindow old in _activeStamps.ToList())
            {
                if (old.TargetWindowHandle == target.Handle &&
                    string.Equals(old.MatchedAnchorId, spawn.MatchedAnchorId, StringComparison.OrdinalIgnoreCase))
                {
                    RectD r = old.GetCurrentPhysicalRect();
                    double dist = double.Hypot(r.CenterX - spawn.PhysicalRect.CenterX, r.CenterY - spawn.PhysicalRect.CenterY);
                    if (dist > 16.0 * dpi || Math.Abs(r.Width - spawn.PhysicalRect.Width) > 8.0 * dpi)
                    {
                        old.TriggerClose(immediate: true);
                    }
                }
            }
        }

        // Rapid-fire tension stacking! Pressing Alt+Z repeatedly over the same seat piles crooked rubber stamps
        // right on top of each other (with playful micro-jitter) while capping buried layers for zero lag.
        List<ZicaStampWindow> sameSpotStamps = _activeStamps
            .Where(s => s.TargetWindowHandle == target.Handle &&
                        double.Hypot(s.GetCurrentPhysicalRect().CenterX - spawn.PhysicalRect.CenterX,
                                     s.GetCurrentPhysicalRect().CenterY - spawn.PhysicalRect.CenterY) < 48.0 * dpi)
            .ToList();

        RectD finalRect = spawn.PhysicalRect;
        if (sameSpotStamps.Count > 0)
        {
            double jx = Math.Round(((Random.Shared.NextDouble() * 12.0) - 6.0) * dpi);
            double jy = Math.Round(((Random.Shared.NextDouble() * 8.0) - 4.0) * dpi);
            finalRect = new RectD(finalRect.Left + jx, finalRect.Top + jy, finalRect.Width, finalRect.Height);

            while (sameSpotStamps.Count >= 6)
            {
                sameSpotStamps[0].TriggerClose(immediate: true);
                sameSpotStamps.RemoveAt(0);
            }
        }

        List<ZicaStampWindow> windowStamps = _activeStamps.Where(s => s.TargetWindowHandle == target.Handle).ToList();
        while (windowStamps.Count >= ZicaSnapEngine.MaxStampsPerWindow)
        {
            windowStamps[0].TriggerClose(immediate: true);
            windowStamps.RemoveAt(0);
        }

        int idx = _stampSequence++;
        ZicaStampWindow stamp = new(
            Config,
            _sound,
            finalRect,
            dpi,
            idx,
            targetWindowHandle: target.Handle,
            matchedAnchorId: spawn.MatchedAnchorId,
            targetWindowBoundsAtSpawn: target.WindowBoundsPhysical);

        stamp.SizeAdjusted += OnZicaStampAdjusted;
        stamp.StampClosed += s =>
        {
            s.SizeAdjusted -= OnZicaStampAdjusted;
            _activeStamps.Remove(s);
        };

        _activeStamps.Add(stamp);
        stamp.Show();
    }

    private void OnZicaStampAdjusted(ZicaStampWindow stamp, RectD newRect)
    {
        if (!newRect.IsValid) return;

        double sDpi = stamp.GetActualDpiScale();
        RectD dip = newRect.ToDip(sDpi);

        // Probe real window underneath the stamp center so each seat's fence learns its own independent size & spot!
        HashSet<IntPtr> ignored = BuildIgnoredHandleSet();
        TargetWindowSnapshot underCenter = WindowTracker.ResolveTargetAtPoint(
            (int)newRect.CenterX,
            (int)newRect.CenterY,
            ignored);

        bool hasWin = underCenter.HasTargetWindow;
        RectD winBounds = underCenter.WindowBoundsPhysical;
        if (hasWin)
        {
            stamp.TargetWindowHandle = underCenter.Handle;
        }
        else if (stamp.TargetWindowHandle != IntPtr.Zero &&
                 WindowTracker.TryGetWindowBoundsPhysical(stamp.TargetWindowHandle, out RectD prevWin))
        {
            hasWin = true;
            winBounds = prevWin;
        }

        // Only update global fallback dimensions when outside a window — never bleed one seat's size into other seats!
        if (!hasWin)
        {
            Config.ZicaWidthDip = Math.Round(dip.Width, 1);
            Config.ZicaHeightDip = Math.Round(dip.Height, 1);
        }

        stamp.MatchedAnchorId = ZicaSnapEngine.LearnOrUpdateAnchor(
            Config.ZicaAnchors,
            stamp.MatchedAnchorId,
            newRect,
            winBounds,
            hasWin,
            sDpi);

        // Immediately clear any older stamps still lingering in the OLD position of THIS SAME seat zone
        // (leaving stamps in all other seats and tables completely untouched!)
        if (!string.IsNullOrWhiteSpace(stamp.MatchedAnchorId))
        {
            foreach (ZicaStampWindow stale in _activeStamps.ToList())
            {
                if (ReferenceEquals(stale, stamp)) continue;
                if (stale.TargetWindowHandle == stamp.TargetWindowHandle &&
                    string.Equals(stale.MatchedAnchorId, stamp.MatchedAnchorId, StringComparison.OrdinalIgnoreCase))
                {
                    stale.TriggerClose(immediate: true);
                }
            }
        }

        _store.SaveConfig(Config);
        ConfigChanged?.Invoke();
    }

    public void ClearZicaAnchors()
    {
        Config.ZicaAnchors.Clear();
        _store.SaveConfig(Config);
        ConfigChanged?.Invoke();
    }

    /// <summary>
    /// Shift+Q (or middle click): Uncovers immediately any Zica stamp or mask under the cursor.
    /// </summary>
    public void HideUnderCursor()
    {
        (int cx, int cy) = WindowTracker.GetCursorPosition();

        // Sweep away any stacked Zica stamps under the cursor in 1 clean tap!
        bool closedAnyStamp = false;
        for (int i = _activeStamps.Count - 1; i >= 0; i--)
        {
            ZicaStampWindow st = _activeStamps[i];
            if (st.GetCurrentPhysicalRect().Contains(cx, cy))
            {
                st.TriggerClose();
                closedAnyStamp = true;
            }
        }
        if (closedAnyStamp) return;

        if (_active.Count == 0)
        {
            if (_activeStamps.Count > 0)
            {
                _activeStamps[^1].TriggerClose();
            }
            return;
        }

        for (int i = _active.Count - 1; i >= 0; i--)
        {
            MaskOverlayWindow ov = _active[i];
            if (ov.GetCurrentPhysicalRect().Contains(cx, cy))
            {
                ov.TriggerRevealExit(immediate: false);
                return;
            }
        }

        _active[^1].TriggerRevealExit(immediate: false);
    }

    public void HideAll(bool immediate = false)
    {
        CancelAllPendingComboVaults();
        _isAdjustModeActive = false;
        AdjustModeChanged?.Invoke(false);
        foreach (MaskOverlayWindow ov in _active.ToList())
        {
            ov.TriggerRevealExit(immediate);
        }
        foreach (ZicaStampWindow st in _activeStamps.ToList())
        {
            st.TriggerClose(immediate);
        }
    }

    /// <summary>
    /// Instant Test Dose ("💊 TOMAR 1 DOSE DE TESTE AGORA!"):
    /// Respects user's saved position & size once adjusted! Only uses center-screen welcome spot on first virgin run.
    /// </summary>
    public void RunInstantDemo(Window? referenceWindow = null)
    {
        if (_isAdjustModeActive)
        {
            ToggleAdjustMode();
        }

        double dpi = WindowTracker.GetDpiScaleForWindow(_getControllerHandle());
        RectD demoRect;
        IntPtr targetHandle = IntPtr.Zero;

        if (Config.HasUserCustomizedGeometry && Config.LastScreenX.HasValue && Config.LastScreenY.HasValue)
        {
            // Honor exact saved position & size — NEVER jump back up to the top of the screen!
            int sx = (int)Config.LastScreenX.Value;
            int sy = (int)Config.LastScreenY.Value;
            RectD savedMonitor = WindowTracker.GetMonitorWorkAreaAt(sx, sy);

            if (_lastTargetHandle != IntPtr.Zero && WindowTracker.TryGetWindowBoundsPhysical(_lastTargetHandle, out RectD winBounds))
            {
                targetHandle = _lastTargetHandle;
                dpi = WindowTracker.GetDpiScaleForWindow(targetHandle);
                demoRect = ProportionalLayoutEngine.ComputeMaskPhysicalRect(
                    winBounds,
                    Config.CurrentZone,
                    savedMonitor,
                    dpi);
            }
            else
            {
                demoRect = ProportionalLayoutEngine.ComputeFallbackPhysicalRect(
                    Config.LastScreenX.Value,
                    Config.LastScreenY.Value,
                    Config.FallbackWidthDip,
                    Config.FallbackHeightDip,
                    savedMonitor,
                    dpi);
            }
        }
        else
        {
            (int cx, int cy) = WindowTracker.GetCursorPosition();
            if (referenceWindow is not null && referenceWindow.IsVisible)
            {
                cx = (int)((referenceWindow.Left + (referenceWindow.Width * 0.5)) * dpi);
                cy = (int)((referenceWindow.Top + (referenceWindow.Height * 0.5)) * dpi);
            }

            RectD monitor = WindowTracker.GetMonitorWorkAreaAt(cx, cy);
            double demoW = Math.Clamp(monitor.Width * 0.30, 380 * dpi, 560 * dpi);
            double demoH = Math.Clamp(demoW * 0.36, 145 * dpi, 215 * dpi);

            double left = monitor.CenterX - (demoW * 0.5);
            double top = monitor.CenterY - (demoH * 0.5);
            demoRect = new RectD(left, top, demoW, demoH);
        }

        SpawnOverlay(targetHandle, demoRect, dpi, isDemo: true, startInAdjust: false, countDose: true);
    }

    /// <summary>
    /// Opens a persistent adjustment overlay (timer paused) to visually position/resize without rush.
    /// </summary>
    public void ToggleAdjustMode()
    {
        if (_isAdjustModeActive)
        {
            _isAdjustModeActive = false;
            foreach (MaskOverlayWindow ov in _active.ToList())
            {
                SaveGeometryFromOverlay(ov, ov.GetCurrentPhysicalRect());
                ov.SetAdjustMode(false);
                ov.TriggerRevealExit(immediate: true);
            }
            AdjustModeChanged?.Invoke(false);
            StatusMessage?.Invoke(LocalizationService.T(Config.Language, "toast_adjust_saved"));
            return;
        }

        _isAdjustModeActive = true;
        AdjustModeChanged?.Invoke(true);

        if (_active.Count > 0)
        {
            foreach (MaskOverlayWindow ov in _active)
            {
                ov.SetAdjustMode(true);
            }
        }
        else
        {
            double dpi = WindowTracker.GetDpiScaleForWindow(_getControllerHandle());
            RectD rect;
            IntPtr targetHandle = IntPtr.Zero;

            if (Config.HasUserCustomizedGeometry && Config.LastScreenX.HasValue && Config.LastScreenY.HasValue)
            {
                RectD monitor = WindowTracker.GetMonitorWorkAreaAt((int)Config.LastScreenX.Value, (int)Config.LastScreenY.Value);
                rect = ProportionalLayoutEngine.ComputeFallbackPhysicalRect(
                    Config.LastScreenX.Value,
                    Config.LastScreenY.Value,
                    Config.FallbackWidthDip,
                    Config.FallbackHeightDip,
                    monitor,
                    dpi);
            }
            else
            {
                (int cx, int cy) = WindowTracker.GetCursorPosition();
                RectD monitor = WindowTracker.GetMonitorWorkAreaAt(cx, cy);
                double w = Math.Clamp(Config.FallbackWidthDip * dpi, 320 * dpi, 540 * dpi);
                double h = Math.Clamp(Config.FallbackHeightDip * dpi, 120 * dpi, 220 * dpi);
                rect = new RectD(monitor.CenterX - (w * 0.5), monitor.CenterY - (h * 0.5), w, h);
            }

            SpawnOverlay(targetHandle, rect, dpi, isDemo: false, startInAdjust: true, countDose: false);
        }

        StatusMessage?.Invoke(LocalizationService.T(Config.Language, "toast_adjust_on"));
    }

    public void RefreshOpenOverlays()
    {
        foreach (MaskOverlayWindow ov in _active.ToList())
        {
            ov.RefreshConfig();
        }
    }

    private MaskOverlayWindow SpawnOverlay(
        IntPtr targetHandle,
        RectD physicalRect,
        double dpiScale,
        bool isDemo,
        bool startInAdjust,
        bool countDose,
        bool isGiantCardShield = false,
        RectD targetBounds = default,
        bool instantOpaque = false,
        double? durationOverrideSeconds = null)
    {
        int phraseIdx = _phraseSequence++;
        MaskOverlayWindow overlay = new(
            Config,
            _sound,
            targetHandle,
            physicalRect,
            dpiScale,
            phraseIdx,
            isDemoMode: isDemo,
            startInAdjustMode: startInAdjust,
            isGiantCardShield: isGiantCardShield,
            targetWindowBoundsAtSpawn: targetBounds,
            instantOpaque: instantOpaque,
            durationOverrideSeconds: durationOverrideSeconds);

        overlay.GeometryAdjusted += OnOverlayGeometryAdjusted;
        overlay.OverlayCompleted += OnOverlayCompleted;

        _active.Add(overlay);
        overlay.Show();

        if (countDose)
        {
            Stats.RecordDose();
            _store.SaveStats(Stats);
            StatsChanged?.Invoke();
        }

        return overlay;
    }

    private void OnOverlayGeometryAdjusted(MaskOverlayWindow overlay, RectD newPhysicalRect)
    {
        SaveGeometryFromOverlay(overlay, newPhysicalRect);
    }

    private void SaveGeometryFromOverlay(MaskOverlayWindow overlay, RectD physicalRect)
    {
        if (!physicalRect.IsValid) return;

        // Always probe what real window sits directly underneath the mask center (ignoring anTILTote & overlays)
        HashSet<IntPtr> ignored = BuildIgnoredHandleSet();
        TargetWindowSnapshot underCenter = WindowTracker.ResolveTargetAtPoint(
            (int)physicalRect.CenterX,
            (int)physicalRect.CenterY,
            ignored);

        RectD resolvedWinBounds = default;
        bool hasResolvedWin = false;
        if (underCenter.HasTargetWindow)
        {
            overlay.TargetWindowHandle = underCenter.Handle;
            _lastTargetHandle = underCenter.Handle;
            resolvedWinBounds = underCenter.WindowBoundsPhysical;
            hasResolvedWin = true;
        }
        else if (overlay.TargetWindowHandle != IntPtr.Zero &&
                 WindowTracker.TryGetWindowBoundsPhysical(overlay.TargetWindowHandle, out RectD prevBounds))
        {
            _lastTargetHandle = overlay.TargetWindowHandle;
            resolvedWinBounds = prevBounds;
            hasResolvedWin = true;
        }

        // Dedicated River Vault persists its OWN independent proportional zone without altering the Board preset!
        if (overlay.IsGiantCardShield)
        {
            if (hasResolvedWin)
            {
                ProportionalZone learnedVault = ProportionalLayoutEngine.LearnZoneFromMask(physicalRect, resolvedWinBounds);
                Config.ApplyVaultZone(learnedVault);
                _store.SaveConfig(Config);
            }
            return;
        }

        double dpi = overlay.GetActualDpiScale();
        RectD dip = physicalRect.ToDip(dpi);

        Config.FallbackWidthDip = Math.Round(dip.Width, 1);
        Config.FallbackHeightDip = Math.Round(dip.Height, 1);
        Config.LastScreenX = Math.Round(physicalRect.CenterX, 1);
        Config.LastScreenY = Math.Round(physicalRect.CenterY, 1);
        Config.HasUserCustomizedGeometry = true;

        if (hasResolvedWin)
        {
            ProportionalZone learned = ProportionalLayoutEngine.LearnZoneFromMask(physicalRect, resolvedWinBounds);
            Config.ApplyZone(learned, CoveragePresetId.Custom);
        }

        _store.SaveConfig(Config);
        ConfigChanged?.Invoke();
    }

    private void OnOverlayCompleted(MaskOverlayWindow overlay, int peakBpm)
    {
        overlay.GeometryAdjusted -= OnOverlayGeometryAdjusted;
        overlay.OverlayCompleted -= OnOverlayCompleted;
        _active.Remove(overlay);
        if (!overlay.IsGiantCardShield && overlay.TargetWindowHandle != IntPtr.Zero)
        {
            // Only cancel pending combo vault if NO board mask remains on this table
            if (!_active.Any(o => o.TargetWindowHandle == overlay.TargetWindowHandle && !o.IsGiantCardShield))
            {
                CancelPendingComboVault(overlay.TargetWindowHandle);
            }
        }

        if (peakBpm > 82)
        {
            Stats.RecordPeakBpm(peakBpm);
            _store.SaveStats(Stats);
            StatsChanged?.Invoke();
        }

        if (_active.Count == 0 && _isAdjustModeActive)
        {
            _isAdjustModeActive = false;
            AdjustModeChanged?.Invoke(false);
        }
    }

    private HashSet<IntPtr> BuildIgnoredHandleSet()
    {
        HashSet<IntPtr> set = [];
        IntPtr ctrl = _getControllerHandle();
        if (ctrl != IntPtr.Zero) set.Add(ctrl);
        foreach (MaskOverlayWindow ov in _active)
        {
            if (ov.WindowHandle != IntPtr.Zero) set.Add(ov.WindowHandle);
        }
        foreach (ZicaStampWindow st in _activeStamps)
        {
            if (st.WindowHandle != IntPtr.Zero) set.Add(st.WindowHandle);
        }
        return set;
    }

    public void Dispose()
    {
        HideAll(immediate: true);
    }
}
