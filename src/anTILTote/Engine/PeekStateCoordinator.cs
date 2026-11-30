using System.Diagnostics;

namespace AnTiltOte.Engine;

/// <summary>
/// Hybrid Peek coordinator combining real-time key-down polling with Win32 WM_HOTKEY repeat heartbeats.
/// Ensures holding F9 (or any combo like Alt+Q / Ctrl+Space) works reliably even when an elevated window
/// owns foreground focus (where GetAsyncKeyState alone can be blocked by Windows UIPI).
/// </summary>
public static class PeekStateCoordinator
{
    private const double HeartbeatWindowSeconds = 0.68; // Bridges Windows' 500ms initial key-repeat delay cleanly
    private static long _lastPulseTimestamp;

    public static void NotifyPeekPulse()
    {
        Interlocked.Exchange(ref _lastPulseTimestamp, Stopwatch.GetTimestamp());
    }

    public static void Reset()
    {
        Interlocked.Exchange(ref _lastPulseTimestamp, 0);
    }

    public static bool IsPeeking(string? hotkeySpec, Func<int, bool> isKeyDown)
    {
        if (HotkeyParser.IsHotkeyHeld(hotkeySpec, isKeyDown))
        {
            return true;
        }

        long last = Interlocked.Read(ref _lastPulseTimestamp);
        if (last <= 0)
        {
            return false;
        }

        double elapsed = Stopwatch.GetElapsedTime(last).TotalSeconds;
        return elapsed >= 0.0 && elapsed <= HeartbeatWindowSeconds;
    }
}
