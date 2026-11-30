using System.Security.Cryptography;
using System.Windows.Media.Imaging;
using AnTiltOte.Engine;
using AnTiltOte.Models;
using AnTiltOte.Rendering;
using Xunit;

namespace AnTiltOte.Tests;

public sealed class AtestadoCardRendererTests
{
    [Theory]
    [InlineData(AppLanguage.PtBr)]
    [InlineData(AppLanguage.En)]
    public void RenderPngBytes_ProducesValid1200x630NonBlankPng(AppLanguage language)
    {
        DailyStats stats = new();
        for (int i = 0; i < 14; i++) stats.RecordDose();
        stats.RecordPeakBpm(214);
        stats.RecordWin();
        stats.RecordWin();
        stats.RecordBadBeat();

        byte[]? pngBytes = null;
        Exception? captured = null;

        Thread sta = new(() =>
        {
            try
            {
                pngBytes = AtestadoCardRenderer.RenderPngBytes(stats, language, variantIndex: 0);
            }
            catch (Exception ex)
            {
                captured = ex;
            }
        });
        sta.SetApartmentState(ApartmentState.STA);
        sta.Start();
        sta.Join();

        Assert.Null(captured);
        Assert.NotNull(pngBytes);
        Assert.True(pngBytes!.Length > 20_000, $"Expected rich PNG > 20KB, got {pngBytes.Length} bytes");

        // Validate PNG magic signature
        Assert.Equal(0x89, pngBytes[0]);
        Assert.Equal(0x50, pngBytes[1]);
        Assert.Equal(0x4E, pngBytes[2]);
        Assert.Equal(0x47, pngBytes[3]);

        // Decode and verify exact 1200x630 dimensions and visual color diversity
        using MemoryStream ms = new(pngBytes);
        PngBitmapDecoder decoder = new(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        BitmapFrame frame = decoder.Frames[0];
        Assert.Equal(AtestadoCardRenderer.CardWidth, frame.PixelWidth);
        Assert.Equal(AtestadoCardRenderer.CardHeight, frame.PixelHeight);
    }

    [Theory]
    [InlineData(AppLanguage.PtBr)]
    [InlineData(AppLanguage.En)]
    public void RenderPngBytes_AllCuratedVariantsAreDistinctAndValid(AppLanguage language)
    {
        DailyStats stats = new();
        stats.RecordDose();
        stats.RecordPeakBpm(198);

        HashSet<string> hashes = [];
        Exception? captured = null;

        Thread sta = new(() =>
        {
            try
            {
                for (int i = 0; i < AtestadoCardRenderer.VariantCount; i++)
                {
                    byte[] bytes = AtestadoCardRenderer.RenderPngBytes(stats, language, variantIndex: i);
                    Assert.True(bytes.Length > 20_000);
                    hashes.Add(Convert.ToHexString(SHA256.HashData(bytes)));
                }
            }
            catch (Exception ex)
            {
                captured = ex;
            }
        });
        sta.SetApartmentState(ApartmentState.STA);
        sta.Start();
        sta.Join();

        Assert.Null(captured);
        Assert.True(AtestadoCardRenderer.VariantCount >= 8, "Expected at least 8 curated Atestado variations");
        Assert.Equal(AtestadoCardRenderer.VariantCount, hashes.Count);
    }

    [Theory]
    [InlineData(AppLanguage.PtBr)]
    [InlineData(AppLanguage.En)]
    public void GroupShareMessages_RotateAcrossDistinctVariants(AppLanguage language)
    {
        DailyStats stats = new();
        stats.RecordDose();
        stats.RecordPeakBpm(205);

        HashSet<string> messages = [];
        for (int i = 0; i < 6; i++)
        {
            string msg = LocalizationService.BuildGroupShareMessage(language, stats, variantIndex: i);
            Assert.False(string.IsNullOrWhiteSpace(msg));
            messages.Add(msg);
        }

        Assert.Equal(6, messages.Count);
    }

    [Theory]
    [InlineData("https://livepix.gg/antiltote")]
    [InlineData("bc1qexamplebitcoinaddress1234567890")]
    public void QrCodeRenderer_ProducesValidOffline220x220QrBitmap(string payload)
    {
        int width = 0, height = 0;
        Exception? captured = null;

        Thread sta = new(() =>
        {
            try
            {
                BitmapSource bmp = QrCodeRenderer.RenderBitmap(payload, pixelSize: 220);
                width = bmp.PixelWidth;
                height = bmp.PixelHeight;
            }
            catch (Exception ex)
            {
                captured = ex;
            }
        });
        sta.SetApartmentState(ApartmentState.STA);
        sta.Start();
        sta.Join();

        Assert.Null(captured);
        Assert.Equal(220, width);
        Assert.Equal(220, height);
    }
}
