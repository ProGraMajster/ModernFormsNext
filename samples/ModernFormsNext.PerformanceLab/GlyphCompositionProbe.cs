using System.Drawing;
using System.Security.Cryptography;
using System.Text.Json;
using SkiaSharp;

namespace ModernFormsNext.PerformanceLab;

/// <summary>Compares alternate glyph composition paths on matched offscreen targets.</summary>
internal static class GlyphCompositionProbe
{
    private static readonly SKColor Background = new(63, 91, 157);
    private static readonly SKColor Foreground = SKColors.White;
    private static readonly SKPoint Origin = new(11, 13);
    private const int Width = 172, Height = 82;
    private const int LabelWidth = 144, LabelHeight = 48;
    private const string Text = "Original text • Ág";

    internal static int Run(string backend, string output)
    {
        if (backend is not ("software" or "wgl" or "angle"))
            throw new ArgumentException("Choose software, wgl, or angle.");

        using var receipt = new FileStream(output, FileMode.CreateNew);
        using var window = backend == "software" ? null : new QualificationWindow(show: false);
        using IQualificationGlContext? device = backend switch {
            "wgl" => new WglQualificationContext(window!.Dc),
            "angle" => new AngleQualificationContext(window!.Handle),
            _ => null
        };
        using var gl = device is null ? null : device.UsesGles
            ? GRGlInterface.CreateGles(device.Resolve)
            : GRGlInterface.CreateOpenGl(device.Resolve);
        using var context = gl is null ? null : GRContext.CreateGl(gl);
        if (device is not null && context is null)
            throw new InvalidOperationException("The selected Ganesh context could not be created.");

        using var typeface = SKTypeface.FromFamilyName("Segoe UI") ?? throw new InvalidOperationException("Segoe UI is unavailable.");
        using var srgb = SKColorSpace.CreateSrgb();
        using var linear = SKColorSpace.CreateSrgbLinear();
        var rows = new List<Result>();
        var baseline = new Variant("framework", SKColorType.Rgba8888, SKAlphaType.Opaque);
        Measure(baseline, null);
        Measure(baseline with { Name = "bgra-target", Color = SKColorType.Bgra8888 }, null);
        Measure(baseline with { Name = "premul-target", Alpha = SKAlphaType.Premul }, null);
        Measure(baseline with { Name = "srgb-target" }, srgb);
        Measure(baseline with { Name = "linear-target" }, linear);
        Measure(baseline with { Name = "srgb-matched-source", MatchSourceColor = true }, srgb);
        Measure(baseline with { Name = "linear-matched-source", MatchSourceColor = true }, linear);
        Measure(baseline with { Name = "rgba-source", SourceColor = SKColorType.Rgba8888 }, null);
        Measure(baseline with { Name = "opaque-source", SourceAlpha = SKAlphaType.Opaque }, null);
        Measure(baseline with { Name = "linear-sampling", Sampling = SKFilterMode.Linear }, null);
        Measure(baseline with { Name = "src-blend", Blend = SKBlendMode.Src }, null);
        Measure(baseline with { Name = "fractional-origin", XShift = .25f }, null);
        Measure(baseline with { Name = "fractional-origin-linear-sampling", XShift = .25f, Sampling = SKFilterMode.Linear }, null);
        Measure(baseline with { Name = "coverage-only", Alpha = SKAlphaType.Premul, Transparent = true }, null);

        var font = baseline with { Name = "font-control", Edging = SKFontEdging.SubpixelAntialias };
        Measure(font, null);
        Measure(font with { Name = "grayscale-edging", Edging = SKFontEdging.Antialias }, null);
        Measure(font with { Name = "aliased-edging", Edging = SKFontEdging.Alias }, null);
        Measure(font with { Name = "no-hinting", Hinting = SKFontHinting.None }, null);
        Measure(font with { Name = "full-hinting", Hinting = SKFontHinting.Full }, null);
        Measure(font with { Name = "no-subpixel-positioning", Subpixel = false }, null);
        Measure(font with { Name = "fractional-font-origin", XShift = .25f }, null);
        Measure(font with { Name = "fractional-font-origin-no-subpixel", XShift = .25f, Subpixel = false }, null);

        JsonSerializer.Serialize(receipt, new {
            Backend = backend, Skia = SkiaSharpVersion.Native.ToString(), typeface.FamilyName,
            Text, Width, Height, Cases = rows
        }, new JsonSerializerOptions { WriteIndented = true });
        return 0;

        void Measure(Variant variant, SKColorSpace? colorSpace)
        {
            var info = new SKImageInfo(Width, Height, variant.Color, variant.Alpha, colorSpace);
            using var raster = new SKBitmap(new SKImageInfo(LabelWidth, LabelHeight, variant.SourceColor ?? SKImageInfo.PlatformColorType,
                variant.SourceAlpha, variant.MatchSourceColor ? colorSpace : null));
            using (var canvas = new SKCanvas(raster))
                DrawGlyphs(canvas, typeface, variant);
            using var image = SKImage.FromBitmap(raster) ?? throw new InvalidOperationException("Could not snapshot the raster label.");
            using var reference = CreateSurface(info, context);
            using var direct = CreateSurface(info, context);
            if (reference is null || direct is null) {
                rows.Add(new(variant.Name, "unsupported-target", null, null, null, null));
                return;
            }

            var x = Origin.X + variant.XShift;
            reference.Canvas.Clear(variant.Transparent ? SKColors.Transparent : SKColors.DarkSlateGray);
            using var paint = new SKPaint { BlendMode = variant.Blend };
            reference.Canvas.DrawImage(image, x, Origin.Y, new SKSamplingOptions(variant.Sampling), paint);
            direct.Canvas.Clear(variant.Transparent ? SKColors.Transparent : SKColors.DarkSlateGray);
            direct.Canvas.Save();
            direct.Canvas.ClipRect(new SKRect(x, Origin.Y, x + LabelWidth, Origin.Y + LabelHeight));
            direct.Canvas.Translate(x, Origin.Y);
            DrawGlyphs(direct.Canvas, typeface, variant);
            direct.Canvas.Restore();

            byte[] expected = Read(reference, context, colorSpace);
            byte[] observed = Read(direct, context, colorSpace);
            var expectedMask = GlyphMask(expected);
            var observedMask = GlyphMask(observed);
            rows.Add(new(variant.Name, "measured", Compare(expected, observed), Compare(expectedMask, observedMask),
                Hash(expected), Hash(observed)));
        }
    }

    private static void DrawGlyphs(SKCanvas canvas, SKTypeface typeface, Variant variant)
    {
        canvas.Clear(variant.Transparent ? SKColors.Transparent : Background);
        if (variant.Edging is null) {
            canvas.DrawText(Text, typeface, 16, new Rectangle(4, 4, 132, 40), Foreground, ContentAlignment.MiddleLeft);
            return;
        }

        using var font = new SKFont(typeface, 16) { Edging = variant.Edging.Value, Hinting = variant.Hinting, Subpixel = variant.Subpixel };
        using var paint = new SKPaint { Color = Foreground, IsAntialias = true };
        canvas.DrawText(Text, 4, 29, SKTextAlign.Left, font, paint);
    }

    private static SKSurface? CreateSurface(SKImageInfo info, GRContext? context)
        => context is null ? SKSurface.Create(info) : SKSurface.Create(context, true, info, 0);

    private static byte[] Read(SKSurface surface, GRContext? context, SKColorSpace? colorSpace)
    {
        if (context is not null) {
            context.Flush(surface);
            context.Submit(true);
            if (context.IsAbandoned)
                throw new InvalidOperationException("The offscreen context became unavailable.");
        }
        using var bitmap = new SKBitmap(new SKImageInfo(Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul, colorSpace));
        if (!surface.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0))
            throw new InvalidOperationException("Could not read the composition target.");
        return bitmap.Bytes;
    }

    private static byte[] GlyphMask(byte[] pixels)
    {
        // A luminance-independent bright ink mask keeps threshold observations separate from exact pixels.
        var mask = new byte[pixels.Length];
        for (int i = 0; i < pixels.Length; i += 4) {
            if (pixels[i] > 170 && pixels[i + 1] > 185 && pixels[i + 2] > 190)
                mask[i] = 255;
        }
        return mask;
    }

    private static Differences Compare(byte[] expected, byte[] observed)
    {
        int pixels = 0, channels = 0, max = 0;
        for (int i = 0; i < expected.Length; i += 4) {
            bool unequal = false;
            for (int c = 0; c < 4; c++) {
                int difference = Math.Abs(expected[i + c] - observed[i + c]);
                if (difference == 0) continue;
                channels++;
                max = Math.Max(max, difference);
                unequal = true;
            }
            if (unequal) pixels++;
        }
        return new(pixels, channels, max);
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    private sealed record Variant(string Name, SKColorType Color, SKAlphaType Alpha, bool MatchSourceColor = false,
        SKColorType? SourceColor = null, SKAlphaType SourceAlpha = SKAlphaType.Premul,
        SKFilterMode Sampling = SKFilterMode.Nearest, SKBlendMode Blend = SKBlendMode.SrcOver,
        float XShift = 0, SKFontEdging? Edging = null, SKFontHinting Hinting = SKFontHinting.Normal, bool Subpixel = true,
        bool Transparent = false);
    private sealed record Result(string Name, string Status, Differences? Exact, Differences? InkMask, string? RasterSha256, string? DirectSha256);
    private sealed record Differences(int Pixels, int Channels, int MaximumChannelDifference);
}
