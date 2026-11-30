using AnTiltOte.Audio;
using AnTiltOte.Engine;
using AnTiltOte.Models;
using AnTiltOte.Rendering;

namespace AnTiltOte.Services;

/// <summary>
/// Headless end-to-end self-test runner invoked via `anTILTote.exe --self-test`.
/// Validates configuration, proportional layout math, UTI telemetry curve,
/// all 13 procedural WAV SFX cues, and renders a real 1200x630 Atestado PNG card.
/// </summary>
public static class SelfTestRunner
{
    public static int Run(string[] args)
    {
        string? customOutDir = null;
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], "--self-test-out", StringComparison.OrdinalIgnoreCase))
            {
                customOutDir = args[i + 1];
            }
        }

        string tempRoot = Path.Combine(Path.GetTempPath(), $"anTILTote_selftest_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempRoot);

            // 1. Config & Stats persistence
            ConfigStore store = new(tempRoot);
            AppConfig cfg = store.LoadConfig();
            if (cfg.Theme != MaskTheme.UtiSosRiver)
            {
                throw new InvalidOperationException("Default theme must be UtiSosRiver.");
            }
            store.SaveConfig(cfg);

            DailyStats stats = store.LoadStats();
            for (int i = 0; i < 14; i++) stats.RecordDose();
            stats.RecordPeakBpm(214);
            stats.RecordWin();
            stats.RecordWin();
            stats.RecordWin();
            stats.RecordBadBeat();
            store.SaveStats(stats);

            // 2. Proportional Layout Math (multi-monitor / mixed DPI)
            RectD monitor2 = new(1920, 0, 2560, 1440);
            RectD window = new(2100, 120, 1200, 820);
            RectD mask = ProportionalLayoutEngine.ComputeMaskPhysicalRect(
                window,
                ProportionalZone.StandardPreset,
                monitor2,
                dpiScale: 1.5);
            if (!mask.IsValid || mask.Left < window.Left || mask.Right > window.Right)
            {
                throw new InvalidOperationException("Proportional layout failed bounds validation.");
            }

            ProportionalZone learned = ProportionalLayoutEngine.LearnZoneFromMask(mask, window);
            if (Math.Abs(learned.Rx - ProportionalZone.StandardPreset.Rx) > 0.02 ||
                Math.Abs(learned.Rw - ProportionalZone.StandardPreset.Rw) > 0.02)
            {
                throw new InvalidOperationException("Proportional learning round-trip drifted.");
            }

            // 3. UTI Telemetry Curve (82 -> 115 -> 165 -> 215 -> flatline -> defib)
            UtiSnapshot s0 = UtiTelemetryEngine.Evaluate(0.0);
            UtiSnapshot s1 = UtiTelemetryEngine.Evaluate(0.55);
            UtiSnapshot s2 = UtiTelemetryEngine.Evaluate(0.90);
            UtiSnapshot s3 = UtiTelemetryEngine.Evaluate(0.96);
            UtiSnapshot s4 = UtiTelemetryEngine.Evaluate(0.99);
            if (s0.Bpm != 82 || s1.Phase != UtiPhase.Tachycardia || s2.Phase != UtiPhase.Emergency ||
                !s3.IsFlatline || s4.Phase != UtiPhase.Defibrillator)
            {
                throw new InvalidOperationException("UTI telemetry phase progression mismatch.");
            }

            // 4. Procedural WAV Synthesis for ALL cues (including complete UTI suite)
            foreach (SoundCue cue in Enum.GetValues<SoundCue>())
            {
                byte[] wav = WavSynthesizer.SynthesizeWavBytes(cue);
                if (wav.Length < 1024 || wav[0] != 'R' || wav[1] != 'I' || wav[2] != 'F' || wav[3] != 'F' ||
                    wav[8] != 'W' || wav[9] != 'A' || wav[10] != 'V' || wav[11] != 'E')
                {
                    throw new InvalidOperationException($"Invalid WAV header synthesized for cue {cue}.");
                }
            }

            // 5. Real WPF Window XAML Instantiation Smoke Test (MainWindow, CapileModalWindow, MaskOverlayWindow)
            using (SoundEngine testSound = new() { SilentMode = true })
            {
                UI.MainWindow mainWin = new(store, cfg, stats, testSound);
                mainWin.DisposeServicesForTest();
                mainWin.Close();

                DonateWalletsConfig testDonate = DonateWalletsConfig.CreateDefaultTemplate();
                testDonate.Links[0].Url = "https://livepix.gg/antiltote";
                UI.CapileModalWindow capileWin = new(testDonate, AppLanguage.PtBr);
                capileWin.Close();

                UI.MaskOverlayWindow maskWin = new(
                    cfg,
                    testSound,
                    IntPtr.Zero,
                    new RectD(100, 100, 420, 160),
                    dpiScale: 1.0,
                    phraseStartIndex: 0,
                    isDemoMode: true);
                maskWin.Close();

                UI.ZicaStampWindow zicaWin = new(cfg, testSound, new RectD(220, 220, 176, 70), 1.0, 0);
                zicaWin.Close();
            }

            // 6. Real 1200x630 Atestado PNG render on STA thread
            byte[] pngBytes = AtestadoCardRenderer.RenderPngBytes(stats, AppLanguage.PtBr);
            if (pngBytes.Length < 15_000 || pngBytes[0] != 0x89 || pngBytes[1] != 0x50 || pngBytes[2] != 0x4E || pngBytes[3] != 0x47)
            {
                throw new InvalidOperationException("Atestado PNG output failed header/size check.");
            }

            string outDir = customOutDir ?? tempRoot;
            Directory.CreateDirectory(outDir);
            string pngPath = Path.Combine(outDir, "Atestado_SelfTest_Preview.png");
            File.WriteAllBytes(pngPath, pngBytes);

            Console.WriteLine($"[anTILTote --self-test] PASS | SFX={Enum.GetValues<SoundCue>().Length} WAV cues | PNG={pngBytes.Length} bytes | Path={pngPath}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[anTILTote --self-test] FAIL: {ex}");
            return 1;
        }
        finally
        {
            try
            {
                if (Directory.Exists(tempRoot))
                {
                    Directory.Delete(tempRoot, recursive: true);
                }
            }
            catch
            {
                // Ignore temp cleanup races
            }
        }
    }
}
