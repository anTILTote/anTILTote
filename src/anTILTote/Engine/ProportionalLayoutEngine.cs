using AnTiltOte.Models;

namespace AnTiltOte.Engine;

/// <summary>
/// Pure, DPI-aware proportional mask layout engine.
/// Translates normalized (rx, ry, rw, rh) zones onto any window on any monitor/DPI
/// and learns back updated ratios whenever the user drags or scroll-resizes.
/// </summary>
public static class ProportionalLayoutEngine
{
    public const double MinMaskWidthPhysical = 120.0;
    public const double MinMaskHeightPhysical = 46.0;

    /// <summary>
    /// Computes the physical pixel mask rectangle inside a target window, clamped to both
    /// the target window (when valid) and the monitor work area.
    /// </summary>
    public static RectD ComputeMaskPhysicalRect(
        RectD targetWindowPhysical,
        ProportionalZone zone,
        RectD monitorBoundsPhysical,
        double dpiScale = 1.0)
    {
        double safeScale = dpiScale > 0.1 ? dpiScale : 1.0;
        double minW = MinMaskWidthPhysical * safeScale;
        double minH = MinMaskHeightPhysical * safeScale;
        ProportionalZone z = zone.Clamp();

        RectD container = targetWindowPhysical.IsValid ? targetWindowPhysical : monitorBoundsPhysical;
        if (!container.IsValid)
        {
            container = new RectD(0, 0, 1920 * safeScale, 1080 * safeScale);
        }

        double maxW = Math.Max(minW, container.Width);
        double maxH = Math.Max(minH, container.Height);

        double width = Math.Clamp(container.Width * z.Rw, Math.Min(minW, container.Width), maxW);
        double height = Math.Clamp(container.Height * z.Rh, Math.Min(minH, container.Height), maxH);

        double centerX = container.Left + (container.Width * z.Rx);
        double centerY = container.Top + (container.Height * z.Ry);

        double left = centerX - (width * 0.5);
        double top = centerY - (height * 0.5);

        // Clamp inside container first
        left = ClampCoordinate(left, width, container.Left, container.Right);
        top = ClampCoordinate(top, height, container.Top, container.Bottom);

        // Also clamp inside visible monitor bounds when valid
        if (monitorBoundsPhysical.IsValid)
        {
            double clampedW = Math.Min(width, monitorBoundsPhysical.Width);
            double clampedH = Math.Min(height, monitorBoundsPhysical.Height);
            width = Math.Max(Math.Min(minW, monitorBoundsPhysical.Width), clampedW);
            height = Math.Max(Math.Min(minH, monitorBoundsPhysical.Height), clampedH);
            left = ClampCoordinate(left, width, monitorBoundsPhysical.Left, monitorBoundsPhysical.Right);
            top = ClampCoordinate(top, height, monitorBoundsPhysical.Top, monitorBoundsPhysical.Bottom);
        }

        return new RectD(Math.Round(left), Math.Round(top), Math.Round(width), Math.Round(height));
    }

    /// <summary>
    /// Computes fallback mask position centered around cursor (or last saved position) when no target window is detected.
    /// </summary>
    public static RectD ComputeFallbackPhysicalRect(
        double cursorX,
        double cursorY,
        double fallbackWidthDip,
        double fallbackHeightDip,
        RectD monitorBoundsPhysical,
        double dpiScale = 1.0)
    {
        double safeScale = dpiScale > 0.1 ? dpiScale : 1.0;
        double width = Math.Max(MinMaskWidthPhysical * safeScale, fallbackWidthDip * safeScale);
        double height = Math.Max(MinMaskHeightPhysical * safeScale, fallbackHeightDip * safeScale);

        double left = cursorX - (width * 0.5);
        double top = cursorY - (height * 0.5);

        if (monitorBoundsPhysical.IsValid)
        {
            width = Math.Min(width, monitorBoundsPhysical.Width);
            height = Math.Min(height, monitorBoundsPhysical.Height);
            left = ClampCoordinate(left, width, monitorBoundsPhysical.Left, monitorBoundsPhysical.Right);
            top = ClampCoordinate(top, height, monitorBoundsPhysical.Top, monitorBoundsPhysical.Bottom);
        }

        return new RectD(Math.Round(left), Math.Round(top), Math.Round(width), Math.Round(height));
    }

    /// <summary>
    /// Learns normalized proportional ratios (rx, ry, rw, rh) from a manually dragged/resized mask relative to a target window.
    /// </summary>
    public static ProportionalZone LearnZoneFromMask(RectD maskPhysical, RectD targetWindowPhysical)
    {
        if (!maskPhysical.IsValid || !targetWindowPhysical.IsValid ||
            targetWindowPhysical.Width < 120 || targetWindowPhysical.Height < 80)
        {
            return ProportionalZone.StandardPreset;
        }

        double rw = maskPhysical.Width / targetWindowPhysical.Width;
        double rh = maskPhysical.Height / targetWindowPhysical.Height;
        double rx = (maskPhysical.CenterX - targetWindowPhysical.Left) / targetWindowPhysical.Width;
        double ry = (maskPhysical.CenterY - targetWindowPhysical.Top) / targetWindowPhysical.Height;

        return new ProportionalZone(rx, ry, rw, rh).Clamp();
    }

    /// <summary>
    /// Scales a mask proportionally around its center in response to Alt+Scroll wheel steps.
    /// </summary>
    public static RectD ScaleAroundCenter(
        RectD currentDip,
        int wheelSteps,
        double stepFactor = 0.08,
        double minWidthDip = 120.0,
        double minHeightDip = 46.0,
        double maxWidthDip = 1800.0,
        double maxHeightDip = 1100.0)
    {
        if (!currentDip.IsValid || wheelSteps == 0)
        {
            return currentDip;
        }

        double multiplier = Math.Pow(1.0 + stepFactor, wheelSteps);
        double aspect = currentDip.Width / Math.Max(1.0, currentDip.Height);

        double newWidth = Math.Clamp(currentDip.Width * multiplier, minWidthDip, maxWidthDip);
        double newHeight = newWidth / aspect;

        if (newHeight < minHeightDip)
        {
            newHeight = minHeightDip;
            newWidth = Math.Clamp(newHeight * aspect, minWidthDip, maxWidthDip);
        }
        else if (newHeight > maxHeightDip)
        {
            newHeight = maxHeightDip;
            newWidth = Math.Clamp(newHeight * aspect, minWidthDip, maxWidthDip);
        }

        double newLeft = currentDip.CenterX - (newWidth * 0.5);
        double newTop = currentDip.CenterY - (newHeight * 0.5);

        return new RectD(Math.Round(newLeft, 1), Math.Round(newTop, 1), Math.Round(newWidth, 1), Math.Round(newHeight, 1));
    }

    private static double ClampCoordinate(double start, double length, double minBound, double maxBound)
    {
        double maxStart = maxBound - length;
        if (maxStart < minBound)
        {
            return minBound;
        }
        return Math.Clamp(start, minBound, maxStart);
    }
}
