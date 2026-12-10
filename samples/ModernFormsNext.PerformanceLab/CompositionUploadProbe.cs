using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using SkiaSharp;

namespace ModernFormsNext.PerformanceLab;

/// <summary>Compares isolated composition strategies on an offscreen Ganesh or raster target.</summary>
internal static class CompositionUploadProbe
{
    private const int Frames = 60;
    private const long TextureBudget = 4L * 1024 * 1024;

    internal static int Run(string backend, string variantName, string workload, string output)
    {
        if (!Enum.TryParse<Variant>(variantName, true, out var variant) || !Enum.IsDefined(variant) ||
            workload is not ("static" or "small" or "scroll" or "motion" or "dense" or "dpi") ||
            backend is not ("software" or "wgl" or "angle"))
            throw new ArgumentException("Choose software/wgl/angle, baseline/snapshot/texture/damage/layers and static/small/scroll/motion/dense/dpi.");
        using var receipt = new FileStream(output, FileMode.CreateNew);
        using var window = backend == "software" ? null : new QualificationWindow(show: false);
        using IQualificationGlContext? device = backend switch
        {
            "wgl" => new WglQualificationContext(window!.Dc),
            "angle" => new AngleQualificationContext(window!.Handle),
            _ => null
        };
        var upload = device is null ? null : new CompositionGlUploads(device.Resolve);
        using var gl = device is null ? null : device.UsesGles
            ? GRGlInterface.CreateGles(upload!.Resolve)
            : GRGlInterface.CreateOpenGl(upload!.Resolve);
        using var context = gl is null ? null : GRContext.CreateGl(gl);
        if (device is not null && context is null) throw new InvalidOperationException("Ganesh context initialization failed.");
        using var queries = backend == "wgl" ? GlTimerQueries.TryCreate(device!.Resolve, Frames) : null;
        var info = workload == "dpi" ? new SKImageInfo(1440, 1014) : new SKImageInfo(960, 676);
        using var outputSurface = CreateSurface(info, context);
        int tileSize = workload == "dpi" ? 18 : 12;
        using var tile = new SKBitmap(tileSize, tileSize);
        tile.Erase(new(100, 160, 200));
        using var tileImage = SKImage.FromBitmap(tile);
        using var process = Process.GetCurrentProcess();
        using var scene = new Scene(info, context, tileImage, variant, workload);
        // Warm the same strategy on an independent revision and dispose it after draining.
        using (var warm = new Scene(info, context, tileImage, variant, workload))
            for (int i = 0; i < 6; i++) { warm.Draw(outputSurface.Canvas, i); Submit(outputSurface, context); }

        var uploadsBefore = upload?.Capture();
        var before = Sample(process);
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int frame = 0; frame < Frames; frame++)
        {
            queries?.Begin(frame);
            scene.Draw(outputSurface.Canvas, frame);
            Submit(outputSurface, context);
            queries?.End();
        }
        double elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        long managed = GC.GetAllocatedBytesForCurrentThread() - allocated;
        var after = Sample(process);
        var uploads = upload?.Difference(uploadsBefore!);
        var gpu = queries?.ReadMilliseconds();
        int objects = 0;
        long bytes = 0;
        context?.GetResourceCacheUsage(out objects, out bytes);

        // Separate correctness replay, with synchronous readback outside the timed interval.
        using var check = new Scene(info, context, tileImage, variant, workload);
        using var pixels = new SKBitmap(info);
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        for (int frame = 0; frame < Frames; frame++)
        {
            check.Draw(outputSurface.Canvas, frame);
            Submit(outputSurface, context);
            if (frame is not (0 or 1 or 29 or 59)) continue;
            if (!outputSurface.ReadPixels(info, pixels.GetPixels(), pixels.RowBytes, 0, 0))
                throw new InvalidOperationException("The pixel parity readback failed.");
            digest.AppendData(MemoryMarshal.AsBytes(pixels.Pixels.AsSpan()));
        }
        JsonSerializer.Serialize(receipt, new
        {
            backend, variant = variant.ToString().ToLowerInvariant(), workload, frames = Frames, width = info.Width, height = info.Height,
            environment = RuntimeInformation.FrameworkDescription, nativeSkia = SkiaSharpVersion.Native.ToString(),
            wallMs = elapsed, cpuMs = after.CpuMs - before.CpuMs, workingSetBytes = after.WorkingSet,
            privateBytes = after.PrivateBytes, managed, gpuMs = gpu?.Sum(), cacheObjects = context is null ? (int?)null : objects,
            skiaCacheBytes = context is null ? (long?)null : bytes,
            textureBudgetBytes = TextureBudget, scene.EstimatedPinnedTextureBytes, scene.SnapshotCopyPayload,
            uploads, pixelSha256 = Convert.ToHexString(digest.GetHashAndReset()).ToLowerInvariant()
        }, new JsonSerializerOptions { WriteIndented = true });
        return 0;
    }

    private static void Submit(SKSurface target, GRContext? context)
    {
        if (context is null) target.Flush();
        else
        {
            context.Flush(target);
            // The benchmark bounds resource lifetime with one synchronous submission per frame.
            context.Submit(true);
            if (context.IsAbandoned) throw new InvalidOperationException("The Ganesh context was abandoned.");
        }
    }

    private static SKSurface CreateSurface(SKImageInfo info, GRContext? context) =>
        (context is null ? SKSurface.Create(info) : SKSurface.Create(context, true, info)) ??
        throw new InvalidOperationException("Could not allocate the composition target.");

    private static (double CpuMs, long WorkingSet, long PrivateBytes) Sample(Process process)
    {
        process.Refresh();
        return (process.TotalProcessorTime.TotalMilliseconds, process.WorkingSet64, process.PrivateMemorySize64);
    }

    private enum Variant { Baseline, Snapshot, Texture, Damage, Layers }

    private sealed class Scene : IDisposable
    {
        private readonly SKImage tile;
        private readonly Variant variant;
        private readonly string workload;
        private readonly Layer[] layers;
        private int current = -1;

        internal Scene(SKImageInfo info, GRContext? context, SKImage tile, Variant variant, string workload)
        {
            this.tile = tile;
            this.variant = variant;
            this.workload = workload;
            layers = [new(info.WithSize(info.Width, info.Height / 2), 0, variant, context),
                new(info.WithSize(info.Width, info.Height - info.Height / 2), info.Height / 2, variant, context)];
        }

        internal long SnapshotCopyPayload => layers.Sum(layer => layer.CopyPayload);
        internal long EstimatedPinnedTextureBytes => layers.Sum(layer => layer.PinnedTextureBytes);

        internal void Draw(SKCanvas output, int frame)
        {
            for (int index = 0; index < layers.Length; index++)
            {
                var layer = layers[index];
                var damage = DirtyRect(layer.Info, index, current, frame);
                if (variant == Variant.Layers)
                {
                    using var restore = new SKAutoCanvasRestore(output, true);
                    output.Translate(0, layer.Top);
                    output.ClipRect(new(0, 0, layer.Info.Width, layer.Info.Height));
                    Paint(output, layer.Info, index, frame);
                }
                else
                {
                    if (!damage.IsEmpty)
                    {
                        using var restore = new SKAutoCanvasRestore(layer.Raster, true);
                        layer.Raster.ClipRect(damage);
                        Paint(layer.Raster, layer.Info, index, frame);
                        layer.Raster.Flush();
                        layer.Refresh(damage);
                    }
                    layer.Draw(output);
                }
            }
            current = frame;
        }

        private SKRectI DirtyRect(SKImageInfo info, int index, int previous, int frame)
        {
            if (previous < 0 || workload == "scroll") return new(0, 0, info.Width, info.Height);
            if ((workload == "small" || workload == "dpi") && index == 0) return SmallArea;
            if (workload == "motion" && index == 1) return SKRectI.Union(Marker(previous), Marker(frame));
            return default;
        }

        private SKRectI SmallArea => workload == "dpi" ? new(21, 21, 75, 75) : new(14, 14, 50, 50);

        private static SKRectI Marker(int frame)
        {
            int left = 20 + frame * 3 % 240;
            return new(left, 58, left + 24, 80);
        }

        private void Paint(SKCanvas canvas, SKImageInfo info, int index, int frame)
        {
            canvas.DrawColor(index == 0 ? new SKColor(20, 33, 72) : new SKColor(29, 86, 46), SKBlendMode.Src);
            int items = workload == "dense" ? 600 : 135;
            int scroll = workload == "scroll" ? frame * 4 : 0;
            var sampling = new SKSamplingOptions(SKFilterMode.Nearest);
            for (int item = 0; item < items; item++)
            {
                int x = (item * 53 + scroll) % (info.Width - tile.Width);
                int y = 93 + (item * 37 + scroll) % (info.Height - 110);
                canvas.DrawImage(tile, x, y, sampling);
            }
            if ((workload == "small" || workload == "dpi") && index == 0)
                canvas.DrawRect(SmallArea, MarkerPaint(frame));
            if (workload == "motion" && index == 1)
                canvas.DrawRect(Marker(frame), MarkerPaint(frame));
        }

        private readonly SKPaint markerPaint = new();
        private SKPaint MarkerPaint(int frame)
        {
            markerPaint.Color = new(238, (byte)(100 + frame % 100), 75);
            return markerPaint;
        }

        public void Dispose()
        {
            foreach (var layer in layers) layer.Dispose();
            markerPaint.Dispose();
        }
    }

    private sealed class Layer : IDisposable
    {
        private static readonly SKSamplingOptions sampling = new(SKFilterMode.Nearest);
        private readonly Variant variant;
        private readonly GRContext? context;
        private readonly SKBitmap? raster;
        private readonly SKCanvas? rasterCanvas;
        private readonly SKSurface? damageSurface;
        private SKImage? snapshot;

        internal Layer(SKImageInfo info, int top, Variant variant, GRContext? context)
        {
            Info = info;
            Top = top;
            this.variant = variant;
            this.context = context;
            if (variant != Variant.Layers)
            {
                raster = new SKBitmap(info);
                rasterCanvas = new SKCanvas(raster);
            }
            if (variant == Variant.Damage) damageSurface = CreateSurface(info, context);
        }

        internal int Top { get; }
        internal SKImageInfo Info { get; }
        internal SKCanvas Raster => rasterCanvas ?? throw new InvalidOperationException("Direct composition has no flattened bitmap.");
        internal long CopyPayload { get; private set; }
        internal long PinnedTextureBytes { get; private set; }

        internal void Refresh(SKRectI damage)
        {
            if (variant == Variant.Damage)
            {
                using var crop = new SKBitmap();
                if (!raster!.ExtractSubset(crop, damage)) throw new InvalidOperationException("Invalid layer damage.");
                // The mutable subset is read synchronously to create an owned immutable image.
                using var patch = SKImage.FromBitmap(crop) ?? throw new InvalidOperationException("Could not snapshot the damage.");
                CopyPayload += (long)damage.Width * damage.Height * 4;
                damageSurface!.Canvas.DrawImage(patch, damage.Left, damage.Top, sampling);
            }
            else if (variant is Variant.Snapshot or Variant.Texture)
            {
                snapshot?.Dispose();
                PinnedTextureBytes = 0;
                long bytes = (long)Info.Width * Info.Height * 4;
                snapshot = SKImage.FromBitmap(raster!) ?? throw new InvalidOperationException("Could not snapshot the layer.");
                CopyPayload += bytes;
                if (variant == Variant.Texture && context is not null && bytes <= TextureBudget / 2)
                {
                    var textured = snapshot.ToTextureImage(context);
                    if (textured?.IsTextureBacked != true)
                    {
                        textured?.Dispose();
                        throw new InvalidOperationException("The image could not be uploaded into this generation.");
                    }
                    snapshot.Dispose();
                    snapshot = textured;
                    PinnedTextureBytes = bytes;
                }
            }
        }

        internal void Draw(SKCanvas output)
        {
            if (variant == Variant.Damage)
            {
                using var image = damageSurface!.Snapshot();
                output.DrawImage(image, 0, Top, sampling);
            }
            else if (snapshot is not null) output.DrawImage(snapshot, 0, Top, sampling);
            else
            {
                CopyPayload += (long)Info.Width * Info.Height * 4;
                output.DrawBitmap(raster!, 0, Top, sampling);
            }
        }

        public void Dispose()
        {
            snapshot?.Dispose();
            damageSurface?.Dispose();
            rasterCanvas?.Dispose();
            raster?.Dispose();
        }
    }
}

