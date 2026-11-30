using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using AnTiltOte.Audio;
using AnTiltOte.Engine;
using AnTiltOte.Interop;
using AnTiltOte.Models;
using AnTiltOte.Rendering;

namespace AnTiltOte.UI;

public partial class MaskOverlayWindow : Window
{
    private enum DragMode
    {
        None,
        Move,
        ResizeLeft,
        ResizeRight,
        ResizeTop,
        ResizeBottom,
        ResizeTopLeft,
        ResizeTopRight,
        ResizeBottomLeft,
        ResizeBottomRight
    }

    private const double EdgeHitZoneDip = 10.0;

    private readonly AppConfig _config;
    private readonly SoundEngine _sound;
    private readonly bool _isDemoMode;
    private readonly bool _instantOpaque;
    private readonly double _effectiveDurationSeconds;
    private readonly bool _isManual;
    private readonly int _phraseStartIndex;
    private readonly string[] _luckySymbols;
    private readonly RectD _initialPhysicalRect;

    private readonly Stopwatch _clock = new();
    private double _activeElapsedSeconds;
    private double _lastWallSeconds;
    private double _exitStartSeconds = -1;
    private double _lastAlarmPulseSeconds = -10;
    private double _stripeScrollOffset;

    private bool _isExiting;
    private bool _isClosed;
    private bool _flatlineSoundPlayed;
    private bool _defibSoundPlayed;
    private bool _revealDingPlayed;
    private bool _explicitAdjustMode;
    private bool _altHoverAdjustActive;
    private bool _middleClickHeld;
    private DragMode _dragMode = DragMode.None;
    private NativeMethods.POINT _dragStartCursorPhysical;
    private RectD _dragStartRectPhysical;
    private double _dragMaxPointerDelta;
    private RectD _targetWindowBoundsAtSpawn;
    private double _lastWindowWatchWall;

    private IntPtr _hwnd;
    private AnimatedImageSequence? _imageSequence;
    private int _peakBpmThisDose = 82;

    public IntPtr TargetWindowHandle { get; set; }
    public bool IsGiantCardShield { get; }
    public double DpiScale { get; private set; } = 1.0;

    public event Action<MaskOverlayWindow, RectD>? GeometryAdjusted;
    public event Action<MaskOverlayWindow, int>? OverlayCompleted;

    public MaskOverlayWindow(
        AppConfig config,
        SoundEngine sound,
        IntPtr targetWindowHandle,
        RectD initialPhysicalRect,
        double dpiScale,
        int phraseStartIndex,
        bool isDemoMode = false,
        bool startInAdjustMode = false,
        bool isGiantCardShield = false,
        RectD targetWindowBoundsAtSpawn = default,
        bool instantOpaque = false,
        double? durationOverrideSeconds = null)
    {
        InitializeComponent();

        _config = config;
        _sound = sound;
        TargetWindowHandle = targetWindowHandle;
        IsGiantCardShield = isGiantCardShield;
        _targetWindowBoundsAtSpawn = targetWindowBoundsAtSpawn;
        DpiScale = dpiScale > 0.1 ? dpiScale : 1.0;
        _initialPhysicalRect = initialPhysicalRect;
        _phraseStartIndex = phraseStartIndex;
        _isDemoMode = isDemoMode;
        _instantOpaque = instantOpaque;
        _explicitAdjustMode = startInAdjustMode;
        _isManual = !startInAdjustMode && config.ManualDuration;
        // Always honor user's configured Board Dose Timer (or calibrated Combo Vault duration)
        _effectiveDurationSeconds = Math.Clamp(durationOverrideSeconds ?? config.DurationSeconds, 2.0, 25.0);

        _luckySymbols = BuildLuckyRow(config);

        RectD dip = initialPhysicalRect.ToDip(DpiScale);
        Left = dip.Left;
        Top = dip.Top;
        Width = Math.Max(120, dip.Width);
        Height = Math.Max(46, dip.Height);

        // Zero-gap seamless replacement: start immediately opaque when replacing an existing board mask!
        Opacity = instantOpaque ? Math.Clamp(config.MaskOpacity, 0.35, 1.0) : 0.0;
        ApplyThemeVisuals();

        UtiCanvas.HeartbeatPeakTriggered += OnUtiHeartbeatPeak;
        LuckyRaffle.ReelTickTriggered += OnLuckyReelTick;
        LuckyRaffle.ReelLockedTriggered += OnLuckyReelLocked;
        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closed += OnWindowClosed;

        PreviewMouseLeftButtonDown += OnOverlayMouseLeftButtonDown;
        PreviewMouseMove += OnOverlayMouseMove;
        PreviewMouseLeftButtonUp += OnOverlayMouseLeftButtonUp;
        PreviewMouseWheel += OnOverlayMouseWheel;
        PreviewMouseDown += OnOverlayMouseDown;
        MouseEnter += (_, _) => UpdateInteractiveState();
        MouseLeave += (_, _) => UpdateInteractiveState();
    }

    public IntPtr WindowHandle => _hwnd;

    public double GetActualDpiScale()
    {
        try
        {
            if (_hwnd != IntPtr.Zero)
            {
                double winDpi = WindowTracker.GetDpiScaleForWindow(_hwnd);
                if (winDpi > 0.1)
                {
                    DpiScale = winDpi;
                    return winDpi;
                }
            }
            DpiScale visualDpi = VisualTreeHelper.GetDpi(this);
            if (visualDpi.DpiScaleX > 0.1)
            {
                DpiScale = visualDpi.DpiScaleX;
                return DpiScale;
            }
        }
        catch
        {
            // Fallback to cached DpiScale
        }
        return DpiScale;
    }

    /// <summary>
    /// Reads the exact physical screen bounds directly via Win32 GetWindowRect (zero WPF DPI drift!).
    /// </summary>
    public RectD GetCurrentPhysicalRect()
    {
        if (_hwnd != IntPtr.Zero && NativeMethods.GetWindowRect(_hwnd, out NativeMethods.RECT r) && r.Width > 0 && r.Height > 0)
        {
            return new RectD(r.Left, r.Top, r.Width, r.Height);
        }
        return new RectD(Left, Top, Width, Height).ToPhysical(GetActualDpiScale());
    }

    private void ApplyPhysicalBounds(RectD physical)
    {
        if (!physical.IsValid) return;

        if (_hwnd != IntPtr.Zero)
        {
            NativeMethods.SetWindowPos(
                _hwnd,
                IntPtr.Zero,
                (int)Math.Round(physical.Left),
                (int)Math.Round(physical.Top),
                Math.Max(120, (int)Math.Round(physical.Width)),
                Math.Max(46, (int)Math.Round(physical.Height)),
                NativeMethods.SwpNoZOrder | NativeMethods.SwpNoActivate);
        }
        else
        {
            RectD dip = physical.ToDip(GetActualDpiScale());
            Left = dip.Left;
            Top = dip.Top;
            Width = Math.Max(120, dip.Width);
            Height = Math.Max(46, dip.Height);
        }
    }

    public void SetAdjustMode(bool enabled)
    {
        _explicitAdjustMode = enabled;
        UpdateInteractiveState();
    }

    public void RefreshConfig()
    {
        ApplyThemeVisuals();
        UpdateInteractiveState();
    }

    public void TriggerRevealExit(bool immediate = false)
    {
        if (_isClosed) return;
        if (immediate)
        {
            FinishAndClose();
            return;
        }

        if (!_isExiting)
        {
            _isExiting = true;
            _exitStartSeconds = _activeElapsedSeconds;
            if (_config.Theme == MaskTheme.UtiSosRiver && !_defibSoundPlayed)
            {
                _defibSoundPlayed = true;
                _sound.Play(SoundCue.UtiDefibZap);
            }
            else if (!_revealDingPlayed)
            {
                _revealDingPlayed = true;
                _sound.Play(SoundCue.RevealCurtainDing);
            }
        }
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        UpdateInteractiveState();
        // Snap immediately to exact requested physical pixel rect (0px drift across any DPI/monitor!)
        ApplyPhysicalBounds(_initialPhysicalRect);
        GetActualDpiScale();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _clock.Start();
        _lastWallSeconds = 0.0;
        _activeElapsedSeconds = 0.0;
        CompositionTarget.Rendering += OnRenderTick;
        if (!_explicitAdjustMode)
        {
            if (IsGiantCardShield)
            {
                _sound.Play(SoundCue.LuckyReelLock, gainMultiplier: 0.90);
            }
            else
            {
                _sound.PlayThemeEntrance(_config.Theme);
            }
        }
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _isClosed = true;
        CompositionTarget.Rendering -= OnRenderTick;
        UtiCanvas.HeartbeatPeakTriggered -= OnUtiHeartbeatPeak;
        LuckyRaffle.ReelTickTriggered -= OnLuckyReelTick;
        LuckyRaffle.ReelLockedTriggered -= OnLuckyReelLocked;
        OverlayCompleted?.Invoke(this, _peakBpmThisDose);
    }

    private static readonly string[] VaultMemesPt =
    [
        "SE O COFRE NÃO ABRIR, NÃO BATEU!",
        "BLINDAGEM ANTI-SLOWROLL · 100%",
        "RESPIRA, A CARTA TÁ PRESA AQUI!",
        "CONTEÚDO PERIGOSO · 2,27% LACRADO",
        "FÉ NO LONGO PRAZO · NÃO OLHE!"
    ];

    private static readonly string[] VaultMemesEn =
    [
        "LOCKED VAULT = NO 1-OUTER!",
        "SLOW-ROLL SHIELD · 100% SEALED",
        "BREATHE, THE RIVER IS LOCKED IN!",
        "HAZARDOUS 2.27% SEALED INSIDE",
        "TRUST THE LONG RUN · DON'T PEEK!"
    ];

    private void ApplyThemeVisuals()
    {
        UtiCanvas.Visibility = Visibility.Collapsed;
        LuckyRaffle.Visibility = Visibility.Collapsed;
        CensuradoPanel.Visibility = Visibility.Collapsed;
        TantoFazPanel.Visibility = Visibility.Collapsed;
        ZenPanel.Visibility = Visibility.Collapsed;
        ImagePanel.Visibility = Visibility.Collapsed;
        GiantVaultPanel.Visibility = Visibility.Collapsed;

        if (IsGiantCardShield)
        {
            GiantVaultPanel.Visibility = Visibility.Visible;
            bool isEn = _config.Language == AppLanguage.En;
            VaultTopTitle.Text = isEn ? "RIVER VAULT · SEALED" : "COFRE DO RIVER";
            string[] memes = isEn ? VaultMemesEn : VaultMemesPt;
            VaultMemeText.Text = memes[Math.Abs(_phraseStartIndex) % memes.Length];
            ApplyBorderStyle();
            AdjustHintLabel.Text = isEn
                ? "✋ Drag to move · Click to unlock"
                : "✋ Arraste para mover · Clique para abrir";
            return;
        }

        switch (_config.Theme)
        {
            case MaskTheme.UtiSosRiver:
                UtiCanvas.Visibility = Visibility.Visible;
                UtiCanvas.Reset(_config.Language);
                break;

            case MaskTheme.RezaForte:
                LuckyRaffle.Visibility = Visibility.Visible;
                LuckyRaffle.Configure(_luckySymbols, _config.SymbolStyle, instantLocked: _explicitAdjustMode);
                break;

            case MaskTheme.CensuradoEv:
                CensuradoPanel.Visibility = Visibility.Visible;
                CautionStampText.Text = _config.Language == AppLanguage.En
                    ? "⚠️ 1-OUTER HAZARD (2.27%) — DO NOT LOOK ⚠️"
                    : "⚠️ ÁREA DE 1-OUTER (2,27%) — NÃO OLHE ⚠️";
                break;

            case MaskTheme.ModoTantoFaz:
                TantoFazPanel.Visibility = Visibility.Visible;
                UpdateTantoFazPhrase(0);
                break;

            case MaskTheme.CapaceteZen:
                ZenPanel.Visibility = Visibility.Visible;
                ZenPanel.Background = new SolidColorBrush(ParseColor(_config.ZenBackgroundColor, Color.FromRgb(11, 14, 20)));
                break;

            case MaskTheme.ImagemGif:
                ImagePanel.Visibility = Visibility.Visible;
                _imageSequence = GifFrameCache.LoadLocal(_config.LocalImagePath);
                ImageEmptyHint.Visibility = _imageSequence is null ? Visibility.Visible : Visibility.Collapsed;
                ImageEmptyHint.Text = _config.Language == AppLanguage.En
                    ? "🖼️ Drag & drop a local PNG / JPG / GIF onto anTILTote"
                    : "🖼️ Arraste um PNG / JPG / GIF local para o anTILTote";
                if (_imageSequence is not null)
                {
                    OverlayImage.Source = _imageSequence.GetFrameAt(0);
                }
                break;
        }

        ApplyBorderStyle();
        AdjustHintLabel.Text = _config.Language == AppLanguage.En
            ? "✋ Drag to move · Edges/Scroll resize"
            : "✋ Arraste para mover · Bordas/Scroll redimensionam";
    }

    private void ApplyBorderStyle()
    {
        if (!_config.ShowBorder || _config.BorderStyle == BorderStyleMode.None)
        {
            CustomBorderRect.StrokeThickness = 0;
            CustomBorderRect.Stroke = Brushes.Transparent;
            return;
        }

        Color borderColor = ParseColor(_config.BorderColor, Color.FromRgb(16, 185, 129));
        CustomBorderRect.Stroke = new SolidColorBrush(borderColor);
        CustomBorderRect.StrokeThickness = Math.Clamp(_config.BorderWidth, 1.0, 12.0);

        double gap = Math.Clamp(_config.BorderDashSpacing, 1.0, 20.0);
        CustomBorderRect.StrokeDashArray = _config.BorderStyle switch
        {
            BorderStyleMode.Solid => null,
            BorderStyleMode.Dash => new DoubleCollection([Math.Max(2.0, gap), Math.Max(2.0, gap)]),
            BorderStyleMode.Dot => new DoubleCollection([1.0, Math.Max(2.0, gap)]),
            _ => null
        };
    }

    private void UpdateTantoFazPhrase(double elapsedSeconds)
    {
        List<string> phrases = _config.GetActivePhrases();
        int step = _config.PhraseRotateSeconds > 0
            ? (int)(elapsedSeconds / _config.PhraseRotateSeconds)
            : 0;
        string text = phrases[(_phraseStartIndex + step) % phrases.Count];

        if (!string.Equals(TantoFazText.Text, text, StringComparison.Ordinal))
        {
            TantoFazText.Text = text;
        }

        TantoFazText.FontFamily = new FontFamily(_config.PhraseFontFamily);
        TantoFazText.FontWeight = _config.PhraseFontBold ? FontWeights.Bold : FontWeights.Normal;
        TantoFazText.FontStyle = _config.PhraseFontItalic ? FontStyles.Italic : FontStyles.Normal;
        TantoFazText.Foreground = new SolidColorBrush(ParseColor(_config.PhraseFontColor, Colors.White));

        double autoSize = Math.Clamp(Math.Min(_config.PhraseFontSize, Height * 0.28), 11.0, 48.0);
        TantoFazText.FontSize = autoSize;
    }

    private void OnRenderTick(object? sender, EventArgs e)
    {
        if (_isClosed) return;

        double wallNow = _clock.Elapsed.TotalSeconds;
        double dt = Math.Clamp(wallNow - _lastWallSeconds, 0.001, 0.08);
        _lastWallSeconds = wallNow;

        bool isActivelyDragging = _dragMode != DragMode.None;
        bool isPeeking = !_explicitAdjustMode && !isActivelyDragging && IsPeekKeyHeld();

        // Read-only target window watch: if host window is minimized, closed, hidden, or dragged off-screen, stop immediately!
        if (!_explicitAdjustMode && !isActivelyDragging && TargetWindowHandle != IntPtr.Zero &&
            _targetWindowBoundsAtSpawn.IsValid && (wallNow - _lastWindowWatchWall) >= 0.16)
        {
            _lastWindowWatchWall = wallNow;
            if (!WindowTracker.IsWindowStillActiveAt(TargetWindowHandle, _targetWindowBoundsAtSpawn))
            {
                FinishAndClose();
                return;
            }
        }

        // Pause timer seamlessly while dragging/resizing OR holding F9 to peek so mask never vanishes mid-peek!
        if (!isActivelyDragging && !_explicitAdjustMode && !isPeeking)
        {
            _activeElapsedSeconds += dt;
        }

        double now = _activeElapsedSeconds;

        // 1. Live Alt-hover adjust & middle-click uncover
        PollPointerInteractionShortcuts();

        // 2. Peek (hold configured key to turn mask content 95% crystal-clear glass while keeping crisp emerald frame)
        PeekOverlayChrome.Visibility = isPeeking ? Visibility.Visible : Visibility.Collapsed;
        if (isPeeking)
        {
            PeekBadgeText.Text = _config.Language == AppLanguage.En
                ? $"👁 PEEKING · RELEASE {_config.HotkeyPeek}"
                : $"👁 ESPIANDO · SOLTE {_config.HotkeyPeek}";
        }

        // 3. Elastic entrance (instant opaque when seamlessly replacing an existing board mask so 0ms cards ever peek!)
        (double entranceScale, double entranceOpacity) = _instantOpaque
            ? (1.0, 1.0)
            : SqueezeAnimationEngine.EvaluateEntrance(wallNow);
        EntranceScale.ScaleX = entranceScale;
        EntranceScale.ScaleY = entranceScale;

        // 4. Progress & Auto-Expiration Timer
        double progress;
        if (_explicitAdjustMode)
        {
            progress = 0.25;
        }
        else if (_isManual)
        {
            progress = UtiTelemetryEngine.ComputeManualModeProgress(now);
        }
        else
        {
            progress = Math.Clamp(now / _effectiveDurationSeconds, 0.0, 1.0);
            if (!_isExiting && !isActivelyDragging && progress >= 1.0)
            {
                TriggerRevealExit();
            }
        }

        // 5. Render active theme at 60fps
        double shakeAmp = 0.0;
        RenderActiveThemeFrame(now, dt, progress, ref shakeAmp);

        // 6. Exit Choreography (Squeeze 3-Stage / Fade / Curtain)
        double exitOpacity = 1.0;
        if (_isExiting)
        {
            double exitElapsed = now - _exitStartSeconds;
            ExitAnimationFrame exitFrame = SqueezeAnimationEngine.EvaluateExit(_config.ExitAnimation, exitElapsed);

            if (exitFrame.IsCompleted)
            {
                FinishAndClose();
                return;
            }

            exitOpacity = exitFrame.OpacityMultiplier;
            shakeAmp = Math.Max(shakeAmp, exitFrame.ShakeAmplitudePx);
            ApplyRevealClip(exitFrame.RevealedFraction, exitFrame.Stage);
        }
        else
        {
            MaskContentHost.Clip = null;
            SqueezeTensionLine.Visibility = Visibility.Collapsed;
        }

        // 7. Apply GPU micro-tremor (disabled during drag for rock-steady positioning)
        if (isActivelyDragging)
        {
            ShakeTranslate.X = 0;
            ShakeTranslate.Y = 0;
        }
        else
        {
            (double sx, double sy) = UtiTelemetryEngine.ComputeShakeOffset(wallNow, shakeAmp);
            ShakeTranslate.X = sx;
            ShakeTranslate.Y = sy;
        }

        // 8. Final opacity: during Peek, drop ONLY MaskContentHost to 5% crystal-clear glass while keeping Peek badge crisp!
        MaskContentHost.Opacity = isPeeking ? 0.05 : 1.0;
        double targetAlpha = isPeeking ? 0.94 : _config.MaskOpacity;
        Opacity = Math.Clamp(targetAlpha * entranceOpacity * exitOpacity, 0.0, 1.0);
    }

    private void RenderActiveThemeFrame(double now, double dt, double progress, ref double shakeAmp)
    {
        if (IsGiantCardShield)
        {
            // Smooth spinning bank-vault wheel: speeds up slightly near reveal + LED pulses red in final 35%!
            double spinDegPerSec = progress >= 0.65 ? 95.0 : 38.0;
            VaultWheelRotate.Angle = (VaultWheelRotate.Angle + (spinDegPerSec * dt)) % 360.0;
            bool highTension = progress >= 0.65;
            VaultStatusLed.Opacity = highTension
                ? (0.35 + (0.65 * Math.Abs(Math.Sin(now * 9.0))))
                : (0.65 + (0.35 * Math.Sin(now * 3.0)));
            VaultStatusLed.Fill = highTension
                ? new SolidColorBrush(Color.FromRgb(239, 68, 68))
                : new SolidColorBrush(Color.FromRgb(52, 211, 153));
            if (highTension && !_isExiting)
            {
                shakeAmp = 1.1;
            }
            return;
        }

        switch (_config.Theme)
        {
            case MaskTheme.UtiSosRiver:
                UtiSnapshot snap = UtiCanvas.Advance(dt, progress, _config.Language);
                if (snap.Bpm > _peakBpmThisDose)
                {
                    _peakBpmThisDose = snap.Bpm;
                }
                shakeAmp = snap.ShakeAmplitudePx;

                if (!_explicitAdjustMode && _dragMode == DragMode.None)
                {
                    if (snap.Phase == UtiPhase.Emergency && (now - _lastAlarmPulseSeconds) >= 1.15)
                    {
                        _lastAlarmPulseSeconds = now;
                        _sound.Play(SoundCue.UtiSoftAlarm, gainMultiplier: 0.72);
                    }
                    else if (snap.Phase == UtiPhase.Flatline && !_flatlineSoundPlayed)
                    {
                        _flatlineSoundPlayed = true;
                        _sound.Play(SoundCue.UtiFlatline);
                    }
                    else if (snap.Phase == UtiPhase.Defibrillator && !_defibSoundPlayed)
                    {
                        _defibSoundPlayed = true;
                        _sound.Play(SoundCue.UtiDefibZap);
                    }
                }
                break;

            case MaskTheme.RezaForte:
                LuckyRaffle.Advance(dt, progress, _isManual, allowAudio: !_explicitAdjustMode && !_isExiting && _dragMode == DragMode.None);
                break;

            case MaskTheme.CensuradoEv:
                RenderCautionStripes(dt, now);
                break;

            case MaskTheme.ModoTantoFaz:
                UpdateTantoFazPhrase(now);
                break;

            case MaskTheme.CapaceteZen:
                double barWidth = _isManual
                    ? ActualWidth * (0.5 + 0.5 * Math.Sin(now * 1.6))
                    : ActualWidth * Math.Clamp(1.0 - progress, 0.0, 1.0);
                ZenProgressFill.Width = Math.Max(0, barWidth);
                break;

            case MaskTheme.ImagemGif:
                if (_imageSequence is not null && _imageSequence.Frames.Count > 1)
                {
                    OverlayImage.Source = _imageSequence.GetFrameAt(now);
                }
                break;
        }
    }

    private void RenderCautionStripes(double dt, double now)
    {
        double w = ActualWidth;
        double h = ActualHeight;
        if (w < 10 || h < 10) return;

        double stripeW = Math.Clamp(h * 0.22, 16.0, 32.0);
        double period = stripeW * 2.0;
        _stripeScrollOffset = (_stripeScrollOffset + (dt * 44.0)) % period;

        CautionStripeCanvas.Children.Clear();
        SolidColorBrush yellowBrush = new(Color.FromRgb(245, 158, 11));
        double skew = h * 0.72;

        for (double x = -skew - period + _stripeScrollOffset; x < w + period; x += period)
        {
            Polygon poly = new()
            {
                Fill = yellowBrush,
                Opacity = 0.88,
                Points =
                [
                    new Point(x, h),
                    new Point(x + stripeW, h),
                    new Point(x + stripeW + skew, 0),
                    new Point(x + skew, 0)
                ]
            };
            CautionStripeCanvas.Children.Add(poly);
        }

        CautionStampText.FontSize = Math.Clamp(Math.Min(h * 0.19, w * 0.042), 10.5, 22.0);
        CautionStampBorder.Opacity = 0.90 + (0.10 * Math.Sin(now * 4.0));
    }

    private void ApplyRevealClip(double revealedFraction, SqueezeStage stage)
    {
        double w = ActualWidth;
        double h = ActualHeight;
        if (w <= 1 || h <= 1) return;

        double cutX = Math.Clamp(revealedFraction, 0.0, 1.0) * w;
        double remainingW = Math.Max(0.0, w - cutX);
        MaskContentHost.Clip = new RectangleGeometry(new Rect(cutX, 0, remainingW, h));

        if (_config.ExitAnimation == ExitAnimationMode.SqueezeThreeStage && revealedFraction > 0.02 && revealedFraction < 0.99)
        {
            SqueezeTensionLine.Visibility = Visibility.Visible;
            SqueezeTensionLine.Margin = new Thickness(Math.Max(0, cutX - 1.5), 0, 0, 0);
            SqueezeTensionLine.Background = stage == SqueezeStage.RiverTremor
                ? new SolidColorBrush(Color.FromRgb(239, 68, 68))
                : new SolidColorBrush(Color.FromRgb(52, 211, 153));
        }
        else
        {
            SqueezeTensionLine.Visibility = Visibility.Collapsed;
        }
    }

    private void OnUtiHeartbeatPeak(UtiSnapshot snap)
    {
        if (_explicitAdjustMode || _isExiting || _dragMode != DragMode.None) return;
        SoundCue cue = snap.Phase switch
        {
            UtiPhase.Stable => SoundCue.UtiBeepCalm,
            UtiPhase.Tachycardia => SoundCue.UtiBeepWarn,
            _ => SoundCue.UtiBeepCritical
        };
        _sound.Play(cue);
    }

    private void OnLuckyReelTick()
    {
        _sound.Play(SoundCue.LuckyReelTick, gainMultiplier: 0.55);
    }

    private void OnLuckyReelLocked(int reelIndex)
    {
        _sound.Play(reelIndex == 4 ? SoundCue.LuckySparkle : SoundCue.LuckyReelLock, gainMultiplier: 0.78);
    }

    private void PollPointerInteractionShortcuts()
    {
        (int cx, int cy) = WindowTracker.GetCursorPosition();
        RectD physical = GetCurrentPhysicalRect();
        bool cursorInside = physical.Contains(cx, cy);

        // If Click-Through is enabled, Alt + hover unlocks live drag/resize
        bool altDown = NativeMethods.IsKeyDown(NativeMethods.VkMenu);
        bool wantAltAdjust = (altDown && cursorInside) || _dragMode != DragMode.None;
        if (wantAltAdjust != _altHoverAdjustActive)
        {
            _altHoverAdjustActive = wantAltAdjust;
            UpdateInteractiveState();
        }

        // Middle-click while hovering over mask closes it immediately
        bool mbtnDown = NativeMethods.IsKeyDown(NativeMethods.VkMButton);
        if (mbtnDown && !_middleClickHeld && cursorInside && !_explicitAdjustMode)
        {
            _middleClickHeld = true;
            TriggerRevealExit(immediate: true);
        }
        else if (!mbtnDown)
        {
            _middleClickHeld = false;
        }
    }

    private bool IsPeekKeyHeld() => PeekStateCoordinator.IsPeeking(_config.HotkeyPeek, NativeMethods.IsKeyDown);

    private bool CanInteractDirectly => _explicitAdjustMode || _altHoverAdjustActive || !_config.LockClicksRequireAlt;

    private void UpdateInteractiveState()
    {
        bool interactive = CanInteractDirectly;
        AdjustOverlayChrome.Visibility = (_explicitAdjustMode || _altHoverAdjustActive || _dragMode != DragMode.None || (IsMouseOver && !_config.LockClicksRequireAlt))
            ? Visibility.Visible
            : Visibility.Collapsed;

        if (_hwnd != IntPtr.Zero)
        {
            WindowTracker.SetOverlayWindowStyles(_hwnd, clickThrough: !interactive);
        }
    }

    private DragMode HitTestEdgeOrBody(Point pos)
    {
        double w = RootHost.ActualWidth > 10 ? RootHost.ActualWidth : ActualWidth;
        double h = RootHost.ActualHeight > 10 ? RootHost.ActualHeight : ActualHeight;
        double cornerZone = 18.0;

        bool cLeft = pos.X <= cornerZone;
        bool cRight = pos.X >= w - cornerZone;
        bool cTop = pos.Y <= cornerZone;
        bool cBottom = pos.Y >= h - cornerZone;

        if (cTop && cLeft) return DragMode.ResizeTopLeft;
        if (cTop && cRight) return DragMode.ResizeTopRight;
        if (cBottom && cLeft) return DragMode.ResizeBottomLeft;
        if (cBottom && cRight) return DragMode.ResizeBottomRight;

        // River Vault shield strictly resizes proportionally from its 4 corners (never squashed flat!)
        if (IsGiantCardShield)
        {
            return DragMode.Move;
        }

        bool left = pos.X <= EdgeHitZoneDip;
        bool right = pos.X >= w - EdgeHitZoneDip;
        bool top = pos.Y <= EdgeHitZoneDip;
        bool bottom = pos.Y >= h - EdgeHitZoneDip;

        if (left) return DragMode.ResizeLeft;
        if (right) return DragMode.ResizeRight;
        if (top) return DragMode.ResizeTop;
        if (bottom) return DragMode.ResizeBottom;
        return DragMode.Move;
    }

    private static Cursor CursorForDragMode(DragMode mode) => mode switch
    {
        DragMode.ResizeLeft or DragMode.ResizeRight => Cursors.SizeWE,
        DragMode.ResizeTop or DragMode.ResizeBottom => Cursors.SizeNS,
        DragMode.ResizeTopLeft or DragMode.ResizeBottomRight => Cursors.SizeNWSE,
        DragMode.ResizeTopRight or DragMode.ResizeBottomLeft => Cursors.SizeNESW,
        _ => Cursors.SizeAll
    };

    private void OnOverlayMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle && !_explicitAdjustMode)
        {
            TriggerRevealExit(immediate: true);
            e.Handled = true;
        }
    }

    private void OnOverlayMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!CanInteractDirectly) return;

        BeginDrag(HitTestEdgeOrBody(e.GetPosition(RootHost)));
        e.Handled = true;
    }

    private void GripTopLeft_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) { BeginDrag(DragMode.ResizeTopLeft); e.Handled = true; }
    private void GripTopRight_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) { BeginDrag(DragMode.ResizeTopRight); e.Handled = true; }
    private void GripBottomLeft_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) { BeginDrag(DragMode.ResizeBottomLeft); e.Handled = true; }

    private void ResizeGrip_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        BeginDrag(DragMode.ResizeBottomRight);
        e.Handled = true;
    }

    private void BeginDrag(DragMode mode)
    {
        _dragMode = mode;
        _dragMaxPointerDelta = 0.0;
        NativeMethods.GetCursorPos(out _dragStartCursorPhysical);
        _dragStartRectPhysical = GetCurrentPhysicalRect();
        Cursor = CursorForDragMode(mode);
        UpdateInteractiveState();
        CaptureMouse();
    }

    private void OnOverlayMouseMove(object sender, MouseEventArgs e)
    {
        if (_dragMode == DragMode.None)
        {
            if (CanInteractDirectly)
            {
                Cursor = CursorForDragMode(HitTestEdgeOrBody(e.GetPosition(RootHost)));
            }
            return;
        }

        NativeMethods.GetCursorPos(out NativeMethods.POINT cur);
        double dx = cur.X - _dragStartCursorPhysical.X;
        double dy = cur.Y - _dragStartCursorPhysical.Y;
        _dragMaxPointerDelta = Math.Max(_dragMaxPointerDelta, double.Hypot(dx, dy));

        // Do not jitter window position until pointer moves past normal-click threshold (5px)
        if (_dragMode == DragMode.Move && _dragMaxPointerDelta <= 5.0)
        {
            return;
        }

        double dpi = GetActualDpiScale();
        double minW = 120.0 * dpi;
        double minH = 46.0 * dpi;

        // River Vault shield locks its vertical card aspect ratio across all 4 corners!
        if (IsGiantCardShield && _dragMode != DragMode.Move)
        {
            double vaultRatio = _dragStartRectPhysical.Width / Math.Max(1.0, _dragStartRectPhysical.Height);
            ZicaResizeCorner corner = _dragMode switch
            {
                DragMode.ResizeTopLeft => ZicaResizeCorner.TopLeft,
                DragMode.ResizeTopRight => ZicaResizeCorner.TopRight,
                DragMode.ResizeBottomLeft => ZicaResizeCorner.BottomLeft,
                _ => ZicaResizeCorner.BottomRight
            };
            RectD locked = ZicaSnapEngine.ResizeCornerKeepingAspect(
                _dragStartRectPhysical,
                dx,
                dy,
                corner,
                aspectRatio: vaultRatio,
                minWidthPhysical: minW,
                maxWidthPhysical: 620.0 * dpi);
            ApplyPhysicalBounds(locked);
            return;
        }

        double l = _dragStartRectPhysical.Left;
        double t = _dragStartRectPhysical.Top;
        double w = _dragStartRectPhysical.Width;
        double h = _dragStartRectPhysical.Height;

        switch (_dragMode)
        {
            case DragMode.Move:
                l += dx;
                t += dy;
                break;

            case DragMode.ResizeRight:
                w = Math.Max(minW, w + dx);
                break;

            case DragMode.ResizeBottom:
                h = Math.Max(minH, h + dy);
                break;

            case DragMode.ResizeBottomRight:
                w = Math.Max(minW, w + dx);
                h = Math.Max(minH, h + dy);
                break;

            case DragMode.ResizeLeft:
                double newWL = Math.Max(minW, w - dx);
                l = _dragStartRectPhysical.Right - newWL;
                w = newWL;
                break;

            case DragMode.ResizeTop:
                double newHT = Math.Max(minH, h - dy);
                t = _dragStartRectPhysical.Bottom - newHT;
                h = newHT;
                break;

            case DragMode.ResizeTopLeft:
                double nwTL = Math.Max(minW, w - dx);
                double nhTL = Math.Max(minH, h - dy);
                l = _dragStartRectPhysical.Right - nwTL;
                t = _dragStartRectPhysical.Bottom - nhTL;
                w = nwTL;
                h = nhTL;
                break;

            case DragMode.ResizeTopRight:
                double nhTR = Math.Max(minH, h - dy);
                t = _dragStartRectPhysical.Bottom - nhTR;
                w = Math.Max(minW, w + dx);
                h = nhTR;
                break;

            case DragMode.ResizeBottomLeft:
                double nwBL = Math.Max(minW, w - dx);
                l = _dragStartRectPhysical.Right - nwBL;
                w = nwBL;
                h = Math.Max(minH, h + dy);
                break;
        }

        ApplyPhysicalBounds(new RectD(l, t, w, h));
    }

    private void OnOverlayMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_dragMode == DragMode.None) return;

        DragMode finishedMode = _dragMode;
        _dragMode = DragMode.None;
        ReleaseMouseCapture();
        UpdateInteractiveState();

        // Normal quick left-click on the Board mask OR River Vault closes it IMMEDIATELY (0ms)!
        if (!_explicitAdjustMode && finishedMode == DragMode.Move && _dragMaxPointerDelta <= 5.0)
        {
            TriggerRevealExit(immediate: true);
            e.Handled = true;
            return;
        }

        GeometryAdjusted?.Invoke(this, GetCurrentPhysicalRect());
        e.Handled = true;
    }

    private void OnOverlayMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!CanInteractDirectly) return;

        int steps = e.Delta > 0 ? 1 : -1;
        double dpi = GetActualDpiScale();
        RectD currentDip = GetCurrentPhysicalRect().ToDip(dpi);
        RectD scaledDip = ProportionalLayoutEngine.ScaleAroundCenter(currentDip, steps);
        ApplyPhysicalBounds(scaledDip.ToPhysical(dpi));

        GeometryAdjusted?.Invoke(this, GetCurrentPhysicalRect());
        e.Handled = true;
    }

    private void FinishAndClose()
    {
        if (_isClosed) return;
        _isClosed = true;
        try
        {
            Close();
        }
        catch
        {
            // Ignore duplicate close race
        }
    }

    private static string[] BuildLuckyRow(AppConfig config)
    {
        if (!config.RandomSymbols)
        {
            string chosen = LuckySymbolsCatalog.NormalizeGlyph(config.LuckySymbol);
            return [chosen, chosen, chosen, chosen, chosen];
        }

        string[] row = new string[5];
        for (int i = 0; i < 5; i++)
        {
            row[i] = LuckySymbolsCatalog.All[Random.Shared.Next(LuckySymbolsCatalog.All.Count)].Glyph;
        }
        return row;
    }

    private static Color ParseColor(string hex, Color fallback)
    {
        try
        {
            object? obj = ColorConverter.ConvertFromString(hex);
            return obj is Color c ? c : fallback;
        }
        catch
        {
            return fallback;
        }
    }
}
