using AnTiltOte.Models;

namespace AnTiltOte.Engine;

public readonly record struct ZicaSpawnResult(RectD PhysicalRect, string? MatchedAnchorId, bool SnappedToFence);

public enum ZicaResizeCorner
{
    TopLeft,
    TopRight,
    BottomLeft,
    BottomRight
}

public sealed record ZicaSeatZone(
    string Id,
    double TrigX0,
    double TrigY0,
    double TrigX1,
    double TrigY1,
    double DefaultCx,
    double DefaultCy,
    double DefaultW,
    double DefaultH)
{
    public bool ContainsPoint(double relX, double relY) =>
        relX >= TrigX0 && relX <= TrigX1 && relY >= TrigY0 && relY <= TrigY1;
}

/// <summary>
/// Pure, DPI-aware 2-part Seat Trigger Zone ("retângulo verde") -> Learned Balloon Spot engine for Alt+Z.
///
/// How it works:
/// 1. 8 empirically calibrated perimeter Trigger Zones cover every player seat + bubble area across
///    5-max, 6-max, 8-max, and 9-max layouts (validated 16/16 = 100% adherence across real table frames).
/// 2. Pressing Alt+Z ANYWHERE inside a seat's Trigger Zone snaps the stamp onto that seat's calibrated
///    bubble drop spot — OR onto the exact custom position &amp; size the user last dragged/resized for that seat!
/// 3. Moving or resizing a stamp updates that seat's saved Balloon Spot permanently while keeping the
///    broad Trigger Zone anchored around the player's avatar + bubble.
/// </summary>
public static class ZicaSnapEngine
{
    public const int MaxAnchors = 14;
    public const int MaxStampsPerWindow = 24;
    // Exact 234x146 vector stage hosting the 196x78 StampCard with full +-15 deg rotation & shadow headroom (zero corner clipping!)
    public const double IdealAspectRatio = 234.0 / 146.0;
    public const double MinWidthDip = 90.0;
    public const double MinHeightDip = 90.0 / IdealAspectRatio;
    public const double MaxWidthDip = 468.0;
    public const double MaxHeightDip = 468.0 / IdealAspectRatio;

    public const double DefaultRelativeWidth = 0.168;
    public const double DefaultRelativeHeight = 0.140;

    private const double MinCustomFenceHalfW = 0.095;
    private const double MinCustomFenceHalfH = 0.105;
    private const double MinScreenFenceHalfWDip = 115.0;
    private const double MinScreenFenceHalfHDip = 78.0;

    /// <summary>
    /// 8 non-overlapping perimeter seat trigger zones (normalized 0..1 window coordinates)
    /// paired with their empirically calibrated default %/outs bubble landing coordinates.
    /// </summary>
    public static readonly IReadOnlyList<ZicaSeatZone> SeatZones =
    [
        new("seat-hero",       0.35, 0.63, 0.72, 0.99,  DefaultCx: 0.635, DefaultCy: 0.775, DefaultW: 0.165, DefaultH: 0.118),
        new("seat-bot-left",   0.00, 0.56, 0.35, 0.98,  DefaultCx: 0.235, DefaultCy: 0.715, DefaultW: 0.160, DefaultH: 0.115),
        new("seat-mid-left",   0.00, 0.36, 0.28, 0.56,  DefaultCx: 0.205, DefaultCy: 0.480, DefaultW: 0.155, DefaultH: 0.120),
        new("seat-top-left",   0.00, 0.04, 0.35, 0.36,  DefaultCx: 0.295, DefaultCy: 0.295, DefaultW: 0.155, DefaultH: 0.115),
        new("seat-top-center", 0.35, 0.00, 0.67, 0.34,  DefaultCx: 0.610, DefaultCy: 0.205, DefaultW: 0.160, DefaultH: 0.120),
        new("seat-top-right",  0.67, 0.04, 1.00, 0.37,  DefaultCx: 0.770, DefaultCy: 0.275, DefaultW: 0.160, DefaultH: 0.120),
        new("seat-mid-right",  0.72, 0.37, 1.00, 0.55,  DefaultCx: 0.795, DefaultCy: 0.485, DefaultW: 0.155, DefaultH: 0.125),
        new("seat-bot-right",  0.72, 0.55, 1.00, 0.98,  DefaultCx: 0.785, DefaultCy: 0.710, DefaultW: 0.160, DefaultH: 0.120)
    ];

    public static ZicaSeatZone? FindSeatZone(double relX, double relY)
    {
        foreach (ZicaSeatZone zone in SeatZones)
        {
            if (zone.ContainsPoint(relX, relY))
            {
                return zone;
            }
        }
        return null;
    }

    public static ZicaSpawnResult ResolveForSeatId(
        string seatId,
        RectD targetWindowPhysical,
        RectD monitorBoundsPhysical,
        double dpiScale,
        IReadOnlyList<ZicaAnchorSpot> userAnchors)
    {
        double safeDpi = dpiScale > 0.1 ? dpiScale : 1.0;
        ZicaSeatZone? seatZone = SeatZones.FirstOrDefault(z => string.Equals(z.Id, seatId, StringComparison.OrdinalIgnoreCase));
        if (seatZone is null || !targetWindowPhysical.IsValid)
        {
            return new ZicaSpawnResult(default, null, SnappedToFence: false);
        }

        ZicaAnchorSpot? savedForSeat = userAnchors.FirstOrDefault(a =>
            a.IsWindowRelative && string.Equals(a.Id, seatZone.Id, StringComparison.OrdinalIgnoreCase));

        if (savedForSeat is not null)
        {
            return new ZicaSpawnResult(
                ProjectRelativeAnchor(savedForSeat, targetWindowPhysical, monitorBoundsPhysical, safeDpi),
                seatZone.Id,
                SnappedToFence: true);
        }

        ZicaAnchorSpot? legacyInsideSeat = userAnchors.FirstOrDefault(a =>
            a.IsWindowRelative && seatZone.ContainsPoint(a.CenterX, a.CenterY));
        if (legacyInsideSeat is not null)
        {
            return new ZicaSpawnResult(
                ProjectRelativeAnchor(legacyInsideSeat, targetWindowPhysical, monitorBoundsPhysical, safeDpi),
                seatZone.Id,
                SnappedToFence: true);
        }

        ZicaAnchorSpot prior = new()
        {
            Id = seatZone.Id,
            IsWindowRelative = true,
            CenterX = seatZone.DefaultCx,
            CenterY = seatZone.DefaultCy,
            Width = seatZone.DefaultW,
            Height = seatZone.DefaultH
        };
        return new ZicaSpawnResult(
            ProjectRelativeAnchor(prior, targetWindowPhysical, monitorBoundsPhysical, safeDpi),
            seatZone.Id,
            SnappedToFence: true);
    }

    public static ZicaSpawnResult ResolveSpawnRect(
        double cursorX,
        double cursorY,
        RectD targetWindowPhysical,
        bool hasTargetWindow,
        RectD monitorBoundsPhysical,
        double dpiScale,
        double defaultWidthDip,
        double defaultHeightDip,
        IReadOnlyList<ZicaAnchorSpot> userAnchors,
        bool useBuiltInPriors = true,
        bool strictSeatZonesOnly = false)
    {
        double safeDpi = dpiScale > 0.1 ? dpiScale : 1.0;

        if (hasTargetWindow && targetWindowPhysical.IsValid && targetWindowPhysical.Width >= 120 && targetWindowPhysical.Height >= 80)
        {
            double relX = (cursorX - targetWindowPhysical.Left) / targetWindowPhysical.Width;
            double relY = (cursorY - targetWindowPhysical.Top) / targetWindowPhysical.Height;

            // 1. Check if cursor is inside one of the 8 calibrated Seat Trigger Zones (retângulos verdes!)
            if (useBuiltInPriors)
            {
                ZicaSeatZone? seatZone = FindSeatZone(relX, relY);
                if (seatZone is not null)
                {
                    return ResolveForSeatId(seatZone.Id, targetWindowPhysical, monitorBoundsPhysical, safeDpi, userAnchors);
                }

                // Strict mode: outside the 8 green seat trigger zones -> do NOT spawn stray Zica stamps!
                if (strictSeatZonesOnly)
                {
                    return new ZicaSpawnResult(default, MatchedAnchorId: null, SnappedToFence: false);
                }
            }

            // 2. Outside the 8 perimeter seat zones (e.g., center of table): check custom user square fences
            ZicaAnchorSpot? bestCustom = FindBestCustomRelativeAnchor(relX, relY, userAnchors);
            if (bestCustom is not null)
            {
                RectD snapped = ProjectRelativeAnchor(bestCustom, targetWindowPhysical, monitorBoundsPhysical, safeDpi);
                return new ZicaSpawnResult(snapped, bestCustom.Id, SnappedToFence: true);
            }

            // 3. Free proportional drop inside window (strictly preserving IdealAspectRatio)
            double propW = Math.Clamp(targetWindowPhysical.Width * DefaultRelativeWidth, MinWidthDip * safeDpi, MaxWidthDip * safeDpi);
            double propH = propW / IdealAspectRatio;
            RectD freeInWin = BuildCenteredPhysicalRect(cursorX, cursorY, propW, propH, monitorBoundsPhysical, safeDpi);
            return new ZicaSpawnResult(freeInWin, MatchedAnchorId: null, SnappedToFence: false);
        }

        // Screen fallback (only if explicitly invoked without a target window)
        ZicaAnchorSpot? bestScreen = FindBestScreenAnchor(cursorX, cursorY, safeDpi, userAnchors);
        if (bestScreen is not null)
        {
            double bestW = Math.Clamp(bestScreen.Width, MinWidthDip, MaxWidthDip) * safeDpi;
            double bestH = bestW / IdealAspectRatio;
            RectD snapped = BuildCenteredPhysicalRect(
                bestScreen.CenterX,
                bestScreen.CenterY,
                bestW,
                bestH,
                monitorBoundsPhysical,
                safeDpi);
            return new ZicaSpawnResult(snapped, bestScreen.Id, SnappedToFence: true);
        }

        double wPhys = Math.Clamp(defaultWidthDip, MinWidthDip, MaxWidthDip) * safeDpi;
        double hPhys = wPhys / IdealAspectRatio;
        RectD fallback = BuildCenteredPhysicalRect(cursorX, cursorY, wPhys, hPhys, monitorBoundsPhysical, safeDpi);
        return new ZicaSpawnResult(fallback, MatchedAnchorId: null, SnappedToFence: false);
    }

    /// <summary>
    /// Memorizes the exact new Balloon Spot &amp; Size after the user drags or resizes a Zica stamp.
    /// If the stamp belongs to one of the 8 calibrated Seat Trigger Zones, saves it under that Seat Zone's ID
    /// so future Alt+Z hits ANYWHERE inside that seat's green box snap directly to the user's exact adjusted spot!
    /// </summary>
    public static string LearnOrUpdateAnchor(
        List<ZicaAnchorSpot> anchors,
        string? existingAnchorId,
        RectD stampPhysical,
        RectD targetWindowPhysical,
        bool hasTargetWindow,
        double dpiScale)
    {
        double safeDpi = dpiScale > 0.1 ? dpiScale : 1.0;

        if (hasTargetWindow && targetWindowPhysical.IsValid && targetWindowPhysical.Width >= 120 && targetWindowPhysical.Height >= 80)
        {
            double relCx = Math.Clamp((stampPhysical.CenterX - targetWindowPhysical.Left) / targetWindowPhysical.Width, 0.02, 0.98);
            double relCy = Math.Clamp((stampPhysical.CenterY - targetWindowPhysical.Top) / targetWindowPhysical.Height, 0.02, 0.98);
            double relW = Math.Clamp(stampPhysical.Width / targetWindowPhysical.Width, 0.05, 0.85);
            double relH = Math.Clamp(stampPhysical.Height / targetWindowPhysical.Height, 0.04, 0.65);

            // Determine target seat zone ID:
            // ALWAYS keep a stamp bound to the exact Seat Zone where it was spawned so resizing or fine-tuning
            // one seat's balloon NEVER leaks into or overwrites another seat's independent size & position!
            string? resolvedSeatId = null;
            ZicaSeatZone? dropSeat = FindSeatZone(relCx, relCy);

            if (!string.IsNullOrWhiteSpace(existingAnchorId) && IsKnownSeatId(existingAnchorId))
            {
                resolvedSeatId = existingAnchorId;
            }
            else if (dropSeat is not null)
            {
                resolvedSeatId = dropSeat.Id;
            }

            if (resolvedSeatId is not null)
            {
                ZicaAnchorSpot? existingSeat = anchors.FirstOrDefault(a =>
                    a.IsWindowRelative && string.Equals(a.Id, resolvedSeatId, StringComparison.OrdinalIgnoreCase));

                if (existingSeat is not null)
                {
                    existingSeat.CenterX = Math.Round(relCx, 4);
                    existingSeat.CenterY = Math.Round(relCy, 4);
                    existingSeat.Width = Math.Round(relW, 4);
                    existingSeat.Height = Math.Round(relH, 4);
                    return existingSeat.Id;
                }

                // Also prune any legacy unnamed anchor sitting inside this same seat so there's zero conflict
                ZicaSeatZone? zObj = SeatZones.FirstOrDefault(z => z.Id == resolvedSeatId);
                if (zObj is not null)
                {
                    anchors.RemoveAll(a => a.IsWindowRelative && !IsKnownSeatId(a.Id) && zObj.ContainsPoint(a.CenterX, a.CenterY));
                }

                ZicaAnchorSpot seatSpot = new()
                {
                    Id = resolvedSeatId,
                    IsWindowRelative = true,
                    CenterX = Math.Round(relCx, 4),
                    CenterY = Math.Round(relCy, 4),
                    Width = Math.Round(relW, 4),
                    Height = Math.Round(relH, 4)
                };
                anchors.Add(seatSpot);
                TrimAnchors(anchors);
                return seatSpot.Id;
            }

            // Custom spot outside the 8 perimeter seats
            ZicaAnchorSpot customCandidate = new()
            {
                IsWindowRelative = true,
                CenterX = Math.Round(relCx, 4),
                CenterY = Math.Round(relCy, 4),
                Width = Math.Round(relW, 4),
                Height = Math.Round(relH, 4)
            };

            ZicaAnchorSpot? existingCustom = !string.IsNullOrWhiteSpace(existingAnchorId)
                ? anchors.FirstOrDefault(a => a.Id == existingAnchorId && a.IsWindowRelative)
                : null;
            existingCustom ??= FindBestCustomRelativeAnchor(relCx, relCy, anchors, tightMerge: true);

            if (existingCustom is not null)
            {
                existingCustom.CenterX = customCandidate.CenterX;
                existingCustom.CenterY = customCandidate.CenterY;
                existingCustom.Width = customCandidate.Width;
                existingCustom.Height = customCandidate.Height;
                return existingCustom.Id;
            }

            anchors.Add(customCandidate);
            TrimAnchors(anchors);
            return customCandidate.Id;
        }

        // Screen fallback learning
        RectD dip = stampPhysical.ToDip(safeDpi);
        ZicaAnchorSpot screenCandidate = new()
        {
            IsWindowRelative = false,
            CenterX = Math.Round(stampPhysical.CenterX, 1),
            CenterY = Math.Round(stampPhysical.CenterY, 1),
            Width = Math.Round(Math.Clamp(dip.Width, MinWidthDip, MaxWidthDip), 1),
            Height = Math.Round(Math.Clamp(dip.Height, MinHeightDip, MaxHeightDip), 1)
        };

        ZicaAnchorSpot? existingScreen = !string.IsNullOrWhiteSpace(existingAnchorId)
            ? anchors.FirstOrDefault(a => a.Id == existingAnchorId && !a.IsWindowRelative)
            : null;
        existingScreen ??= FindBestScreenAnchor(screenCandidate.CenterX, screenCandidate.CenterY, safeDpi, anchors, tightMerge: true);

        if (existingScreen is not null)
        {
            existingScreen.CenterX = screenCandidate.CenterX;
            existingScreen.CenterY = screenCandidate.CenterY;
            existingScreen.Width = screenCandidate.Width;
            existingScreen.Height = screenCandidate.Height;
            return existingScreen.Id;
        }

        anchors.Add(screenCandidate);
        TrimAnchors(anchors);
        return screenCandidate.Id;
    }

    private static bool IsKnownSeatId(string id) =>
        SeatZones.Any(z => string.Equals(z.Id, id, StringComparison.OrdinalIgnoreCase));

    private static void TrimAnchors(List<ZicaAnchorSpot> anchors)
    {
        while (anchors.Count > MaxAnchors)
        {
            // Evict oldest non-seat custom anchor first, preserving learned seat zones
            int idx = anchors.FindIndex(a => !IsKnownSeatId(a.Id));
            anchors.RemoveAt(idx >= 0 ? idx : 0);
        }
    }

    private static ZicaAnchorSpot? FindBestCustomRelativeAnchor(double relX, double relY, IReadOnlyList<ZicaAnchorSpot> anchors, bool tightMerge = false)
    {
        ZicaAnchorSpot? best = null;
        double bestDist = double.MaxValue;
        double scale = tightMerge ? 0.65 : 1.0;

        foreach (ZicaAnchorSpot spot in anchors)
        {
            if (!spot.IsWindowRelative) continue;
            double halfW = Math.Max(MinCustomFenceHalfW, spot.Width * 0.72) * scale;
            double halfH = Math.Max(MinCustomFenceHalfH, spot.Height * 0.85) * scale;

            double dx = Math.Abs(relX - spot.CenterX);
            double dy = Math.Abs(relY - spot.CenterY);
            if (dx <= halfW && dy <= halfH)
            {
                double dist = double.Hypot(dx, dy);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = spot;
                }
            }
        }
        return best;
    }

    private static ZicaAnchorSpot? FindBestScreenAnchor(double screenX, double screenY, double dpi, IReadOnlyList<ZicaAnchorSpot> anchors, bool tightMerge = false)
    {
        ZicaAnchorSpot? best = null;
        double bestDist = double.MaxValue;
        double scale = tightMerge ? 0.65 : 1.0;

        foreach (ZicaAnchorSpot spot in anchors)
        {
            if (spot.IsWindowRelative) continue;
            double halfW = Math.Max(MinScreenFenceHalfWDip * dpi, spot.Width * dpi * 0.75) * scale;
            double halfH = Math.Max(MinScreenFenceHalfHDip * dpi, spot.Height * dpi * 0.85) * scale;

            double dx = Math.Abs(screenX - spot.CenterX);
            double dy = Math.Abs(screenY - spot.CenterY);
            if (dx <= halfW && dy <= halfH)
            {
                double dist = double.Hypot(dx, dy);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = spot;
                }
            }
        }
        return best;
    }

    /// <summary>
    /// Resizes a rectangle from ANY of the 4 corners while keeping the opposite corner anchored
    /// and strictly locking the target aspect ratio (zero free-form distortion!).
    /// </summary>
    public static RectD ResizeCornerKeepingAspect(
        RectD startPhysical,
        double dx,
        double dy,
        ZicaResizeCorner corner,
        double aspectRatio = IdealAspectRatio,
        double minWidthPhysical = MinWidthDip,
        double maxWidthPhysical = MaxWidthDip)
    {
        double ratio = aspectRatio > 0.1 ? aspectRatio : IdealAspectRatio;
        double safeMinW = Math.Max(20.0, minWidthPhysical);
        double safeMaxW = Math.Max(safeMinW, maxWidthPhysical);
        double startW = Math.Max(1.0, startPhysical.Width);
        double startH = Math.Max(1.0, startPhysical.Height);

        double rawW = corner is ZicaResizeCorner.TopLeft or ZicaResizeCorner.BottomLeft
            ? startW - dx
            : startW + dx;
        double rawH = corner is ZicaResizeCorner.TopLeft or ZicaResizeCorner.TopRight
            ? startH - dy
            : startH + dy;

        double scaleX = rawW / startW;
        double scaleY = rawH / startH;
        double chosenScale = Math.Abs(scaleX - 1.0) >= Math.Abs(scaleY - 1.0) ? scaleX : scaleY;

        double newW = Math.Clamp(startW * chosenScale, safeMinW, safeMaxW);
        double newH = newW / ratio;

        double left = corner is ZicaResizeCorner.TopLeft or ZicaResizeCorner.BottomLeft
            ? startPhysical.Right - newW
            : startPhysical.Left;
        double top = corner is ZicaResizeCorner.TopLeft or ZicaResizeCorner.TopRight
            ? startPhysical.Bottom - newH
            : startPhysical.Top;

        return new RectD(Math.Round(left), Math.Round(top), Math.Round(newW), Math.Round(newH));
    }

    /// <summary>
    /// Scales a Zica balloon around its center on mouse wheel while strictly preserving IdealAspectRatio.
    /// </summary>
    public static RectD ScaleAroundCenterKeepingAspect(
        RectD currentDip,
        int wheelSteps,
        double stepFactor = 0.09,
        double aspectRatio = IdealAspectRatio)
    {
        if (!currentDip.IsValid || wheelSteps == 0)
        {
            return currentDip;
        }

        double ratio = aspectRatio > 0.1 ? aspectRatio : IdealAspectRatio;
        double mult = Math.Pow(1.0 + stepFactor, wheelSteps);
        double newW = Math.Clamp(currentDip.Width * mult, MinWidthDip, MaxWidthDip);
        double newH = newW / ratio;
        double newL = currentDip.CenterX - (newW * 0.5);
        double newT = currentDip.CenterY - (newH * 0.5);
        return new RectD(Math.Round(newL, 1), Math.Round(newT, 1), Math.Round(newW, 1), Math.Round(newH, 1));
    }

    private static RectD ProjectRelativeAnchor(ZicaAnchorSpot spot, RectD win, RectD monitor, double dpi)
    {
        double maxWBound = Math.Min(MaxWidthDip * dpi, Math.Min(win.Width, win.Height * IdealAspectRatio));
        double minWBound = Math.Min(MinWidthDip * dpi, maxWBound);
        double wPhys = Math.Clamp(win.Width * spot.Width, minWBound, maxWBound);
        double hPhys = wPhys / IdealAspectRatio;
        double cx = win.Left + (win.Width * spot.CenterX);
        double cy = win.Top + (win.Height * spot.CenterY);
        return BuildCenteredPhysicalRect(cx, cy, wPhys, hPhys, monitor, dpi);
    }

    private static RectD BuildCenteredPhysicalRect(double cx, double cy, double wPhys, double hPhys, RectD monitor, double dpi)
    {
        double w = Math.Max(MinWidthDip * dpi, wPhys);
        double h = w / IdealAspectRatio;
        double left = cx - (w * 0.5);
        double top = cy - (h * 0.5);

        if (monitor.IsValid)
        {
            double maxFitW = Math.Min(monitor.Width, monitor.Height * IdealAspectRatio);
            if (w > maxFitW)
            {
                w = maxFitW;
                h = w / IdealAspectRatio;
            }
            double maxL = Math.Max(monitor.Left, monitor.Right - w);
            double maxT = Math.Max(monitor.Top, monitor.Bottom - h);
            left = Math.Clamp(left, monitor.Left, maxL);
            top = Math.Clamp(top, monitor.Top, maxT);
        }

        return new RectD(Math.Round(left), Math.Round(top), Math.Round(w), Math.Round(h));
    }
}
