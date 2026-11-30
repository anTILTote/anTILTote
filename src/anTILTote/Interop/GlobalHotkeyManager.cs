using System.Windows.Interop;
using AnTiltOte.Engine;

namespace AnTiltOte.Interop;

public sealed record HotkeyRegistrationReport(
    bool ApplyOk,
    bool ZicaOk,
    bool GiantCardOk,
    bool ComboOk,
    bool HideOk,
    bool PeekOk,
    IReadOnlyList<string> Conflicts);

/// <summary>
/// Standard Win32 RegisterHotKey manager + Single-Instance Wake message receiver.
/// Registers Peek WITHOUT MOD_NOREPEAT so holding F9 / Alt+Q fires continuous WM_HOTKEY heartbeats
/// even across elevated foreground windows!
/// </summary>
public sealed class GlobalHotkeyManager : IDisposable
{
    public const int IdApply = 0xA101;
    public const int IdZica = 0xA102;
    public const int IdHide = 0xA103;
    public const int IdPeek = 0xA104;
    public const int IdGiantCard = 0xA105;
    public const int IdCombo = 0xA106;
    public static readonly uint WakeMessageId = NativeMethods.RegisterWindowMessage("anTILTote_v1_WakeController");

    private HwndSource? _source;
    private readonly HashSet<int> _registeredIds = [];
    private bool _disposed;

    public event Action? ApplyPressed;
    public event Action? ZicaPressed;
    public event Action? GiantCardPressed;
    public event Action? ComboPressed;
    public event Action? HideUnderCursorPressed;
    public event Action? PeekHeartbeatPressed;
    public event Action? WakeRequested;

    public static void BroadcastWakeExistingInstance()
    {
        if (WakeMessageId != 0)
        {
            NativeMethods.PostMessage(NativeMethods.HwndBroadcast, WakeMessageId, IntPtr.Zero, IntPtr.Zero);
        }
    }

    public void Attach(IntPtr windowHandle)
    {
        Detach();
        _source = HwndSource.FromHwnd(windowHandle);
        _source?.AddHook(WndProc);
    }

    public HotkeyRegistrationReport RegisterAll(
        string applySpec,
        string zicaSpec,
        string hideSpec,
        string peekSpec = "F9",
        string giantCardSpec = "Alt+S",
        string comboSpec = "Alt+C")
    {
        UnregisterAll();
        List<string> conflicts = [];

        bool applyOk = TryRegister(IdApply, applySpec, allowRepeat: false, conflicts);
        bool zicaOk = TryRegister(IdZica, zicaSpec, allowRepeat: false, conflicts);
        bool giantOk = TryRegister(IdGiantCard, giantCardSpec, allowRepeat: false, conflicts);
        bool comboOk = TryRegister(IdCombo, comboSpec, allowRepeat: false, conflicts);
        bool hideOk = TryRegister(IdHide, hideSpec, allowRepeat: false, conflicts);
        bool peekOk = TryRegister(IdPeek, peekSpec, allowRepeat: true, conflicts);

        return new HotkeyRegistrationReport(applyOk, zicaOk, giantOk, comboOk, hideOk, peekOk, conflicts);
    }

    private bool TryRegister(int id, string spec, bool allowRepeat, List<string> conflicts)
    {
        if (_source is null || _source.Handle == IntPtr.Zero)
        {
            return false;
        }

        if (!HotkeyParser.TryParse(spec, out ParsedHotkey parsed))
        {
            conflicts.Add($"{spec} (inválido)");
            return false;
        }

        uint mods = allowRepeat ? (parsed.Modifiers & ~HotkeyParser.ModNoRepeat) : parsed.Modifiers;
        if (NativeMethods.RegisterHotKey(_source.Handle, id, mods, parsed.VirtualKey))
        {
            _registeredIds.Add(id);
            return true;
        }

        conflicts.Add($"{parsed.NormalizedDisplay} (em uso por outro app)");
        return false;
    }

    public void UnregisterAll()
    {
        if (_source is null || _source.Handle == IntPtr.Zero)
        {
            _registeredIds.Clear();
            return;
        }

        foreach (int id in _registeredIds)
        {
            NativeMethods.UnregisterHotKey(_source.Handle, id);
        }
        _registeredIds.Clear();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (WakeMessageId != 0 && (uint)msg == WakeMessageId)
        {
            WakeRequested?.Invoke();
            handled = true;
            return IntPtr.Zero;
        }

        if (msg == NativeMethods.WmHotkey)
        {
            int id = wParam.ToInt32();
            switch (id)
            {
                case IdApply:
                    ApplyPressed?.Invoke();
                    handled = true;
                    break;
                case IdZica:
                    ZicaPressed?.Invoke();
                    handled = true;
                    break;
                case IdGiantCard:
                    GiantCardPressed?.Invoke();
                    handled = true;
                    break;
                case IdCombo:
                    ComboPressed?.Invoke();
                    handled = true;
                    break;
                case IdHide:
                    HideUnderCursorPressed?.Invoke();
                    handled = true;
                    break;
                case IdPeek:
                    PeekStateCoordinator.NotifyPeekPulse();
                    PeekHeartbeatPressed?.Invoke();
                    handled = true;
                    break;
            }
        }
        return IntPtr.Zero;
    }

    public void Detach()
    {
        UnregisterAll();
        if (_source is not null)
        {
            _source.RemoveHook(WndProc);
            _source = null;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Detach();
    }
}
