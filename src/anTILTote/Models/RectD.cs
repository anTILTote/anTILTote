namespace AnTiltOte.Models;

/// <summary>
/// Represents a rectangle in physical screen pixels or device-independent pixels (DIPs).
/// </summary>
public readonly record struct RectD(double Left, double Top, double Width, double Height)
{
    public double Right => Left + Width;
    public double Bottom => Top + Height;
    public double CenterX => Left + (Width * 0.5);
    public double CenterY => Top + (Height * 0.5);
    public bool IsValid => Width > 0 && Height > 0 && double.IsFinite(Left) && double.IsFinite(Top) && double.IsFinite(Width) && double.IsFinite(Height);

    public bool Contains(double x, double y) =>
        x >= Left && x <= Right && y >= Top && y <= Bottom;

    public RectD ToDip(double dpiScale)
    {
        double safeScale = dpiScale > 0.1 ? dpiScale : 1.0;
        return new RectD(Left / safeScale, Top / safeScale, Width / safeScale, Height / safeScale);
    }

    public RectD ToPhysical(double dpiScale)
    {
        double safeScale = dpiScale > 0.1 ? dpiScale : 1.0;
        return new RectD(Left * safeScale, Top * safeScale, Width * safeScale, Height * safeScale);
    }
}

/// <summary>
/// Normalized window-relative mask coordinates (0.0 to 1.0).
/// rx/ry = mask center relative to target window; rw/rh = mask size relative to target window.
/// </summary>
public readonly record struct ProportionalZone(double Rx, double Ry, double Rw, double Rh)
{
    // Empirically calibrated across 16 real multi-layout frames (5-max, 6-max, 8-max, 9-max + giant slow-reveal card)
    public static readonly ProportionalZone StandardPreset = new(0.500, 0.495, 0.460, 0.215);
    public static readonly ProportionalZone StrongPreset = new(0.500, 0.475, 0.490, 0.435);
    public static readonly ProportionalZone CavalarPreset = new(0.500, 0.450, 0.760, 0.580);
    // Dedicated vertical shield strictly over the giant slow-reveal river card (measured x=0.40..0.60, y=0.276..0.670)
    public static readonly ProportionalZone GiantCardShieldZone = new(0.500, 0.473, 0.250, 0.430);

    public ProportionalZone Clamp()
    {
        double rw = Math.Clamp(double.IsFinite(Rw) ? Rw : 0.48, 0.08, 0.98);
        double rh = Math.Clamp(double.IsFinite(Rh) ? Rh : 0.17, 0.05, 0.95);
        double halfW = rw * 0.5;
        double halfH = rh * 0.5;
        double rx = Math.Clamp(double.IsFinite(Rx) ? Rx : 0.50, halfW, 1.0 - halfW);
        double ry = Math.Clamp(double.IsFinite(Ry) ? Ry : 0.49, halfH, 1.0 - halfH);
        return new ProportionalZone(
            Math.Round(rx, 5),
            Math.Round(ry, 5),
            Math.Round(rw, 5),
            Math.Round(rh, 5));
    }
}
