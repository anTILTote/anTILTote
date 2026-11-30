using AnTiltOte.Models;

namespace AnTiltOte.Engine;

public enum UtiPhase
{
    Stable = 0,       // 0% -> 40%: 82 -> 115 BPM (Emerald)
    Tachycardia = 1,  // 40% -> 75%: 120 -> 165 BPM (Amber)
    Emergency = 2,    // 75% -> 94%: 175 -> 215 BPM (Red + 1.5px micro-tremor)
    Flatline = 3,     // 94% -> 97.5%: flatline ("piiiiiii")
    Defibrillator = 4 // 97.5% -> 100%: "⚡ AFASTA!" flash & shock
}

public readonly record struct UtiSnapshot(
    UtiPhase Phase,
    int Bpm,
    double Progress,
    double AmplitudeScale,
    double ShakeAmplitudePx,
    double DefibFlashIntensity,
    string StatusText,
    string AccentHex,
    bool IsFlatline);

/// <summary>
/// Pure, deterministic 60fps ICU / ECG telemetry engine for the flagship "UTI · SOS River" theme.
/// </summary>
public static class UtiTelemetryEngine
{
    public const double StableEnd = 0.40;
    public const double TachycardiaEnd = 0.75;
    public const double EmergencyEnd = 0.94;
    public const double FlatlineEnd = 0.975;

    /// <summary>
    /// Computes instantaneous BPM, medical phase, micro-tremor intensity, color accent, and status banner
    /// from normalized progress p in [0.0, 1.0].
    /// </summary>
    public static UtiSnapshot Evaluate(double progress, AppLanguage language = AppLanguage.PtBr)
    {
        double p = Math.Clamp(double.IsFinite(progress) ? progress : 0.0, 0.0, 1.0);
        bool isEn = language == AppLanguage.En;

        if (p < StableEnd)
        {
            double t = p / StableEnd;
            int bpm = (int)Math.Round(Lerp(82.0, 115.0, SmoothStep(t)));
            return new UtiSnapshot(
                UtiPhase.Stable,
                bpm,
                p,
                AmplitudeScale: 0.72 + (0.14 * t),
                ShakeAmplitudePx: 0.0,
                DefibFlashIntensity: 0.0,
                StatusText: isEn
                    ? "MONITORING EV · VITALS STABLE"
                    : "MONITORANDO EV · SINAIS ESTÁVEIS",
                AccentHex: "#10B981",
                IsFlatline: false);
        }

        if (p < TachycardiaEnd)
        {
            double t = (p - StableEnd) / (TachycardiaEnd - StableEnd);
            int bpm = (int)Math.Round(Lerp(120.0, 165.0, t));
            return new UtiSnapshot(
                UtiPhase.Tachycardia,
                bpm,
                p,
                AmplitudeScale: 0.92 + (0.20 * t),
                ShakeAmplitudePx: 0.0,
                DefibFlashIntensity: 0.0,
                StatusText: isEn
                    ? "⚠️ TURN TACHYCARDIA · HOLD THE MOUSE!"
                    : "⚠️ TAQUICARDIA DE TURN · SEGURA O MOUSE!",
                AccentHex: "#F59E0B",
                IsFlatline: false);
        }

        if (p < EmergencyEnd)
        {
            double t = (p - TachycardiaEnd) / (EmergencyEnd - TachycardiaEnd);
            int bpm = (int)Math.Round(Lerp(175.0, 215.0, t));
            return new UtiSnapshot(
                UtiPhase.Emergency,
                bpm,
                p,
                AmplitudeScale: 1.15 + (0.15 * t),
                ShakeAmplitudePx: 1.5,
                DefibFlashIntensity: 0.0,
                StatusText: isEn
                    ? "🚨 SOS RIVER · 2.27% (1-OUT) DETECTED!"
                    : "🚨 SOS RIVER · 2,27% (1 OUT) DETECTADO!",
                AccentHex: "#EF4444",
                IsFlatline: false);
        }

        if (p < FlatlineEnd)
        {
            return new UtiSnapshot(
                UtiPhase.Flatline,
                Bpm: 0,
                p,
                AmplitudeScale: 0.0,
                ShakeAmplitudePx: 0.0,
                DefibFlashIntensity: 0.0,
                StatusText: isEn
                    ? "── ASYSTOLE · CHARGING PADDLES ──"
                    : "── LINHA RETA · CARREGANDO PÁS ──",
                AccentHex: "#EF4444",
                IsFlatline: true);
        }

        double defibT = (p - FlatlineEnd) / (1.0 - FlatlineEnd);
        double flash = Math.Sin(Math.Clamp(defibT, 0.0, 1.0) * Math.PI);
        return new UtiSnapshot(
            UtiPhase.Defibrillator,
            Bpm: 0,
            p,
            AmplitudeScale: 1.35 * flash,
            ShakeAmplitudePx: 2.2 * flash,
            DefibFlashIntensity: flash,
            StatusText: isEn ? "⚡ CLEAR! REVEALING RIVER!" : "⚡ AFASTA! ABRINDO RIVER!",
            AccentHex: "#34D399",
            IsFlatline: false);
    }

    /// <summary>
    /// Evaluates a realistic synthetic P-QRS-T electrocardiogram sample in [-1.0, +1.0]
    /// given a cardiac cycle phase u in [0.0, 1.0).
    /// </summary>
    public static double SampleEcgWaveform(double cyclePhase, double amplitudeScale = 1.0, bool isFlatline = false)
    {
        if (isFlatline || amplitudeScale <= 0.001)
        {
            return 0.0;
        }

        double u = cyclePhase - Math.Floor(cyclePhase);

        // P wave (atrial depolarization): gentle positive bump around 0.14
        double pWave = 0.14 * Gaussian(u, 0.14, 0.028);
        // Q dip (sharp small negative deflection around 0.27)
        double qWave = -0.18 * Gaussian(u, 0.27, 0.011);
        // R spike (tall sharp ventricular peak around 0.305)
        double rWave = 0.98 * Gaussian(u, 0.305, 0.013);
        // S dip (sharp negative trough around 0.345)
        double sWave = -0.34 * Gaussian(u, 0.345, 0.014);
        // T wave (ventricular repolarization): rounded positive dome around 0.56
        double tWave = 0.28 * Gaussian(u, 0.56, 0.052);

        double raw = (pWave + qWave + rWave + sWave + tWave) * amplitudeScale;
        return Math.Clamp(raw, -1.0, 1.0);
    }

    /// <summary>
    /// Computes deterministic micro-tremor offset in DIPs for emergency / defibrillator states.
    /// </summary>
    public static (double OffsetX, double OffsetY) ComputeShakeOffset(double elapsedSeconds, double amplitudePx)
    {
        if (amplitudePx <= 0.001)
        {
            return (0.0, 0.0);
        }

        double ox = Math.Sin(elapsedSeconds * 78.0) * amplitudePx;
        double oy = Math.Cos(elapsedSeconds * 93.0) * amplitudePx;
        return (ox, oy);
    }

    /// <summary>
    /// Maps manual (infinite timer) elapsed time into an engaging tension curve
    /// that climbs from 82 to ~195 BPM without auto-flatlining until manual reveal.
    /// </summary>
    public static double ComputeManualModeProgress(double elapsedSeconds)
    {
        double t = Math.Max(0.0, elapsedSeconds);
        if (t <= 9.0)
        {
            // Smooth ramp up to 0.88 (high emergency tension)
            return (t / 9.0) * 0.88;
        }

        // Gentle dramatic oscillation between 0.78 and 0.91
        return 0.845 + (0.065 * Math.Sin((t - 9.0) * 1.4));
    }

    private static double Gaussian(double x, double mean, double sigma)
    {
        double z = (x - mean) / sigma;
        return Math.Exp(-0.5 * z * z);
    }

    private static double Lerp(double a, double b, double t) => a + ((b - a) * Math.Clamp(t, 0.0, 1.0));

    private static double SmoothStep(double t)
    {
        double x = Math.Clamp(t, 0.0, 1.0);
        return x * x * (3.0 - (2.0 * x));
    }
}
