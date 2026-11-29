using System.Diagnostics;
using System.Text.Json;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.GpuQualification;
using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit;
using SkiaSharp;

namespace ModernFormsNext.PerformanceLab;

/// <summary>Executes the same visible draw workload with a CPU DIB or a native GL back buffer.</summary>
internal static class GpuQualification
{
    internal static int Run(string mode, string output)
    {
        if (mode is not ("software" or "wgl" or "angle"))
            throw new ArgumentException("Choose software, wgl or angle.");
        if (Directory.Exists(output) || File.Exists(output))
            throw new ArgumentException("Choose a new output directory.");

        const int frames = 120;
        using var process = Process.GetCurrentProcess();
        using var window = new QualificationWindow();
        var monitor = WindowsEnvironment.Read(window.Handle);
        var start = Stopwatch.GetTimestamp();
        using IQualificationGlContext? native = mode switch
        {
            "wgl" => new WglQualificationContext(window.Dc),
            "angle" => new AngleQualificationContext(window.Handle),
            _ => null
        };
        using var target = new QualificationSurface(window, native, mode);
        var initMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        using var scene = new QualificationScene(192);
        bool immediateAccepted = native?.SetSwapInterval(0) ?? false;
        start = Stopwatch.GetTimestamp();
        Draw(window, target, scene, 0, verify: true);
        var firstVerifiedFrameMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        for (int i = 1; i <= 90; i++) Draw(window, target, scene, i);
        target.Finish();

        using var query = native is null || native.UsesGles ? null : GlTimerQueries.TryCreate(native.Resolve, frames);
        target.Query = query;
        var before = ProcessSample.Capture(process);
        var timings = new QualificationFrameTiming[frames];
        for (int i = 0; i < timings.Length; i++)
            timings[i] = Draw(window, target, scene, i, queryIndex: i);
        target.Finish();
        var after = ProcessSample.Capture(process);
        var gpu = query?.ReadMilliseconds();
        target.Query = null;
        query?.Dispose();
        long? cacheBytes = target.CacheBytes;

        window.Resize();
        Draw(window, target, scene, 17, verify: true);
        var resized = window.Size;
        var sync = native?.SetSwapInterval(1) ?? false;
        var paced = new double[24];
        for (int i = 0; i < paced.Length; i++)
            paced[i] = Draw(window, target, scene, i).PresentCallMs;
        var idleBefore = ProcessSample.Capture(process);
        Thread.Sleep(350);
        var idleAfter = ProcessSample.Capture(process);
        target.Finish();

        string? vendor = target.Vendor, renderer = target.Renderer, version = target.Version;
        target.Dispose();
        native?.Dispose();
        window.Dispose();
        using var newWindow = new QualificationWindow();
        using IQualificationGlContext? recreatedNative = mode switch
        {
            "wgl" => new WglQualificationContext(newWindow.Dc),
            "angle" => new AngleQualificationContext(newWindow.Handle),
            _ => null
        };
        using var recreated = new QualificationSurface(newWindow, recreatedNative, mode);
        Draw(newWindow, recreated, scene, 19, verify: true);
        recreated.Finish();

        Directory.CreateDirectory(output);
        File.WriteAllText(System.IO.Path.Combine(output, "results.json"), JsonSerializer.Serialize(new
        {
            mode, monitor, initMs, firstVerifiedFrameMs,
            pixelProof = "exact opaque marker read from the drawn target before its native submission",
            renderer, vendor, version, resize = new { resized.Width, resized.Height, verified = true },
            orderlyContextRecreation = true, actualDeviceLoss = "unobserved",
            resourceCacheBytes = cacheBytes, vram = "unavailable",
            immediateSwapIntervalAccepted = immediateAccepted, swapIntervalOneAccepted = sync,
            pacedPresentCallMs = Distribution.From(paced), timings,
            drawCallWallMs = Distribution.From(timings.Select(t => t.DrawMs)),
            skiaSubmissionWallMs = Distribution.From(timings.Select(t => t.SubmitCpuMs)),
            nativePresentCallWallMs = Distribution.From(timings.Select(t => t.PresentCallMs)),
            gpuQueryMs = gpu, gpuQueryDistributionMs = gpu is null ? null : Distribution.From(gpu),
            process = ProcessObservation.Compare(before, after),
            idle = ProcessObservation.Compare(idleBefore, idleAfter),
            compositorPresentation = "unobserved", physicalScanout = "unobserved"
        }, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
        Console.WriteLine($"{mode}: {vendor} {renderer}, {frames} draws/present calls");
        return 0;
    }

    private static QualificationFrameTiming Draw(QualificationWindow window, QualificationSurface target,
        QualificationScene scene, int index, bool verify = false, int? queryIndex = null)
    {
        window.Pump();
        var (width, height) = window.Size;
        target.QueryIndex = target.Query is null ? null : queryIndex;
        var start = Stopwatch.GetTimestamp();
        double draw;
        var scale = window.Dpi / 96d;
        using (var frame = target.AcquireFrame(new Rect(0, 0, width / scale, height / scale)))
        {
            scene.Draw(frame.Canvas, width, height, index);
            draw = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (verify) QualificationScene.VerifyTarget(target.Surface);
            frame.Complete();
        }
        return new(draw, target.SubmitCpuMs, target.PresentCallMs);
    }

    private readonly record struct QualificationFrameTiming(double DrawMs, double SubmitCpuMs, double PresentCallMs);
}

/// <summary>Exercises the existing window surface and scoped frame contract without registering a renderer.</summary>
internal sealed class QualificationSurface : IWindowRenderSurface
{
    public RenderingDiagnostics Diagnostics => default;
    private readonly QualificationWindow window;
    private readonly IQualificationGlContext? native;
    private readonly GlTarget? gpu;
    private readonly string mode;
    private SKSurface? raster;
    private SKBitmap? bitmap;
    private (int Width, int Height) dimensions;
    private bool busy, disposed;
    private long generation;

    internal QualificationSurface(QualificationWindow window, IQualificationGlContext? native, string mode)
    {
        this.window = window;
        this.native = native;
        this.mode = mode;
        gpu = native is null ? null : new(native.Resolve, native.UsesGles);
        try { Resize(window.Size); }
        catch { Dispose(); throw; }
    }

    internal string? Vendor => gpu?.Vendor;
    internal string? Renderer => gpu?.Renderer;
    internal string? Version => gpu?.Version;
    internal long? CacheBytes => gpu?.CacheBytes;
    internal SKSurface Surface => gpu?.Surface ?? raster!;
    internal double SubmitCpuMs { get; private set; }
    internal double PresentCallMs { get; private set; }
    internal GlTimerQueries? Query { get; set; }
    internal int? QueryIndex { get; set; }

    public IRenderFrame AcquireFrame(Rect damage)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (busy) throw new InvalidOperationException("Only one frame may borrow the qualification target.");
        var size = window.Size;
        if (size != dimensions) Resize(size);
        busy = true;
        return new Frame(this, damage);
    }

    private void Resize((int Width, int Height) size)
    {
        if (gpu is not null) gpu.Resize(size.Width, size.Height);
        else
        {
            raster?.Dispose();
            bitmap?.Dispose();
            bitmap = new SKBitmap(size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Opaque);
            raster = SKSurface.Create(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes);
        }
        dimensions = size;
        generation++;
    }

    internal void Finish() => gpu?.Finish();

    private void FinishLease(bool completed)
    {
        try
        {
            if (!completed) return;
            if (QueryIndex is int queryIndex) Query!.Begin(queryIndex);
            long start = Stopwatch.GetTimestamp();
            if (gpu is { } target) target.Submit();
            else Surface.Flush();
            SubmitCpuMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (QueryIndex.HasValue) Query!.End();
            start = Stopwatch.GetTimestamp();
            if (native is null) window.RasterPresent(dimensions.Width, dimensions.Height, bitmap!.GetPixels());
            else native.Present();
            PresentCallMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
        finally { busy = false; }
    }

    public void Dispose()
    {
        if (disposed) return;
        if (busy) throw new InvalidOperationException("Dispose the active frame before replacing its backing.");
        disposed = true;
        raster?.Dispose();
        bitmap?.Dispose();
        gpu?.Dispose();
    }

    internal sealed class Frame(QualificationSurface owner, Rect damage) : IRenderFrame
    {
        private bool completed, disposed;
        public SKCanvas Canvas => !completed && !disposed ? owner.Surface.Canvas :
            throw new InvalidOperationException("The qualification frame no longer owns the canvas.");
        public SKImageInfo ImageInfo => new(owner.dimensions.Width, owner.dimensions.Height,
            owner.gpu is null ? SKColorType.Bgra8888 : SKColorType.Rgba8888, SKAlphaType.Opaque);
        public Size LogicalSize => new(owner.dimensions.Width / Scale, owner.dimensions.Height / Scale);
        public double Scale => owner.window.Dpi / 96d;
        public Rect Damage => damage;
        public PerformanceRenderInfo RenderInfo => new()
        {
            Backend = owner.mode, Renderer = owner.Renderer ?? "Skia raster", PixelWidth = ImageInfo.Width,
            PixelHeight = ImageInfo.Height, BackingGeneration = owner.generation, Scale = Scale
        };
        public void Complete() { ObjectDisposedException.ThrowIf(disposed, this); completed = true; }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            owner.FinishLease(completed);
        }
    }
}
