using AnTiltOte.Engine;
using AnTiltOte.Models;
using Xunit;

namespace AnTiltOte.Tests;

public sealed class ProportionalLayoutEngineTests
{
    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(2.0)]
    public void StandardPreset_ScalesCleanlyAcrossDpisAndMultiMonitors(double dpiScale)
    {
        // Secondary monitor to the right (Monitor 2)
        RectD monitor2 = new(1920, 0, 2560, 1440);
        RectD window = new(2120, 140, 1280, 860);

        RectD mask = ProportionalLayoutEngine.ComputeMaskPhysicalRect(
            window,
            CoveragePresets.Standard.Zone,
            monitor2,
            dpiScale);

        Assert.True(mask.IsValid);
        Assert.InRange(mask.Width / window.Width, 0.44, 0.48);
        Assert.InRange(mask.Height / window.Height, 0.20, 0.23);
        Assert.True(mask.Left >= window.Left);
        Assert.True(mask.Right <= window.Right);
        Assert.True(mask.Top >= window.Top);
        Assert.True(mask.Bottom <= window.Bottom);
    }

    [Fact]
    public void NegativeLeftMonitor_ClampsCorrectlyInsideMonitorWorkArea()
    {
        RectD leftMonitor = new(-1920, 0, 1920, 1040);
        RectD partiallyOffscreenWindow = new(-2050, -50, 900, 620);

        RectD mask = ProportionalLayoutEngine.ComputeMaskPhysicalRect(
            partiallyOffscreenWindow,
            CoveragePresets.Strong.Zone,
            leftMonitor,
            dpiScale: 1.0);

        Assert.True(mask.IsValid);
        Assert.True(mask.Left >= leftMonitor.Left);
        Assert.True(mask.Top >= leftMonitor.Top);
        Assert.True(mask.Right <= leftMonitor.Right);
        Assert.True(mask.Bottom <= leftMonitor.Bottom);
    }

    [Fact]
    public void CavalarPreset_LeavesBottomActionControlsFree()
    {
        RectD monitor = new(0, 0, 1920, 1080);
        RectD window = new(100, 100, 1000, 700);

        RectD mask = ProportionalLayoutEngine.ComputeMaskPhysicalRect(
            window,
            CoveragePresets.Cavalar.Zone,
            monitor,
            dpiScale: 1.0);

        double bottomMarginRatio = (window.Bottom - mask.Bottom) / window.Height;
        Assert.True(bottomMarginRatio >= 0.20, $"Expected bottom controls free (>=20%), got {bottomMarginRatio:P1}");
        Assert.InRange(mask.Width / window.Width, 0.74, 0.78);
        Assert.InRange(mask.Height / window.Height, 0.56, 0.60);
    }

    [Fact]
    public void LearnZoneFromMask_RoundTripsAcrossResizedTableWindows()
    {
        RectD largeWindow = new(0, 0, 1400, 960);
        RectD userDraggedMask = new(310, 340, 760, 230);

        ProportionalZone learned = ProportionalLayoutEngine.LearnZoneFromMask(userDraggedMask, largeWindow);

        // Apply learned zone to a much smaller tiled window on Monitor 2
        RectD monitor2 = new(1920, 0, 1920, 1080);
        RectD smallWindow = new(1940, 20, 620, 440);
        RectD projected = ProportionalLayoutEngine.ComputeMaskPhysicalRect(smallWindow, learned, monitor2, dpiScale: 1.0);

        Assert.InRange(projected.Width / smallWindow.Width, learned.Rw - 0.02, learned.Rw + 0.02);
        Assert.InRange(projected.Height / smallWindow.Height, learned.Rh - 0.02, learned.Rh + 0.02);
        double projectedRx = (projected.CenterX - smallWindow.Left) / smallWindow.Width;
        double projectedRy = (projected.CenterY - smallWindow.Top) / smallWindow.Height;
        Assert.InRange(projectedRx, learned.Rx - 0.02, learned.Rx + 0.02);
        Assert.InRange(projectedRy, learned.Ry - 0.02, learned.Ry + 0.02);
    }

    [Fact]
    public void ExtremeOrNaNZones_AreSafelyClamped()
    {
        ProportionalZone wild = new ProportionalZone(double.NaN, 5.0, -3.0, 99.0).Clamp();
        Assert.InRange(wild.Rw, 0.08, 0.98);
        Assert.InRange(wild.Rh, 0.05, 0.95);
        Assert.InRange(wild.Rx, wild.Rw * 0.5, 1.0 - (wild.Rw * 0.5));
        Assert.InRange(wild.Ry, wild.Rh * 0.5, 1.0 - (wild.Rh * 0.5));
    }

    [Fact]
    public void ScaleAroundCenter_PreservesCenterAndAspectRatio()
    {
        RectD initial = new(400, 300, 320, 160);
        RectD grown = ProportionalLayoutEngine.ScaleAroundCenter(initial, wheelSteps: 2);

        Assert.True(grown.Width > initial.Width);
        Assert.True(grown.Height > initial.Height);
        Assert.InRange(grown.CenterX, initial.CenterX - 0.5, initial.CenterX + 0.5);
        Assert.InRange(grown.CenterY, initial.CenterY - 0.5, initial.CenterY + 0.5);
        Assert.InRange(grown.Width / grown.Height, 1.98, 2.02);
    }
}
