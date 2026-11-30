namespace AnTiltOte.Models;

/// <summary>
/// Memorized square geofence ("cerca quadrada") for a Zica Stamp (Alt+Z).
/// When the user adjusts a Zica stamp's position or size (e.g., over a seat's % / outs bubble),
/// future Alt+Z presses anywhere near that fence snap cleanly to the exact saved spot and size,
/// scaling automatically across resized windows and multi-monitor layouts.
/// </summary>
public sealed class ZicaAnchorSpot
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];

    /// <summary>
    /// True when learned relative to a target window (0..1 normalized coordinates).
    /// False when learned on bare desktop / screen coordinates (physical center + DIP size).
    /// </summary>
    public bool IsWindowRelative { get; set; } = true;

    public double CenterX { get; set; }
    public double CenterY { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
}
