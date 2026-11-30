using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AnTiltOte.Rendering;

public sealed record AnimatedImageFrame(BitmapSource Image, double DurationSeconds);

public sealed class AnimatedImageSequence
{
    public IReadOnlyList<AnimatedImageFrame> Frames { get; }
    public double TotalDurationSeconds { get; }

    public AnimatedImageSequence(IReadOnlyList<AnimatedImageFrame> frames)
    {
        Frames = frames;
        TotalDurationSeconds = Math.Max(0.04, frames.Sum(static f => f.DurationSeconds));
    }

    public BitmapSource GetFrameAt(double elapsedSeconds)
    {
        if (Frames.Count == 1)
        {
            return Frames[0].Image;
        }

        double t = elapsedSeconds % TotalDurationSeconds;
        double acc = 0.0;
        for (int i = 0; i < Frames.Count; i++)
        {
            acc += Frames[i].DurationSeconds;
            if (t <= acc)
            {
                return Frames[i].Image;
            }
        }
        return Frames[^1].Image;
    }
}

/// <summary>
/// Loads local PNG, JPG, WEBP, BMP, and animated GIF files strictly from disk (zero network)
/// with proper GIF frame compositing for silky 60fps playback.
/// </summary>
public static class GifFrameCache
{
    private static string? _cachedPath;
    private static DateTime _cachedWriteUtc;
    private static AnimatedImageSequence? _cachedSequence;

    public static AnimatedImageSequence? LoadLocal(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return null;
        }

        try
        {
            DateTime writeUtc = File.GetLastWriteTimeUtc(filePath);
            if (_cachedSequence is not null &&
                string.Equals(_cachedPath, filePath, StringComparison.OrdinalIgnoreCase) &&
                _cachedWriteUtc == writeUtc)
            {
                return _cachedSequence;
            }

            string resolvedPath = filePath!;
            AnimatedImageSequence? loaded = Path.GetExtension(resolvedPath).Equals(".gif", StringComparison.OrdinalIgnoreCase)
                ? LoadAnimatedGif(resolvedPath)
                : LoadStaticImage(resolvedPath);

            if (loaded is not null)
            {
                _cachedPath = filePath;
                _cachedWriteUtc = writeUtc;
                _cachedSequence = loaded;
            }
            return loaded;
        }
        catch
        {
            return null;
        }
    }

    private static AnimatedImageSequence? LoadStaticImage(string path)
    {
        BitmapImage bmp = new();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.UriSource = new Uri(path, UriKind.Absolute);
        bmp.EndInit();
        bmp.Freeze();
        return new AnimatedImageSequence([new AnimatedImageFrame(bmp, 1.0)]);
    }

    private static AnimatedImageSequence? LoadAnimatedGif(string path)
    {
        using FileStream stream = File.OpenRead(path);
        GifBitmapDecoder decoder = new(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        if (decoder.Frames.Count == 0)
        {
            return null;
        }

        int canvasW = decoder.Frames[0].PixelWidth;
        int canvasH = decoder.Frames[0].PixelHeight;
        if (decoder.Metadata is BitmapMetadata globalMeta)
        {
            canvasW = ReadMetaInt(globalMeta, "/logscrdesc/Width", canvasW);
            canvasH = ReadMetaInt(globalMeta, "/logscrdesc/Height", canvasH);
        }

        canvasW = Math.Max(1, canvasW);
        canvasH = Math.Max(1, canvasH);

        List<AnimatedImageFrame> composited = [];
        BitmapSource? previousCanvas = null;

        foreach (BitmapFrame rawFrame in decoder.Frames)
        {
            int left = 0, top = 0, delayCs = 8, disposal = 0;
            if (rawFrame.Metadata is BitmapMetadata meta)
            {
                left = ReadMetaInt(meta, "/imgdesc/Left", 0);
                top = ReadMetaInt(meta, "/imgdesc/Top", 0);
                delayCs = ReadMetaInt(meta, "/grctlext/Delay", 8);
                disposal = ReadMetaInt(meta, "/grctlext/Disposal", 0);
            }

            double delaySec = Math.Clamp((delayCs <= 1 ? 8 : delayCs) / 100.0, 0.02, 2.0);

            DrawingVisual dv = new();
            using (DrawingContext dc = dv.RenderOpen())
            {
                if (previousCanvas is not null)
                {
                    dc.DrawImage(previousCanvas, new Rect(0, 0, canvasW, canvasH));
                }
                dc.DrawImage(rawFrame, new Rect(left, top, rawFrame.PixelWidth, rawFrame.PixelHeight));
            }

            RenderTargetBitmap rtb = new(canvasW, canvasH, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();

            composited.Add(new AnimatedImageFrame(rtb, delaySec));

            // Disposal 2 = restore to background (clear); 3 = restore previous; 0/1 = keep
            if (disposal == 2)
            {
                previousCanvas = null;
            }
            else if (disposal != 3)
            {
                previousCanvas = rtb;
            }
        }

        return composited.Count > 0 ? new AnimatedImageSequence(composited) : null;
    }

    private static int ReadMetaInt(BitmapMetadata meta, string query, int fallback)
    {
        try
        {
            if (meta.ContainsQuery(query))
            {
                object? val = meta.GetQuery(query);
                if (val is not null)
                {
                    return Convert.ToInt32(val);
                }
            }
        }
        catch
        {
            // Ignore malformed GIF extension blocks
        }
        return fallback;
    }
}
