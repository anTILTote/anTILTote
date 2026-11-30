namespace AnTiltOte.Models;

public enum MaskTheme
{
    UtiSosRiver = 0,
    RezaForte = 1,
    CensuradoEv = 2,
    ModoTantoFaz = 3,
    CapaceteZen = 4,
    ImagemGif = 5
}

public enum SymbolStyle
{
    Classic = 0,
    Gold = 1,
    Neon = 2,
    Red = 3
}

public enum ExitAnimationMode
{
    SqueezeThreeStage = 0,
    SmoothFade = 1,
    Curtain = 2
}

public enum BorderStyleMode
{
    None = 0,
    Solid = 1,
    Dash = 2,
    Dot = 3
}

public enum AppLanguage
{
    PtBr = 0,
    En = 1
}

public enum CoveragePresetId
{
    Standard = 0,
    Strong = 1,
    Cavalar = 2,
    Custom = 3
}

public sealed record LuckySymbolOption(string Id, string Glyph, string LabelPt, string LabelEn);

public static class LuckySymbolsCatalog
{
    public static readonly IReadOnlyList<LuckySymbolOption> All =
    [
        new("clover", "🍀", "Trevo de quatro folhas", "Four-leaf clover"),
        new("magnet", "🧲", "Ferradura / Ímã", "Horseshoe / Magnet"),
        new("maneki", "招", "Gato da sorte (Maneki-neko)", "Lucky cat (Maneki-neko)"),
        new("rabbit", "🐇", "Pé de coelho", "Rabbit's foot"),
        new("seven", "7", "Número 7 de cassino", "Casino lucky 7"),
        new("diamond", "♦", "Diamante", "Diamond"),
        new("star", "★", "Estrela", "Star"),
        new("heart", "♥", "Coração", "Heart"),
        new("coin", "$", "Moeda da sorte", "Lucky coin")
    ];

    public static string NormalizeGlyph(string? glyph)
    {
        if (string.IsNullOrWhiteSpace(glyph))
        {
            return "🍀";
        }

        string trimmed = glyph.Trim();
        if (trimmed == "＄")
        {
            return "$";
        }

        return All.Any(s => s.Glyph == trimmed) ? trimmed : "🍀";
    }
}
