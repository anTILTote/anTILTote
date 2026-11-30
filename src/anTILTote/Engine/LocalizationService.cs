using AnTiltOte.Models;

namespace AnTiltOte.Engine;

public static class LocalizationService
{
    public static string T(AppLanguage lang, string key) =>
        lang == AppLanguage.En ? GetEn(key) : GetPt(key);

    private static int _shareMessageCounter;

    public static string BuildGroupShareMessage(AppLanguage lang, DailyStats stats, int? variantIndex = null)
    {
        int doses = Math.Max(1, stats.DosesToday);
        int bpm = Math.Max(115, stats.PeakBpmToday);
        int wins = stats.WinsToday;
        int blocked = stats.BadBeatsBlockedToday;

        string[] templates = lang == AppLanguage.En
            ? [
                $"🩺 Anti-Tilt Medical Clearance issued! {doses} dose(s) taken today · Peak heart rate survived: {bpm} BPM · 2.27% (1-outer) river safely blocked. Free open-source Windows toy: anTILTote v1.0 🍀⚡",
                $"💊 Fresh prescription from the River ICU: {doses} dose(s) of anTILTote today, {bpm} BPM survived, mouse 100% intact ({wins} shipped | {blocked} blocked). Free & open-source: anTILTote v1.0 🫀",
                $"🧿 Jinx neutralized & EV protected! Took {doses} dose(s) with eyes shut (peak {bpm} BPM). If you didn't watch the 2.27% river land, legally it never happened — anTILTote v1.0 🍀",
                $"⚡ ICU Shift Report: {doses} dose(s) applied · {bpm} BPM peak · Keyboard survived another 1-in-44 showdown. Prescribed 1x 3-stage Squeeze — anTILTote v1.0 🩺",
                $"🧘 Zen Helmet certified! {doses} dose(s) today ({bpm} BPM survived). Zero angry 'nice hand' messages typed in chat — anTILTote v1.0 💊",
                $"📋 Signed by Dr. E. V. Variance: {doses} dose(s) taken · {wins} shipped | {blocked} 2.27% rivers blocked. Cleared for the next all-in — anTILTote v1.0 🍀⚡"
            ]
            : [
                $"🩺 Alta da UTI Anti-Tilt confirmada! {doses} dose(s) aplicada(s) hoje · Pico cardíaco sobrevivido: {bpm} BPM · River de 2,27% (1 out) bloqueado com sucesso. Antídoto open-source grátis pra Windows: anTILTote v1.0 🍀⚡",
                $"💊 Receita fresca do Plantão do River: {doses} dose(s) de anTILTote hoje, {bpm} BPM sobrevividos e mouse 100% intacto ({wins} cravada(s) | {blocked} river(s) bloqueado(s)) — anTILTote v1.0 🫀",
                $"🧿 Carimbo Zica validado! {doses} dose(s) de olho fechado (pico {bpm} BPM). Se não olhou o river de 2,27% bater, juridicamente não aconteceu — anTILTote v1.0 🍀",
                $"⚡ Boletim da UTI: {doses} dose(s) aplicada(s) · Pico {bpm} BPM · Teclado sobreviveu a mais um 1-outer (1 em 44). Prescrito 1 Squeeze 3x + água gelada — anTILTote v1.0 🩺",
                $"🧘 Alta com Capacete Zen! {doses} dose(s) hoje ({bpm} BPM). Nenhum 'nice hand' de raiva digitado no chat da mesa — anTILTote v1.0 💊",
                $"📋 Assinado pelo Dr. Everson Variância: {doses} dose(s) · {wins} cravada(s) | {blocked} river(s) de 2,27% bloqueado(s). Liberado pro próximo all-in — anTILTote v1.0 🍀⚡"
            ];

        int idx = variantIndex.HasValue
            ? ((variantIndex.Value % templates.Length) + templates.Length) % templates.Length
            : (Interlocked.Increment(ref _shareMessageCounter) - 1) % templates.Length;

        return templates[idx];
    }

    private static string GetPt(string key) => key switch
    {
        "tagline" => "O Antídoto Oficial Contra o River de 2,27%",
        "btn_test_dose" => "🧪 Testar 1 Dose Agora!",
        "btn_adjust" => "✋ Ajustar na Tela",
        "btn_adjust_done" => "✅ Salvar Ajuste",
        "btn_customize" => "⚙ Personalizar",
        "btn_atestado" => "🩺 Copiar Atestado pro Zap / X",
        "btn_copy_msg" => "📋 Copiar Mensagem pro Grupo",
        "btn_capile" => "☕ 1 BB pro Capilé",
        "btn_win" => "👑 Cravei!",
        "btn_badbeat" => "💀 2,27% bateu",
        "step1" => "1. Escolha o Tema",
        "step2" => "2. Aperte Alt+A em qualquer janela",
        "step3" => "3. Gere seu Atestado pro Zap",
        "section_presets" => "DOSAGEM EM 1 CLIQUE",
        "section_themes" => "ESCOLHA SEU ANTÍDOTO (60FPS)",
        "section_squeeze" => "TIMING & REVELAÇÃO",
        "exit_squeeze" => "🔥 Squeeze 3 Tempos",
        "exit_fade" => "✨ Fade Suave",
        "exit_curtain" => "🎭 Cortina",
        "manual_mode" => "∞ Manual",
        "toast_atestado_copied" => "✅ Atestado PNG copiado! Aperte Ctrl+V no WhatsApp, Discord ou X.",
        "toast_msg_copied" => "📋 Mensagem copiada! Cole no grupo junto com o Atestado.",
        "toast_adjust_on" => "✋ Modo Ajuste ativo: arraste ou use Scroll na máscara e clique em Salvar Ajuste.",
        "toast_adjust_saved" => "✅ Proporção memorizada! Vai escalar sozinha em qualquer janela ou monitor.",
        _ => key
    };

    private static string GetEn(string key) => key switch
    {
        "tagline" => "The Official Antidote Against the 2.27% River",
        "btn_test_dose" => "🧪 Test 1 Dose Now!",
        "btn_adjust" => "✋ Adjust on Screen",
        "btn_adjust_done" => "✅ Save Adjustment",
        "btn_customize" => "⚙ Customize",
        "btn_atestado" => "🩺 Copy Medical Card (Share)",
        "btn_copy_msg" => "📋 Copy Group Message",
        "btn_capile" => "☕ Tip 1 BB",
        "btn_win" => "👑 Shipped it!",
        "btn_badbeat" => "💀 2.27% hit",
        "step1" => "1. Pick a Theme",
        "step2" => "2. Press Alt+A on any window",
        "step3" => "3. Share your Medical Card",
        "section_presets" => "ONE-CLICK DOSAGE",
        "section_themes" => "CHOOSE YOUR ANTIDOTE (60FPS)",
        "section_squeeze" => "TIMER & REVEAL STYLE",
        "exit_squeeze" => "🔥 3-Stage Squeeze",
        "exit_fade" => "✨ Smooth Fade",
        "exit_curtain" => "🎭 Curtain",
        "manual_mode" => "∞ Manual",
        "toast_atestado_copied" => "✅ Medical Card PNG copied! Press Ctrl+V in Discord, WhatsApp, or X.",
        "toast_msg_copied" => "📋 Share message copied to clipboard!",
        "toast_adjust_on" => "✋ Adjust Mode ON: drag or scroll the mask, then click Save Adjustment.",
        "toast_adjust_saved" => "✅ Ratios memorized! Auto-scales across any window size or monitor.",
        _ => key
    };
}
