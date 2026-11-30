using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using AnTiltOte.Audio;
using AnTiltOte.Engine;
using AnTiltOte.Interop;
using AnTiltOte.Models;

namespace AnTiltOte.UI;

/// <summary>
/// Compact 60fps "Selo Zica / Carimbo Anti-Out" (Alt+Z) dropped over any % / outs bubble!
/// Features:
/// - Frantic +-15 deg alternating stamp tilt (never parallel back-to-back!) inside a 234x146 vector headroom (zero clipping!).
/// - Click-through outer margin (zero conflict with green seat trigger zones!).
/// - Flush Top-Left corner grip (strictly proportional aspect-locked resize, independent size &amp; position per seat!).
/// - Dual-Viewbox internal layout guaranteeing zero icon or text truncation across all 18 PT-BR/EN phrases.
/// </summary>
public partial class ZicaStampWindow : Window
{
    private enum DragMode
    {
        None,
        Move,
        ResizeTopLeft
    }

    private sealed record StampPreset(string Icon, string TitlePt, string SubPt, string TitleEn, string SubEn, string BgHex, string AccentHex, string TextHex);

    private static readonly StampPreset[] Presets =
    [
        new("★", "ZICADO!", "SEM OUTS AQUI", "JINXED!", "ZERO OUTS HERE", "#F5EFF6FF", "#1D4ED8", "#1E3A8A"),
        new("♣", "SAL GROSSO!", "XÔ 2,27%", "SALT SHIELD!", "NO 2.27% TODAY", "#F5FAF7EC", "#059669", "#065F46"),
        new("✕", "0% DE CHANCE", "CARIMBADO", "0% EQUITY", "STAMPED SHUT", "#F5FEF2F2", "#DC2626", "#991B1B"),
        new("▲", "XÔ 1-OUTER!", "BLOQUEADO", "NO 1-OUTER!", "BLOCKED", "#F5FFFBEB", "#D97706", "#92400E"),
        new("■", "OUTS PRESOS", "NEM TENTA", "OUTS LOCKED", "DON'T TRY IT", "#F5F1F5F9", "#334155", "#0F172A"),
        new("♥", "VAMOOO!!", "SEGURA ESSA", "HOLD IT!!", "ONE TIME!", "#F5ECFDF5", "#059669", "#047857"),
        new("♦", "NEM ADIANTA", "SEM MILAGRE", "NICE TRY", "NO MIRACLES", "#F5FDF2F8", "#DB2777", "#9D174D"),
        new("⚡", "SEGURA!!", "RIVER LIMPO", "HOLD PLEASE", "CLEAN RIVER", "#F5FEFCE8", "#CA8A04", "#854D0E"),
        new("✦", "REZA ATIVA", "EV BLINDADO", "LUCK SHIELD", "EV PROTECTED", "#F5ECFDF5", "#10B981", "#065F46")
    ];

    private static int _tiltSign = 1;

    public static IReadOnlyList<(string TitlePt, string SubPt, string TitleEn, string SubEn)> AllStampTexts =>
        Presets.Select(static p => (p.TitlePt, p.SubPt, p.TitleEn, p.SubEn)).ToArray();

    /// <summary>
    /// Generates a lively alternating rubber-stamp tilt angle within [-15 deg, +15 deg],
    /// avoiding flat horizontal duplicates so rapid-fire stamps visibly crisscross like real tilt stamping!
    /// </summary>
    public static double NextStampTiltAngle()
    {
        _tiltSign = -_tiltSign;
        double magnitude = 5.5 + (Random.Shared.NextDouble() * 9.5); // 5.5 .. 15.0 deg alternating sign -> >= 11 deg delta!
        return Math.Round(_tiltSign * magnitude, 1);
    }

    private readonly AppConfig _config;
    private readonly SoundEngine _sound;
    private readonly RectD _initialPhysical;
    private readonly double _durationSeconds;
    private readonly bool _isManual;
    private readonly Stopwatch _clock = new();

    private double _activeElapsed;
    private double _lastWall;
    private double _exitStart = -1;
    private bool _isExiting;
    private bool _isClosed;
    private bool _middleClickHeld;
    private DragMode _dragMode = DragMode.None;
    private NativeMethods.POINT _dragStartCursor;
    private RectD _dragStartRect;
    private double _dragMaxPointerDelta;
    private RectD _targetWindowBoundsAtSpawn;
    private double _lastWindowWatchWall;
    private IntPtr _hwnd;
    private double _dpiScale;

    public IntPtr TargetWindowHandle { get; set; }
    public string? MatchedAnchorId { get; set; }

    public event Action<ZicaStampWindow, RectD>? SizeAdjusted;
    public event Action<ZicaStampWindow>? StampClosed;

    public ZicaStampWindow(
        AppConfig config,
        SoundEngine sound,
        RectD initialPhysical,
        double dpiScale,
        int stampIndex,
        IntPtr targetWindowHandle = default,
        string? matchedAnchorId = null,
        RectD targetWindowBoundsAtSpawn = default)
    {
        InitializeComponent();

        _config = config;
        _sound = sound;
        _initialPhysical = initialPhysical;
        _dpiScale = dpiScale > 0.1 ? dpiScale : 1.0;
        _isManual = config.ManualDuration;
        _durationSeconds = Math.Clamp(config.ZicaDurationSeconds, 2.0, 25.0);
        TargetWindowHandle = targetWindowHandle;
        MatchedAnchorId = matchedAnchorId;
        _targetWindowBoundsAtSpawn = targetWindowBoundsAtSpawn;

        ApplyPreset(Presets[Math.Abs(stampIndex) % Presets.Length]);

        RectD dip = initialPhysical.ToDip(_dpiScale);
        double wDip = Math.Clamp(dip.Width, ZicaSnapEngine.MinWidthDip, ZicaSnapEngine.MaxWidthDip);
        double hDip = wDip / ZicaSnapEngine.IdealAspectRatio;
        Left = dip.Left;
        Top = dip.Top;
        Width = wDip;
        Height = hDip;
        Opacity = 0.0;

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closed += OnClosed;

        PreviewMouseLeftButtonDown += OnMouseDownAction;
        PreviewMouseMove += OnMouseMoveDrag;
        PreviewMouseLeftButtonUp += OnMouseUpDrag;
        PreviewMouseWheel += OnMouseWheelScale;
        PreviewMouseDown += OnMouseMiddleDown;
        StampCard.MouseEnter += (_, _) => UpdateHoverChrome();
        StampCard.MouseLeave += (_, _) => UpdateHoverChrome();
        Cursor = Cursors.SizeAll;
    }

    public IntPtr WindowHandle => _hwnd;

    public double GetActualDpiScale()
    {
        if (_hwnd != IntPtr.Zero)
        {
            double d = WindowTracker.GetDpiScaleForWindow(_hwnd);
            if (d > 0.1) _dpiScale = d;
        }
        return _dpiScale;
    }

    public RectD GetCurrentPhysicalRect()
    {
        if (_hwnd != IntPtr.Zero && NativeMethods.GetWindowRect(_hwnd, out NativeMethods.RECT r) && r.Width > 0 && r.Height > 0)
        {
            return new RectD(r.Left, r.Top, r.Width, r.Height);
        }
        return new RectD(Left, Top, Width, Height).ToPhysical(GetActualDpiScale());
    }

    public void TriggerClose(bool immediate = false)
    {
        if (_isClosed) return;
        if (immediate)
        {
            Finish();
            return;
        }
        if (!_isExiting)
        {
            _isExiting = true;
            _exitStart = _activeElapsed;
        }
    }

    private void ApplyPreset(StampPreset preset)
    {
        bool isEn = _config.Language == AppLanguage.En;
        StampIcon.Text = preset.Icon;
        StampTitle.Text = isEn ? preset.TitleEn : preset.TitlePt;
        StampSub.Text = isEn ? preset.SubEn : preset.SubPt;

        Color bg = ParseColor(preset.BgHex, Color.FromRgb(250, 247, 236));
        Color accent = ParseColor(preset.AccentHex, Color.FromRgb(220, 38, 38));
        Color text = ParseColor(preset.TextHex, Color.FromRgb(185, 28, 28));

        StampCard.Background = new SolidColorBrush(bg);
        StampCard.BorderBrush = new SolidColorBrush(accent);
        StampIconBadge.Background = new SolidColorBrush(accent);
        InnerDashFrame.BorderBrush = new SolidColorBrush(Color.FromArgb(140, accent.R, accent.G, accent.B));
        StampTitle.Foreground = new SolidColorBrush(text);

        // Frantic alternating +-15 deg tilt — stays 100% inside the 234x146 vector headroom (zero corner clipping!)
        StampTilt.Angle = NextStampTiltAngle();
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        WindowTracker.SetOverlayWindowStyles(_hwnd, clickThrough: _config.LockClicksRequireAlt);
        ApplyPhysicalBounds(_initialPhysical);
        GetActualDpiScale();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _clock.Start();
        CompositionTarget.Rendering += OnTick;
        _sound.Play(SoundCue.ZicaStamp);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _isClosed = true;
        CompositionTarget.Rendering -= OnTick;
        StampClosed?.Invoke(this);
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (_isClosed) return;

        double wall = _clock.Elapsed.TotalSeconds;
        double dt = Math.Clamp(wall - _lastWall, 0.001, 0.08);
        _lastWall = wall;

        bool isDragging = _dragMode != DragMode.None;
        bool peeking = !isDragging && IsPeekHeld();

        // Read-only target window watch: if host window minimizes, closes, or leaves position, close stamp immediately!
        if (!isDragging && TargetWindowHandle != IntPtr.Zero && _targetWindowBoundsAtSpawn.IsValid && (wall - _lastWindowWatchWall) >= 0.16)
        {
            _lastWindowWatchWall = wall;
            if (!WindowTracker.IsWindowStillActiveAt(TargetWindowHandle, _targetWindowBoundsAtSpawn))
            {
                Finish();
                return;
            }
        }

        // Pause timer seamlessly while user is dragging/resizing or holding F9 to peek!
        if (!isDragging && !peeking)
        {
            _activeElapsed += dt;
        }

        // Middle-click anywhere over stamp closes it immediately
        (int cx, int cy) = WindowTracker.GetCursorPosition();
        bool over = GetCurrentPhysicalRect().Contains(cx, cy);
        bool mDown = NativeMethods.IsKeyDown(NativeMethods.VkMButton);
        if (mDown && !_middleClickHeld && over)
        {
            _middleClickHeld = true;
            TriggerClose(immediate: true);
        }
        else if (!mDown)
        {
            _middleClickHeld = false;
        }

        // Crisp rubber-stamp pop entrance (0.78 -> 1.03 -> 1.00 in 160ms — stays 100% inside 234x146 headroom at +-15 deg!)
        double entT = Math.Clamp(wall / 0.16, 0.0, 1.0);
        double scale = entT < 1.0
            ? 0.78 + (0.22 * (1.0 - Math.Pow(1.0 - entT, 3.0))) + (0.03 * Math.Sin(entT * Math.PI))
            : (isDragging ? 1.0 : 1.0 + (0.012 * Math.Sin(wall * 5.0)));
        StampScale.ScaleX = scale;
        StampScale.ScaleY = scale;

        if (!_isManual && !_isExiting && !isDragging && !peeking && _activeElapsed >= _durationSeconds)
        {
            TriggerClose();
        }

        double exitAlpha = 1.0;
        if (_isExiting)
        {
            double exT = Math.Clamp((_activeElapsed - _exitStart) / 0.26, 0.0, 1.0);
            if (exT >= 1.0)
            {
                Finish();
                return;
            }
            exitAlpha = 1.0 - exT;
            StampScale.ScaleX = 1.0 - (0.12 * exT);
            StampScale.ScaleY = 1.0 - (0.12 * exT);
        }

        // Crystal-clear F9 peek: stamp body drops to 5% glass while flush emerald outline stays crisp!
        InnerDashFrame.Opacity = peeking ? 0.05 : 1.0;
        StampCard.Background.Opacity = peeking ? 0.05 : 1.0;
        StampCard.BorderBrush.Opacity = peeking ? 0.05 : 1.0;
        PeekOutline.Visibility = peeking ? Visibility.Visible : Visibility.Collapsed;

        double baseAlpha = peeking ? 0.92 : Math.Clamp(_config.MaskOpacity, 0.45, 1.0);
        Opacity = Math.Clamp(baseAlpha * Math.Min(1.0, entT * 3.0) * exitAlpha, 0.0, 1.0);
    }

    private bool IsPeekHeld() => PeekStateCoordinator.IsPeeking(_config.HotkeyPeek, NativeMethods.IsKeyDown);

    private void UpdateHoverChrome()
    {
        bool show = !_config.LockClicksRequireAlt && (StampCard.IsMouseOver || _dragMode != DragMode.None);
        HoverResizeChrome.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>
    /// Hit-tests strictly in StampCard's local 196x78 coordinate space (automatically undoing Viewbox + +-15 deg tilt!):
    /// ONLY the flush Top-Left corner triggers proportional resize; the rest of the card drags or quick-clicks to close.
    /// </summary>
    private DragMode HitTestTopLeftOrBody(MouseEventArgs e)
    {
        Point pos = e.GetPosition(StampCard);
        if (pos.X >= -2 && pos.X <= 24 && pos.Y >= -2 && pos.Y <= 24)
        {
            return DragMode.ResizeTopLeft;
        }
        return DragMode.Move;
    }

    private static Cursor CursorForDragMode(DragMode mode) => mode switch
    {
        DragMode.ResizeTopLeft => Cursors.SizeNWSE,
        _ => Cursors.SizeAll
    };

    private void OnMouseMiddleDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle)
        {
            TriggerClose(immediate: true);
            e.Handled = true;
        }
    }

    private void GripTopLeft_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        BeginDrag(DragMode.ResizeTopLeft);
        e.Handled = true;
    }

    private void OnMouseDownAction(object sender, MouseButtonEventArgs e)
    {
        BeginDrag(HitTestTopLeftOrBody(e));
        e.Handled = true;
    }

    private void BeginDrag(DragMode mode)
    {
        _dragMode = mode;
        _dragMaxPointerDelta = 0.0;
        NativeMethods.GetCursorPos(out _dragStartCursor);
        _dragStartRect = GetCurrentPhysicalRect();
        Cursor = CursorForDragMode(mode);
        UpdateHoverChrome();
        CaptureMouse();
    }

    private void OnMouseMoveDrag(object sender, MouseEventArgs e)
    {
        if (_dragMode == DragMode.None)
        {
            Cursor = CursorForDragMode(HitTestTopLeftOrBody(e));
            return;
        }

        NativeMethods.GetCursorPos(out NativeMethods.POINT cur);
        double dx = cur.X - _dragStartCursor.X;
        double dy = cur.Y - _dragStartCursor.Y;
        _dragMaxPointerDelta = Math.Max(_dragMaxPointerDelta, double.Hypot(dx, dy));
        if (_dragMode == DragMode.Move && _dragMaxPointerDelta <= 5.0)
        {
            return;
        }

        double dpi = GetActualDpiScale();
        double minW = ZicaSnapEngine.MinWidthDip * dpi;
        double maxW = ZicaSnapEngine.MaxWidthDip * dpi;

        RectD next = _dragMode == DragMode.ResizeTopLeft
            ? ZicaSnapEngine.ResizeCornerKeepingAspect(_dragStartRect, dx, dy, ZicaResizeCorner.TopLeft, ZicaSnapEngine.IdealAspectRatio, minW, maxW)
            : new RectD(_dragStartRect.Left + dx, _dragStartRect.Top + dy, _dragStartRect.Width, _dragStartRect.Height);

        ApplyPhysicalBounds(next);
    }

    private void OnMouseUpDrag(object sender, MouseButtonEventArgs e)
    {
        if (_dragMode == DragMode.None) return;
        DragMode finishedMode = _dragMode;
        _dragMode = DragMode.None;
        ReleaseMouseCapture();
        UpdateHoverChrome();

        // Normal quick left-click on a Zica stamp closes it IMMEDIATELY (0ms)!
        if (finishedMode == DragMode.Move && _dragMaxPointerDelta <= 5.0)
        {
            TriggerClose(immediate: true);
            e.Handled = true;
            return;
        }

        SizeAdjusted?.Invoke(this, GetCurrentPhysicalRect());
        e.Handled = true;
    }

    private void OnMouseWheelScale(object sender, MouseWheelEventArgs e)
    {
        int steps = e.Delta > 0 ? 1 : -1;
        double dpi = GetActualDpiScale();
        RectD curDip = GetCurrentPhysicalRect().ToDip(dpi);
        RectD scaledDip = ZicaSnapEngine.ScaleAroundCenterKeepingAspect(curDip, steps, stepFactor: 0.09);
        ApplyPhysicalBounds(scaledDip.ToPhysical(dpi));
        SizeAdjusted?.Invoke(this, GetCurrentPhysicalRect());
        e.Handled = true;
    }

    private void ApplyPhysicalBounds(RectD physical)
    {
        if (_hwnd != IntPtr.Zero)
        {
            double dpi = GetActualDpiScale();
            int wPx = Math.Max((int)Math.Round(ZicaSnapEngine.MinWidthDip * dpi), (int)Math.Round(physical.Width));
            int hPx = Math.Max((int)Math.Round(ZicaSnapEngine.MinHeightDip * dpi), (int)Math.Round(wPx / ZicaSnapEngine.IdealAspectRatio));
            NativeMethods.SetWindowPos(
                _hwnd,
                IntPtr.Zero,
                (int)Math.Round(physical.Left),
                (int)Math.Round(physical.Top),
                wPx,
                hPx,
                NativeMethods.SwpNoZOrder | NativeMethods.SwpNoActivate);
        }
    }

    private void Finish()
    {
        if (_isClosed) return;
        _isClosed = true;
        try { Close(); } catch { }
    }

    private static Color ParseColor(string hex, Color fallback)
    {
        try
        {
            object? obj = ColorConverter.ConvertFromString(hex);
            return obj is Color c ? c : fallback;
        }
        catch { return fallback; }
    }
}
