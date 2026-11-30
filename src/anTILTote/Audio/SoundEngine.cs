using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using AnTiltOte.Models;

namespace AnTiltOte.Audio;

/// <summary>
/// Zero-temp-file, zero-idle-CPU polyphonic Win32 waveOut PCM sound engine.
/// Plays pre-synthesized 16-bit 44.1kHz PCM cues directly from memory with independent mute & volume.
/// </summary>
public sealed class SoundEngine : IDisposable
{
    private const uint WaveMapper = unchecked((uint)-1);
    private const uint CallbackEvent = 0x00050000;
    private const int MaxConcurrentVoices = 6;

    private readonly ConcurrentDictionary<SoundCue, short[]> _cache = new();
    private int _activeVoices;
    private bool _disposed;

    public bool IsMuted { get; set; }
    public double Volume { get; set; } = 0.72;
    public bool SilentMode { get; set; }

    public void Prewarm()
    {
        foreach (SoundCue cue in Enum.GetValues<SoundCue>())
        {
            _cache.GetOrAdd(cue, WavSynthesizer.SynthesizeSamples);
        }
    }

    public void PlayThemeEntrance(MaskTheme theme)
    {
        SoundCue cue = theme switch
        {
            MaskTheme.UtiSosRiver => SoundCue.UtiBeepCalm,
            MaskTheme.RezaForte => SoundCue.LuckySparkle,
            MaskTheme.CensuradoEv => SoundCue.CensuradoWhoosh,
            MaskTheme.ModoTantoFaz => SoundCue.TantoFazStamp,
            MaskTheme.CapaceteZen => SoundCue.ZenVisorClick,
            MaskTheme.ImagemGif => SoundCue.ZenVisorClick,
            _ => SoundCue.ZenVisorClick
        };
        Play(cue);
    }

    public void Play(SoundCue cue, double gainMultiplier = 1.0)
    {
        if (_disposed || SilentMode || IsMuted || Volume <= 0.005)
        {
            return;
        }

        if (Interlocked.Increment(ref _activeVoices) > MaxConcurrentVoices)
        {
            Interlocked.Decrement(ref _activeVoices);
            return;
        }

        short[] source = _cache.GetOrAdd(cue, WavSynthesizer.SynthesizeSamples);
        double effectiveGain = Math.Clamp(Volume * gainMultiplier, 0.0, 1.0);

        byte[] pcmBytes = new byte[source.Length * 2];
        for (int i = 0; i < source.Length; i++)
        {
            short scaled = (short)Math.Clamp(Math.Round(source[i] * effectiveGain), short.MinValue, short.MaxValue);
            pcmBytes[i * 2] = (byte)(scaled & 0xFF);
            pcmBytes[(i * 2) + 1] = (byte)((scaled >> 8) & 0xFF);
        }

        ThreadPool.QueueUserWorkItem(_ => PlayPcmBlocking(pcmBytes));
    }

    private void PlayPcmBlocking(byte[] pcmBytes)
    {
        IntPtr hWaveOut = IntPtr.Zero;
        GCHandle dataPin = default;
        GCHandle hdrPin = default;

        try
        {
            using AutoResetEvent doneEvent = new(false);
            WAVEFORMATEX format = new()
            {
                wFormatTag = 1,
                nChannels = (ushort)WavSynthesizer.Channels,
                nSamplesPerSec = (uint)WavSynthesizer.SampleRate,
                nAvgBytesPerSec = (uint)(WavSynthesizer.SampleRate * WavSynthesizer.Channels * (WavSynthesizer.BitsPerSample / 8)),
                nBlockAlign = (ushort)(WavSynthesizer.Channels * (WavSynthesizer.BitsPerSample / 8)),
                wBitsPerSample = (ushort)WavSynthesizer.BitsPerSample,
                cbSize = 0
            };

            IntPtr eventHandle = doneEvent.SafeWaitHandle.DangerousGetHandle();
            uint openRes = waveOutOpen(out hWaveOut, WaveMapper, ref format, eventHandle, IntPtr.Zero, CallbackEvent);
            if (openRes != 0 || hWaveOut == IntPtr.Zero)
            {
                return;
            }

            // Reset initial WOM_OPEN signal before queuing buffer
            doneEvent.Reset();

            dataPin = GCHandle.Alloc(pcmBytes, GCHandleType.Pinned);
            WAVEHDR header = new()
            {
                lpData = dataPin.AddrOfPinnedObject(),
                dwBufferLength = (uint)pcmBytes.Length,
                dwFlags = 0
            };

            hdrPin = GCHandle.Alloc(header, GCHandleType.Pinned);
            IntPtr hdrPtr = hdrPin.AddrOfPinnedObject();
            uint hdrSize = (uint)Marshal.SizeOf<WAVEHDR>();

            if (waveOutPrepareHeader(hWaveOut, hdrPtr, hdrSize) == 0)
            {
                if (waveOutWrite(hWaveOut, hdrPtr, hdrSize) == 0)
                {
                    int expectedMs = (int)((pcmBytes.Length / 2.0 / WavSynthesizer.SampleRate) * 1000.0) + 650;
                    doneEvent.WaitOne(Math.Clamp(expectedMs, 400, 4000));
                }
                waveOutUnprepareHeader(hWaveOut, hdrPtr, hdrSize);
            }
        }
        catch
        {
            // Never crash UI on missing/disconnected audio endpoint.
        }
        finally
        {
            if (hWaveOut != IntPtr.Zero)
            {
                try { waveOutReset(hWaveOut); } catch { }
                try { waveOutClose(hWaveOut); } catch { }
            }
            if (hdrPin.IsAllocated) hdrPin.Free();
            if (dataPin.IsAllocated) dataPin.Free();
            Interlocked.Decrement(ref _activeVoices);
        }
    }

    public void Dispose()
    {
        _disposed = true;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WAVEFORMATEX
    {
        public ushort wFormatTag;
        public ushort nChannels;
        public uint nSamplesPerSec;
        public uint nAvgBytesPerSec;
        public ushort nBlockAlign;
        public ushort wBitsPerSample;
        public ushort cbSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WAVEHDR
    {
        public IntPtr lpData;
        public uint dwBufferLength;
        public uint dwBytesRecorded;
        public IntPtr dwUser;
        public uint dwFlags;
        public uint dwLoops;
        public IntPtr lpNext;
        public IntPtr reserved;
    }

    [DllImport("winmm.dll")]
    private static extern uint waveOutOpen(
        out IntPtr phwo,
        uint uDeviceID,
        ref WAVEFORMATEX pwfx,
        IntPtr dwCallback,
        IntPtr dwInstance,
        uint fdwOpen);

    [DllImport("winmm.dll")]
    private static extern uint waveOutPrepareHeader(IntPtr hwo, IntPtr pwh, uint cbwh);

    [DllImport("winmm.dll")]
    private static extern uint waveOutWrite(IntPtr hwo, IntPtr pwh, uint cbwh);

    [DllImport("winmm.dll")]
    private static extern uint waveOutUnprepareHeader(IntPtr hwo, IntPtr pwh, uint cbwh);

    [DllImport("winmm.dll")]
    private static extern uint waveOutReset(IntPtr hwo);

    [DllImport("winmm.dll")]
    private static extern uint waveOutClose(IntPtr hwo);
}
