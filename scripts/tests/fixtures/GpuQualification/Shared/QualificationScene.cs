using SkiaSharp;

namespace ModernFormsNext.GpuQualification;

/// <summary>Identical canvas commands for the raster reference and each hardware target.</summary>
internal sealed class QualificationScene : IDisposable
{
    private static readonly SKColor Background = new(21, 30, 48);
    private static readonly SKColor ProofColor = new(38, 208, 120);
    private readonly SKTypeface typeface;
    private readonly SKFont font;
    private readonly SKPaint paint = new() { IsAntialias = true };
    private readonly SKPaint gradientPaint = new() { IsAntialias = true };
    private readonly SKShader gradient = SKShader.CreateLinearGradient(new(4, 0), new(92, 48),
        [new SKColor(51, 117, 219), new SKColor(161, 72, 211)], null, SKShaderTileMode.Clamp);
    private readonly SKTextBlob title, row;
    private readonly SKPath shape;
    private readonly SKImage image;
    private readonly int cards;

    internal QualificationScene(int cards)
    {
        this.cards = cards;
        typeface = SKTypeface.FromFamilyName("sans-serif") ?? SKTypeface.Default;
        font = new SKFont(typeface, 15) { Edging = SKFontEdging.Antialias };
        title = SKTextBlob.Create("ModernFormsNext 2.0", font) ?? throw new InvalidOperationException("Title glyphs are unavailable.");
        row = SKTextBlob.Create("Collection item 0128", font) ?? throw new InvalidOperationException("Row glyphs are unavailable.");
        using var builder = new SKPathBuilder();
        builder.MoveTo(0, 0);
        builder.LineTo(31, 18);
        builder.LineTo(3, 32);
        builder.Close();
        shape = builder.Detach();
        gradientPaint.Shader = gradient;
        using var bitmap = new SKBitmap(32, 32, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(new SKColor(235, 106, 53));
            paint.Color = new SKColor(42, 97, 179);
            canvas.DrawCircle(16, 16, 11, paint);
        }
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        image = SKImage.FromEncodedData(png);
    }

    internal void Draw(SKCanvas canvas, int width, int height, int frame)
    {
        canvas.Clear(Background);
        paint.Color = ProofColor;
        canvas.DrawRect(4, 4, 16, 16, paint);
        paint.Color = SKColors.White;
        canvas.DrawText(title, 26, 23, paint);
        canvas.Save();
        canvas.ClipRect(new SKRect(12, 34, width - 12, height - 12));
        int columns = Math.Max(1, (width - 24) / 100);
        int phase = frame % 48;
        for (int i = 0; i < cards; i++)
        {
            int x = 12 + i % columns * 100;
            int y = 39 + i / columns * 45 - phase;
            if (y + 44 <= 34 || y >= height - 12) continue;
            canvas.Save();
            canvas.Translate(x, y);
            canvas.DrawRoundRect(new SKRect(1, 0, 98, 44), 6, 6, gradientPaint);
            canvas.DrawImage(image, new SKRect(3, 5, 35, 37), new SKSamplingOptions(SKFilterMode.Linear));
            paint.Color = new SKColor(8, 28, 68, 162);
            canvas.DrawRect(33, 20, 65, 23, paint);
            paint.Color = SKColors.White;
            canvas.Save();
            canvas.ClipRect(new SKRect(38, 0, 96, 43));
            canvas.DrawText(row, 38, 32, paint);
            canvas.Restore();
            paint.Color = new SKColor(247, 212, 84, 156);
            canvas.Translate(35 + phase % 25, 3);
            canvas.DrawPath(shape, paint);
            canvas.Restore();
        }
        canvas.Restore();
    }

    internal static void VerifyTarget(SKSurface surface)
    {
        // This readback runs before timing. It exercises the actual wrapped target.
        using var sample = new SKBitmap(1, 1, SKColorType.Rgba8888, SKAlphaType.Opaque);
        if (!surface.ReadPixels(sample.Info, sample.GetPixels(), sample.RowBytes, 8, 8) ||
            sample.GetPixel(0, 0) != ProofColor)
            throw new InvalidOperationException("The presented target did not contain the expected pixels.");
    }

    public void Dispose()
    {
        image.Dispose();
        shape.Dispose();
        row.Dispose();
        title.Dispose();
        gradientPaint.Dispose();
        gradient.Dispose();
        paint.Dispose();
        font.Dispose();
        // Skia may return its shared default fallback.
        if (!ReferenceEquals(typeface, SKTypeface.Default)) typeface.Dispose();
    }
}
