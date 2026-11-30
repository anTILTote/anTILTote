using System.Text;

namespace AnTiltOte.Audio;

public enum SoundCue
{
    UtiBeepCalm,
    UtiBeepWarn,
    UtiBeepCritical,
    UtiSoftAlarm,
    UtiFlatline,
    UtiDefibZap,
    LuckySparkle,
    LuckyReelTick,
    LuckyReelLock,
    ZenVisorClick,
    TantoFazStamp,
    CensuradoWhoosh,
    RevealCurtainDing,
    ReactionWinFanfare,
    ReactionBadBeatWomp,
    ZicaStamp
}

/// <summary>
/// 100% procedural, zero-copyright 16-bit 44.1 kHz Mono PCM WAV synthesizer.
/// Generates clean, tactile medical monitor & arcade sound cues strictly from math.
/// </summary>
public static class WavSynthesizer
{
    public const int SampleRate = 44100;
    public const short Channels = 1;
    public const short BitsPerSample = 16;

    public static short[] SynthesizeSamples(SoundCue cue) => cue switch
    {
        SoundCue.UtiBeepCalm => GenerateMedicalBeep(freqHz: 880.0, durationSec: 0.068, gain: 0.42, harmonicMix: 0.08),
        SoundCue.UtiBeepWarn => GenerateMedicalBeep(freqHz: 1060.0, durationSec: 0.058, gain: 0.48, harmonicMix: 0.14),
        SoundCue.UtiBeepCritical => GenerateMedicalBeep(freqHz: 1290.0, durationSec: 0.050, gain: 0.56, harmonicMix: 0.22),
        SoundCue.UtiSoftAlarm => GenerateSoftIcuAlarm(),
        SoundCue.UtiFlatline => GenerateFlatlineTone(freqHz: 960.0, durationSec: 0.42, gain: 0.40),
        SoundCue.UtiDefibZap => GenerateDefibZap(),
        SoundCue.LuckySparkle => GenerateLuckySparkle(),
        SoundCue.LuckyReelTick => GenerateReelTick(),
        SoundCue.LuckyReelLock => GenerateReelLock(),
        SoundCue.ZenVisorClick => GenerateZenVisorClick(),
        SoundCue.TantoFazStamp => GenerateTantoFazStamp(),
        SoundCue.CensuradoWhoosh => GenerateTapeWhoosh(),
        SoundCue.RevealCurtainDing => GenerateRevealCurtainDing(),
        SoundCue.ReactionWinFanfare => GenerateWinFanfare(),
        SoundCue.ReactionBadBeatWomp => GenerateBadBeatWomp(),
        SoundCue.ZicaStamp => GenerateZicaStamp(),
        _ => GenerateMedicalBeep(880.0, 0.06, 0.4, 0.05)
    };

    /// <summary>
    /// Encodes a synthesized cue as a valid standard RIFF/WAVE PCM byte array.
    /// </summary>
    public static byte[] SynthesizeWavBytes(SoundCue cue)
    {
        short[] samples = SynthesizeSamples(cue);
        return EncodePcm16ToWav(samples, SampleRate);
    }

    public static byte[] EncodePcm16ToWav(short[] samples, int sampleRate = SampleRate)
    {
        int dataLength = samples.Length * 2;
        byte[] wav = new byte[44 + dataLength];

        using MemoryStream ms = new(wav);
        using BinaryWriter bw = new(ms, Encoding.ASCII, leaveOpen: true);

        bw.Write(Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(36 + dataLength);
        bw.Write(Encoding.ASCII.GetBytes("WAVE"));
        bw.Write(Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16); // PCM chunk size
        bw.Write((short)1); // AudioFormat = PCM
        bw.Write(Channels);
        bw.Write(sampleRate);
        bw.Write(sampleRate * Channels * (BitsPerSample / 8));
        bw.Write((short)(Channels * (BitsPerSample / 8)));
        bw.Write(BitsPerSample);
        bw.Write(Encoding.ASCII.GetBytes("data"));
        bw.Write(dataLength);

        for (int i = 0; i < samples.Length; i++)
        {
            bw.Write(samples[i]);
        }

        return wav;
    }

    private static short[] GenerateMedicalBeep(double freqHz, double durationSec, double gain, double harmonicMix)
    {
        int count = (int)(SampleRate * durationSec);
        short[] buf = new short[count];
        double attack = 0.005;
        double release = 0.014;

        for (int i = 0; i < count; i++)
        {
            double t = (double)i / SampleRate;
            double env = SmoothAdsr(t, durationSec, attack, release);
            double wave = Math.Sin(2.0 * Math.PI * freqHz * t)
                        + (harmonicMix * Math.Sin(2.0 * Math.PI * (freqHz * 2.0) * t));
            buf[i] = ToPcm16(wave * env * gain);
        }
        return buf;
    }

    private static short[] GenerateSoftIcuAlarm()
    {
        double durationSec = 0.28;
        int count = (int)(SampleRate * durationSec);
        short[] buf = new short[count];

        for (int i = 0; i < count; i++)
        {
            double t = (double)i / SampleRate;
            double sample = 0.0;
            // Gentle double-chime telemetry alert (784 Hz then 1046.5 Hz)
            if (t < 0.11)
            {
                double env = SmoothAdsr(t, 0.11, 0.008, 0.025);
                sample = (Math.Sin(2.0 * Math.PI * 784.0 * t) + 0.12 * Math.Sin(2.0 * Math.PI * 1568.0 * t)) * env * 0.34;
            }
            else if (t >= 0.14 && t < 0.27)
            {
                double lt = t - 0.14;
                double env = SmoothAdsr(lt, 0.13, 0.008, 0.030);
                sample = (Math.Sin(2.0 * Math.PI * 1046.5 * lt) + 0.12 * Math.Sin(2.0 * Math.PI * 2093.0 * lt)) * env * 0.36;
            }
            buf[i] = ToPcm16(sample);
        }
        return buf;
    }

    private static short[] GenerateFlatlineTone(double freqHz, double durationSec, double gain)
    {
        int count = (int)(SampleRate * durationSec);
        short[] buf = new short[count];

        for (int i = 0; i < count; i++)
        {
            double t = (double)i / SampleRate;
            double env = SmoothAdsr(t, durationSec, 0.012, 0.035);
            double wave = Math.Sin(2.0 * Math.PI * freqHz * t)
                        + 0.05 * Math.Sin(2.0 * Math.PI * (freqHz * 3.0) * t);
            buf[i] = ToPcm16(wave * env * gain);
        }
        return buf;
    }

    private static short[] GenerateDefibZap()
    {
        double durationSec = 0.30;
        int count = (int)(SampleRate * durationSec);
        short[] buf = new short[count];
        Random rng = new(4242);
        double phase = 0.0;

        for (int i = 0; i < count; i++)
        {
            double t = (double)i / SampleRate;
            double sample = 0.0;

            if (t < 0.13)
            {
                // Rising capacitor charge whine (450 -> 2100 Hz)
                double p = t / 0.13;
                double freq = 450.0 + (1650.0 * p * p);
                phase += (2.0 * Math.PI * freq) / SampleRate;
                double env = SmoothAdsr(t, 0.13, 0.01, 0.01);
                sample = Math.Sin(phase) * env * 0.28;
            }
            else
            {
                // Crisp defibrillator discharge thump + electric spark crackle
                double lt = t - 0.13;
                double thumpFreq = 190.0 * Math.Exp(-lt * 16.0) + 55.0;
                double thump = Math.Sin(2.0 * Math.PI * thumpFreq * lt) * Math.Exp(-lt * 18.0) * 0.65;
                double spark = ((rng.NextDouble() * 2.0) - 1.0) * Math.Exp(-lt * 28.0) * 0.42;
                double ping = Math.Sin(2.0 * Math.PI * 1560.0 * lt) * Math.Exp(-lt * 14.0) * 0.20;
                sample = thump + spark + ping;
            }

            buf[i] = ToPcm16(sample);
        }
        return buf;
    }

    private static short[] GenerateLuckySparkle()
    {
        double durationSec = 0.40;
        int count = (int)(SampleRate * durationSec);
        short[] buf = new short[count];
        double[] notes = [587.33, 739.99, 880.00, 1174.66, 1479.98]; // D major 9 sparkle
        double step = 0.052;

        for (int i = 0; i < count; i++)
        {
            double t = (double)i / SampleRate;
            double sum = 0.0;
            for (int n = 0; n < notes.Length; n++)
            {
                double start = n * step;
                if (t >= start)
                {
                    double lt = t - start;
                    double env = Math.Min(1.0, lt / 0.006) * Math.Exp(-lt * 11.5);
                    sum += (Math.Sin(2.0 * Math.PI * notes[n] * lt)
                          + 0.25 * Math.Sin(2.0 * Math.PI * (notes[n] * 2.0) * lt)) * env * 0.22;
                }
            }
            buf[i] = ToPcm16(sum);
        }
        return buf;
    }

    private static short[] GenerateReelTick()
    {
        double durationSec = 0.032;
        int count = (int)(SampleRate * durationSec);
        short[] buf = new short[count];
        for (int i = 0; i < count; i++)
        {
            double t = (double)i / SampleRate;
            double env = Math.Min(1.0, t / 0.002) * Math.Exp(-t * 115.0);
            double wave = (0.7 * Math.Sin(2.0 * Math.PI * 1420.0 * t))
                        + (0.3 * Math.Sin(2.0 * Math.PI * 2650.0 * t));
            buf[i] = ToPcm16(wave * env * 0.34);
        }
        return buf;
    }

    private static short[] GenerateReelLock()
    {
        double durationSec = 0.14;
        int count = (int)(SampleRate * durationSec);
        short[] buf = new short[count];
        for (int i = 0; i < count; i++)
        {
            double t = (double)i / SampleRate;
            double env = Math.Min(1.0, t / 0.004) * Math.Exp(-t * 22.0);
            double chime = (0.65 * Math.Sin(2.0 * Math.PI * 1174.66 * t))
                         + (0.35 * Math.Sin(2.0 * Math.PI * 1760.0 * t));
            buf[i] = ToPcm16(chime * env * 0.44);
        }
        return buf;
    }

    private static short[] GenerateZenVisorClick()
    {
        double durationSec = 0.19;
        int count = (int)(SampleRate * durationSec);
        short[] buf = new short[count];

        for (int i = 0; i < count; i++)
        {
            double t = (double)i / SampleRate;
            // Clean futuristic visor lock click + resonant glass harmonic
            double clickFreq = 320.0 + (480.0 * Math.Exp(-t * 40.0));
            double click = Math.Sin(2.0 * Math.PI * clickFreq * t) * Math.Exp(-t * 36.0) * 0.45;
            double chime = Math.Sin(2.0 * Math.PI * 1318.5 * t) * Math.Exp(-t * 16.0) * 0.22;
            buf[i] = ToPcm16(click + chime);
        }
        return buf;
    }

    private static short[] GenerateTantoFazStamp()
    {
        double durationSec = 0.27;
        int count = (int)(SampleRate * durationSec);
        short[] buf = new short[count];
        Random rng = new(9001);

        for (int i = 0; i < count; i++)
        {
            double t = (double)i / SampleRate;
            // Rubber stamp thud (0..0.09s) + playful mini comical horn blip (0.08..0.26s)
            double thud = Math.Sin(2.0 * Math.PI * (120.0 * Math.Exp(-t * 20.0) + 48.0) * t)
                        * Math.Exp(-t * 28.0) * 0.55;
            double slap = ((rng.NextDouble() * 2.0) - 1.0) * Math.Exp(-t * 65.0) * 0.25;
            double horn = 0.0;
            if (t >= 0.075)
            {
                double lt = t - 0.075;
                double f = 415.0 + (35.0 * Math.Sin(lt * 28.0));
                double env = SmoothAdsr(lt, 0.19, 0.012, 0.055);
                horn = (0.6 * Math.Sin(2.0 * Math.PI * f * lt)
                      + 0.28 * Math.Sin(2.0 * Math.PI * (f * 2.0) * lt)
                      + 0.12 * Math.Sin(2.0 * Math.PI * (f * 3.0) * lt)) * env * 0.30;
            }
            buf[i] = ToPcm16(thud + slap + horn);
        }
        return buf;
    }

    private static short[] GenerateTapeWhoosh()
    {
        double durationSec = 0.25;
        int count = (int)(SampleRate * durationSec);
        short[] buf = new short[count];
        Random rng = new(7711);
        double lp = 0.0;
        double hpPrev = 0.0;

        for (int i = 0; i < count; i++)
        {
            double t = (double)i / SampleRate;
            double p = t / durationSec;
            double env = Math.Sin(p * Math.PI);
            double white = (rng.NextDouble() * 2.0) - 1.0;

            // Sweep filter cutoff to create crisp caution-tape whoosh
            double alpha = 0.06 + (0.34 * Math.Sin(p * Math.PI));
            lp += alpha * (white - lp);
            double band = lp - (0.72 * hpPrev);
            hpPrev = lp;

            double tonal = Math.Sin(2.0 * Math.PI * (220.0 + 360.0 * p) * t) * 0.12;
            buf[i] = ToPcm16(((band * 0.72) + tonal) * env * 0.65);
        }
        return buf;
    }

    private static short[] GenerateRevealCurtainDing()
    {
        double durationSec = 0.34;
        int count = (int)(SampleRate * durationSec);
        short[] buf = new short[count];
        Random rng = new(3141);
        double lp = 0.0;

        for (int i = 0; i < count; i++)
        {
            double t = (double)i / SampleRate;
            double white = (rng.NextDouble() * 2.0) - 1.0;
            lp += 0.14 * (white - lp);
            double swipe = t < 0.14 ? lp * Math.Sin((t / 0.14) * Math.PI) * 0.26 : 0.0;

            double ding = 0.0;
            if (t >= 0.06)
            {
                double lt = t - 0.06;
                double env = Math.Min(1.0, lt / 0.005) * Math.Exp(-lt * 10.0);
                ding = (Math.Sin(2.0 * Math.PI * 1046.5 * lt)
                      + 0.35 * Math.Sin(2.0 * Math.PI * 1567.98 * lt)) * env * 0.38;
            }
            buf[i] = ToPcm16(swipe + ding);
        }
        return buf;
    }

    private static short[] GenerateWinFanfare()
    {
        double durationSec = 0.56;
        int count = (int)(SampleRate * durationSec);
        short[] buf = new short[count];
        // Bright triumphant C5 - E5 - G5 - C6 micro-fanfare
        (double Start, double Dur, double Freq)[] notes =
        [
            (0.00, 0.14, 523.25),
            (0.09, 0.14, 659.25),
            (0.18, 0.16, 783.99),
            (0.28, 0.28, 1046.50)
        ];

        for (int i = 0; i < count; i++)
        {
            double t = (double)i / SampleRate;
            double sum = 0.0;
            foreach ((double start, double dur, double freq) in notes)
            {
                if (t >= start && t < start + dur)
                {
                    double lt = t - start;
                    double env = SmoothAdsr(lt, dur, 0.008, Math.Min(0.12, dur * 0.55));
                    double tone = (0.68 * Math.Sin(2.0 * Math.PI * freq * lt))
                                + (0.22 * Math.Sin(2.0 * Math.PI * freq * 2.0 * lt))
                                + (0.10 * Math.Sin(2.0 * Math.PI * freq * 3.0 * lt));
                    sum += tone * env * 0.34;
                }
            }
            buf[i] = ToPcm16(sum);
        }
        return buf;
    }

    private static short[] GenerateBadBeatWomp()
    {
        double durationSec = 0.78;
        int count = (int)(SampleRate * durationSec);
        short[] buf = new short[count];
        // Comedic descending muted trombone: Bb3 -> A3 -> Ab3 -> G3 with gentle bend & vibrato
        (double Start, double Dur, double FreqStart, double FreqEnd)[] notes =
        [
            (0.00, 0.17, 233.08, 228.0),
            (0.18, 0.17, 220.00, 215.0),
            (0.36, 0.17, 207.65, 202.0),
            (0.54, 0.24, 196.00, 178.0)
        ];

        double phase = 0.0;
        for (int i = 0; i < count; i++)
        {
            double t = (double)i / SampleRate;
            double sample = 0.0;
            foreach ((double start, double dur, double f0, double f1) in notes)
            {
                if (t >= start && t < start + dur)
                {
                    double lt = t - start;
                    double p = lt / dur;
                    double freq = f0 + ((f1 - f0) * p) + (3.2 * Math.Sin(2.0 * Math.PI * 5.8 * lt));
                    phase += (2.0 * Math.PI * freq) / SampleRate;
                    double env = SmoothAdsr(lt, dur, 0.015, 0.045);
                    double brass = (0.58 * Math.Sin(phase))
                                 + (0.28 * Math.Sin(2.0 * phase))
                                 + (0.14 * Math.Sin(3.0 * phase));
                    sample = brass * env * 0.44;
                    break;
                }
            }
            buf[i] = ToPcm16(sample);
        }
        return buf;
    }

    private static short[] GenerateZicaStamp()
    {
        // Punchy rubber-stamp THWACK + playful mystical anti-out chime shimmer!
        double durationSec = 0.28;
        int count = (int)(SampleRate * durationSec);
        short[] buf = new short[count];
        Random rng = new(2270);

        for (int i = 0; i < count; i++)
        {
            double t = (double)i / SampleRate;
            double thud = Math.Sin(2.0 * Math.PI * (145.0 * Math.Exp(-t * 24.0) + 52.0) * t)
                        * Math.Exp(-t * 32.0) * 0.62;
            double slap = ((rng.NextDouble() * 2.0) - 1.0) * Math.Exp(-t * 75.0) * 0.30;
            double chime = 0.0;
            if (t >= 0.03)
            {
                double lt = t - 0.03;
                double env = Math.Min(1.0, lt / 0.005) * Math.Exp(-lt * 13.0);
                chime = (0.55 * Math.Sin(2.0 * Math.PI * 987.77 * lt)
                       + 0.35 * Math.Sin(2.0 * Math.PI * 1479.98 * lt)) * env * 0.32;
            }
            buf[i] = ToPcm16(thud + slap + chime);
        }
        return buf;
    }

    private static double SmoothAdsr(double t, double totalDur, double attack, double release)
    {
        if (t < 0 || t > totalDur) return 0.0;
        double a = attack > 0 ? Math.Min(1.0, t / attack) : 1.0;
        double r = release > 0 ? Math.Min(1.0, (totalDur - t) / release) : 1.0;
        return Math.Clamp(Math.Min(a, r), 0.0, 1.0);
    }

    private static short ToPcm16(double value)
    {
        double clamped = Math.Clamp(value, -0.98, 0.98);
        return (short)Math.Round(clamped * short.MaxValue);
    }
}
