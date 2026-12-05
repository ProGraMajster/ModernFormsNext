using System.Diagnostics;
using System.Reflection;
using SkiaSharp;
using Topten.RichTextKit;

namespace ModernFormsNext.GpuQualification;

internal sealed record GraphiteObservation(string Workload, string ManagedSkia, double InitializationMs,
    double SubmissionAndReadbackMs, bool DeviceLost, long BudgetLimitBytes, long BudgetedAfterReadbackBytes,
    long BudgetedAfterCleanupBytes, PixelComparison[] WithoutImageProvider, PixelComparison[] WithImageProvider);

internal sealed record PixelComparison(string Feature, int Pixels, int PixelsDifferingOver16,
    int MaximumChannelDifference);

/// <summary>Compares a private Graphite Vulkan target with the same commands rendered into raster.</summary>
internal static class GraphiteProbe
{
    private static readonly SKImageInfo Target = new(512, 512, SKColorType.Rgba8888, SKAlphaType.Premul);
    private const int Budget = 32 * 1024 * 1024;
    private static readonly (string Name, SKRectI Area)[] Regions = [
        ("gradient-and-clipped-cards", new(12, 34, 412, 398)),
        ("encoded-image", new(16, 44, 44, 75)),
        ("direct-text", new(26, 4, 280, 28)),
        ("direct-emoji", new(16, 417, 49, 452)),
        ("rich-text", new(60, 422, 340, 452)),
        ("cached-bitmap", new(18, 468, 79, 505)),
        ("image-filter", new(94, 459, 181, 505))
    ];

    internal static GraphiteObservation Run(SKGraphiteVkBackendContext backend, long started, Action<string, SKData> save)
    {
        using var context = SKGraphiteContext.CreateVulkan(backend)
            ?? throw new InvalidOperationException("The released SkiaSharp asset could not create Graphite Vulkan.");
        if (context.Backend != SKGraphiteBackend.Vulkan)
            throw new InvalidOperationException("The initialized Graphite backend is not Vulkan.");
        context.MaxBudgetedBytes = Budget;
        using var scene = new QualificationScene(32);
        using var raster = new SKBitmap(Target);
        using (var canvas = new SKCanvas(raster)) Draw(scene, canvas);

        double initialization = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        (PixelComparison[] pixels, double time, long budgeted) direct;
        (PixelComparison[] pixels, double time, long budgeted) uploaded;
        using (var recorder = context.CreateRecorder(Budget)
            ?? throw new InvalidOperationException("Graphite could not allocate a recorder."))
            direct = Render(context, recorder, scene, raster, "graphite-direct", save);

        using (var imageCache = new SKGraphiteImageCache())
        using (var recorder = context.CreateRecorder(Budget, imageCache.FindOrCreate, imageCache.Dispose)
            ?? throw new InvalidOperationException("Graphite could not allocate an image-provider recorder."))
            uploaded = Render(context, recorder, scene, raster, "graphite-uploaded", save);

        // Release all client views before checking the context's own resource cache.
        context.PerformDeferredCleanup(TimeSpan.Zero);
        context.FreeGpuResources();
        Save("raster", raster, save);
        var managed = typeof(SKCanvas).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
        return new("s02-graphite-canvas-v1", managed, initialization, uploaded.time,
            context.IsDeviceLost, context.MaxBudgetedBytes, uploaded.budgeted, context.CurrentBudgetedBytes,
            direct.pixels, uploaded.pixels);
    }

    private static (PixelComparison[] Pixels, double Time, long Budgeted) Render(SKGraphiteContext context,
        SKGraphiteRecorder recorder, QualificationScene scene, SKBitmap raster, string name, Action<string, SKData> save)
    {
        using var surface = SKSurface.Create(recorder, Target)
            ?? throw new InvalidOperationException("Graphite could not allocate an offscreen surface.");
        long started = Stopwatch.GetTimestamp();
        Draw(scene, surface.Canvas);
        using var recording = recorder.Snap()
            ?? throw new InvalidOperationException("Graphite Snap returned no recording.");
        var status = context.InsertRecording(recording);
        if (status != SKGraphiteInsertStatus.Success)
            throw new InvalidOperationException($"Graphite InsertRecording failed: {status}.");
        SubmitAndDrain(context);
        using var rendered = ReadPixels(context, surface);
        double time = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        if (rendered.GetPixel(8, 8) != raster.GetPixel(8, 8))
            throw new InvalidOperationException("The Graphite proof pixel differs from the raster reference.");
        Save(name, rendered, save);
        return (Regions.Select(region => Compare(region.Name, region.Area, raster, rendered)).ToArray(),
            time, context.CurrentBudgetedBytes);
    }

    private static void Draw(QualificationScene scene, SKCanvas canvas)
    {
        scene.Draw(canvas, Target.Width, Target.Height, 0);
        const int smile = 0x1F642;
        using var emojiTypeface = SKFontManager.Default.MatchCharacter(smile)
            ?? throw new InvalidOperationException("The platform emoji glyph is unavailable.");
        using var emojiFont = new SKFont(emojiTypeface, 24);
        if (emojiFont.GetGlyph(smile) == 0) throw new InvalidOperationException("The emoji font returned a missing glyph.");
        using var paint = new SKPaint { Color = SKColors.White, IsAntialias = true };
        canvas.DrawText(char.ConvertFromUtf32(smile), 16, 444, SKTextAlign.Left, emojiFont, paint);

        var text = new TextBlock();
        text.AddText("RichTextKit: office  Zażółć  العربية  🙂", new Style {
            FontFamily = "sans-serif", FontSize = 17, TextColor = SKColors.White
        });
        text.Paint(canvas, new SKPoint(60, 422), new TextPaintOptions { Edging = SKFontEdging.SubpixelAntialias });

        // Match the framework's CPU-owned control back buffer before compositing it into the target.
        using var cached = new SKBitmap(new SKImageInfo(60, 36, SKImageInfo.PlatformColorType, SKAlphaType.Premul));
        using (var cacheCanvas = new SKCanvas(cached)) {
            cacheCanvas.Clear(new SKColor(28, 180, 122));
            paint.Color = new(246, 211, 71);
            cacheCanvas.DrawCircle(31, 18, 12, paint);
        }
        canvas.DrawBitmap(cached, 18, 468, new SKSamplingOptions(SKFilterMode.Nearest));
        using var blur = SKImageFilter.CreateBlur(4, 4);
        paint.ImageFilter = blur;
        paint.Color = new(239, 76, 158);
        canvas.DrawRoundRect(new(113, 466, 155, 497), 4, 4, paint);
    }

    private static void SubmitAndDrain(SKGraphiteContext context)
    {
        // This is a private diagnostic readback. A present path must use explicit GPU synchronization.
        if (!context.Submit(new SKGraphiteSubmitInfo { Sync = true }) || context.IsDeviceLost)
            throw new InvalidOperationException("Graphite submit failed or the Vulkan device was lost.");
    }

    private static SKBitmap ReadPixels(SKGraphiteContext context, SKSurface surface)
    {
        SKBitmap? result = null;
        Exception? copyError = null;
        try {
            context.RequestReadPixels(surface, Target, new SKRectI(0, 0, Target.Width, Target.Height), read => {
                try { result = read?.ToBitmap(); }
                catch (Exception error) { copyError = error; }
            });
            SubmitAndDrain(context);
            context.CheckAsyncWorkCompletion();
            return result ?? throw new InvalidOperationException("Graphite asynchronous readback produced no pixels.", copyError);
        }
        catch {
            result?.Dispose();
            throw;
        }
    }

    private static void Save(string name, SKBitmap bitmap, Action<string, SKData> save)
    {
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new InvalidOperationException($"Could not encode the {name} capture.");
        save(name, png);
    }

    private static PixelComparison Compare(string name, SKRectI region, SKBitmap raster, SKBitmap graphite)
    {
        int count = 0, maximum = 0;
        for (int y = region.Top; y < region.Bottom; y++) {
            for (int x = region.Left; x < region.Right; x++) {
                SKColor expected = raster.GetPixel(x, y), actual = graphite.GetPixel(x, y);
                int delta = Math.Max(Math.Max(Math.Abs(expected.Red - actual.Red), Math.Abs(expected.Green - actual.Green)),
                    Math.Max(Math.Abs(expected.Blue - actual.Blue), Math.Abs(expected.Alpha - actual.Alpha)));
                maximum = Math.Max(maximum, delta);
                if (delta > 16) count++;
            }
        }
        return new(name, region.Width * region.Height, count, maximum);
    }
}
