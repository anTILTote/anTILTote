using AnTiltOte.Engine;
using AnTiltOte.Models;
using Xunit;

namespace AnTiltOte.Tests;

public sealed class SqueezeAnimationEngineTests
{
    [Fact]
    public void Entrance_CompletesElasticSpringAt180Ms()
    {
        (double s0, double o0) = SqueezeAnimationEngine.EvaluateEntrance(0.0);
        (double sMid, double oMid) = SqueezeAnimationEngine.EvaluateEntrance(0.11);
        (double sEnd, double oEnd) = SqueezeAnimationEngine.EvaluateEntrance(0.18);

        Assert.InRange(s0, 0.85, 0.87);
        Assert.Equal(0.0, o0);
        Assert.True(sMid > 0.95);
        Assert.True(oMid > 0.8);
        Assert.Equal(1.0, sEnd);
        Assert.Equal(1.0, oEnd);
    }

    [Fact]
    public void SqueezeThreeStage_HitsExactFlopPauseTurnTremorAndRiverReveal()
    {
        // Stage 1: Flop pause holds strictly at 60%
        ExitAnimationFrame flopPause = SqueezeAnimationEngine.EvaluateExit(
            ExitAnimationMode.SqueezeThreeStage,
            SqueezeAnimationEngine.FlopRevealEnd + 0.25);
        Assert.Equal(SqueezeStage.FlopPause, flopPause.Stage);
        Assert.Equal(0.60, flopPause.RevealedFraction, precision: 4);
        Assert.Equal(0.0, flopPause.ShakeAmplitudePx);
        Assert.False(flopPause.IsCompleted);

        // Stage 2: River tremor holds at 80% with 1.5px micro-tremor for 0.75s
        ExitAnimationFrame tremor = SqueezeAnimationEngine.EvaluateExit(
            ExitAnimationMode.SqueezeThreeStage,
            SqueezeAnimationEngine.TurnRevealEnd + 0.35);
        Assert.Equal(SqueezeStage.RiverTremor, tremor.Stage);
        Assert.Equal(0.80, tremor.RevealedFraction, precision: 4);
        Assert.Equal(1.5, tremor.ShakeAmplitudePx);
        Assert.False(tremor.IsCompleted);

        // Stage 3: River completion at total duration
        ExitAnimationFrame done = SqueezeAnimationEngine.EvaluateExit(
            ExitAnimationMode.SqueezeThreeStage,
            SqueezeAnimationEngine.SqueezeTotalDuration + 0.01);
        Assert.Equal(SqueezeStage.Completed, done.Stage);
        Assert.Equal(1.0, done.RevealedFraction);
        Assert.True(done.IsCompleted);
    }

    [Fact]
    public void SmoothFadeAndCurtain_CompleteCleanly()
    {
        ExitAnimationFrame fadeHalf = SqueezeAnimationEngine.EvaluateExit(ExitAnimationMode.SmoothFade, 0.17);
        Assert.InRange(fadeHalf.OpacityMultiplier, 0.05, 0.95);
        Assert.False(fadeHalf.IsCompleted);

        ExitAnimationFrame fadeEnd = SqueezeAnimationEngine.EvaluateExit(ExitAnimationMode.SmoothFade, 0.50);
        Assert.True(fadeEnd.IsCompleted);

        ExitAnimationFrame curtainHalf = SqueezeAnimationEngine.EvaluateExit(ExitAnimationMode.Curtain, 0.22);
        Assert.InRange(curtainHalf.RevealedFraction, 0.40, 0.60);
        Assert.False(curtainHalf.IsCompleted);

        ExitAnimationFrame curtainEnd = SqueezeAnimationEngine.EvaluateExit(ExitAnimationMode.Curtain, 0.60);
        Assert.True(curtainEnd.IsCompleted);
    }
}
