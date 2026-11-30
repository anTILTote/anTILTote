using System.Text.Json.Serialization;

namespace AnTiltOte.Models;

public sealed class AppConfig
{
    public MaskTheme Theme { get; set; } = MaskTheme.UtiSosRiver;
    public CoveragePresetId PresetId { get; set; } = CoveragePresetId.Standard;

    // Learned proportional geometry relative to target window (0..1)
    public double ZoneRx { get; set; } = ProportionalZone.StandardPreset.Rx;
    public double ZoneRy { get; set; } = ProportionalZone.StandardPreset.Ry;
    public double ZoneRw { get; set; } = ProportionalZone.StandardPreset.Rw;
    public double ZoneRh { get; set; } = ProportionalZone.StandardPreset.Rh;

    // Learned proportional geometry for the dedicated River Vault shield (Alt+S / Alt+C)
    public double VaultRx { get; set; } = ProportionalZone.GiantCardShieldZone.Rx;
    public double VaultRy { get; set; } = ProportionalZone.GiantCardShieldZone.Ry;
    public double VaultRw { get; set; } = ProportionalZone.GiantCardShieldZone.Rw;
    public double VaultRh { get; set; } = ProportionalZone.GiantCardShieldZone.Rh;

    // Last parked position of the main controller window (restored safely on reopen)
    public double? ControllerLeft { get; set; }
    public double? ControllerTop { get; set; }

    // Last fallback size/position when no target window exists
    public double FallbackWidthDip { get; set; } = 380;
    public double FallbackHeightDip { get; set; } = 145;
    public double ZicaWidthDip { get; set; } = 168;
    public double ZicaHeightDip { get; set; } = 105;
    public List<ZicaAnchorSpot> ZicaAnchors { get; set; } = [];
    public double? LastScreenX { get; set; }
    public double? LastScreenY { get; set; }
    public bool HasUserCustomizedGeometry { get; set; }

    // Timer & Animations (independent Board + Zica Stamp timers, 2–25s)
    public double DurationSeconds { get; set; } = 7.7;
    public double ZicaDurationSeconds { get; set; } = 7.7;
    public bool ManualDuration { get; set; }
    public ExitAnimationMode ExitAnimation { get; set; } = ExitAnimationMode.SqueezeThreeStage;
    public double MaskOpacity { get; set; } = 0.96;

    // Audio
    public bool AudioMuted { get; set; }
    public double AudioVolume { get; set; } = 0.72;

    // Language & Onboarding
    public AppLanguage Language { get; set; } = AppLanguage.PtBr;
    public bool OnboardingCollapsed { get; set; }
    public bool AdvancedModeExpanded { get; set; }
    public bool KeepControllerOnTop { get; set; } = true;
    // Renamed from old ClickThroughWhenLocked so existing configs immediately get live drag/resize enabled!
    public bool LockClicksRequireAlt { get; set; }

    // Smart table-window guard ON by default so recreational users never trigger overlays on chat, browsers, IDEs, or desktop!
    public bool OnlyGameTableWindows { get; set; } = true;

    // Optional user-configured custom window title filter (empty = use universal table keywords when OnlyGameTableWindows is true; "*" = allow any non-desktop window)
    public string WindowTitleFilter { get; set; } = string.Empty;

    // Hotkeys
    public string HotkeyApply { get; set; } = "Alt+A";
    public string HotkeyZica { get; set; } = "Alt+Z";
    public string HotkeyGiantCard { get; set; } = "Alt+S";
    public string HotkeyCombo { get; set; } = "Alt+C";
    public string HotkeyHideUnderCursor { get; set; } = "Shift+Q";
    public string HotkeyPeek { get; set; } = "F9";

    // Theme 2: Reza Forte (Lucky Symbols — preserves 100% of legacy options)
    public string LuckySymbol { get; set; } = "🍀";
    public bool RandomSymbols { get; set; }
    public SymbolStyle SymbolStyle { get; set; } = SymbolStyle.Neon;

    // Theme 4: Modo TantoFaz (Rotating phrases — preserves font/color/interval customization)
    public List<string> PhrasesPt { get; set; } =
    [
        "Só 2,27% no river (1 out)... confia",
        "Relaxa, era 80/20",
        "O 1-outer já bateu, nem olha",
        "Respira, o river é só um construto social",
        "Fé no longo prazo (talvez)",
        "Não dói se você não olhar"
    ];

    public List<string> PhrasesEn { get; set; } =
    [
        "Only 2.27% on the river (1 out)... trust me",
        "Relax, you were an 80/20 favorite",
        "The 1-outer already landed, don't look",
        "Breathe, the river is just a social construct",
        "Trust the long run (probably)",
        "It can't hurt you if you don't look"
    ];

    public string PhraseFontFamily { get; set; } = "Segoe UI";
    public double PhraseFontSize { get; set; } = 22;
    public string PhraseFontColor { get; set; } = "#F8FAFC";
    public bool PhraseFontBold { get; set; } = true;
    public bool PhraseFontItalic { get; set; }
    public int PhraseRotateSeconds { get; set; } = 3;

    // Theme 5: Capacete Zen (matte obsidian or custom solid color)
    public string ZenBackgroundColor { get; set; } = "#0B0E14";

    // Theme 6: Imagem / GIF (100% local file, zero network)
    public string LocalImagePath { get; set; } = string.Empty;

    // Customizable border (preserves all legacy border options)
    public bool ShowBorder { get; set; } = true;
    public BorderStyleMode BorderStyle { get; set; } = BorderStyleMode.Solid;
    public string BorderColor { get; set; } = "#10B981";
    public double BorderWidth { get; set; } = 2.0;
    public double BorderDashSpacing { get; set; } = 4.0;

    [JsonIgnore]
    public ProportionalZone CurrentZone => new ProportionalZone(ZoneRx, ZoneRy, ZoneRw, ZoneRh).Clamp();

    [JsonIgnore]
    public ProportionalZone CurrentVaultZone => new ProportionalZone(VaultRx, VaultRy, VaultRw, VaultRh).Clamp();

    public void ApplyZone(ProportionalZone zone, CoveragePresetId? presetId = null)
    {
        ProportionalZone clamped = zone.Clamp();
        ZoneRx = clamped.Rx;
        ZoneRy = clamped.Ry;
        ZoneRw = clamped.Rw;
        ZoneRh = clamped.Rh;
        if (presetId.HasValue)
        {
            PresetId = presetId.Value;
        }
    }

    public void ApplyVaultZone(ProportionalZone zone)
    {
        ProportionalZone clamped = zone.Clamp();
        VaultRx = clamped.Rx;
        VaultRy = clamped.Ry;
        VaultRw = clamped.Rw;
        VaultRh = clamped.Rh;
    }

    public List<string> GetActivePhrases()
    {
        List<string> source = Language == AppLanguage.En ? PhrasesEn : PhrasesPt;
        List<string> cleaned = source
            .Where(static s => !string.IsNullOrWhiteSpace(s))
            .Select(static s => s.Trim())
            .ToList();
        if (cleaned.Count == 0)
        {
            return Language == AppLanguage.En
                ? ["Only 2.27% on the river (1 out)... trust me"]
                : ["Só 2,27% no river (1 out)... confia"];
        }
        return cleaned;
    }

    public void Sanitize()
    {
        ApplyZone(CurrentZone);
        ApplyVaultZone(CurrentVaultZone);
        if (ControllerLeft.HasValue && !double.IsFinite(ControllerLeft.Value)) ControllerLeft = null;
        if (ControllerTop.HasValue && !double.IsFinite(ControllerTop.Value)) ControllerTop = null;
        DurationSeconds = Math.Clamp(double.IsFinite(DurationSeconds) ? DurationSeconds : 7.7, 2.0, 25.0);
        ZicaDurationSeconds = Math.Clamp(double.IsFinite(ZicaDurationSeconds) ? ZicaDurationSeconds : 7.7, 2.0, 25.0);
        MaskOpacity = Math.Clamp(double.IsFinite(MaskOpacity) ? MaskOpacity : 0.96, 0.35, 1.0);
        AudioVolume = Math.Clamp(double.IsFinite(AudioVolume) ? AudioVolume : 0.72, 0.0, 1.0);
        FallbackWidthDip = Math.Clamp(double.IsFinite(FallbackWidthDip) ? FallbackWidthDip : 380, 140, 1600);
        FallbackHeightDip = Math.Clamp(double.IsFinite(FallbackHeightDip) ? FallbackHeightDip : 145, 56, 1000);
        ZicaWidthDip = Math.Clamp(double.IsFinite(ZicaWidthDip) ? ZicaWidthDip : 168, Engine.ZicaSnapEngine.MinWidthDip, Engine.ZicaSnapEngine.MaxWidthDip);
        ZicaHeightDip = Math.Round(ZicaWidthDip / Engine.ZicaSnapEngine.IdealAspectRatio, 1);
        ZicaAnchors ??= [];
        ZicaAnchors = ZicaAnchors
            .Where(static a => a is not null && double.IsFinite(a.CenterX) && double.IsFinite(a.CenterY) && double.IsFinite(a.Width) && double.IsFinite(a.Height) && a.Width > 0 && a.Height > 0)
            .TakeLast(12)
            .ToList();
        PhraseFontSize = Math.Clamp(double.IsFinite(PhraseFontSize) ? PhraseFontSize : 22, 10, 72);
        PhraseRotateSeconds = Math.Clamp(PhraseRotateSeconds, 1, 30);
        BorderWidth = Math.Clamp(double.IsFinite(BorderWidth) ? BorderWidth : 2.0, 1.0, 12.0);
        BorderDashSpacing = Math.Clamp(double.IsFinite(BorderDashSpacing) ? BorderDashSpacing : 4.0, 1.0, 20.0);
        LuckySymbol = LuckySymbolsCatalog.NormalizeGlyph(LuckySymbol);
        if (string.IsNullOrWhiteSpace(PhraseFontFamily)) PhraseFontFamily = "Segoe UI";
        if (string.IsNullOrWhiteSpace(PhraseFontColor)) PhraseFontColor = "#F8FAFC";
        if (string.IsNullOrWhiteSpace(ZenBackgroundColor)) ZenBackgroundColor = "#0B0E14";
        if (string.IsNullOrWhiteSpace(BorderColor)) BorderColor = "#10B981";
        WindowTitleFilter = (WindowTitleFilter ?? string.Empty).Trim();
        HotkeyApply = NormalizeHotkey(HotkeyApply, "Alt+A");
        HotkeyZica = NormalizeHotkey(HotkeyZica, "Alt+Z");
        HotkeyGiantCard = NormalizeHotkey(HotkeyGiantCard, "Alt+S");
        HotkeyCombo = NormalizeHotkey(HotkeyCombo, "Alt+C");
        HotkeyHideUnderCursor = NormalizeHotkey(HotkeyHideUnderCursor, "Shift+Q");
        HotkeyPeek = NormalizeHotkey(HotkeyPeek, "F9");
        PhrasesPt ??= [];
        PhrasesEn ??= [];
    }

    private static string NormalizeHotkey(string? raw, string fallback) =>
        Engine.HotkeyParser.TryParse(raw, out Engine.ParsedHotkey parsed)
            ? parsed.NormalizedDisplay
            : fallback;
}
