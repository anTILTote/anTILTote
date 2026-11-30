using System.Windows;
using AnTiltOte.Audio;
using AnTiltOte.Engine;
using AnTiltOte.Interop;
using AnTiltOte.Models;
using AnTiltOte.Services;
using AnTiltOte.UI;

namespace AnTiltOte;

public partial class App : Application
{
    private Mutex? _singleInstanceMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show(
                $"Erro inesperado no anTILTote:\n\n{args.Exception.Message}",
                "anTILTote v1.0",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            args.Handled = true;
        };

        // Headless automated smoke test mode: `anTILTote.exe --self-test`
        if (e.Args.Any(static a => string.Equals(a, "--self-test", StringComparison.OrdinalIgnoreCase)))
        {
            int code = SelfTestRunner.Run(e.Args);
            Shutdown(code);
            return;
        }

        _singleInstanceMutex = new Mutex(initiallyOwned: true, "Local\\anTILTote_v1_SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            // Wake & bring the already-running tray/window instance straight to the foreground!
            GlobalHotkeyManager.BroadcastWakeExistingInstance();
            Shutdown(0);
            return;
        }

        try
        {
            ConfigStore store = new();
            AppConfig config = store.LoadConfig();
            DailyStats stats = store.LoadStats();

            SoundEngine sound = new();
            sound.Prewarm();

            MainWindow mainWindow = new(store, config, stats, sound);
            MainWindow = mainWindow;
            mainWindow.Show();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Não foi possível abrir o anTILTote:\n\n{ex.Message}",
                "anTILTote v1.0 — Erro ao iniciar",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            _singleInstanceMutex?.ReleaseMutex();
            _singleInstanceMutex?.Dispose();
        }
        catch
        {
            // Safe exit cleanup
        }
        base.OnExit(e);
    }
}
