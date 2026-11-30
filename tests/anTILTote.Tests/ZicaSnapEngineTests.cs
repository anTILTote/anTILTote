using AnTiltOte.Engine;
using AnTiltOte.Models;
using Xunit;

namespace AnTiltOte.Tests;

public sealed class ZicaSnapEngineTests
{
    [Fact]
    public void SeatTriggerZone_ClickAnywhereOnPlayerAvatar_LandsOnCalibratedBubble_AndRemembersManualMove()
    {
        List<ZicaAnchorSpot> anchors = [];
        RectD table1 = new(100, 100, 1000, 720);
        RectD monitor = new(0, 0, 1920, 1080);

        // 1. User clicks right on Hero's avatar ("Sofia!" at rel 0.48, 0.84) — NOT on the bubble!
        ZicaSpawnResult initialHero = ZicaSnapEngine.ResolveSpawnRect(
            cursorX: table1.Left + (table1.Width * 0.48),
            cursorY: table1.Top + (table1.Height * 0.84),
            targetWindowPhysical: table1,
            hasTargetWindow: true,
            monitorBoundsPhysical: monitor,
            dpiScale: 1.0,
            defaultWidthDip: 176,
            defaultHeightDip: 70,
            userAnchors: anchors);

        Assert.True(initialHero.SnappedToFence);
        Assert.Equal("seat-hero", initialHero.MatchedAnchorId);
        // Should land on Hero's bubble to the right of Sofia! (rel 0.635, 0.775 -> px 735, 658)
        Assert.InRange(initialHero.PhysicalRect.CenterX, 732, 738);
        Assert.InRange(initialHero.PhysicalRect.CenterY, 655, 661);

        // 2. User manually moves & resizes that balloon slightly down-right (e.g. rel 0.665, 0.810, size 180x88)
        RectD manuallyMoved = new(675, 639, 180, 88); // center = (765, 683)
        string savedId = ZicaSnapEngine.LearnOrUpdateAnchor(anchors, initialHero.MatchedAnchorId, manuallyMoved, table1, hasTargetWindow: true, dpiScale: 1.0);
        Assert.Equal("seat-hero", savedId);
        Assert.Single(anchors);

        // 3. Next time, user clicks on the FAR LEFT corner of Sofia!'s green box (rel 0.40, 0.88):
        //    MUST still drop at the EXACT manually adjusted spot (765, 683, width 180)!
        ZicaSpawnResult nextHit = ZicaSnapEngine.ResolveSpawnRect(
            cursorX: table1.Left + (table1.Width * 0.40),
            cursorY: table1.Top + (table1.Height * 0.88),
            targetWindowPhysical: table1,
            hasTargetWindow: true,
            monitorBoundsPhysical: monitor,
            dpiScale: 1.0,
            defaultWidthDip: 176,
            defaultHeightDip: 70,
            userAnchors: anchors);

        Assert.True(nextHit.SnappedToFence);
        Assert.Equal("seat-hero", nextHit.MatchedAnchorId);
        Assert.InRange(nextHit.PhysicalRect.CenterX, 763, 767);
        Assert.InRange(nextHit.PhysicalRect.CenterY, 681, 685);
        Assert.InRange(nextHit.PhysicalRect.Width, 178, 182);

        // 4. On a SECOND smaller tiled table (half size), clicking on Sofia!'s avatar scales proportionally!
        RectD table2 = new(1150, 200, 500, 360);
        ZicaSpawnResult table2Hit = ZicaSnapEngine.ResolveSpawnRect(
            cursorX: table2.Left + (table2.Width * 0.50),
            cursorY: table2.Top + (table2.Height * 0.82),
            targetWindowPhysical: table2,
            hasTargetWindow: true,
            monitorBoundsPhysical: monitor,
            dpiScale: 1.0,
            defaultWidthDip: 176,
            defaultHeightDip: 70,
            userAnchors: anchors);

        Assert.True(table2Hit.SnappedToFence);
        Assert.Equal("seat-hero", table2Hit.MatchedAnchorId);
        Assert.InRange(table2Hit.PhysicalRect.Width, 88, 92); // 18% of 500 = 90px
    }

    [Theory]
    [InlineData(0.171, 0.220, "seat-top-left")]
    [InlineData(0.503, 0.152, "seat-top-center")]
    [InlineData(0.852, 0.256, "seat-top-right")]
    [InlineData(0.106, 0.731, "seat-bot-left")]
    [InlineData(0.517, 0.825, "seat-hero")]
    [InlineData(0.889, 0.670, "seat-bot-right")]
    [InlineData(0.080, 0.460, "seat-mid-left")]
    [InlineData(0.920, 0.460, "seat-mid-right")]
    public void AllEightPerimeterSeatTriggerZones_MatchEvery6MaxAnd8MaxPlayerSeat(double relX, double relY, string expectedZoneId)
    {
        ZicaSeatZone? zone = ZicaSnapEngine.FindSeatZone(relX, relY);
        Assert.NotNull(zone);
        Assert.Equal(expectedZoneId, zone!.Id);
    }

    [Fact]
    public void CustomCenterSpot_OutsideGreenSeatZones_SpawnsAtCursorAndLearnsIndependently()
    {
        List<ZicaAnchorSpot> anchors = [];
        RectD table = new(0, 0, 1000, 700);
        RectD monitor = new(0, 0, 1920, 1080);

        // Dead center of table (0.50, 0.50) is outside all 8 perimeter seat zones
        ZicaSpawnResult center = ZicaSnapEngine.ResolveSpawnRect(500, 350, table, true, monitor, 1.0, 160, 64, anchors);
        Assert.False(center.SnappedToFence);
        Assert.Null(center.MatchedAnchorId);
        Assert.InRange(center.PhysicalRect.CenterX, 499, 501);
        Assert.InRange(center.PhysicalRect.CenterY, 349, 351);

        // Strict mode: outside the 8 green seat zones -> must NOT spawn stray Zica stamps!
        ZicaSpawnResult blockedCenter = ZicaSnapEngine.ResolveSpawnRect(500, 350, table, true, monitor, 1.0, 160, 64, anchors, useBuiltInPriors: true, strictSeatZonesOnly: true);
        Assert.False(blockedCenter.SnappedToFence);
        Assert.False(blockedCenter.PhysicalRect.IsValid);

        // ResolveForSeatId works directly for Combo Mode (Alt+C)
        ZicaSpawnResult heroCombo = ZicaSnapEngine.ResolveForSeatId("seat-hero", table, monitor, 1.0, anchors);
        Assert.True(heroCombo.SnappedToFence);
        Assert.Equal("seat-hero", heroCombo.MatchedAnchorId);
        Assert.True(heroCombo.PhysicalRect.IsValid);

        // User resizes a custom anchor -> learns cleanly
        string id = ZicaSnapEngine.LearnOrUpdateAnchor(anchors, null, new RectD(410, 310, 180, 80), table, true, 1.0);
        Assert.Single(anchors);
        Assert.Equal(id, anchors[0].Id);
    }

    [Fact]
    public void HotkeyParser_IsHotkeyHeld_SupportsBothSingleKeyAndModifierCombos()
    {
        Assert.True(HotkeyParser.IsHotkeyHeld("F9", vk => vk == 0x78));
        Assert.False(HotkeyParser.IsHotkeyHeld("F9", vk => vk == 0x77));
        Assert.False(HotkeyParser.IsHotkeyHeld("Alt+E", vk => vk == 0x45));
        Assert.True(HotkeyParser.IsHotkeyHeld("Alt+E", vk => vk is 0x45 or 0x12));
        Assert.False(HotkeyParser.IsHotkeyHeld("Ctrl+Shift+F9", vk => vk is 0x78 or 0x11));
        Assert.True(HotkeyParser.IsHotkeyHeld("Ctrl+Shift+F9", vk => vk is 0x78 or 0x11 or 0x10));
    }

    [Fact]
    public void PeekStateCoordinator_SupportsBothDirectKeyDownAndWmHotkeyPulseBridge()
    {
        PeekStateCoordinator.Reset();
        Assert.False(PeekStateCoordinator.IsPeeking("F9", _ => false));
        Assert.True(PeekStateCoordinator.IsPeeking("F9", vk => vk == 0x78));

        PeekStateCoordinator.NotifyPeekPulse();
        Assert.True(PeekStateCoordinator.IsPeeking("F9", _ => false));

        PeekStateCoordinator.Reset();
        Assert.False(PeekStateCoordinator.IsPeeking("F9", _ => false));
    }

    [Fact]
    public void ComboVaultTiming_TriggersNearFinalThirdAndCoversSlowRollCleanly()
    {
        (double delay77, double dur77) = AnTiltOte.Services.OverlayManager.ComputeComboVaultTiming(7.7);
        Assert.InRange(delay77, 4.3, 4.6); // ~58% of 7.7s -> right when slow-roll giant card begins!
        Assert.InRange(dur77, 3.6, 4.1);   // Covers full giant slow-roll peel synced with reveal!

        (double delay50, double dur50) = AnTiltOte.Services.OverlayManager.ComputeComboVaultTiming(5.0);
        Assert.InRange(delay50, 2.7, 3.1);
        Assert.True(dur50 >= 3.0);
    }

    [Fact]
    public void AppConfigSanitize_NormalizesSpacedHotkeyStringsCleanly()
    {
        AppConfig cfg = new() { HotkeyPeek = "Alt +q", HotkeyApply = " alt + a " };
        cfg.Sanitize();
        Assert.Equal("Alt+Q", cfg.HotkeyPeek);
        Assert.Equal("Alt+A", cfg.HotkeyApply);
    }

    [Theory]
    [InlineData(ZicaResizeCorner.TopLeft, -45.0, -20.0)]
    [InlineData(ZicaResizeCorner.TopLeft, 45.0, 20.0)]
    [InlineData(ZicaResizeCorner.TopRight, 45.0, -20.0)]
    [InlineData(ZicaResizeCorner.TopRight, -45.0, 20.0)]
    [InlineData(ZicaResizeCorner.BottomLeft, -45.0, 20.0)]
    [InlineData(ZicaResizeCorner.BottomLeft, 45.0, -20.0)]
    [InlineData(ZicaResizeCorner.BottomRight, 45.0, 20.0)]
    [InlineData(ZicaResizeCorner.BottomRight, -45.0, -20.0)]
    public void ResizeCornerKeepingAspect_AllFourCorners_LockIdealRatioAndAnchorOppositeCorner(
        ZicaResizeCorner corner,
        double dx,
        double dy)
    {
        RectD start = new(300, 200, 234, 146); // exact IdealAspectRatio (234:146)
        RectD resized = ZicaSnapEngine.ResizeCornerKeepingAspect(
            start,
            dx,
            dy,
            corner,
            ZicaSnapEngine.IdealAspectRatio,
            ZicaSnapEngine.MinWidthDip,
            ZicaSnapEngine.MaxWidthDip);

        double actualRatio = resized.Width / resized.Height;
        Assert.InRange(actualRatio, ZicaSnapEngine.IdealAspectRatio - 0.04, ZicaSnapEngine.IdealAspectRatio + 0.04);
        Assert.InRange(resized.Width, ZicaSnapEngine.MinWidthDip, ZicaSnapEngine.MaxWidthDip);

        // Verify opposite corner remained strictly pinned!
        switch (corner)
        {
            case ZicaResizeCorner.TopLeft:
                Assert.InRange(resized.Right, start.Right - 1, start.Right + 1);
                Assert.InRange(resized.Bottom, start.Bottom - 1, start.Bottom + 1);
                break;
            case ZicaResizeCorner.TopRight:
                Assert.InRange(resized.Left, start.Left - 1, start.Left + 1);
                Assert.InRange(resized.Bottom, start.Bottom - 1, start.Bottom + 1);
                break;
            case ZicaResizeCorner.BottomLeft:
                Assert.InRange(resized.Right, start.Right - 1, start.Right + 1);
                Assert.InRange(resized.Top, start.Top - 1, start.Top + 1);
                break;
            case ZicaResizeCorner.BottomRight:
                Assert.InRange(resized.Left, start.Left - 1, start.Left + 1);
                Assert.InRange(resized.Top, start.Top - 1, start.Top + 1);
                break;
        }
    }

    [Fact]
    public void ScaleAroundCenterKeepingAspect_PreservesCenterAndIdealRatio()
    {
        RectD start = new(100, 100, 234, 146);
        RectD bigger = ZicaSnapEngine.ScaleAroundCenterKeepingAspect(start, wheelSteps: 2);
        Assert.True(bigger.Width > start.Width);
        Assert.InRange(bigger.CenterX, start.CenterX - 0.5, start.CenterX + 0.5);
        Assert.InRange(bigger.CenterY, start.CenterY - 0.5, start.CenterY + 0.5);
        Assert.InRange(bigger.Width / bigger.Height, ZicaSnapEngine.IdealAspectRatio - 0.03, ZicaSnapEngine.IdealAspectRatio + 0.03);
    }

    [Fact]
    public void IndependentPerSeatSizing_ResizingOneSeatNeverAltersAnotherSeat()
    {
        List<ZicaAnchorSpot> anchors = [];
        RectD table = new(0, 0, 1000, 720);
        RectD monitor = new(0, 0, 1920, 1080);

        // Resize Hero seat HUGE (270px wide) and Top-Left seat COMPACT (118px wide)
        ZicaSnapEngine.LearnOrUpdateAnchor(anchors, "seat-hero", new RectD(500, 500, 270, 168), table, hasTargetWindow: true, dpiScale: 1.0);
        ZicaSnapEngine.LearnOrUpdateAnchor(anchors, "seat-top-left", new RectD(200, 150, 118, 74), table, hasTargetWindow: true, dpiScale: 1.0);

        ZicaSpawnResult hero = ZicaSnapEngine.ResolveForSeatId("seat-hero", table, monitor, 1.0, anchors);
        ZicaSpawnResult topLeft = ZicaSnapEngine.ResolveForSeatId("seat-top-left", table, monitor, 1.0, anchors);
        ZicaSpawnResult untouched = ZicaSnapEngine.ResolveForSeatId("seat-bot-right", table, monitor, 1.0, anchors);

        Assert.InRange(hero.PhysicalRect.Width, 268, 272);
        Assert.InRange(topLeft.PhysicalRect.Width, 116, 120);
        Assert.InRange(untouched.PhysicalRect.Width, 158, 162); // Still its own untouched default (0.160 * 1000)!
    }

    [Fact]
    public void StampTiltAngles_AlternateWithinPlusMinus15DegAndNeverRepeatFlat()
    {
        double prev = AnTiltOte.UI.ZicaStampWindow.NextStampTiltAngle();
        Assert.InRange(Math.Abs(prev), 5.5, 15.0);
        for (int i = 0; i < 20; i++)
        {
            double cur = AnTiltOte.UI.ZicaStampWindow.NextStampTiltAngle();
            Assert.InRange(Math.Abs(cur), 5.5, 15.0);
            Assert.True(Math.Abs(cur - prev) >= 10.9, $"Consecutive tilt angles too close: {prev} -> {cur}");
            prev = cur;
        }
    }

    [Fact]
    public void AllZicaStampTexts_FitCleanlyWithoutTruncationAcrossAll18Phrases()
    {
        var texts = AnTiltOte.UI.ZicaStampWindow.AllStampTexts;
        Assert.Equal(9, texts.Count);
        foreach ((string titlePt, string subPt, string titleEn, string subEn) in texts)
        {
            Assert.False(string.IsNullOrWhiteSpace(titlePt));
            Assert.False(string.IsNullOrWhiteSpace(subPt));
            Assert.False(string.IsNullOrWhiteSpace(titleEn));
            Assert.False(string.IsNullOrWhiteSpace(subEn));
            // Max bounds calibrated to 196x78 inner card + DownOnly Viewbox (zero clipping!)
            Assert.True(titlePt.Length <= 14, $"TitlePt too long: {titlePt}");
            Assert.True(subPt.Length <= 16, $"SubPt too long: {subPt}");
            Assert.True(titleEn.Length <= 14, $"TitleEn too long: {titleEn}");
            Assert.True(subEn.Length <= 16, $"SubEn too long: {subEn}");
        }
    }

    [Theory]
    [InlineData("T$ Builder $0.25 : Buy-in $0.25 - Blinds 50 | 100 - Table 10", true)]
    [InlineData("Bounty Hunters Deepstack Turbo $8.88 : Buy-in $8.88 - Blinds 75 | 150 - Table 1", true)]
    [InlineData("Daily Hyper $2 : Buy-in $2 - Blinds 200 | 400 - Table 2", true)]
    [InlineData("Rush & Cash - $0.50 / $1 [6]", true)]
    [InlineData("NL Hold'em $0.05/$0.10 - Fast", true)]
    [InlineData("Pot Limit Omaha 6-Max (PLO5)", true)]
    [InlineData("Mesa 4 - Torneio Noturno", true)]
    [InlineData("Spin & Gold $5", true)]
    [InlineData("Hand Replayer #8421", true)]
    [InlineData("₮1.10 Hyper 2835422 - 225/450 (56)", true)]
    [InlineData("₮0.05/₮0.10 NLHE 6-Max", true)]
    [InlineData("T$2.50 Satellite - 100/200 (25)", true)]
    [InlineData("Sunday PKO #4912 - 500/1000 (125)", true)]
    [InlineData("DesktopPokerClient", true)]
    [InlineData("Club Poker App", true)]
    [InlineData("Hand Replayer - Google Chrome", true)]
    [InlineData("r/poker Discussion - Google Chrome", false)]
    [InlineData("Poker Stream - Twitch - Microsoft Edge", false)]
    [InlineData("Code Editor - workspace", false)]
    [InlineData("Google Chrome - Report 2026/11/30", false)]
    [InlineData("Google Chrome - YouTube", false)]
    [InlineData("WhatsApp", false)]
    [InlineData("Discord", false)]
    [InlineData("File Explorer", false)]
    [InlineData("Explorador de Arquivos", false)]
    [InlineData("Zoom Workplace", false)]
    [InlineData("Portable App Manager", false)]
    [InlineData("Visual Studio Code", false)]
    [InlineData("Spotify Premium", false)]
    [InlineData("Bloco de Notas", false)]
    public void SmartTableWindowGuard_DefaultZeroConfig_AllowsRealTablesAndBlocksOtherApps(string title, bool expectedAllowed)
    {
        bool actual = AnTiltOte.Interop.WindowTracker.MatchesTableWindowTitle(title, onlyGameTables: true, userFilterSpec: "");
        Assert.Equal(expectedAllowed, actual);
    }

    [Fact]
    public void SmartTableWindowGuard_SupportsCustomUserKeywordsAndWildcardUnlock()
    {
        Assert.True(AnTiltOte.Interop.WindowTracker.MatchesTableWindowTitle("Blinds 50 | 100 - Table 10", true, "Blinds"));
        Assert.False(AnTiltOte.Interop.WindowTracker.MatchesTableWindowTitle("Rush & Cash - $0.50 / $1", true, "Blinds"));

        Assert.True(AnTiltOte.Interop.WindowTracker.MatchesTableWindowTitle("demo.mp4 - VLC media player", onlyGameTables: false, userFilterSpec: ""));
        Assert.True(AnTiltOte.Interop.WindowTracker.MatchesTableWindowTitle("demo.mp4 - VLC media player", onlyGameTables: true, userFilterSpec: "*"));
    }
}
