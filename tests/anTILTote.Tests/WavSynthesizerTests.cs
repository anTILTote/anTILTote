using System.Text;
using AnTiltOte.Audio;
using Xunit;

namespace AnTiltOte.Tests;

public sealed class WavSynthesizerTests
{
    [Fact]
    public void AllSoundCues_ProduceValidNonSilent16Bit44100HzWavPcm()
    {
        SoundCue[] allCues = Enum.GetValues<SoundCue>();
        Assert.True(allCues.Length >= 13);

        foreach (SoundCue cue in allCues)
        {
            byte[] wav = WavSynthesizer.SynthesizeWavBytes(cue);
            Assert.True(wav.Length > 44 + 1000, $"Cue {cue} produced unexpectedly short WAV ({wav.Length} bytes)");

            // Verify standard RIFF / WAVE / fmt / data headers
            Assert.Equal("RIFF", Encoding.ASCII.GetString(wav, 0, 4));
            Assert.Equal("WAVE", Encoding.ASCII.GetString(wav, 8, 4));
            Assert.Equal("fmt ", Encoding.ASCII.GetString(wav, 12, 4));
            Assert.Equal("data", Encoding.ASCII.GetString(wav, 36, 4));

            short audioFormat = BitConverter.ToInt16(wav, 20);
            short channels = BitConverter.ToInt16(wav, 22);
            int sampleRate = BitConverter.ToInt32(wav, 24);
            short bitsPerSample = BitConverter.ToInt16(wav, 34);
            int dataBytes = BitConverter.ToInt32(wav, 40);

            Assert.Equal(1, audioFormat);
            Assert.Equal(1, channels);
            Assert.Equal(44100, sampleRate);
            Assert.Equal(16, bitsPerSample);
            Assert.Equal(wav.Length - 44, dataBytes);

            // Verify audio actually contains meaningful non-zero RMS signal without extreme distortion
            double sumSquares = 0;
            int sampleCount = dataBytes / 2;
            for (int i = 0; i < sampleCount; i++)
            {
                short sample = BitConverter.ToInt16(wav, 44 + (i * 2));
                double norm = sample / 32768.0;
                sumSquares += norm * norm;
            }
            double rms = Math.Sqrt(sumSquares / sampleCount);
            Assert.True(rms > 0.02, $"Cue {cue} RMS too low ({rms:F4})");
            Assert.True(rms < 0.85, $"Cue {cue} RMS clipping risk ({rms:F4})");
        }
    }
}
