using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AnTiltOte.Engine;
using AnTiltOte.Models;

namespace AnTiltOte.Rendering;

/// <summary>
/// Renders a hilarious 1200x630 PNG "ATESTADO MÉDICO" styled like a hastily hand-scribbled
/// paper prescription pad from an ICU / ER, complete with blue ballpoint handwriting,
/// crumpled paper folds, illegible doctor scribble signature, and a crooked rubber stamp.
/// </summary>
public static class AtestadoCardRenderer
{
    public const int CardWidth = 1200;
    public const int CardHeight = 630;

    // Classic ballpoint BIC blue ink & paper palette
    private static readonly Color InkBlue = Color.FromRgb(25, 62, 168);
    private static readonly Color InkBlueDark = Color.FromRgb(18, 46, 134);
    private static readonly Color PrintDark = Color.FromRgb(32, 39, 51);
    private static readonly Color PrintMuted = Color.FromRgb(94, 106, 124);
    private static readonly Color StampRed = Color.FromRgb(196, 36, 44);
    private static readonly Color StampGreen = Color.FromRgb(16, 128, 86);

    private sealed record AtestadoVariant(
        string ClinicSub,
        string Line1Prompt,
        string PatientFill,
        string CidCode,
        string RxNote,
        string DoctorLabel,
        string StampLine1,
        string StampLine2,
        string StampLine3,
        double PaperTiltDeg,
        double StampAngleDeg,
        double CoffeeOffsetX);

    private static readonly AtestadoVariant[] PtVariants =
    [
        new(
            ClinicSub: "UNIDADE DE PROTEÇÃO AO EV  ·  FORMULÁRIO Nº 0024-B (PREENCHIDO NA CORRERIA)",
            Line1Prompt: "Atesto, para os devidos fins (e integridade do mouse), que o(a) paciente:",
            PatientFill: "Sobrevivente do River de 2,27% (1 Out · Olho Fechado)",
            CidCode: "R22.7 (1-out)",
            RxNote: "Água gelada, 1 Squeeze 3x e NÃO abrir o replayer. Se não olhou, juridicamente não bateu.",
            DoctorLabel: "Dr. Everson Variância  ·  CRM-UTI 00240-BR",
            StampLine1: "ALTA DA UTI",
            StampLine2: "EV PROTEGIDO · 100%",
            StampLine3: "MOUSE INTACTO",
            PaperTiltDeg: -0.65,
            StampAngleDeg: -13.5,
            CoffeeOffsetX: 0),
        new(
            ClinicSub: "PLANTÃO DO RIVER  ·  PRONTUÁRIO Nº 0227-R (EMERGÊNCIA DE ALL-IN)",
            Line1Prompt: "Atesto, para fins de licença-tilt e defesa do teclado, que o(a) paciente:",
            PatientFill: "Vítima de Milagre Estatístico no River (1 em 44)",
            CidCode: "E80.2 (80/20)",
            RxNote: "Repouso de 5 min longe do lobby. Proibido digitar 'nice hand' com raiva no chat da mesa.",
            DoctorLabel: "Dra. Cláudia Squeeze  ·  CRM-EV 02270-BR",
            StampLine1: "TILT ZERADO",
            StampLine2: "80/20 PRESERVADO",
            StampLine3: "TECLADO SOBREVIVEU",
            PaperTiltDeg: -0.45,
            StampAngleDeg: -11.2,
            CoffeeOffsetX: -14),
        new(
            ClinicSub: "CLÍNICA DE BENZIMENTO DO EV  ·  GUIA Nº 0777-Z (CARIMBO FRESCO)",
            Line1Prompt: "Certifico, com aval da junta de variância, que o(a) paciente abaixo:",
            PatientFill: "Portador de Fé Inabalável no Longo Prazo",
            CidCode: "Z03.3 (Reza)",
            RxNote: "Aplicar 2 doses de Reza Forte + Carimbo Zica (Alt+Z) antes do próximo flip da noite.",
            DoctorLabel: "Dr. Osmar Longo Prazo  ·  CRM-BR 80200",
            StampLine1: "ZICA BARRADA",
            StampLine2: "SAL GROSSO ATIVO",
            StampLine3: "REZA VALIDADA",
            PaperTiltDeg: -0.82,
            StampAngleDeg: -15.0,
            CoffeeOffsetX: 8),
        new(
            ClinicSub: "CARDIOLOGIA DE ALTA VOLATILIDADE  ·  LAUDO Nº 0215-C (SQUEEZE 3X)",
            Line1Prompt: "Declaro, após eletrocardiograma de showdown, que o(a) paciente:",
            PatientFill: "Sobrevivente de Taquicardia em River Suado",
            CidCode: "R00.1 (Taqui)",
            RxNote: "Respirar fundo, soltar o mouse por 30s e lembrar: no gráfico de EV essa mão já é sua.",
            DoctorLabel: "Dra. Vera Equidade  ·  CRM-EV 04401-BR",
            StampLine1: "ALTA IMEDIATA",
            StampLine2: "PRESSÃO CONTROLADA",
            StampLine3: "CORAÇÃO NO LUGAR",
            PaperTiltDeg: -0.55,
            StampAngleDeg: -12.4,
            CoffeeOffsetX: -22),
        new(
            ClinicSub: "PRONTO-ATENDIMENTO DE VARIÂNCIA  ·  FICHA Nº 0990-A (URGÊNCIA)",
            Line1Prompt: "Atesto, sob juramento matemático do baralho, que o(a) paciente:",
            PatientFill: "Testemunha Ocular de Runner-Runner Improvável",
            CidCode: "V01.0 (Run2x)",
            RxNote: "Proibido abrir o gráfico hoje. Tomar água e lembrar que a variância tem humor ácido.",
            DoctorLabel: "Dr. Renato Runner  ·  CRM-UTI 00990-BR",
            StampLine1: "EV BLINDADO",
            StampLine2: "VARIÂNCIA CONTIDA",
            StampLine3: "ZERO REPLAY HOJE",
            PaperTiltDeg: -0.74,
            StampAngleDeg: -14.2,
            CoffeeOffsetX: -6),
        new(
            ClinicSub: "ALA DE SERENIDADE EXTREMA  ·  ATESTADO Nº 0108-Z (CAPACETE ZEN)",
            Line1Prompt: "Atesto, para os devidos fins de paz interior no grind, que o(a) paciente:",
            PatientFill: "Monge Oficial do 'Tanto Faz, Próxima Mão'",
            CidCode: "F99.0 (Zen)",
            RxNote: "Apto(a) pro grind sem olhar pra trás. Capacete Zen liberado sempre que cheirar a zica.",
            DoctorLabel: "Dr. Caio Flipado  ·  CRM-ZEN 05050-BR",
            StampLine1: "PACIENTE ZEN",
            StampLine2: "MENTE BLINDADA",
            StampLine3: "APTO PRO GRIND",
            PaperTiltDeg: -0.40,
            StampAngleDeg: -10.6,
            CoffeeOffsetX: 12),
        new(
            ClinicSub: "PERÍCIA FORENSE DE SHOWDOWN  ·  BOLETIM Nº 0044-P (1 EM 44 CARTAS)",
            Line1Prompt: "Certifico, para fins de comprovação no grupo do Zap, que o(a) paciente:",
            PatientFill: "Pagador Oficial de Imposto da Variância (2,27%)",
            CidCode: "T44.1 (1/44)",
            RxNote: "Direito a 1 desabafo no Zap e 1 café forte. Proibido dar call por vingança na mesa.",
            DoctorLabel: "Dra. Tânia Turn  ·  CRM-UTI 04444-BR",
            StampLine1: "PLANTÃO SALVO",
            StampLine2: "1-OUTER BLOQUEADO",
            StampLine3: "SEM CALL DE RAIVA",
            PaperTiltDeg: -0.68,
            StampAngleDeg: -13.0,
            CoffeeOffsetX: -18),
        new(
            ClinicSub: "ORTOPEDIA DE MOUSE & TECLADO  ·  GUIA Nº 0300-M (RISCO DE IMPACTO)",
            Line1Prompt: "Atesto, preservando a integridade física da mesa e do monitor, que:",
            PatientFill: "Herói que Não Jogou o Mouse na Parede Hoje",
            CidCode: "M77.7 (EV+)",
            RxNote: "Periféricos salvos com sucesso! Manter Alt+A no jeito e evitar clique impulsivo.",
            DoctorLabel: "Dr. Bruno Badbeat  ·  CRM-ORTO 00199-BR",
            StampLine1: "DOSE APLICADA",
            StampLine2: "PERIFÉRICOS SALVOS",
            StampLine3: "MOUSE 100% INTACTO",
            PaperTiltDeg: -0.52,
            StampAngleDeg: -11.8,
            CoffeeOffsetX: 4),
        new(
            ClinicSub: "FÍSICA QUÂNTICA DO RIVER  ·  LAUDO Nº 0001-Q (SCHRÖDINGER)",
            Line1Prompt: "Declaro, segundo a Lei do Olho Fechado, que o(a) paciente:",
            PatientFill: "Praticante de River de Schrödinger (Não Olhei)",
            CidCode: "Q22.7 (Cego)",
            RxNote: "Enquanto a tarja não abre, o pote ainda é seu. Uso contínuo de Alt+A até a ficha voltar.",
            DoctorLabel: "Dra. Helena Holdem  ·  CRM-EV 01337-BR",
            StampLine1: "ALTA DA UTI",
            StampLine2: "LEI QUÂNTICA ATIVA",
            StampLine3: "SE NÃO VIU, NÃO FOI",
            PaperTiltDeg: -0.78,
            StampAngleDeg: -14.8,
            CoffeeOffsetX: -10),
        new(
            ClinicSub: "PLANTÃO NOTURNO DO GRIND  ·  FICHA Nº 0359-N (MADRUGADA)",
            Line1Prompt: "Atesto, com carimbo de plantão de madrugada, que o(a) paciente:",
            PatientFill: "Guerreiro(a) de Reta Final com Nervo de Aço",
            CidCode: "B00.7 (Zica)",
            RxNote: "Hidratação imediata, ombro relaxado e 1 dose de TantoFaz. O baralho uma hora devolve.",
            DoctorLabel: "Dr. Everson Variância  ·  CRM-UTI 00240-BR",
            StampLine1: "ALTA LIBERADA",
            StampLine2: "NERVO DE AÇO · 100%",
            StampLine3: "O BARALHO DEVOLVE",
            PaperTiltDeg: -0.60,
            StampAngleDeg: -12.9,
            CoffeeOffsetX: -4),
    ];

    private static readonly AtestadoVariant[] EnVariants =
    [
        new(
            ClinicSub: "URGENT EV PROTECTION UNIT  ·  FORM #0024-B (ISSUED IN A RUSH)",
            Line1Prompt: "I hereby certify that the patient:",
            PatientFill: "Survivor of the 2.27% River (1-Outer · Eyes Shut)",
            CidCode: "R22.7 (1-out)",
            RxNote: "Cold water, 1x Squeeze 3-stage & DO NOT check replayer. If you didn't look, it never happened.",
            DoctorLabel: "Dr. E. V. Variance  ·  MD-ICU 00240",
            StampLine1: "ICU DISCHARGED",
            StampLine2: "EV PROTECTED · 100%",
            StampLine3: "MOUSE INTACT",
            PaperTiltDeg: -0.65,
            StampAngleDeg: -13.5,
            CoffeeOffsetX: 0),
        new(
            ClinicSub: "RIVER ER NIGHT SHIFT  ·  CHART #0227-R (ALL-IN EMERGENCY)",
            Line1Prompt: "I certify, for tilt-leave & keyboard safety purposes, that:",
            PatientFill: "Victim of a 1-in-44 River Miracle (80/20)",
            CidCode: "E80.2 (80/20)",
            RxNote: "5-min break away from lobby. Strictly forbidden from typing an angry 'nice hand' in chat.",
            DoctorLabel: "Dr. Claire Squeeze  ·  MD-EV 02270",
            StampLine1: "ZERO TILT",
            StampLine2: "80/20 RESPECTED",
            StampLine3: "KEYBOARD SURVIVED",
            PaperTiltDeg: -0.45,
            StampAngleDeg: -11.2,
            CoffeeOffsetX: -14),
        new(
            ClinicSub: "EV MOJO & BLESSING CLINIC  ·  SLIP #0777-Z (FRESH INK)",
            Line1Prompt: "Certified by the Variance Board, the patient listed below is:",
            PatientFill: "Holder of Unshakable Long-Run Faith",
            CidCode: "Z03.3 (Luck)",
            RxNote: "Apply 2x Lucky Spin + Jinx Stamp (Alt+Z) before the next coin-flip of the session.",
            DoctorLabel: "Dr. Oscar Longrun  ·  MD-EV 80200",
            StampLine1: "JINX BLOCKED",
            StampLine2: "MOJO ACTIVATED",
            StampLine3: "CHARM CERTIFIED",
            PaperTiltDeg: -0.82,
            StampAngleDeg: -15.0,
            CoffeeOffsetX: 8),
        new(
            ClinicSub: "HIGH-VOLATILITY CARDIOLOGY  ·  REPORT #0215-C (SQUEEZE 3X)",
            Line1Prompt: "Following emergency showdown ECG monitoring, I confirm:",
            PatientFill: "Survivor of Sweat-Induced Showdown Tachycardia",
            CidCode: "R00.1 (Pulse)",
            RxNote: "Deep breath, hands off mouse for 30s, and remember: on the EV graph that pot is yours.",
            DoctorLabel: "Dr. Vera Equity  ·  MD-ICU 04401",
            StampLine1: "FAST DISCHARGE",
            StampLine2: "VITALS STABILIZED",
            StampLine3: "HEART STILL BEATING",
            PaperTiltDeg: -0.55,
            StampAngleDeg: -12.4,
            CoffeeOffsetX: -22),
        new(
            ClinicSub: "VARIANCE URGENT CARE  ·  TRIAGE #0990-A (CODE RUNNER)",
            Line1Prompt: "I attest, under solemn deck mathematics, that the patient:",
            PatientFill: "Eyewitness to an Improbable Runner-Runner",
            CidCode: "V01.0 (Run2x)",
            RxNote: "Do not open your graph today. Drink water and accept variance has a dark sense of humor.",
            DoctorLabel: "Dr. Ray Runner  ·  MD-ICU 00990",
            StampLine1: "EV SHIELDED",
            StampLine2: "VARIANCE CONTAINED",
            StampLine3: "NO REPLAYER TODAY",
            PaperTiltDeg: -0.74,
            StampAngleDeg: -14.2,
            CoffeeOffsetX: -6),
        new(
            ClinicSub: "EXTREME SERENITY WARD  ·  CLEARANCE #0108-Z (ZEN HELMET)",
            Line1Prompt: "I hereby certify, for inner grind peace, that the patient is:",
            PatientFill: "Certified Monk of 'Whatever, Next Hand'",
            CidCode: "F99.0 (Zen)",
            RxNote: "Cleared to keep grinding without looking back. Zen Helmet authorized on every 1-outer.",
            DoctorLabel: "Dr. Kyle Coinflip  ·  MD-ZEN 05050",
            StampLine1: "ZEN PATIENT",
            StampLine2: "MIND BULLETPROOF",
            StampLine3: "CLEARED TO GRIND",
            PaperTiltDeg: -0.40,
            StampAngleDeg: -10.6,
            CoffeeOffsetX: 12),
        new(
            ClinicSub: "SHOWDOWN FORENSIC UNIT  ·  BULLETIN #0044-P (1 IN 44 CARDS)",
            Line1Prompt: "Certified for official group-chat proof that the patient is:",
            PatientFill: "Official Variance Tax Payer (2.27% Bracket)",
            CidCode: "T44.1 (1/44)",
            RxNote: "Prescribed 1 brief vent in group chat and 1 strong coffee. Zero revenge calls allowed.",
            DoctorLabel: "Dr. Tanya Turn  ·  MD-ICU 04444",
            StampLine1: "SHIFT SAVED",
            StampLine2: "1-OUTER NEUTRALIZED",
            StampLine3: "NO REVENGE CALLS",
            PaperTiltDeg: -0.68,
            StampAngleDeg: -13.0,
            CoffeeOffsetX: -18),
        new(
            ClinicSub: "MOUSE & KEYBOARD ORTHOPEDICS  ·  SLIP #0300-M (IMPACT RISK)",
            Line1Prompt: "I confirm, preserving desk & monitor integrity, that patient:",
            PatientFill: "Hero Who Did Not Throw the Mouse Today",
            CidCode: "M77.7 (EV+)",
            RxNote: "Peripherals safely preserved! Keep Alt+A loaded and stay clear of impulsive re-clicks.",
            DoctorLabel: "Dr. Bruce Badbeat  ·  MD-ER 00199",
            StampLine1: "DOSE APPLIED",
            StampLine2: "GEAR PRESERVED",
            StampLine3: "MOUSE 100% INTACT",
            PaperTiltDeg: -0.52,
            StampAngleDeg: -11.8,
            CoffeeOffsetX: 4),
        new(
            ClinicSub: "QUANTUM RIVER PHYSICS  ·  CASE #0001-Q (SCHRÖDINGER)",
            Line1Prompt: "Declared under the Closed-Eyes Law that the patient is a:",
            PatientFill: "Practitioner of Schrödinger's River (Eyes Shut)",
            CidCode: "Q22.7 (Blind)",
            RxNote: "Until the overlay clears, the pot is still yours. Continuous Alt+A use until chips return.",
            DoctorLabel: "Dr. Helen Holdem  ·  MD-EV 01337",
            StampLine1: "ICU DISCHARGED",
            StampLine2: "QUANTUM LAW ACTIVE",
            StampLine3: "UNSEEN = UNHIT",
            PaperTiltDeg: -0.78,
            StampAngleDeg: -14.8,
            CoffeeOffsetX: -10),
        new(
            ClinicSub: "LATE-NIGHT GRIND SHIFT  ·  SLIP #0359-N (DEEP RUN)",
            Line1Prompt: "Stamped on the graveyard shift confirming that the patient:",
            PatientFill: "Deep-Run Warrior with Nerves of Steel",
            CidCode: "B00.7 (Jinx)",
            RxNote: "Hydrate immediately, drop your shoulders, and take 1 Whatever dose. The deck owes you one.",
            DoctorLabel: "Dr. E. V. Variance  ·  MD-ICU 00240",
            StampLine1: "CLEARED NOW",
            StampLine2: "NERVES OF STEEL",
            StampLine3: "THE DECK PAYS BACK",
            PaperTiltDeg: -0.60,
            StampAngleDeg: -12.9,
            CoffeeOffsetX: -4),
    ];

    public static int VariantCount => PtVariants.Length;

    // Non-repeating shuffled deck so repeat clicks always feel fresh without chaotic bloat.
    private static readonly object DeckLock = new();
    private static readonly List<int> RemainingDeck = [];
    private static int _lastPickedIndex = -1;
    private static bool _firstPickPending = true;

    private static int PickNextVariantIndex()
    {
        lock (DeckLock)
        {
            if (_firstPickPending)
            {
                _firstPickPending = false;
                RemainingDeck.Clear();
                for (int i = 1; i < PtVariants.Length; i++)
                {
                    RemainingDeck.Add(i);
                }
                ShuffleDeck(RemainingDeck);
                _lastPickedIndex = 0;
                return 0;
            }

            if (RemainingDeck.Count == 0)
            {
                for (int i = 0; i < PtVariants.Length; i++)
                {
                    RemainingDeck.Add(i);
                }
                ShuffleDeck(RemainingDeck);
                // Prevent immediate back-to-back repeat across deck boundaries
                if (RemainingDeck.Count > 1 && RemainingDeck[^1] == _lastPickedIndex)
                {
                    (RemainingDeck[0], RemainingDeck[^1]) = (RemainingDeck[^1], RemainingDeck[0]);
                }
            }

            int next = RemainingDeck[^1];
            RemainingDeck.RemoveAt(RemainingDeck.Count - 1);
            _lastPickedIndex = next;
            return next;
        }
    }

    private static void ShuffleDeck(List<int> deck)
    {
        for (int i = deck.Count - 1; i > 0; i--)
        {
            int j = Random.Shared.Next(i + 1);
            (deck[i], deck[j]) = (deck[j], deck[i]);
        }
    }

    public static BitmapSource RenderBitmap(DailyStats stats, AppLanguage language = AppLanguage.PtBr, int? variantIndex = null)
    {
        stats.EnsureCurrentDate();
        bool isEn = language == AppLanguage.En;
        AtestadoVariant[] pool = isEn ? EnVariants : PtVariants;
        int resolvedIndex = variantIndex.HasValue
            ? ((variantIndex.Value % pool.Length) + pool.Length) % pool.Length
            : PickNextVariantIndex();
        AtestadoVariant variant = pool[resolvedIndex];

        int doses = Math.Max(1, stats.DosesToday);
        int totalDoses = Math.Max(doses, stats.TotalDosesAllTime);
        int peakBpm = Math.Max(115, stats.PeakBpmToday);

        DrawingVisual visual = new();
        using (DrawingContext dc = visual.RenderOpen())
        {
            // 1. Subtle dark desk edge behind slightly tilted paper slip
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(24, 28, 35)), null, new Rect(0, 0, CardWidth, CardHeight));

            // Paper drop shadow
            dc.PushTransform(new RotateTransform(variant.PaperTiltDeg, CardWidth * 0.5, CardHeight * 0.5));
            Rect paperRect = new(34, 24, CardWidth - 68, CardHeight - 48);
            dc.DrawRoundedRectangle(
                new SolidColorBrush(Color.FromArgb(145, 0, 0, 0)),
                null,
                new Rect(paperRect.Left + 8, paperRect.Top + 10, paperRect.Width, paperRect.Height),
                4,
                4);

            // 2. Warm off-white prescription pad paper with subtle aging gradient
            LinearGradientBrush paperBrush = new(
                Color.FromRgb(250, 247, 236),
                Color.FromRgb(239, 233, 214),
                new Point(0, 0),
                new Point(1, 1));
            dc.DrawRoundedRectangle(
                paperBrush,
                new Pen(new SolidColorBrush(Color.FromRgb(196, 189, 168)), 1.5),
                paperRect,
                3,
                3);

            // Clip inner textures cleanly to paper sheet
            dc.PushClip(new RectangleGeometry(paperRect));

            // 3. Torn/perforated notepad top edge holes (ripped in a rush!)
            DrawPerforatedTopEdge(dc, paperRect);

            // 4. Subtle ruled notebook lines + faint paper crease folds & coffee-ring/smudge vibe
            DrawPaperTextureAndFolds(dc, paperRect, variant.CoffeeOffsetX);

            // 5. Faint ECG watermark in background (looks like official hospital letterhead)
            DrawWatermarkEcg(dc, paperRect);

            // 6. Official Hospital / ER Header (printed letterhead)
            double leftX = paperRect.Left + 46;
            double rightX = paperRect.Right - 46;

            // Red medical cross emblem
            DrawMedicalCross(dc, leftX + 22, paperRect.Top + 62, 34);

            string clinicTitle = isEn
                ? "ANTI-TILT EMERGENCY CLINIC · RIVER ICU"
                : "PRONTO-SOCORRO ANTI-TILT · UTI DO RIVER";

            DrawPrintedText(dc, clinicTitle, leftX + 56, paperRect.Top + 42, 24, FontWeights.Black, PrintDark);
            DrawPrintedText(dc, variant.ClinicSub, leftX + 56, paperRect.Top + 72, 12.5, FontWeights.SemiBold, PrintMuted);

            // Subtle printed anTILTote badge top-right
            DrawMiniBrandHeader(dc, rightX - 188, paperRect.Top + 43);

            // Double printed header separator line
            double headerLineY = paperRect.Top + 102;
            dc.DrawLine(new Pen(new SolidColorBrush(PrintDark), 2.2), new Point(leftX, headerLineY), new Point(rightX, headerLineY));
            dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(140, 32, 39, 51)), 0.9), new Point(leftX, headerLineY + 4), new Point(rightX, headerLineY + 4));

            // 7. Big Centered Title: "ATESTADO MÉDICO"
            string mainTitle = isEn ? "MEDICAL CLEARANCE CERTIFICATE" : "ATESTADO MÉDICO";
            FormattedText titleFt = CreateFormattedText(mainTitle, 26, FontWeights.Black, PrintDark, "Georgia");
            dc.DrawText(titleFt, new Point(paperRect.Left + ((paperRect.Width - titleFt.Width) * 0.5), headerLineY + 14));

            // Date & time scribbled in blue ink on top right below header
            string dateStr = DateTime.Now.ToString("dd/MM/yyyy   HH:mm", CultureInfo.InvariantCulture);
            DrawPrintedText(dc, isEn ? "Date/Time:" : "Data/Hora:", rightX - 245, headerLineY + 21, 13, FontWeights.Bold, PrintMuted);
            DrawHandText(dc, dateStr, rightX - 165, headerLineY + 15, 16.5, InkBlue, tiltDeg: -1.2);
            dc.DrawLine(
                new Pen(new SolidColorBrush(Color.FromArgb(110, 94, 106, 124)), 1.0) { DashStyle = DashStyles.Dot },
                new Point(rightX - 170, headerLineY + 38),
                new Point(rightX, headerLineY + 38));

            // 8. Form Body: Printed prompts + hastily scribbled blue BIC handwriting!
            double y = headerLineY + 62;

            DrawPrintedText(dc, variant.Line1Prompt, leftX, y, 15.5, FontWeights.SemiBold, PrintDark);

            // Dotted patient line with crooked handwritten patient name
            double patientLineY = y + 48;
            dc.DrawLine(
                new Pen(new SolidColorBrush(Color.FromArgb(140, 94, 106, 124)), 1.2) { DashStyle = DashStyles.Dot },
                new Point(leftX, patientLineY),
                new Point(rightX - 220, patientLineY));

            DrawHandText(dc, variant.PatientFill, leftX + 18, y + 18, 22, InkBlue, tiltDeg: -0.9);

            // CID code box on the right
            Rect cidBox = new(rightX - 204, y + 12, 204, 42);
            dc.DrawRectangle(
                new SolidColorBrush(Color.FromArgb(30, 32, 39, 51)),
                new Pen(new SolidColorBrush(PrintMuted), 1.2),
                cidBox);
            DrawPrintedText(dc, "CID-10:", cidBox.Left + 8, cidBox.Top + 12, 13, FontWeights.Bold, PrintDark);
            DrawHandText(dc, variant.CidCode, cidBox.Left + 62, cidBox.Top + 5, 17.5, InkBlueDark, tiltDeg: -2.0);

            // 9. Hand-checked Clinical Checklist Box (Doses, Peak BPM, Cravei vs Bad Beats)
            double listY = patientLineY + 18;
            DrawPrintedText(
                dc,
                isEn ? "Clinical Telemetry & Emergency Dosage Applied:" : "Telemetria de UTI & Dosagem Aplicada na Sessão:",
                leftX,
                listY,
                14.5,
                FontWeights.Bold,
                PrintDark);

            double checkY = listY + 28;
            string doseLine = isEn
                ? $"{doses} dose(s) of anTILTote taken today   (all-time total: {totalDoses})"
                : $"{doses} dose(s) de anTILTote hoje   (histórico total: {totalDoses})";
            DrawHandCheckItem(dc, leftX + 6, checkY, doseLine, tiltDeg: -0.5);

            string bpmStatus = peakBpm >= 175
                ? (isEn ? "CRITICAL ICU RED ZONE!" : "ZONA VERMELHA DE UTI!")
                : (isEn ? "vitals stable" : "sinais estáveis");
            string bpmLine = isEn
                ? $"Peak heart rate survived: {peakBpm} BPM — {bpmStatus}"
                : $"Pico cardíaco sobrevivido: {peakBpm} BPM — {bpmStatus}";
            DrawHandCheckItem(dc, leftX + 6, checkY + 37, bpmLine, tiltDeg: 0.4, highlightRed: peakBpm >= 175);

            string scoreLine = isEn
                ? $"Session chart:  {stats.WinsToday} Shipped  |  {stats.BadBeatsBlockedToday} 2.27% river(s) blocked"
                : $"Evolução clínica:  {stats.WinsToday} Cravada(s)  |  {stats.BadBeatsBlockedToday} river(s) de 2,27% bloqueado(s)";
            DrawHandCheckItem(dc, leftX + 6, checkY + 74, scoreLine, tiltDeg: -0.6);

            // 10. Quick Doctor Prescription Note (hasty margin note)
            double rxY = checkY + 120;
            DrawPrintedText(dc, isEn ? "Rx / Conduct:" : "Conduta / Obs:", leftX, rxY + 4, 15, FontWeights.ExtraBold, PrintDark);
            DrawHandText(dc, variant.RxNote, leftX + 124, rxY, 16.5, InkBlueDark, tiltDeg: -0.45, maxWidth: 660);
            dc.DrawLine(
                new Pen(new SolidColorBrush(Color.FromArgb(95, 94, 106, 124)), 1.0),
                new Point(leftX + 120, rxY + 29),
                new Point(rightX - 300, rxY + 29));
            dc.DrawLine(
                new Pen(new SolidColorBrush(Color.FromArgb(80, 94, 106, 124)), 1.0),
                new Point(leftX + 120, rxY + 58),
                new Point(rightX - 300, rxY + 58));

            // 11. Illegible Doctor Scribble Signature (classic comic squiggle!)
            double sigY = paperRect.Bottom - 78;
            DrawDoctorSignatureScribble(dc, leftX + 44, sigY - 12);
            dc.DrawLine(new Pen(new SolidColorBrush(PrintDark), 1.2), new Point(leftX + 20, sigY + 14), new Point(leftX + 380, sigY + 14));
            DrawPrintedText(
                dc,
                variant.DoctorLabel,
                leftX + 36,
                sigY + 19,
                13,
                FontWeights.Bold,
                PrintMuted);

            // 12. Crooked Heavy Rubber Stamp slapped onto right side
            DrawRubberMedicalStamp(
                dc,
                centerX: rightX - 155,
                centerY: paperRect.Bottom - 126,
                angleDeg: variant.StampAngleDeg,
                line1: variant.StampLine1,
                line2: variant.StampLine2,
                line3: variant.StampLine3);

            // 13. Small Printed Notepad Footer
            string footer = isEn
                ? "anTILTote v1.0 · Free Open-Source Anti-Tilt Toy for Windows · 100% Offline · Zero Network"
                : "anTILTote v1.0 · Antídoto Open-Source Grátis para Windows · 100% Offline · Zero Rede";
            FormattedText footFt = CreateFormattedText(footer, 12, FontWeights.SemiBold, PrintMuted, "Segoe UI");
            dc.DrawText(footFt, new Point(paperRect.Left + ((paperRect.Width - footFt.Width) * 0.5), paperRect.Bottom - 26));

            dc.Pop(); // clip
            dc.Pop(); // rotate
        }

        RenderTargetBitmap rtb = new(CardWidth, CardHeight, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);
        rtb.Freeze();
        return rtb;
    }

    public static byte[] RenderPngBytes(DailyStats stats, AppLanguage language = AppLanguage.PtBr, int? variantIndex = null)
    {
        BitmapSource bitmap = RenderBitmap(stats, language, variantIndex);
        PngBitmapEncoder encoder = new();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using MemoryStream ms = new();
        encoder.Save(ms);
        return ms.ToArray();
    }

    public static (BitmapSource Bitmap, string? SavedPath) RenderCopyAndSave(
        DailyStats stats,
        AppLanguage language,
        string outputDirectory,
        bool copyToClipboard = true,
        int? variantIndex = null)
    {
        BitmapSource bitmap = RenderBitmap(stats, language, variantIndex);

        if (copyToClipboard)
        {
            try
            {
                Clipboard.SetImage(bitmap);
            }
            catch
            {
                // Ignore busy clipboard
            }
        }

        string? savedPath = null;
        try
        {
            Directory.CreateDirectory(outputDirectory);
            string fileName = $"Atestado_anTILTote_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png";
            savedPath = Path.Combine(outputDirectory, fileName);

            PngBitmapEncoder encoder = new();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using FileStream fs = File.Create(savedPath);
            encoder.Save(fs);
        }
        catch
        {
            savedPath = null;
        }

        return (bitmap, savedPath);
    }

    private static void DrawPerforatedTopEdge(DrawingContext dc, Rect paper)
    {
        SolidColorBrush holeBrush = new(Color.FromRgb(28, 32, 40));
        Pen ringPen = new(new SolidColorBrush(Color.FromArgb(90, 140, 132, 114)), 1.0);
        for (double x = paper.Left + 26; x < paper.Right - 20; x += 34)
        {
            dc.DrawEllipse(holeBrush, ringPen, new Point(x, paper.Top + 12), 5.5, 5.5);
        }

        // Faint perforation tear dashes below spiral holes
        dc.DrawLine(
            new Pen(new SolidColorBrush(Color.FromArgb(75, 130, 122, 102)), 1.0) { DashStyle = DashStyles.Dash },
            new Point(paper.Left + 8, paper.Top + 26),
            new Point(paper.Right - 8, paper.Top + 26));
    }

    private static void DrawPaperTextureAndFolds(DrawingContext dc, Rect paper, double coffeeOffsetX = 0)
    {
        // Faint horizontal ruled notepad lines
        Pen rulePen = new(new SolidColorBrush(Color.FromArgb(30, 86, 132, 186)), 1.0);
        for (double y = paper.Top + 148; y < paper.Bottom - 36; y += 36)
        {
            dc.DrawLine(rulePen, new Point(paper.Left + 28, y), new Point(paper.Right - 28, y));
        }

        // Subtle vertical red margin line (authentic school/clinic pad feel)
        dc.DrawLine(
            new Pen(new SolidColorBrush(Color.FromArgb(34, 210, 68, 68)), 1.2),
            new Point(paper.Left + 34, paper.Top + 28),
            new Point(paper.Left + 34, paper.Bottom - 16));

        // Realistic paper fold crease across the middle (like stuffed into a pocket!)
        LinearGradientBrush foldShadow = new(
            Color.FromArgb(0, 80, 72, 54),
            Color.FromArgb(26, 80, 72, 54),
            new Point(0, 0),
            new Point(0, 1));
        dc.DrawRectangle(foldShadow, null, new Rect(paper.Left, paper.Top + (paper.Height * 0.49) - 10, paper.Width, 10));
        dc.DrawLine(
            new Pen(new SolidColorBrush(Color.FromArgb(55, 255, 255, 255)), 1.4),
            new Point(paper.Left, paper.Top + (paper.Height * 0.49)),
            new Point(paper.Right, paper.Top + (paper.Height * 0.49)));

        // Subtle diagonal corner crease bottom-left
        dc.DrawLine(
            new Pen(new SolidColorBrush(Color.FromArgb(24, 90, 82, 62)), 3.0),
            new Point(paper.Left + 4, paper.Bottom - 86),
            new Point(paper.Left + 92, paper.Bottom - 4));

        // Faint coffee cup ring smudge in far top-right margin (hasty shift detail!)
        dc.DrawEllipse(
            null,
            new Pen(new SolidColorBrush(Color.FromArgb(24, 146, 98, 52)), 4.5),
            new Point(paper.Right - 46 + coffeeOffsetX, paper.Top + 124),
            44,
            42);
    }

    private static void DrawWatermarkEcg(DrawingContext dc, Rect paper)
    {
        StreamGeometry geo = new();
        using (StreamGeometryContext ctx = geo.Open())
        {
            double yBase = paper.Top + (paper.Height * 0.56);
            int steps = 220;
            for (int i = 0; i <= steps; i++)
            {
                double frac = (double)i / steps;
                double x = paper.Left + 40 + ((paper.Width - 80) * frac);
                double ecg = UtiTelemetryEngine.SampleEcgWaveform(frac * 3.8, amplitudeScale: 1.0, isFlatline: false);
                double y = yBase - (ecg * 46.0);
                if (i == 0) ctx.BeginFigure(new Point(x, y), false, false);
                else ctx.LineTo(new Point(x, y), true, true);
            }
        }
        geo.Freeze();
        dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(24, 16, 130, 88)), 2.5), geo);
    }

    private static void DrawMedicalCross(DrawingContext dc, double cx, double cy, double size)
    {
        double arm = size * 0.34;
        double half = size * 0.5;
        SolidColorBrush red = new(StampRed);
        dc.DrawRoundedRectangle(red, null, new Rect(cx - (arm * 0.5), cy - half, arm, size), 3, 3);
        dc.DrawRoundedRectangle(red, null, new Rect(cx - half, cy - (arm * 0.5), size, arm), 3, 3);
    }

    private static void DrawMiniBrandHeader(DrawingContext dc, double x, double y)
    {
        FormattedText tAn = CreateFormattedText("an", 25, FontWeights.Black, PrintDark, "Segoe UI");
        FormattedText tTilt = CreateFormattedText("TILT", 25, FontWeights.Black, StampRed, "Segoe UI");
        FormattedText tOte = CreateFormattedText("ote", 25, FontWeights.Black, StampGreen, "Segoe UI");
        FormattedText tVer = CreateFormattedText(" v1.0", 13, FontWeights.Bold, PrintMuted, "Segoe UI");

        dc.DrawText(tAn, new Point(x, y));
        dc.DrawText(tTilt, new Point(x + tAn.Width, y));
        dc.DrawText(tOte, new Point(x + tAn.Width + tTilt.Width, y));
        dc.DrawText(tVer, new Point(x + tAn.Width + tTilt.Width + tOte.Width + 2, y + 10));
    }

    private static void DrawHandCheckItem(DrawingContext dc, double x, double y, string text, double tiltDeg, bool highlightRed = false)
    {
        // Printed empty checkbox
        Rect box = new(x, y + 5, 19, 19);
        dc.DrawRectangle(null, new Pen(new SolidColorBrush(PrintDark), 1.6), box);

        // Hastily hand-drawn blue ballpoint X/checkmark overflowing the box!
        Pen inkPen = new(new SolidColorBrush(highlightRed ? StampRed : InkBlue), 2.8)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        dc.DrawLine(inkPen, new Point(box.Left + 2, box.Top + 10), new Point(box.Left + 8, box.Bottom - 2));
        dc.DrawLine(inkPen, new Point(box.Left + 8, box.Bottom - 2), new Point(box.Right + 5, box.Top - 5));

        DrawHandText(dc, text, x + 32, y - 1, 19.5, highlightRed ? StampRed : InkBlue, tiltDeg);
    }

    private static void DrawDoctorSignatureScribble(DrawingContext dc, double startX, double startY)
    {
        // Classic wildly illegible rushed physician scribble in BIC blue ink!
        StreamGeometry sig = new();
        using (StreamGeometryContext ctx = sig.Open())
        {
            ctx.BeginFigure(new Point(startX, startY + 6), false, false);
            Point[] pts =
            [
                new(startX + 14, startY - 38),
                new(startX + 32, startY - 30),
                new(startX + 20, startY + 12),
                new(startX + 38, startY - 18),
                new(startX + 52, startY + 10),
                new(startX + 66, startY - 10),
                new(startX + 82, startY + 9),
                new(startX + 98, startY - 26),
                new(startX + 108, startY + 14),
                new(startX + 126, startY - 6),
                new(startX + 146, startY + 8),
                new(startX + 166, startY - 10),
                new(startX + 190, startY + 6),
                new(startX + 216, startY - 4),
                new(startX + 280, startY - 2)
            ];
            ctx.PolyBezierTo(pts, isStroked: true, isSmoothJoin: true);
        }
        sig.Freeze();

        Pen bicPen = new(new SolidColorBrush(Color.FromArgb(228, InkBlueDark.R, InkBlueDark.G, InkBlueDark.B)), 2.5)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        dc.DrawGeometry(null, bicPen, sig);

        // Quick underline flick under scribble
        dc.DrawLine(
            new Pen(new SolidColorBrush(Color.FromArgb(190, InkBlueDark.R, InkBlueDark.G, InkBlueDark.B)), 1.9) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round },
            new Point(startX + 12, startY + 11),
            new Point(startX + 245, startY + 5));
    }

    private static void DrawRubberMedicalStamp(DrawingContext dc, double centerX, double centerY, double angleDeg, string line1, string line2, string line3)
    {
        dc.PushTransform(new RotateTransform(angleDeg, centerX, centerY));

        Rect outer = new(centerX - 134, centerY - 46, 268, 92);
        Rect inner = new(centerX - 126, centerY - 38, 252, 76);

        // Semi-transparent ink impression like real rubber stamp ink on paper
        Color ink = StampRed;
        dc.DrawRoundedRectangle(
            new SolidColorBrush(Color.FromArgb(20, ink.R, ink.G, ink.B)),
            new Pen(new SolidColorBrush(Color.FromArgb(212, ink.R, ink.G, ink.B)), 3.8),
            outer,
            8,
            8);
        dc.DrawRoundedRectangle(
            null,
            new Pen(new SolidColorBrush(Color.FromArgb(170, ink.R, ink.G, ink.B)), 1.4) { DashStyle = DashStyles.Dash },
            inner,
            5,
            5);

        DrawCenteredText(dc, line1, new Rect(outer.Left, outer.Top + 10, outer.Width, 30), 23, FontWeights.Black, Color.FromArgb(220, ink.R, ink.G, ink.B), "Segoe UI");
        DrawCenteredText(dc, line2, new Rect(outer.Left, outer.Top + 42, outer.Width, 20), 13.5, FontWeights.ExtraBold, Color.FromArgb(215, ink.R, ink.G, ink.B), "Segoe UI");
        DrawCenteredText(dc, line3, new Rect(outer.Left, outer.Top + 63, outer.Width, 18), 11.5, FontWeights.Bold, Color.FromArgb(195, ink.R, ink.G, ink.B), "Segoe UI");

        dc.Pop();
    }

    private static void DrawPrintedText(DrawingContext dc, string text, double x, double y, double size, FontWeight weight, Color color)
    {
        FormattedText ft = CreateFormattedText(text, size, weight, color, "Segoe UI");
        dc.DrawText(ft, new Point(x, y));
    }

    private static void DrawHandText(DrawingContext dc, string text, double x, double y, double size, Color color, double tiltDeg, double? maxWidth = null)
    {
        // Segoe Print is installed natively on Windows 10/11 and looks genuinely handwritten!
        dc.PushTransform(new RotateTransform(tiltDeg, x, y));
        FormattedText ft = CreateFormattedText(text, size, FontWeights.Bold, color, "Segoe Print", italic: false);
        if (maxWidth.HasValue)
        {
            ft.MaxTextWidth = maxWidth.Value;
        }
        dc.DrawText(ft, new Point(x, y));
        dc.Pop();
    }

    private static void DrawCenteredText(DrawingContext dc, string text, Rect box, double size, FontWeight weight, Color color, string family)
    {
        FormattedText ft = CreateFormattedText(text, size, weight, color, family);
        double x = box.Left + ((box.Width - ft.Width) * 0.5);
        double y = box.Top + ((box.Height - ft.Height) * 0.5);
        dc.DrawText(ft, new Point(x, y));
    }

    private static FormattedText CreateFormattedText(string text, double size, FontWeight weight, Color color, string fontFamily, bool italic = false)
    {
        Typeface tf = new(
            new FontFamily(fontFamily),
            italic ? FontStyles.Italic : FontStyles.Normal,
            weight,
            FontStretches.Normal);

        return new FormattedText(
            text,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            tf,
            size,
            new SolidColorBrush(color),
            1.0);
    }
}
