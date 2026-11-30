using AnTiltOte.Models;

namespace AnTiltOte.Engine;

public enum SqueezeStage
{
    Hidden = 0,
    FlopReveal = 1,   // 0% -> 60% revealed
    FlopPause = 2,    // 0.55s suspense pause at 60%
    TurnReveal = 3,   // 60% -> 80% revealed
    RiverTremor = 4,  // 0.75s dramatic 1.5px micro-tremor at 80%
    RiverSnap = 5,    // 80% -> 100% revealed
    Completed = 6
}

public readonly record struct ExitAnimationFrame(
    double RevealedFraction,
    double OpacityMultiplier,
    double ShakeAmplitudePx,
    SqueezeStage Stage,
    bool IsCompleted);

/// <summary>
/// Pure 60fps entrance & exit choreography engine:
/// - Elastic spring entrance (180ms)
/// - Signature 3-Stage Squeeze (60% Flop -> 0.55s pause -> 80% Turn -> 0.75s 1.5px tremor -> 100% River)
/// - Smooth Fade & Curtain reveal
/// </summary>
public static class SqueezeAnimationEngine
{
    public const double EntranceDurationSeconds = 0.18;

    // 3-Stage Squeeze timestamps (seconds from exit start)
    public const double FlopRevealEnd = 0.24;
    public const double FlopPauseEnd = FlopRevealEnd + 0.55;      // 0.79s
    public const double TurnRevealEnd = FlopPauseEnd + 0.20;      // 0.99s
    public const double RiverTremorEnd = TurnRevealEnd + 0.75;    // 1.74s
    public const double SqueezeTotalDuration = RiverTremorEnd + 0.22; // 1.96s

    public const double SmoothFadeDuration = 0.34;
    public const double CurtainDuration = 0.44;

    /// <summary>
    /// Elastic spring entrance scale & opacity over 180ms.
    /// </summary>
    public static (double Scale, double Opacity) EvaluateEntrance(double elapsedSeconds)
    {
        double t = Math.Clamp(elapsedSeconds / EntranceDurationSeconds, 0.0, 1.0);
        if (t >= 1.0)
        {
            return (1.0, 1.0);
        }

        // Back-ease overshoot for snappy tactile "pill pop" feel
        const double c1 = 1.70158;
        const double c3 = c1 + 1.0;
        double u = t - 1.0;
        double backOut = 1.0 + (c3 * u * u * u) + (c1 * u * u);

        double scale = 0.86 + (0.14 * backOut);
        double opacity = Math.Clamp(t * 1.45, 0.0, 1.0);
        return (scale, opacity);
    }

    public static double GetTotalExitDuration(ExitAnimationMode mode) =>
        mode switch
        {
            ExitAnimationMode.SqueezeThreeStage => SqueezeTotalDuration,
            ExitAnimationMode.SmoothFade => SmoothFadeDuration,
            ExitAnimationMode.Curtain => CurtainDuration,
            _ => SmoothFadeDuration
        };

    public static ExitAnimationFrame EvaluateExit(ExitAnimationMode mode, double elapsedSeconds)
    {
        double t = Math.Max(0.0, elapsedSeconds);
        return mode switch
        {
            ExitAnimationMode.SmoothFade => EvaluateSmoothFade(t),
            ExitAnimationMode.Curtain => EvaluateCurtain(t),
            _ => EvaluateSqueezeThreeStage(t)
        };
    }

    private static ExitAnimationFrame EvaluateSmoothFade(double t)
    {
        double p = Math.Clamp(t / SmoothFadeDuration, 0.0, 1.0);
        double eased = 1.0 - Math.Pow(1.0 - p, 3.0);
        bool done = p >= 1.0;
        return new ExitAnimationFrame(
            RevealedFraction: done ? 1.0 : 0.0,
            OpacityMultiplier: 1.0 - eased,
            ShakeAmplitudePx: 0.0,
            Stage: done ? SqueezeStage.Completed : SqueezeStage.RiverSnap,
            IsCompleted: done);
    }

    private static ExitAnimationFrame EvaluateCurtain(double t)
    {
        double p = Math.Clamp(t / CurtainDuration, 0.0, 1.0);
        double eased = p < 0.5 ? 4.0 * p * p * p : 1.0 - (Math.Pow(-2.0 * p + 2.0, 3.0) * 0.5);
        bool done = p >= 1.0;
        return new ExitAnimationFrame(
            RevealedFraction: eased,
            OpacityMultiplier: 1.0 - (0.15 * eased),
            ShakeAmplitudePx: 0.0,
            Stage: done ? SqueezeStage.Completed : SqueezeStage.RiverSnap,
            IsCompleted: done);
    }

    private static ExitAnimationFrame EvaluateSqueezeThreeStage(double t)
    {
        if (t < FlopRevealEnd)
        {
            double p = EaseOutCubic(t / FlopRevealEnd);
            return new ExitAnimationFrame(0.60 * p, 1.0, 0.0, SqueezeStage.FlopReveal, false);
        }

        if (t < FlopPauseEnd)
        {
            return new ExitAnimationFrame(0.60, 1.0, 0.0, SqueezeStage.FlopPause, false);
        }

        if (t < TurnRevealEnd)
        {
            double p = EaseOutCubic((t - FlopPauseEnd) / (TurnRevealEnd - FlopPauseEnd));
            return new ExitAnimationFrame(0.60 + (0.20 * p), 1.0, 0.0, SqueezeStage.TurnReveal, false);
        }

        if (t < RiverTremorEnd)
        {
            return new ExitAnimationFrame(0.80, 1.0, 1.5, SqueezeStage.RiverTremor, false);
        }

        if (t < SqueezeTotalDuration)
        {
            double p = EaseOutCubic((t - RiverTremorEnd) / (SqueezeTotalDuration - RiverTremorEnd));
            return new ExitAnimationFrame(
                RevealedFraction: 0.80 + (0.20 * p),
                OpacityMultiplier: 1.0 - (0.85 * p),
                ShakeAmplitudePx: 0.0,
                Stage: SqueezeStage.RiverSnap,
                IsCompleted: false);
        }

        return new ExitAnimationFrame(1.0, 0.0, 0.0, SqueezeStage.Completed, true);
    }

    private static double EaseOutCubic(double x)
    {
        double c = Math.Clamp(x, 0.0, 1.0);
        return 1.0 - Math.Pow(1.0 - c, 3.0);
    }
}
