using System.Windows;
using System.Windows.Resources;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace AnTiltOte.Services;

/// <summary>
/// Clean Windows System Tray icon & quick-action context menu using native NotifyIcon.
/// </summary>
public sealed class TrayService : IDisposable
{
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Drawing.Icon _icon;
    private bool _disposed;

    public event Action? OpenRequested;
    public event Action? TestDoseRequested;
    public event Action? AdjustRequested;
    public event Action? RecordWinRequested;
    public event Action? RecordBadBeatRequested;
    public event Action? CopyAtestadoRequested;
    public event Action? ExitRequested;

    public TrayService()
    {
        _icon = LoadAppIcon();
        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = _icon,
            Text = "anTILTote v1.0 — Antídoto Anti-Tilt",
            Visible = true
        };

        Forms.ContextMenuStrip menu = new();
        menu.Items.Add("💊 Abrir anTILTote", null, (_, _) => OpenRequested?.Invoke());
        menu.Items.Add("🧪 Testar 1 Dose Agora!", null, (_, _) => TestDoseRequested?.Invoke());
        menu.Items.Add("✋ Ajustar na Tela", null, (_, _) => AdjustRequested?.Invoke());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("👑 Cravei! (+1)", null, (_, _) => RecordWinRequested?.Invoke());
        menu.Items.Add("💀 2,27% (1 out) bateu (+1)", null, (_, _) => RecordBadBeatRequested?.Invoke());
        menu.Items.Add("🩺 Copiar Atestado pro Zap", null, (_, _) => CopyAtestadoRequested?.Invoke());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Sair", null, (_, _) => ExitRequested?.Invoke());

        _notifyIcon.ContextMenuStrip = menu;
        _notifyIcon.DoubleClick += (_, _) => OpenRequested?.Invoke();
    }

    public void ShowBalloon(string title, string text)
    {
        if (_disposed) return;
        try
        {
            _notifyIcon.ShowBalloonTip(2500, title, text, Forms.ToolTipIcon.None);
        }
        catch
        {
            // Safe ignore
        }
    }

    private static Drawing.Icon LoadAppIcon()
    {
        try
        {
            Uri uri = new("pack://application:,,,/Assets/anTILTote.ico", UriKind.Absolute);
            StreamResourceInfo? info = Application.GetResourceStream(uri);
            if (info is not null)
            {
                using Stream stream = info.Stream;
                return new Drawing.Icon(stream);
            }
        }
        catch
        {
            // Fallback to system icon if pack stream unavailable
        }
        return (Drawing.Icon)Drawing.SystemIcons.Shield.Clone();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _icon.Dispose();
        }
        catch
        {
            // Ignore shutdown races
        }
    }
}
