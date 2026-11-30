using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QRCoder;

namespace AnTiltOte.Rendering;

/// <summary>
/// 100% offline ISO/IEC 18004 QR Code vector renderer via QRCoder (MIT) + WPF RenderTargetBitmap.
/// Zero network calls; scans cleanly on every smartphone camera (Pix, LivePix, Ko-fi, and Crypto wallets).
/// </summary>
public static class QrCodeRenderer
{
    public static BitmapSource RenderBitmap(string payload, int pixelSize = 220)
    {
        if (string.IsNullOrWhiteSpace(payload))
        {
            throw new ArgumentException("QR payload cannot be empty.", nameof(payload));
        }

        using QRCodeGenerator generator = new();
        using QRCodeData data = generator.CreateQrCode(payload.Trim(), QRCodeGenerator.ECCLevel.M);

        int moduleCount = data.ModuleMatrix.Count;
        int quietModules = 2;
        int totalModules = moduleCount + (quietModules * 2);
        double cellSize = (double)pixelSize / totalModules;

        DrawingVisual visual = new();
        using (DrawingContext dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, pixelSize, pixelSize));

            SolidColorBrush darkBrush = new(Color.FromRgb(15, 23, 42));
            darkBrush.Freeze();

            for (int row = 0; row < moduleCount; row++)
            {
                for (int col = 0; col < moduleCount; col++)
                {
                    if (data.ModuleMatrix[row][col])
                    {
                        double x = (col + quietModules) * cellSize;
                        double y = (row + quietModules) * cellSize;
                        // Slight 0.35px overlap avoids hairline anti-alias gaps between adjacent modules
                        dc.DrawRectangle(darkBrush, null, new Rect(x, y, cellSize + 0.35, cellSize + 0.35));
                    }
                }
            }
        }

        RenderTargetBitmap rtb = new(pixelSize, pixelSize, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);
        rtb.Freeze();
        return rtb;
    }
}
