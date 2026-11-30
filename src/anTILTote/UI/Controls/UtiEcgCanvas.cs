using System.Globalization;
using System.Windows;
using System.Windows.Media;
using AnTiltOte.Engine;
using AnTiltOte.Models;

namespace AnTiltOte.UI.Controls;

/// <summary>
/// GPU-accelerated 60fps real-time hospital ECG monitor control for the flagship "UTI · SOS River" theme.
/// Draws authentic scrolling P-QRS-T waveforms, fading phosphor trace, dynamic BPM readout,
/// phase alerts, and comic flatline + defibrillator flash ("⚡ AFASTA!").
/// </summary>
public sealed class UtiEcgCanvas : FrameworkElement
{
    private const int BufferSize = 180;
    private readonly double[] _samples = new double[BufferSize];
    private int _writeHead;
    private double _cardiacPhase;
    private double _sampleAccumulator;
    private double _heartPulseGlow;
    private bool _rPeakFiredInCycle;

    private UtiSnapshot _current = UtiTelemetryEngine.Evaluate(0.0, AppLanguage.PtBr);
    private AppLanguage _language = AppLanguage.PtBr;

    public event Action<UtiSnapshot>? HeartbeatPeakTriggered;

    public UtiSnapshot CurrentSnapshot => _current;

    public void Reset(AppLanguage language)
    {
        _language = language;
        Array.Clear(_samples);
        _writeHead = 0;
        _cardiacPhase = 0.0;
        _sampleAccumulator = 0.0;
        _heartPulseGlow = 0.0;
        _rPeakFiredInCycle = false;
        _current = UtiTelemetryEngine.Evaluate(0.0, language);
        InvalidateVisual();
    }

    public UtiSnapshot Advance(double deltaSeconds, double normalizedProgress, AppLanguage language)
    {
        _language = language;
        double dt = Math.Clamp(deltaSeconds, 0.001, 0.08);
        _current = UtiTelemetryEngine.Evaluate(normalizedProgress, language);

        _heartPulseGlow = Math.Max(0.0, _heartPulseGlow - (dt * 3.8));

        // Sample waveform smoothly at 90 samples/sec so trace scrolls effortlessly at 60fps
        const double sampleInterval = 1.0 / 90.0;
        _sampleAccumulator += dt;

        while (_sampleAccumulator >= sampleInterval)
        {
            _sampleAccumulator -= sampleInterval;

            if (_current.IsFlatline)
            {
                _samples[_writeHead] = 0.0;
            }
            else if (_current.Phase == UtiPhase.Defibrillator)
            {
                // Sharp shockwave spike during defibrillator discharge
                _samples[_writeHead] = Math.Sin(_writeHead * 1.35) * _current.DefibFlashIntensity;
            }
            else
            {
                double beatsPerSec = Math.Max(0.8, _current.Bpm / 60.0);
                double prevPhase = _cardiacPhase;
                _cardiacPhase += sampleInterval * beatsPerSec;
                if (_cardiacPhase >= 1.0)
                {
                    _cardiacPhase -= Math.Floor(_cardiacPhase);
                    _rPeakFiredInCycle = false;
                }

                // Trigger synchronized heartbeat audio right at R-wave peak (~0.305)
                if (!_rPeakFiredInCycle && (prevPhase < 0.305 && _cardiacPhase >= 0.305))
                {
                    _rPeakFiredInCycle = true;
                    _heartPulseGlow = 1.0;
                    HeartbeatPeakTriggered?.Invoke(_current);
                }

                _samples[_writeHead] = UtiTelemetryEngine.SampleEcgWaveform(
                    _cardiacPhase,
                    _current.AmplitudeScale,
                    isFlatline: false);
            }

            _writeHead = (_writeHead + 1) % BufferSize;
        }

        InvalidateVisual();
        return _current;
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth;
        double h = ActualHeight;
        if (w < 20 || h < 20)
        {
            return;
        }

        Color accent = ParseHex(_current.AccentHex, Color.FromRgb(16, 185, 129));
        bool isEmergency = _current.Phase is UtiPhase.Emergency or UtiPhase.Flatline;

        // 1. Hospital CRT/OLED background
        Color bgTop = isEmergency ? Color.FromRgb(26, 9, 14) : Color.FromRgb(6, 15, 13);
        Color bgBot = isEmergency ? Color.FromRgb(14, 6, 10) : Color.FromRgb(9, 13, 20);
        dc.DrawRoundedRectangle(
            new LinearGradientBrush(bgTop, bgBot, new Point(0, 0), new Point(0, 1)),
            null,
            new Rect(0, 0, w, h),
            10,
            10);

        // 2. Crisp hospital grid
        double gridStep = Math.Clamp(Math.Min(w, h) / 7.5, 10.0, 22.0);
        Pen minorPen = new(new SolidColorBrush(Color.FromArgb(24, accent.R, accent.G, accent.B)), 0.75);
        Pen majorPen = new(new SolidColorBrush(Color.FromArgb(46, accent.R, accent.G, accent.B)), 1.0);
        int colIdx = 0;
        for (double x = 0; x <= w; x += gridStep, colIdx++)
        {
            dc.DrawLine(colIdx % 4 == 0 ? majorPen : minorPen, new Point(x, 0), new Point(x, h));
        }
        int rowIdx = 0;
        for (double y = 0; y <= h; y += gridStep, rowIdx++)
        {
            dc.DrawLine(rowIdx % 4 == 0 ? majorPen : minorPen, new Point(0, y), new Point(w, y));
        }

        // 3. ECG Trace Area (middle band with headroom for top telemetry & bottom banner)
        double topMargin = Math.Clamp(h * 0.24, 16, 36);
        double bottomMargin = Math.Clamp(h * 0.24, 18, 34);
        double traceTop = topMargin;
        double traceHeight = Math.Max(14, h - topMargin - bottomMargin);
        double traceCenterY = traceTop + (traceHeight * 0.56);
        double ampPx = traceHeight * 0.44;
        double padX = Math.Clamp(w * 0.03, 6, 16);
        double traceWidth = Math.Max(10, w - (padX * 2));

        // Draw segmented phosphor trace (oldest fades out, newest glows bright)
        int gapWidth = 6;
        Point? leadPoint = null;

        for (int i = 0; i < BufferSize - 1; i++)
        {
            int idxA = (_writeHead + i) % BufferSize;
            int idxB = (_writeHead + i + 1) % BufferSize;

            // Leave authentic hospital sweep erase gap ahead of write head
            if (i < gapWidth)
            {
                continue;
            }

            double ageNorm = (double)(i - gapWidth) / (BufferSize - 1 - gapWidth);
            double x1 = padX + (traceWidth * ((double)idxA / (BufferSize - 1)));
            double x2 = padX + (traceWidth * ((double)idxB / (BufferSize - 1)));
            if (x2 < x1)
            {
                continue; // Wrap boundary
            }

            double y1 = traceCenterY - (_samples[idxA] * ampPx);
            double y2 = traceCenterY - (_samples[idxB] * ampPx);

            byte alphaGlow = (byte)Math.Clamp(ageNorm * 110, 12, 110);
            byte alphaCore = (byte)Math.Clamp(ageNorm * 255, 25, 255);

            Pen glowPen = new(new SolidColorBrush(Color.FromArgb(alphaGlow, accent.R, accent.G, accent.B)), 5.0)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            Pen corePen = new(new SolidColorBrush(Color.FromArgb(alphaCore, accent.R, accent.G, accent.B)), 2.1)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };

            Point p1 = new(x1, y1);
            Point p2 = new(x2, y2);
            dc.DrawLine(glowPen, p1, p2);
            dc.DrawLine(corePen, p1, p2);

            if (i == BufferSize - 2)
            {
                leadPoint = p2;
            }
        }

        // Bright glowing phosphor lead dot
        if (leadPoint.HasValue)
        {
            dc.DrawEllipse(
                new SolidColorBrush(Color.FromArgb(120, accent.R, accent.G, accent.B)),
                null,
                leadPoint.Value,
                6.5,
                6.5);
            dc.DrawEllipse(Brushes.White, null, leadPoint.Value, 2.8, 2.8);
        }

        // 4. Top Telemetry Header (ECG LEAD II + Pulsing Heart & BPM)
        double headerFontSize = Math.Clamp(h * 0.125, 9.5, 16.0);
        double bpmFontSize = Math.Clamp(h * 0.175, 12.0, 26.0);

        FormattedText leadFt = CreateText(
            _current.Phase == UtiPhase.Emergency ? "● UTI · SOS RIVER" : "● UTI · ECG II",
            headerFontSize,
            FontWeights.Bold,
            accent);
        dc.DrawText(leadFt, new Point(padX, Math.Max(4, topMargin * 0.22)));

        string bpmLabel = _current.IsFlatline || _current.Phase == UtiPhase.Defibrillator
            ? "--- BPM"
            : $"{_current.Bpm} BPM";

        byte heartAlpha = (byte)Math.Clamp(160 + (_heartPulseGlow * 95), 160, 255);
        FormattedText bpmFt = CreateText(
            $"♥ {bpmLabel}",
            bpmFontSize,
            FontWeights.Black,
            Color.FromArgb(heartAlpha, accent.R, accent.G, accent.B));
        dc.DrawText(bpmFt, new Point(w - padX - bpmFt.Width, Math.Max(2, topMargin * 0.10)));

        // 5. Bottom Dynamic Clinical Status Banner
        double statusFontSize = Math.Clamp(h * 0.12, 9.0, 15.5);
        Rect bannerRect = new(padX, h - bottomMargin + 2, traceWidth, Math.Max(14, bottomMargin - 6));
        dc.DrawRoundedRectangle(
            new SolidColorBrush(Color.FromArgb(145, 8, 12, 18)),
            new Pen(new SolidColorBrush(Color.FromArgb(115, accent.R, accent.G, accent.B)), 1.0),
            bannerRect,
            5,
            5);

        FormattedText statusFt = CreateText(_current.StatusText, statusFontSize, FontWeights.ExtraBold, Color.FromRgb(248, 250, 252));
        statusFt.MaxTextWidth = Math.Max(20, bannerRect.Width - 10);
        statusFt.Trimming = TextTrimming.CharacterEllipsis;
        statusFt.MaxLineCount = 1;
        double sx = bannerRect.Left + Math.Max(4, (bannerRect.Width - statusFt.Width) * 0.5);
        double sy = bannerRect.Top + Math.Max(0, (bannerRect.Height - statusFt.Height) * 0.5);
        dc.DrawText(statusFt, new Point(sx, sy));

        // 6. Defibrillator Flash ("⚡ AFASTA!")
        if (_current.DefibFlashIntensity > 0.01)
        {
            byte flashAlpha = (byte)Math.Clamp(_current.DefibFlashIntensity * 195, 0, 220);
            dc.DrawRoundedRectangle(
                new SolidColorBrush(Color.FromArgb(flashAlpha, 236, 253, 245)),
                null,
                new Rect(0, 0, w, h),
                10,
                10);

            string shockText = _language == AppLanguage.En ? "⚡ CLEAR!" : "⚡ AFASTA!";
            FormattedText shockFt = CreateText(
                shockText,
                Math.Clamp(h * 0.34, 18, 44),
                FontWeights.Black,
                Color.FromRgb(6, 78, 59));
            dc.DrawText(shockFt, new Point((w - shockFt.Width) * 0.5, (h - shockFt.Height) * 0.5));
        }
    }

    private static FormattedText CreateText(string text, double size, FontWeight weight, Color color)
    {
        return new FormattedText(
            text,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, weight, FontStretches.Normal),
            size,
            new SolidColorBrush(color),
            1.0);
    }

    private static Color ParseHex(string hex, Color fallback)
    {
        try
        {
            object? converted = ColorConverter.ConvertFromString(hex);
            return converted is Color c ? c : fallback;
        }
        catch
        {
            return fallback;
        }
    }
}
