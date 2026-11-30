using System.Globalization;
using System.Windows;
using System.Windows.Media;
using AnTiltOte.Models;

namespace AnTiltOte.UI.Controls;

/// <summary>
/// 60fps GPU-rendered 5-reel vertical Raffle Spin / Slot Machine visual for "Reza Forte".
/// Each reel accelerates, scrolls smoothly through all 9 lucky symbols, decelerates with cubic ease,
/// and locks left-to-right with an elastic pop & glow flash!
/// </summary>
public sealed class LuckyRaffleCanvas : FrameworkElement
{
    private static readonly string[] Pool = LuckySymbolsCatalog.All.Select(static s => s.Glyph).ToArray();
    private static readonly double[] LockProgressThresholds = [0.22, 0.36, 0.50, 0.64, 0.80];

    private string[] _targetSymbols = ["🍀", "🍀", "🍀", "🍀", "🍀"];
    private int[] _targetPoolIndices = [0, 0, 0, 0, 0];
    private readonly double[] _reelSpinTotals = [14.0, 20.0, 26.0, 32.0, 41.0];
    private readonly double[] _reelPositions = new double[5];
    private readonly bool[] _reelLocked = new bool[5];
    private readonly double[] _lockPopAge = new double[5];

    private SymbolStyle _style = SymbolStyle.Neon;
    private double _elapsedSeconds;
    private double _lastTickSoundSeconds = -1.0;

    public event Action? ReelTickTriggered;
    public event Action<int>? ReelLockedTriggered;

    public void Configure(string[] targetSymbols, SymbolStyle style, bool instantLocked = false)
    {
        _style = style;
        _targetSymbols = targetSymbols.Length == 5 ? targetSymbols : ["🍀", "🍀", "🍀", "🍀", "🍀"];
        _elapsedSeconds = 0.0;
        _lastTickSoundSeconds = -1.0;

        for (int i = 0; i < 5; i++)
        {
            int idx = Array.IndexOf(Pool, _targetSymbols[i]);
            _targetPoolIndices[i] = idx >= 0 ? idx : 0;
            // Make total travel land cleanly on the target symbol index
            double baseSpins = 12 + (i * 6) + (i == 4 ? 5 : 0);
            _reelSpinTotals[i] = (baseSpins * Pool.Length) + _targetPoolIndices[i];
            _reelPositions[i] = instantLocked ? _reelSpinTotals[i] : 0.0;
            _reelLocked[i] = instantLocked;
            _lockPopAge[i] = instantLocked ? 1.0 : 0.0;
        }

        InvalidateVisual();
    }

    public void Advance(double deltaSeconds, double normalizedProgress, bool manualMode, bool allowAudio)
    {
        double dt = Math.Clamp(deltaSeconds, 0.001, 0.08);
        _elapsedSeconds += dt;

        // In manual mode, run a crisp 4.2s raffle spin and then hold the jackpot glow
        double p = manualMode
            ? Math.Clamp(_elapsedSeconds / 4.2, 0.0, 1.0)
            : Math.Clamp(normalizedProgress, 0.0, 1.0);

        bool anySpinning = false;

        for (int i = 0; i < 5; i++)
        {
            double lockAt = LockProgressThresholds[i];
            if (p >= lockAt)
            {
                _reelPositions[i] = _reelSpinTotals[i];
                if (!_reelLocked[i])
                {
                    _reelLocked[i] = true;
                    _lockPopAge[i] = 0.0;
                    if (allowAudio)
                    {
                        ReelLockedTriggered?.Invoke(i);
                    }
                }
                else
                {
                    _lockPopAge[i] = Math.Min(1.0, _lockPopAge[i] + (dt * 3.8));
                }
            }
            else
            {
                anySpinning = true;
                double localT = Math.Clamp(p / lockAt, 0.0, 1.0);
                // Smooth cubic deceleration like a weighted mechanical prize wheel
                double eased = 1.0 - Math.Pow(1.0 - localT, 3.0);
                _reelPositions[i] = eased * _reelSpinTotals[i];
            }
        }

        if (anySpinning && allowAudio && (_elapsedSeconds - _lastTickSoundSeconds) >= 0.085)
        {
            _lastTickSoundSeconds = _elapsedSeconds;
            ReelTickTriggered?.Invoke();
        }

        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth;
        double h = ActualHeight;
        if (w < 24 || h < 20) return;

        (Color fg, Color accent) = _style switch
        {
            SymbolStyle.Gold => (Color.FromRgb(254, 240, 138), Color.FromRgb(245, 158, 11)),
            SymbolStyle.Neon => (Color.FromRgb(110, 231, 183), Color.FromRgb(16, 185, 129)),
            SymbolStyle.Red => (Color.FromRgb(254, 202, 202), Color.FromRgb(239, 68, 68)),
            _ => (Color.FromRgb(248, 250, 252), Color.FromRgb(148, 163, 184))
        };

        // Outer sleek machine housing
        dc.DrawRoundedRectangle(
            new LinearGradientBrush(Color.FromRgb(17, 22, 34), Color.FromRgb(9, 12, 19), new Point(0, 0), new Point(0, 1)),
            null,
            new Rect(0, 0, w, h),
            10,
            10);

        double padX = Math.Clamp(w * 0.025, 6, 14);
        double padY = Math.Clamp(h * 0.10, 5, 12);
        double gap = Math.Clamp(w * 0.015, 4, 10);
        double reelW = Math.Max(14, (w - (padX * 2) - (gap * 4)) / 5.0);
        double reelH = Math.Max(16, h - (padY * 2));
        double symFontSize = Math.Clamp(Math.Min(reelH * 0.58, reelW * 0.64), 13.0, 58.0);

        bool allLocked = _reelLocked[4];

        for (int i = 0; i < 5; i++)
        {
            double rx = padX + (i * (reelW + gap));
            Rect reelRect = new(rx, padY, reelW, reelH);

            bool locked = _reelLocked[i];
            double popIntensity = locked ? Math.Sin((1.0 - _lockPopAge[i]) * Math.PI) : 0.0;
            double jackpotPulse = allLocked ? (0.5 + (0.5 * Math.Sin((_elapsedSeconds * 7.5) + (i * 0.6)))) : 0.0;

            Color reelBorderColor = locked
                ? Color.FromArgb((byte)Math.Clamp(165 + (popIntensity * 90) + (jackpotPulse * 65), 140, 255), accent.R, accent.G, accent.B)
                : Color.FromArgb(95, 71, 85, 105);

            // Individual reel slot drum backdrop
            dc.DrawRoundedRectangle(
                new LinearGradientBrush(Color.FromRgb(11, 15, 24), Color.FromRgb(22, 30, 46), new Point(0, 0), new Point(0, 1)),
                new Pen(new SolidColorBrush(reelBorderColor), locked ? 1.8 : 1.1),
                reelRect,
                7,
                7);

            // Lock glow flash inside reel
            if (popIntensity > 0.02 || (allLocked && jackpotPulse > 0.1))
            {
                byte glowA = (byte)Math.Clamp((popIntensity * 85) + (jackpotPulse * 30), 0, 110);
                dc.DrawRoundedRectangle(
                    new SolidColorBrush(Color.FromArgb(glowA, accent.R, accent.G, accent.B)),
                    null,
                    reelRect,
                    7,
                    7);
            }

            // Clip scrolling symbols strictly inside the reel window
            dc.PushClip(new RectangleGeometry(reelRect, 7, 7));

            double pos = _reelPositions[i];
            int baseIdx = (int)Math.Floor(pos);
            double frac = pos - baseIdx;
            double itemSpacing = reelH * 0.88;

            // Render previous, current, and next symbol in the vertical drum
            for (int offset = -1; offset <= 1; offset++)
            {
                int poolIndex = ((baseIdx + offset) % Pool.Length + Pool.Length) % Pool.Length;
                string glyph = Pool[poolIndex];

                double yCenter = reelRect.Top + (reelH * 0.5) + ((offset - frac) * itemSpacing);
                double distNorm = Math.Abs(yCenter - (reelRect.Top + (reelH * 0.5))) / Math.Max(1.0, reelH * 0.65);
                double alpha = Math.Clamp(1.0 - (distNorm * 0.78), 0.15, 1.0);

                // Subtle elastic bounce on lock
                double scale = 1.0 + (locked && offset == 0 ? (popIntensity * 0.22) : 0.0);
                double drawSize = symFontSize * scale;

                bool isEmoji = glyph.EnumerateRunes().Any(static r => r.Value > 0xFFFF);
                Typeface tf = new(
                    new FontFamily(isEmoji ? "Segoe UI Emoji" : "Segoe UI Symbol"),
                    FontStyles.Normal,
                    FontWeights.Bold,
                    FontStretches.Normal);

                FormattedText ft = new(
                    glyph,
                    CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,
                    tf,
                    drawSize,
                    new SolidColorBrush(Color.FromArgb((byte)(alpha * 255), fg.R, fg.G, fg.B)),
                    1.0);

                double gx = reelRect.Left + ((reelW - ft.Width) * 0.5);
                double gy = yCenter - (ft.Height * 0.5);
                dc.DrawText(ft, new Point(gx, gy));
            }

            // Cylindrical drum shading top & bottom
            double shadeH = reelH * 0.24;
            dc.DrawRectangle(
                new LinearGradientBrush(Color.FromArgb(165, 6, 8, 13), Color.FromArgb(0, 6, 8, 13), new Point(0, 0), new Point(0, 1)),
                null,
                new Rect(reelRect.Left, reelRect.Top, reelW, shadeH));
            dc.DrawRectangle(
                new LinearGradientBrush(Color.FromArgb(0, 6, 8, 13), Color.FromArgb(165, 6, 8, 13), new Point(0, 0), new Point(0, 1)),
                null,
                new Rect(reelRect.Left, reelRect.Bottom - shadeH, reelW, shadeH));

            dc.Pop();
        }
    }
}
