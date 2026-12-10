using System.Reflection;
using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit;
using ModernFormsNext.WindowKit.Controls;
using ModernFormsNext.WindowKit.Controls.Platform.Surfaces;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Tests;

[Collection(InputBindingCollectionTests.Name)]
public sealed class FormBackingDamageTests
{
    [Theory]
    [InlineData("software", 1d)]
    [InlineData("software", 1.5d)]
    [InlineData("rotating", 1d)]
    [InlineData("rotating", 1.5d)]
    [InlineData("retained", 1d)]
    [InlineData("retained", 1.5d)]
    public void MovedControlMatchesFullPaintWithAndWithoutPreservedBacking(string mode, double scale)
    {
        bool hardware = mode != "software";
        bool retained = mode == "retained";
        const int logicalWidth = 80;
        const int logicalHeight = 60;
        using var runtime = Application.PushRuntimeStateForTesting();
        var implementation = DispatchProxy.Create<IWindowImpl, PaintWindow>();
        var platform = (PaintWindow)(object)implementation;
        using var factory = TestWindowFactoryScope.Push(() => implementation);
        platform.Scale = scale;
        var pixels = new PixelSize((int)(logicalWidth * scale), (int)(logicalHeight * scale));
        using var raster = new RasterBacking(pixels);
        using var rotating = new SimulatedGpuBacking(pixels);
        platform.ReportedSurfaces = [raster];
        platform.Gpu = hardware ? rotating : null;
        IRenderingBackend renderer = hardware
            ? new GpuRenderingBackend(new(RenderingMode.Hardware, HardwareRenderingBackend.OpenGL), enableRetainedComposition: retained)
            : new SoftwareRenderingBackend(new(RenderingMode.Software));
        using var form = new Form(renderer) {
            UseSystemDecorations = true,
            ClientSize = new System.Drawing.Size(logicalWidth, logicalHeight)
        };
        form.Style.BackgroundColor = SKColors.White;
        var moving = form.Controls.Add(new Control { Bounds = new System.Drawing.Rectangle(8, 8, 12, 12) });
        moving.Style.BackgroundColor = SKColors.Crimson;
        var fixedControl = form.Controls.Add(new Control { Bounds = new System.Drawing.Rectangle(64, 38, 12, 12) });
        fixedControl.Style.BackgroundColor = SKColors.Blue;

        form.shown = true;
        form.adapter.PerformLayout();
        form.adapter.CreateControl();
        var client = new Rect(platform.LogicalSize);
        platform.Paint!(client);
        var first = Presented();
        Assert.Equal(SKColors.Crimson, Pixel(first, 12, 12));
        Assert.Equal(SKColors.Blue, Pixel(first, 70, 42));

        platform.Invalidated = null;
        moving.Left = 34;
        Assert.True(platform.Invalidated.HasValue);
        var damage = platform.Invalidated.Value;
        Assert.True(damage.Contains(new Point(12, 12)));
        Assert.True(damage.Contains(new Point(40, 12)));
        // Send a bounded native paint receipt to exercise the frame-level contract independently
        // of any broader window invalidation requested while laying out the moved control.
        var nativeDamage = new Rect(6, 6, 42, 16);
        if (hardware && !retained) rotating.PoisonNextBuffer();
        platform.Paint(nativeDamage);

        var second = Presented();
        if (hardware && !retained) Assert.NotSame(first, second);
        if (retained) {
            Assert.Same(first, second);
            Assert.InRange(rotating.LastPaintClip.Width, 1, pixels.Width - 1);
        }
        Assert.Equal(SKColors.White, Pixel(second, 12, 12));
        Assert.Equal(SKColors.Crimson, Pixel(second, 40, 12));
        Assert.Equal(SKColors.Blue, Pixel(second, 70, 42));
        byte[] actual = second.Bytes;
        platform.Paint(client);
        Assert.Equal(Presented().Bytes, actual);

        SKBitmap Presented() => hardware ? rotating.Presented! : raster.Bitmap;
        SKColor Pixel(SKBitmap bitmap, int x, int y) => bitmap.GetPixel((int)(x * scale), (int)(y * scale));
    }

    [Fact]
    public void RetainedFrameRequiresSuccessfulPredecessorAndRedrawsMissedOrChangedFrames()
    {
        var implementation = DispatchProxy.Create<IWindowImpl, PaintWindow>();
        var platform = (PaintWindow)(object)implementation;
        platform.Scale = 1;
        using var gpu = new SimulatedGpuBacking(new PixelSize(80, 60));
        platform.Gpu = gpu;
        var backend = new GpuRenderingBackend(new(RenderingMode.Hardware, HardwareRenderingBackend.OpenGL),
            enableRetainedComposition: true);
        using var surface = Assert.IsType<GpuRenderingBackend.WindowSurface>(backend.CreateSurface(implementation));
        var full = new Rect(platform.LogicalSize);
        var small = new Rect(4, 6, 12, 14);

        Paint(full);
        Paint(small);

        gpu.AcquireUnavailable = true;
        Assert.Null(surface.AcquireFrame(small, retainComposition: true));
        gpu.AcquireUnavailable = false;
        Paint(full);

        gpu.RejectPresentation = true;
        Paint(small);
        gpu.RejectPresentation = false;
        Paint(full);

        using (var aborted = surface.AcquireFrame(small, retainComposition: true)!)
            Assert.Equal(small, aborted.Damage);
        Paint(full);

        using (var active = surface.AcquireFrame(small, retainComposition: true)!) {
            Assert.Null(surface.AcquireFrame(small, retainComposition: true));
            active.Complete();
        }
        Assert.Equal(full, platform.Invalidated);
        Paint(full);
        Paint(small);

        platform.Scale = 1.5;
        Paint(full);
        Paint(small);

        gpu.Generation++;
        Paint(full);
        Paint(small);

        using (var fullOnly = surface.AcquireFrame(small)!) {
            Assert.Equal(full, fullOnly.Damage);
            fullOnly.Complete();
        }
        Paint(full);

        void Paint(Rect expected)
        {
            using var frame = surface.AcquireFrame(small, retainComposition: true)!;
            Assert.Equal(expected, frame.Damage);
            frame.Complete();
        }
    }

    private class PaintWindow : DispatchProxy
    {
        internal Size LogicalSize = new(80, 60);
        internal double Scale;
        internal Action<Rect>? Paint;
        internal Rect? Invalidated;
        internal IGpuRenderTargetProvider? Gpu;
        internal object[] ReportedSurfaces = [];

        protected override object? Invoke(MethodInfo? method, object?[]? arguments)
        {
            switch (method?.Name) {
                case "get_ClientSize": return LogicalSize;
                case "get_RenderScaling":
                case "get_DesktopScaling": return Scale;
                case "get_Surfaces": return ReportedSurfaces;
                case "get_Handle": return new PlatformHandle(IntPtr.Zero, "TEST");
                case "set_Paint": Paint = (Action<Rect>?)arguments![0]; return null;
                case "TryGetFeature": return (Type)arguments![0]! == typeof(IGpuRenderTargetProvider) ? Gpu : null;
                case "Resize": LogicalSize = (Size)arguments![0]!; return null;
                case "Invalidate":
                    var rectangle = (Rect)arguments![0]!;
                    Invalidated = Invalidated is { } current ? current.Union(rectangle) : rectangle;
                    return null;
            }

            return method is not null && method.ReturnType != typeof(void) && method.ReturnType.IsValueType
                ? Activator.CreateInstance(method.ReturnType) : null;
        }
    }

    private sealed class RasterBacking(PixelSize size) : IFramebufferPlatformSurface, IDisposable
    {
        internal SKBitmap Bitmap { get; } = new(size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul);

        public ILockedFramebuffer Lock() => new LockedFramebuffer(Bitmap.GetPixels(), size, Bitmap.RowBytes,
            new Vector(96, 96), PixelFormat.Bgra8888, () => { });

        public void Dispose() => Bitmap.Dispose();
    }

    private sealed class SimulatedGpuBacking : IGpuRenderTargetProvider, IGpuRenderTarget
    {
        private readonly SKBitmap[] images;
        private SKCanvas? canvas;
        private int index;
        private bool disposed, retained, valid;
        internal bool AcquireUnavailable, RejectPresentation;
        internal long Generation = 1;
        internal SKRectI LastPaintClip;

        internal SimulatedGpuBacking(PixelSize size)
        {
            images = [CreateBitmap(), CreateBitmap()];
            SKBitmap CreateBitmap() => new(size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        }

        public GpuTechnology PreferredTechnology => GpuTechnology.OpenGL;
        public bool Supports(GpuTechnology technology) => technology == PreferredTechnology;
        public IGpuRenderTarget CreateTarget(GpuTechnology technology) => this;
        internal SKBitmap? Presented { get; private set; }

        internal void PoisonNextBuffer() => images[index].Erase(SKColors.Magenta);

        public GpuTargetFrame? BeginFrame() => BeginFrame(false);

        public GpuTargetFrame? BeginFrame(bool retainComposition)
        {
            if (AcquireUnavailable) return null;
            retained = retainComposition;
            var backing = images[retained ? 0 : index];
            canvas = new SKCanvas(backing);
            // For a rotating target, an unchanged generation still allows different images.
            bool preserved = retained && valid;
            valid = false;
            return new(canvas, backing.Info, Generation, null, null, null, preserved);
        }

        public bool EndFrame(bool present)
        {
            LastPaintClip = canvas!.DeviceClipBounds;
            canvas.Flush();
            canvas.Dispose();
            canvas = null;
            if (!present || RejectPresentation) return false;
            Presented = images[retained ? 0 : index];
            valid = retained;
            if (!retained) index = 1 - index;
            return true;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            canvas?.Dispose();
            foreach (var image in images)
                image.Dispose();
        }
    }
}
