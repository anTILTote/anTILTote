namespace AnTiltOte.Models;

public sealed record CoveragePreset(
    CoveragePresetId Id,
    string Icon,
    string TitlePt,
    string SubtitlePt,
    string TitleEn,
    string SubtitleEn,
    ProportionalZone Zone);

public static class CoveragePresets
{
    public static readonly CoveragePreset Standard = new(
        CoveragePresetId.Standard,
        "🎯",
        "Dose Padrão (5 Cartas Exatas)",
        "46% × 22% · cobre todo o board",
        "Standard Dose (Exact 5-Card Board)",
        "46% × 22% · full 5-card strip",
        ProportionalZone.StandardPreset);

    public static readonly CoveragePreset Strong = new(
        CoveragePresetId.Strong,
        "🛡️",
        "Dose Forte (Anti-Carta Gigante)",
        "49% × 44% · tampa slow-roll gigante",
        "Strong Dose (Giant-Card Shield)",
        "49% × 44% · blocks slow-roll card",
        ProportionalZone.StrongPreset);

    public static readonly CoveragePreset Cavalar = new(
        CoveragePresetId.Cavalar,
        "🪖",
        "Dose Cavalar (Blindagem Total)",
        "76% × 58% · board + carta gigante + %",
        "Max Dose (Full Shield)",
        "76% × 58% · board + giant + odds",
        ProportionalZone.CavalarPreset);

    public static readonly IReadOnlyList<CoveragePreset> All = [Standard, Strong, Cavalar];

    public static CoveragePreset? FindById(CoveragePresetId id) =>
        id switch
        {
            CoveragePresetId.Standard => Standard,
            CoveragePresetId.Strong => Strong,
            CoveragePresetId.Cavalar => Cavalar,
            _ => null
        };
}
