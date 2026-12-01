using System.Diagnostics;
using Xunit;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit;
using ModernFormsNext.WindowKit.Controls;
using ModernFormsNext.WindowKit.Controls.Platform.Surfaces;
using ModernFormsNext.WindowKit.Input;
using ModernFormsNext.WindowKit.Input.Raw;
using ModernFormsNext.WindowKit.Platform;
using ModernFormsNext.WindowKit.Skia;
using SkiaSharp;

namespace ModernFormsNext.Tests;

public sealed class RenderingBackendTests
{
    [Theory]
    [InlineData(RenderingMode.Auto)]
    [InlineData(RenderingMode.Software)]
    public void PolicyResolvesToHonestSoftwareMetadata(RenderingMode requested)
    {
        var backend = new SoftwareRenderingBackend(new(requested));
        using var pixels = new Pixels(60, 40);
        var window = new Target { Surfaces = new object[] { pixels }, ClientSize = new Size(40, 26.5), RenderScaling = 1.5 };
        using var surface = backend.CreateSurface(window);
        using var frame = surface.AcquireFrame(new Rect(2.25, 3.75, 10.5, 9.25))!;
        Assert.Equal(RenderingMode.Software, backend.Active.Mode);
        Assert.Equal(new SKImageInfo(60, 40, SKColorType.Bgra8888, SKAlphaType.Premul), frame.ImageInfo);
        Assert.Equal(window.ClientSize, frame.LogicalSize);
        Assert.Equal(1.5, frame.Scale);
        Assert.Equal(new Rect(2.25, 3.75, 10.5, 9.25), frame.Damage);
        Assert.Equal(requested, frame.RenderInfo.RequestedMode);
        Assert.Equal(RenderingMode.Software, frame.RenderInfo.ActiveMode);
        Assert.Equal("Skia Raster", frame.RenderInfo.Renderer);
        Assert.Equal(PerformanceAcceleration.Software, frame.RenderInfo.Acceleration);
        Assert.Null(frame.RenderInfo.FallbackReason);
        Assert.Equal(60 * 40 * 4, frame.RenderInfo.BackingBytes);
        Assert.Equal(PerformanceRedraw.PartialSurface, frame.RenderInfo.Redraw);
        frame.Canvas.DrawColor(SKColors.Crimson);
        frame.Complete();
        Assert.Equal(SKColors.Crimson, pixels.Bitmap.GetPixel(5, 5));
    }

    [Fact]
    public void ResizeAndRecreatedPresentationAreResolvedAtEveryAcquisition()
    {
        using var first = new Pixels(40, 30);
        using var second = new Pixels(125, 75);
        var window = new Target { Surfaces = new object[] { first }, ClientSize = new Size(40, 30) };
        using var surface = new SoftwareRenderingBackend(new(RenderingMode.Auto)).CreateSurface(window);
        using (var frame = surface.AcquireFrame(new Rect(window.ClientSize))!) frame.Complete();
        window.Surfaces = Array.Empty<object>();
        Assert.Throws<InvalidOperationException>(() => surface.AcquireFrame(default));
        window.Surfaces = new object[] { second };
        window.ClientSize = new Size(100, 60);
        window.RenderScaling = 1.25;
        using (var frame = surface.AcquireFrame(new Rect(window.ClientSize))!) {
            Assert.Equal(125, frame.ImageInfo.Width);
            Assert.Equal(75, frame.ImageInfo.Height);
            Assert.Equal(1.25, frame.Scale);
            Assert.Equal(PerformanceRedraw.FullSurface, frame.RenderInfo.Redraw);
        }
        Assert.Equal(1, first.Locks);
        Assert.Equal(1, second.Locks);
        Assert.Equal(0, first.ActiveLocks);
        Assert.Equal(0, second.ActiveLocks);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void PixelMappingMatchesThePreviousRasterPath(int kind)
    {
        using var pixels = new Pixels(20, 12, kind == 0 ? SKColorType.Bgra8888 : kind == 1 ? SKColorType.Rgba8888 : SKColorType.Rgb565);
        using var surface = new SoftwareRenderingBackend(new(RenderingMode.Software)).CreateSurface(
            new Target { Surfaces = new object[] { pixels } });
        using var frame = surface.AcquireFrame(default)!;
        Assert.Equal(pixels.Bitmap.ColorType, frame.ImageInfo.ColorType);
        Assert.Equal(kind == 2 ? SKAlphaType.Opaque : SKAlphaType.Premul, frame.ImageInfo.AlphaType);
        Assert.Equal(pixels.Bitmap.RowBytes, frame.RenderInfo.RowBytes);
    }

    [Theory]
    [InlineData("lock")]
    [InlineData("metadata")]
    [InlineData("surface")]
    [InlineData("paint")]
    [InlineData("unlock")]
    public void FailuresReleaseTheFrameAndPermitSubsequentPainting(string failure)
    {
        using var pixels = new Pixels(20, 12);
        using var surface = new SoftwareRenderingBackend(new(RenderingMode.Auto)).CreateSurface(
            new Target { Surfaces = new object[] { pixels } });
        pixels.Failure = failure;
        Assert.Throws<InvalidOperationException>(() => {
            using var frame = surface.AcquireFrame(default)!;
            if (failure == "paint") throw new InvalidOperationException("paint");
            frame.Complete();
        });
        Assert.Equal(0, pixels.ActiveLocks);
        pixels.Failure = null;
        using (var frame = surface.AcquireFrame(default)!) frame.Complete();
        Assert.Equal(0, pixels.ActiveLocks);
    }

    [Fact]
    public void NestedFramesAreDistinctAndSurfaceDisposalDefersActiveLeaseCleanup()
    {
        using var pixels = new Pixels(20, 12);
        var surface = new SoftwareRenderingBackend(new(RenderingMode.Auto)).CreateSurface(
            new Target { Surfaces = new object[] { pixels } });
        var outer = surface.AcquireFrame(default)!;
        var inner = surface.AcquireFrame(default)!;
        Assert.NotSame(outer, inner);
        Assert.NotSame(outer.Canvas, inner.Canvas);
        Assert.Equal(2, pixels.ActiveLocks);
        inner.Complete();
        inner.Dispose();
        Assert.Equal(1, pixels.ActiveLocks);
        surface.Dispose();
        surface.Dispose();
        Assert.Throws<ObjectDisposedException>(() => surface.AcquireFrame(default));
        Assert.Equal(1, pixels.ActiveLocks);
        outer.Dispose();
        outer.Dispose();
        Assert.Equal(0, pixels.ActiveLocks);
        Assert.Throws<ObjectDisposedException>(() => _ = outer.Canvas);
    }

    [Fact]
    public void DisposedLeaseCannotAccessOrReleaseAReusedFrame()
    {
        using var pixels = new Pixels(20, 12);
        using var surface = new SoftwareRenderingBackend(new(RenderingMode.Auto)).CreateSurface(
            new Target { Surfaces = new object[] { pixels } });
        var retired = surface.AcquireFrame(default)!;
        retired.Dispose();
        using var current = surface.AcquireFrame(default)!;
        Assert.Throws<ObjectDisposedException>(() => _ = retired.Canvas);
        Assert.Throws<ObjectDisposedException>(() => _ = retired.ImageInfo);
        Assert.Throws<ObjectDisposedException>(() => _ = retired.RenderInfo);
        Assert.Throws<ObjectDisposedException>(retired.Complete);
        retired.Dispose();
        Assert.Equal(1, pixels.ActiveLocks);
        current.Canvas.DrawColor(SKColors.Crimson);
        current.Complete();
        Assert.Throws<ObjectDisposedException>(() => _ = current.Canvas);
        Assert.Throws<ObjectDisposedException>(() => _ = current.RenderInfo);
    }

    [Fact]
    public void ForeignThreadCannotReadDrawCompleteOrReleaseAFrame()
    {
        using var pixels = new Pixels(20, 12);
        using var surface = new SoftwareRenderingBackend(new(RenderingMode.Auto)).CreateSurface(
            new Target { Surfaces = new object[] { pixels } });
        using var frame = surface.AcquireFrame(default)!;
        Exception? failure = null;
        var thread = new Thread(() => {
            try {
                Assert.Throws<InvalidOperationException>(() => surface.AcquireFrame(default));
                Assert.Throws<InvalidOperationException>(() => _ = frame.Canvas);
                Assert.Throws<InvalidOperationException>(() => _ = frame.ImageInfo);
                Assert.Throws<InvalidOperationException>(() => _ = frame.RenderInfo);
                Assert.Throws<InvalidOperationException>(frame.Complete);
                Assert.Throws<InvalidOperationException>(frame.Dispose);
                Assert.Throws<InvalidOperationException>(surface.Dispose);
            }
            catch (Exception error) { failure = error; }
        });
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.Equal(1, pixels.ActiveLocks);
        frame.Canvas.DrawColor(SKColors.Crimson);
        frame.Complete();
    }

    [Fact]
    public void MissingDiagnosticRendererDoesNotEraseExistingIdentity()
    {
        using var root = new Panel();
        using var profiler = PerformanceProfiler.StartForTesting(null, () => 0, 1000);
        using (var outer = PerformanceRecorder.BeginRender(root, new() { Renderer = "Borrowed canvas" })) {
            using (var nested = PerformanceRecorder.BeginRender(root, default)) nested.Complete();
            outer.Complete();
        }
        Assert.Equal("Borrowed canvas", profiler.Capture().LatestFrame!.Value.RenderInfo.Renderer);
    }

    [Fact]
    public void WarmFrameAcquisitionDoesNotAddPerFrameAllocationComparedWithOldPath()
    {
        using var pixels = new Pixels(80, 60);
        var target = new Target { Surfaces = new object[] { pixels } };
        using var surface = new SoftwareRenderingBackend(new(RenderingMode.Auto)).CreateSurface(target);
        void Current() { using var frame = surface.AcquireFrame(default)!; _ = frame.Canvas; frame.Complete(); }
        void Baseline() {
            var platform = target.Surfaces.OfType<IFramebufferPlatformSurface>().First();
            using var backing = platform.Lock();
            var info = new SKImageInfo(backing.Size.Width, backing.Size.Height, backing.Format.ToSkColorType(), SKAlphaType.Premul);
            using var raster = SKSurface.Create(info, backing.Address, backing.RowBytes);
            _ = raster.Canvas;
        }
        for (int i = 0; i < 256; i++) { Baseline(); Current(); }
        static (long Bytes, double Microseconds) Measure(Action draw) {
            const int count = 2000;
            long bytes = GC.GetAllocatedBytesForCurrentThread(), started = Stopwatch.GetTimestamp();
            for (int i = 0; i < count; i++) draw();
            return ((GC.GetAllocatedBytesForCurrentThread() - bytes) / count,
                Stopwatch.GetElapsedTime(started).TotalMicroseconds / count);
        }
        var baseline = Measure(Baseline);
        var current = Measure(Current);
        Assert.True(current.Bytes <= baseline.Bytes,
            $"Software frame allocated {current.Bytes} bytes; legacy raster allocated {baseline.Bytes} bytes.");
        if (Environment.GetEnvironmentVariable("MFN_RENDER_OUTPUT") is { Length: > 0 } output) {
            Directory.CreateDirectory(output);
            File.WriteAllText(System.IO.Path.Combine(output, "frame-measurements.json"),
                System.Text.Json.JsonSerializer.Serialize(new {
                    baselineBytes = baseline.Bytes, currentBytes = current.Bytes,
                    baselineMicroseconds = baseline.Microseconds, currentMicroseconds = current.Microseconds }));
        }
    }

    [Theory]
    [InlineData(RenderingFallbackPolicy.Disabled, null)]
    [InlineData(RenderingFallbackPolicy.Software, RenderingMode.Software)]
    public void ExplicitGpuRequiresAProviderOrAnAuthorizedSoftwareFallback(RenderingFallbackPolicy fallback,
        RenderingMode? expected)
    {
        using var pixels = new Pixels(80, 60);
        var window = new Target { Surfaces = [pixels] };
        var backend = new GpuRenderingBackend(new(RenderingMode.Hardware, FallbackPolicy: fallback));
        using var surface = Assert.IsType<GpuRenderingBackend.WindowSurface>(backend.CreateSurface(window));
        Assert.Equal(RenderingAvailability.Unsupported, surface.GetAvailability(HardwareRenderingBackend.Auto));
        Assert.Null(backend.Active.Mode);

        using var frame = surface.AcquireFrame(new Rect(window.ClientSize));
        Assert.Equal(RenderingFailureReason.UnsupportedConfiguration, surface.Diagnostics.FailureReason);
        Assert.Equal(expected, surface.Diagnostics.ActiveMode);
        Assert.Equal(expected, backend.Active.Mode);
        if (expected is null) {
            Assert.Null(frame);
            Assert.Equal(0, pixels.Locks);
        } else {
            Assert.NotNull(frame);
            Assert.Equal(RenderingFailureReason.UnsupportedConfiguration, frame.RenderInfo.FallbackCode);
            frame.Complete();
        }
    }

    [Theory]
    [InlineData(RenderingFallbackPolicy.Disabled)]
    [InlineData(RenderingFallbackPolicy.Software)]
    public void GpuInitializationFailureIsTerminalAndFallbackRequiresFreshPaint(RenderingFallbackPolicy fallback)
    {
        using var pixels = new Pixels(80, 60);
        using var target = new GpuTarget { FailInitialization = true };
        var provider = new TargetProvider(target);
        var window = new Target { GpuProvider = provider, Surfaces = [pixels] };
        var backend = new GpuRenderingBackend(new(RenderingMode.Hardware, HardwareRenderingBackend.OpenGL, fallback));
        using var surface = Assert.IsType<GpuRenderingBackend.WindowSurface>(backend.CreateSurface(window));

        Assert.Null(surface.AcquireFrame(default));
        Assert.True(target.Disposed);
        Assert.Equal(0, pixels.Locks);
        Assert.Equal(RenderingAvailability.Failed, surface.GetAvailability(HardwareRenderingBackend.Auto));
        Assert.Equal(RenderingFailureReason.InitializationFailed, surface.Diagnostics.FailureReason);
        Assert.Null(surface.Diagnostics.ActiveMode);

        using var next = surface.AcquireFrame(new Rect(window.ClientSize));
        Assert.Equal(1, provider.Creations);
        if (fallback == RenderingFallbackPolicy.Software) {
            Assert.Equal(new Rect(window.ClientSize), Assert.Single(window.Invalidations));
            Assert.NotNull(next);
            Assert.Equal(RenderingMode.Software, surface.Diagnostics.ActiveMode);
            Assert.Equal(RenderingFailureReason.InitializationFailed, next.RenderInfo.FallbackCode);
            next.Complete();
        } else {
            Assert.Empty(window.Invalidations);
            Assert.Null(next);
            Assert.Equal(0, pixels.Locks);
        }
    }

    [Fact]
    public void GpuFramesUseFullDamageAndOnlyCompletedFramesPresent()
    {
        using var target = new GpuTarget();
        var window = new Target { GpuProvider = new TargetProvider(target), RenderScaling = 2, ClientSize = new(40, 30) };
        var backend = new GpuRenderingBackend(new(RenderingMode.Hardware, HardwareRenderingBackend.OpenGL, RenderingFallbackPolicy.Disabled));
        using var surface = Assert.IsType<GpuRenderingBackend.WindowSurface>(backend.CreateSurface(window));
        Assert.Equal(RenderingAvailability.NotProbed, surface.GetAvailability(HardwareRenderingBackend.Auto));
        Assert.Null(surface.Diagnostics.ActiveMode);

        using (var abandoned = surface.AcquireFrame(default)) {
            Assert.NotNull(abandoned);
            Assert.Equal(new Rect(0, 0, 40, 30), abandoned.Damage);
            Assert.Equal(2, abandoned.Scale);
            Assert.Equal(80, abandoned.ImageInfo.Width);
            Assert.Null(surface.AcquireFrame(default));
        }
        Assert.Equal(0, target.Presentations);
        Assert.Null(backend.Active.Mode);

        var committed = Assert.IsAssignableFrom<IRenderFrame>(surface.AcquireFrame(default));
        committed.Complete();
        Assert.Throws<ObjectDisposedException>(() => committed.Canvas);
        committed.Dispose();
        committed.Dispose();
        Assert.Equal(1, target.Presentations);
        Assert.Equal(RenderingAvailability.Available, surface.GetAvailability(HardwareRenderingBackend.Auto));
        Assert.Equal(HardwareRenderingBackend.OpenGL, backend.Active.HardwareBackend);
        Assert.Equal(RenderingCapabilities.HardwareAcceleration, surface.Diagnostics.Capabilities);
        Assert.Equal("Test renderer", surface.Diagnostics.DeviceName);
    }

    [Fact]
    public void ContextLossRetriesOnceThenWaitsForAFullSoftwarePaint()
    {
        using var pixels = new Pixels(80, 60);
        using var first = new GpuTarget();
        using var replacement = new GpuTarget();
        var provider = new TargetProvider(first, replacement);
        var window = new Target { GpuProvider = provider, Surfaces = [pixels] };
        var backend = new GpuRenderingBackend(new(RenderingMode.Hardware, HardwareRenderingBackend.OpenGL, RenderingFallbackPolicy.Software));
        using var surface = backend.CreateSurface(window);

        using (var frame = Assert.IsAssignableFrom<IRenderFrame>(surface.AcquireFrame(default))) {
            Assert.Equal(1, frame.RenderInfo.BackingGeneration);
            first.PresentationFailure = GpuTargetFailure.ContextLost;
            frame.Complete();
        }
        Assert.True(first.Disposed);
        Assert.Equal(new Rect(window.ClientSize), Assert.Single(window.Invalidations));

        using (var frame = Assert.IsAssignableFrom<IRenderFrame>(surface.AcquireFrame(default))) {
            Assert.Equal(2, frame.RenderInfo.BackingGeneration);
            frame.Complete();
        }
        Assert.Equal(HardwareRenderingBackend.OpenGL, backend.Active.HardwareBackend);

        replacement.LoseAcquisition = true;
        Assert.Null(surface.AcquireFrame(default));
        Assert.True(replacement.Disposed);
        Assert.Equal(0, pixels.Locks);
        Assert.Equal(2, window.Invalidations.Count);

        using var software = Assert.IsAssignableFrom<IRenderFrame>(surface.AcquireFrame(new Rect(window.ClientSize)));
        Assert.Equal(RenderingMode.Software, surface.Diagnostics.ActiveMode);
        Assert.Equal(RenderingFailureReason.ContextLost, surface.Diagnostics.FailureReason);
        Assert.Equal(RenderingFailureReason.ContextLost, software.RenderInfo.FallbackCode);
        software.Complete();
        Assert.Equal(2, provider.Creations);
    }

    [Theory]
    [InlineData(RenderingFallbackPolicy.Disabled)]
    [InlineData(RenderingFallbackPolicy.Software)]
    public void AngleSwapFailureRetiresTheTargetWithoutTryingAnotherGpu(RenderingFallbackPolicy fallback)
    {
        using var pixels = new Pixels(80, 60);
        using var target = new GpuTarget { PresentationFailure = GpuTargetFailure.PresentationFailed };
        var provider = new TargetProvider(target) { PreferredTechnology = GpuTechnology.AngleD3D11 };
        var window = new Target { GpuProvider = provider, Surfaces = [pixels] };
        var backend = new GpuRenderingBackend(new(RenderingMode.Hardware, HardwareRenderingBackend.AngleD3D11, fallback));
        using var surface = backend.CreateSurface(window);

        using (var frame = Assert.IsAssignableFrom<IRenderFrame>(surface.AcquireFrame(default))) frame.Complete();
        Assert.True(target.Disposed);
        Assert.Equal(0, target.Presentations);
        Assert.Equal(0, pixels.Locks);
        Assert.Equal(RenderingFailureReason.PresentationFailed, surface.Diagnostics.FailureReason);
        Assert.Null(surface.Diagnostics.ActiveHardwareBackend);

        using var next = surface.AcquireFrame(new Rect(window.ClientSize));
        Assert.Equal(1, provider.Creations);
        if (fallback == RenderingFallbackPolicy.Software) {
            Assert.NotNull(next);
            Assert.Equal(RenderingMode.Software, next.RenderInfo.ActiveMode);
            Assert.Equal(RenderingFailureReason.PresentationFailed, next.RenderInfo.FallbackCode);
            next.Complete();
        } else {
            Assert.Null(next);
            Assert.Equal(0, pixels.Locks);
        }
    }

    [Fact]
    public void FailureIsLocalAndClosingAPaintedWindowRetiresItsApplicationStatus()
    {
        using var pixels = new Pixels(80, 60);
        using var hardware = new GpuTarget();
        var backend = new GpuRenderingBackend(new(RenderingMode.Hardware, FallbackPolicy: RenderingFallbackPolicy.Software));
        using var first = backend.CreateSurface(new Target { GpuProvider = new TargetProvider(hardware) });
        using var second = backend.CreateSurface(new Target { Surfaces = [pixels] });
        using (var frame = Assert.IsAssignableFrom<IRenderFrame>(first.AcquireFrame(default))) frame.Complete();
        using (var frame = Assert.IsAssignableFrom<IRenderFrame>(second.AcquireFrame(default))) frame.Complete();

        Assert.Equal(HardwareRenderingBackend.OpenGL, first.Diagnostics.ActiveHardwareBackend);
        Assert.Equal(RenderingMode.Software, second.Diagnostics.ActiveMode);
        Assert.Null(backend.Active.Mode);

        var ongoing = Assert.IsAssignableFrom<IRenderFrame>(first.AcquireFrame(default));
        first.Dispose();
        Assert.False(hardware.Disposed);
        ongoing.Complete();
        ongoing.Dispose();
        Assert.True(hardware.Disposed);
        Assert.Equal(1, hardware.Presentations);
        Assert.Equal(RenderingMode.Software, backend.Active.Mode);
    }

    [Theory]
    [InlineData(HardwareRenderingBackend.Auto)]
    [InlineData(HardwareRenderingBackend.OpenGLES)]
    public void HardwareSelectionReportsOpenGlesOnlyAfterASwap(HardwareRenderingBackend requested)
    {
        using var target = new GpuTarget();
        var provider = new TargetProvider(target) { PreferredTechnology = GpuTechnology.OpenGLES };
        var backend = new GpuRenderingBackend(new(RenderingMode.Hardware, requested));
        using var surface = Assert.IsType<GpuRenderingBackend.WindowSurface>(
            backend.CreateSurface(new Target { GpuProvider = provider }));

        Assert.Null(surface.Diagnostics.ActiveMode);
        Assert.Equal(requested, surface.Diagnostics.RequestedHardwareBackend);
        Assert.Equal(RenderingAvailability.NotProbed, surface.GetAvailability(HardwareRenderingBackend.OpenGLES));
        Assert.Equal(RenderingAvailability.Unsupported, surface.GetAvailability(HardwareRenderingBackend.OpenGL));
        Assert.Equal(0, provider.Creations);
        using (var frame = Assert.IsAssignableFrom<IRenderFrame>(surface.AcquireFrame(default))) {
            Assert.Equal(HardwareRenderingBackend.OpenGLES, frame.RenderInfo.ActiveHardwareBackend);
            Assert.Null(surface.Diagnostics.ActiveHardwareBackend);
            frame.Complete();
        }
        Assert.Equal(RenderingMode.Hardware, surface.Diagnostics.ActiveMode);
        Assert.Equal(HardwareRenderingBackend.OpenGLES, surface.Diagnostics.ActiveHardwareBackend);
        Assert.Equal(HardwareRenderingBackend.OpenGLES, backend.Active.HardwareBackend);
    }

    [Theory]
    [InlineData(HardwareRenderingBackend.OpenGL, true)]
    [InlineData(HardwareRenderingBackend.AngleD3D11, false)]
    public void ExplicitHardwareDoesNotTryAnotherTechnology(HardwareRenderingBackend requested, bool preferOpenGles)
    {
        var provider = new TargetProvider { PreferredTechnology = preferOpenGles ? GpuTechnology.OpenGLES : GpuTechnology.OpenGL };
        var backend = new GpuRenderingBackend(new(RenderingMode.Hardware, requested));
        using var surface = backend.CreateSurface(new Target { GpuProvider = provider });
        Assert.Null(surface.AcquireFrame(default));
        Assert.Equal(0, provider.Creations);
        Assert.Equal(RenderingFailureReason.UnsupportedConfiguration, surface.Diagnostics.FailureReason);
    }

    private sealed class TargetProvider(params GpuTarget[] targets) : IGpuRenderTargetProvider
    {
        internal int Creations;
        public GpuTechnology PreferredTechnology { get; init; } = GpuTechnology.OpenGL;
        public bool Supports(GpuTechnology technology) => technology == PreferredTechnology;
        public IGpuRenderTarget CreateTarget(GpuTechnology technology) => targets[Creations++];
    }

    private sealed class GpuTarget : IGpuRenderTarget
    {
        private readonly SKImageInfo info = new(80, 60);
        private readonly SKSurface surface = SKSurface.Create(new SKImageInfo(80, 60))!;
        internal int Presentations;
        internal bool Disposed, FailInitialization, LoseAcquisition;
        internal GpuTargetFailure? PresentationFailure;

        public GpuTargetFrame? BeginFrame()
        {
            if (FailInitialization) throw new GpuTargetException(GpuTargetFailure.InitializationFailed, "Injected initialization failure.");
            if (LoseAcquisition) throw new GpuTargetException(GpuTargetFailure.ContextLost, "Injected acquisition loss.");
            return new(surface.Canvas, info, 1, "Test renderer", "Test vendor", "Test driver");
        }

        public bool EndFrame(bool present)
        {
            if (!present) return false;
            if (PresentationFailure is { } failure) throw new GpuTargetException(failure, "Injected presentation failure.");
            Presentations++;
            return true;
        }

        public void Dispose()
        {
            if (Disposed) return;
            Disposed = true;
            surface.Dispose();
        }
    }

    private sealed class Pixels : IFramebufferPlatformSurface, IDisposable
    {
        internal SKBitmap Bitmap { get; }
        internal int Locks, ActiveLocks;
        internal string? Failure;
        private readonly Action unlock;
        internal Pixels(int width, int height, SKColorType type = SKColorType.Bgra8888) {
            Bitmap = new SKBitmap(width, height, type, type == SKColorType.Rgb565 ? SKAlphaType.Opaque : SKAlphaType.Premul);
            unlock = () => { ActiveLocks--; if (Failure == "unlock") throw new InvalidOperationException("unlock"); };
        }
        public ILockedFramebuffer Lock() {
            if (Failure == "lock") throw new InvalidOperationException("lock");
            Locks++; ActiveLocks++;
            var format = Bitmap.ColorType == SKColorType.Rgb565 ? PixelFormat.Rgb565 :
                Bitmap.ColorType == SKColorType.Rgba8888 ? PixelFormat.Rgba8888 : PixelFormat.Bgra8888;
            var result = new LockedFramebuffer(Bitmap.GetPixels(), new PixelSize(Bitmap.Width, Bitmap.Height),
                Failure == "surface" ? 1 : Bitmap.RowBytes, new Vector(96, 96), format, unlock);
            return Failure == "metadata" ? new BadMetadata(result) : result;
        }
        public void Dispose() => Bitmap.Dispose();
    }
    private sealed class BadMetadata(ILockedFramebuffer backing) : ILockedFramebuffer
    {
        public IntPtr Address => backing.Address;
        public PixelSize Size => throw new InvalidOperationException("metadata");
        public int RowBytes => backing.RowBytes;
        public Vector Dpi => backing.Dpi;
        public PixelFormat Format => backing.Format;
        public void Dispose() => backing.Dispose();
    }
    private sealed class Target : ITopLevelImpl
    {
        internal IGpuRenderTargetProvider? GpuProvider { get; set; }
        internal List<Rect> Invalidations { get; } = [];
        public Size ClientSize { get; set; } = new(80, 60);
        public Size? FrameSize => ClientSize;
        public double RenderScaling { get; set; } = 1;
        public IEnumerable<object> Surfaces { get; set; } = Array.Empty<object>();
        public Action<RawInputEventArgs>? Input { get; set; }
        public Action<Rect>? Paint { get; set; }
        public Action<Size, WindowResizeReason>? Resized { get; set; }
        public Action<double>? ScalingChanged { get; set; }
        public Action<WindowTransparencyLevel>? TransparencyLevelChanged { get; set; }
        public Action? Closed { get; set; }
        public Action? LostFocus { get; set; }
        public WindowTransparencyLevel TransparencyLevel => default;
        public AcrylicPlatformCompensationLevels AcrylicCompensationLevels => default;
        public void SetInputRoot(IInputRoot inputRoot) { }
        public void Invalidate(Rect rect) => Invalidations.Add(rect);
        public Point PointToClient(PixelPoint point) => default;
        public PixelPoint PointToScreen(Point point) => default;
        public void SetCursor(ICursorImpl? cursor) { }
        public IPopupImpl? CreatePopup() => null;
        public void SetTransparencyLevelHint(IReadOnlyList<WindowTransparencyLevel> levels) { }
        public void SetFrameThemeVariant(PlatformThemeVariant variant) { }
        public object? TryGetFeature(Type type) => type == typeof(IGpuRenderTargetProvider) ? GpuProvider : null;
        public void Dispose() { }
    }
}
