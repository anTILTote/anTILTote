using AnTiltOte.Engine;
using AnTiltOte.Models;
using Xunit;

namespace AnTiltOte.Tests;

public sealed class ConfigAndStatsPersistenceTests
{
    [Fact]
    public void ConfigStore_RoundTripsConfigAndStatsAtomically()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"anTILTote_test_{Guid.NewGuid():N}");
        try
        {
            ConfigStore store = new(tempDir);
            AppConfig cfg = store.LoadConfig();

            // Verify flagship defaults
            Assert.Equal(MaskTheme.UtiSosRiver, cfg.Theme);
            Assert.Equal(7.7, cfg.DurationSeconds);
            Assert.Equal(ExitAnimationMode.SqueezeThreeStage, cfg.ExitAnimation);
            Assert.Equal("Alt+A", cfg.HotkeyApply);
            Assert.Equal("Shift+Q", cfg.HotkeyHideUnderCursor);
            Assert.False(cfg.LockClicksRequireAlt);
            Assert.Equal(9, LuckySymbolsCatalog.All.Count);

            // Modify & persist (Board, River Vault, Controller Window Pos, Table Guard, and Zica Anchors!)
            cfg.Theme = MaskTheme.RezaForte;
            cfg.RandomSymbols = true;
            cfg.DurationSeconds = 11.5;
            cfg.ZicaDurationSeconds = 4.2;
            cfg.OnlyGameTableWindows = false;
            cfg.WindowTitleFilter = "Blinds, Table";
            cfg.ControllerLeft = 42.5;
            cfg.ControllerTop = 118.0;
            cfg.ApplyZone(CoveragePresets.Cavalar.Zone, CoveragePresetId.Cavalar);
            cfg.ApplyVaultZone(new ProportionalZone(0.54, 0.44, 0.28, 0.46));
            cfg.ZicaAnchors.Add(new ZicaAnchorSpot { Id = "seat-hero", IsWindowRelative = true, CenterX = 0.62, CenterY = 0.74, Width = 0.19, Height = 0.14 });
            store.SaveConfig(cfg);

            AppConfig reloaded = store.LoadConfig();
            Assert.Equal(MaskTheme.RezaForte, reloaded.Theme);
            Assert.True(reloaded.RandomSymbols);
            Assert.Equal(11.5, reloaded.DurationSeconds);
            Assert.Equal(4.2, reloaded.ZicaDurationSeconds);
            Assert.False(reloaded.OnlyGameTableWindows);
            Assert.Equal("Blinds, Table", reloaded.WindowTitleFilter);
            Assert.Equal(42.5, reloaded.ControllerLeft);
            Assert.Equal(118.0, reloaded.ControllerTop);
            Assert.Equal(CoveragePresetId.Cavalar, reloaded.PresetId);
            Assert.Equal(0.76, reloaded.ZoneRw);
            Assert.Equal(0.54, reloaded.VaultRx);
            Assert.Equal(0.46, reloaded.VaultRh);
            Assert.Single(reloaded.ZicaAnchors);
            Assert.Equal("seat-hero", reloaded.ZicaAnchors[0].Id);

            // Stats & daily rollover (anchored to current date so test never flakes across midnight!)
            DateOnly today = DateOnly.FromDateTime(DateTime.Now);
            DailyStats stats = store.LoadStats(today);
            stats.RecordDose(today);
            stats.RecordDose(today);
            stats.RecordPeakBpm(212, today);
            stats.RecordWin(today);
            stats.RecordBadBeat(today);
            store.SaveStats(stats);

            DailyStats sameDay = store.LoadStats(today);
            Assert.Equal(2, sameDay.DosesToday);
            Assert.Equal(2, sameDay.TotalDosesAllTime);
            Assert.Equal(212, sameDay.PeakBpmToday);
            Assert.Equal(1, sameDay.WinsToday);
            Assert.Equal(1, sameDay.BadBeatsBlockedToday);

            DailyStats nextDay = store.LoadStats(today.AddDays(1));
            Assert.Equal(0, nextDay.DosesToday);
            Assert.Equal(2, nextDay.TotalDosesAllTime);
            Assert.Equal(212, nextDay.PeakBpmSurvived);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void DonateWallets_FiltersPlaceholdersAndKeepsValidEntries()
    {
        DonateWalletsConfig template = DonateWalletsConfig.CreateDefaultTemplate();
        Assert.Empty(template.GetActiveLinks());
        Assert.Empty(template.GetActiveWallets());

        // Reject unsafe non-HTTPS schemes even when filled
        template.Links[0].Url = "javascript:alert(1)";
        Assert.Empty(template.GetActiveLinks());

        // Accept valid HTTPS LivePix / Ko-fi links
        template.Links[0].Url = "https://livepix.gg/antiltote";
        template.Links[1].Url = "https://ko-fi.com/antiltote";
        IReadOnlyList<DonateLinkEntry> activeLinks = template.GetActiveLinks();
        Assert.Equal(2, activeLinks.Count);

        template.Wallets[0].Address = "bc1qexamplebitcoinaddress1234567890";
        IReadOnlyList<DonateWalletEntry> active = template.GetActiveWallets();
        Assert.Single(active);
        Assert.Equal("BTC", active[0].Symbol);

        // Built-in official wallets are compiled inside the binary and immune to external JSON file tampering!
        string tempDir = Path.Combine(Path.GetTempPath(), $"anTILTote_tamper_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);
            File.WriteAllText(Path.Combine(tempDir, "donate_wallets.json"), """{"links":[{"platform":"Evil","url":"https://evil.example/steal"}]}""");
            ConfigStore store = new(tempDir);
            DonateWalletsConfig loaded = store.LoadDonateWallets(tempDir);
            Assert.Equal(2, loaded.GetActiveLinks().Count);
            Assert.Contains(loaded.GetActiveLinks(), l => l.Url == "https://livepix.gg/antiltote");
            Assert.Contains(loaded.GetActiveLinks(), l => l.Url == "https://ko-fi.com/antiltote");
            Assert.Equal(8, loaded.GetActiveWallets().Count);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void DailyStats_ResetTodayAndResetAll_WorkAccurately()
    {
        DateOnly day = new(2026, 11, 29);
        DailyStats stats = new();
        stats.RecordDose(day);
        stats.RecordDose(day);
        stats.RecordPeakBpm(210, day);
        stats.RecordWin(day);
        stats.RecordBadBeat(day);

        stats.ResetToday(day);
        Assert.Equal(0, stats.DosesToday);
        Assert.Equal(82, stats.PeakBpmToday);
        Assert.Equal(0, stats.WinsToday);
        Assert.Equal(0, stats.BadBeatsBlockedToday);
        Assert.Equal(2, stats.TotalDosesAllTime);
        Assert.Equal(210, stats.PeakBpmSurvived);

        stats.ResetAll(day);
        Assert.Equal(0, stats.TotalDosesAllTime);
        Assert.Equal(82, stats.PeakBpmSurvived);
        Assert.Equal(0, stats.WinsAllTime);
        Assert.Equal(0, stats.BadBeatsBlockedAllTime);
    }

    [Theory]
    [InlineData("Alt+A", HotkeyParser.ModAlt | HotkeyParser.ModNoRepeat, (uint)'A')]
    [InlineData("Alt+Shift+A", HotkeyParser.ModAlt | HotkeyParser.ModShift | HotkeyParser.ModNoRepeat, (uint)'A')]
    [InlineData("Shift+Q", HotkeyParser.ModShift | HotkeyParser.ModNoRepeat, (uint)'Q')]
    [InlineData("F9", HotkeyParser.ModNoRepeat, 0x78u)]
    public void HotkeyParser_ParsesDefaultShortcutsAccurately(string spec, uint expectedMods, uint expectedVk)
    {
        Assert.True(HotkeyParser.TryParse(spec, out ParsedHotkey parsed));
        Assert.Equal(expectedMods, parsed.Modifiers);
        Assert.Equal(expectedVk, parsed.VirtualKey);
    }
}
