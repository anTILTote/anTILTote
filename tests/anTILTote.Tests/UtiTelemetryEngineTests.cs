using AnTiltOte.Engine;
using AnTiltOte.Models;
using Xunit;

namespace AnTiltOte.Tests;

public sealed class UtiTelemetryEngineTests
{
    [Fact]
    public void Evaluate_ProgressesThroughAllFiveClinicalPhasesWithExpectedBpm()
    {
        UtiSnapshot start = UtiTelemetryEngine.Evaluate(0.00, AppLanguage.PtBr);
        Assert.Equal(UtiPhase.Stable, start.Phase);
        Assert.Equal(82, start.Bpm);
        Assert.Equal(0.0, start.ShakeAmplitudePx);
        Assert.Contains("ESTÁVEIS", start.StatusText);

        UtiSnapshot lateStable = UtiTelemetryEngine.Evaluate(0.399, AppLanguage.PtBr);
        Assert.Equal(UtiPhase.Stable, lateStable.Phase);
        Assert.InRange(lateStable.Bpm, 113, 115);

        UtiSnapshot tachy = UtiTelemetryEngine.Evaluate(0.575, AppLanguage.PtBr);
        Assert.Equal(UtiPhase.Tachycardia, tachy.Phase);
        Assert.InRange(tachy.Bpm, 138, 148);
        Assert.Contains("TAQUICARDIA", tachy.StatusText);

        UtiSnapshot emergency = UtiTelemetryEngine.Evaluate(0.93, AppLanguage.PtBr);
        Assert.Equal(UtiPhase.Emergency, emergency.Phase);
        Assert.InRange(emergency.Bpm, 210, 215);
        Assert.Equal(1.5, emergency.ShakeAmplitudePx);
        Assert.Contains("2,27%", emergency.StatusText);

        UtiSnapshot flatline = UtiTelemetryEngine.Evaluate(0.955, AppLanguage.PtBr);
        Assert.Equal(UtiPhase.Flatline, flatline.Phase);
        Assert.True(flatline.IsFlatline);
        Assert.Equal(0, flatline.Bpm);

        UtiSnapshot defib = UtiTelemetryEngine.Evaluate(0.988, AppLanguage.PtBr);
        Assert.Equal(UtiPhase.Defibrillator, defib.Phase);
        Assert.True(defib.DefibFlashIntensity > 0.5);
        Assert.Contains("AFASTA", defib.StatusText);
    }

    [Fact]
    public void SampleEcgWaveform_HasDistinctRPeakAndFlatlineZero()
    {
        double rPeak = UtiTelemetryEngine.SampleEcgWaveform(0.305, amplitudeScale: 1.0, isFlatline: false);
        double baseline = UtiTelemetryEngine.SampleEcgWaveform(0.02, amplitudeScale: 1.0, isFlatline: false);
        double sTrough = UtiTelemetryEngine.SampleEcgWaveform(0.345, amplitudeScale: 1.0, isFlatline: false);
        double flat = UtiTelemetryEngine.SampleEcgWaveform(0.305, amplitudeScale: 1.0, isFlatline: true);

        Assert.True(rPeak > 0.85, $"Expected sharp R peak > 0.85, got {rPeak}");
        Assert.InRange(baseline, -0.05, 0.05);
        Assert.True(sTrough < -0.20, $"Expected negative S deflection, got {sTrough}");
        Assert.Equal(0.0, flat);

        // Verify entire cardiac cycle remains strictly bounded in [-1, 1]
        for (int i = 0; i <= 200; i++)
        {
            double sample = UtiTelemetryEngine.SampleEcgWaveform(i / 200.0, amplitudeScale: 1.3);
            Assert.InRange(sample, -1.0, 1.0);
        }
    }

    [Fact]
    public void ManualModeProgress_BuildsTensionWithoutAutoFlatlining()
    {
        for (double sec = 0; sec <= 25; sec += 0.5)
        {
            double p = UtiTelemetryEngine.ComputeManualModeProgress(sec);
            Assert.InRange(p, 0.0, UtiTelemetryEngine.EmergencyEnd - 0.01);
        }
    }
}
