using System.Reflection;
using ModernFormsNext.Renderers;
using ModernFormsNext.WindowKit;
using ModernFormsNext.WindowKit.Platform;
using ModernFormsNext.WindowKit.Controls.Platform.Surfaces;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Tests;

[Collection(InputBindingCollectionTests.Name)]
public sealed class WindowRenderingDamageTests
{
    [Theory]
    [InlineData(1d)]
    [InlineData(1.25d)]
    [InlineData(1.5d)]
    [InlineData(2d)]
    public void ProductionPaintPreservesPixelsOutsideOutwardRoundedDamage(double scale)
    {
        using var backing = new Backing((int)(20 * scale), (int)(16 * scale));
        var native = DispatchProxy.Create<IWindowBaseImpl, WindowProxy>();
        var proxy = (WindowProxy)(object)native;
        proxy.Scale = scale;
        proxy.Surfaces = new object[] { backing };
        using var window = new ProbeWindow(native);
        var damage = new Rect(1.1, 1.1, 3.2, 2.7);
        backing.Bitmap.Erase(SKColors.Lime);
        proxy.Paint!(damage);
        int left = (int)Math.Floor(damage.Left * scale), top = (int)Math.Floor(damage.Top * scale);
        int right = (int)Math.Ceiling(damage.Right * scale), bottom = (int)Math.Ceiling(damage.Bottom * scale);
        for (int y = 0; y < backing.Bitmap.Height; y++)
            for (int x = 0; x < backing.Bitmap.Width; x++) {
                bool inside = x >= left && x < right && y >= top && y < bottom;
                Assert.Equal(inside, backing.Bitmap.GetPixel(x, y) != SKColors.Lime);
            }
        Assert.Equal(new[] { "background", "paint" }, window.Order);
        Assert.Equal(1, backing.Unlocks);
        window.Dispose();
        proxy.Paint!(new Rect(0, 0, 20, 16));
        Assert.Equal(1, backing.Unlocks);
        window.adapter.Dispose();
    }

    [Fact]
    public void MovingFrameworkControlReusesItsPixelsAndRecomposesTheOldAndNewAreas()
    {
        using var root = new VisibleRoot { Size = new System.Drawing.Size(50, 24) };
        var child = new Control { Bounds = new System.Drawing.Rectangle(4, 4, 12, 12) };
        child.Style.BackgroundColor = SKColors.Crimson;
        root.Controls.Add(child);
        root.CreateControl();
        using var bitmap = new SKBitmap(50, 24);
        using var canvas = new SKCanvas(bitmap);

        Paint();
        Assert.Equal(SKColors.Crimson, bitmap.GetPixel(8, 8));
        Assert.False(child.NeedsPaint);
        var original = child.GetBackBuffer();

        child.Left = 24;
        Assert.False(child.NeedsPaint);
        Assert.Same(original, child.GetBackBuffer());
        Paint();
        Assert.Equal(SKColors.White, bitmap.GetPixel(8, 8));
        Assert.Equal(SKColors.Crimson, bitmap.GetPixel(28, 8));

        child.Style.BackgroundColor = SKColors.Blue;
        child.Invalidate();
        Assert.True(child.NeedsPaint);
        Paint();
        Assert.Equal(SKColors.Blue, bitmap.GetPixel(28, 8));
        child.Width = 18;
        Assert.True(child.NeedsPaint);

        void Paint()
        {
            canvas.Clear(SKColors.White);
            root.PaintChildren(new PaintEventArgs(bitmap.Info, canvas, 1));
            canvas.Flush();
        }
    }

    [Fact]
    public void MovingAnApplicationPainterStillReevaluatesPositionDependentPixels()
    {
        using var root = new VisibleRoot { Size = new System.Drawing.Size(50, 24) };
        var child = new PositionPainter { Bounds = new System.Drawing.Rectangle(4, 4, 12, 12) };
        root.Controls.Add(child);
        root.CreateControl();
        using var bitmap = new SKBitmap(50, 24);
        using var canvas = new SKCanvas(bitmap);
        var args = new PaintEventArgs(bitmap.Info, canvas, 1);
        root.PaintChildren(args);
        Assert.Equal(SKColors.Crimson, bitmap.GetPixel(8, 8));
        child.Left = 24;
        root.PaintChildren(args);
        Assert.Equal(SKColors.Blue, bitmap.GetPixel(28, 8));
    }

    [Fact]
    public void MovingAClippedNestedControlExposesLocalPixelsAndUpdatesTheAncestorCache()
    {
        using var root = new VisibleRoot { Size = new System.Drawing.Size(50, 24) };
        var parent = root.Controls.Add(new Control { Bounds = new System.Drawing.Rectangle(8, 2, 28, 20) });
        parent.Style.BackgroundColor = SKColors.White;
        var child = parent.Controls.Add(new Control { Bounds = new System.Drawing.Rectangle(20, 2, 16, 12) });
        child.Style.BackgroundColor = SKColors.Crimson;
        var foreground = parent.Controls.Add(new Control { Bounds = new System.Drawing.Rectangle(9, 3, 5, 6) });
        foreground.Style.BackgroundColor = SKColors.Blue;

        root.CreateControl();
        using var bitmap = new SKBitmap(50, 24);
        using var canvas = new SKCanvas(bitmap);
        var args = new PaintEventArgs(bitmap.Info, canvas, 1);
        root.PaintChildren(args);
        Assert.Equal(SKColors.Crimson, bitmap.GetPixel(32, 6));
        Assert.False(child.NeedsPaint);
        var childBuffer = child.GetBackBuffer();

        child.Left = 3;
        Assert.False(child.NeedsPaint);
        Assert.True(parent.NeedsPaint);
        root.PaintChildren(args);
        canvas.Flush();
        Assert.Same(childBuffer, child.GetBackBuffer());
        Assert.Equal(SKColors.White, bitmap.GetPixel(32, 6));
        Assert.Equal(SKColors.Crimson, bitmap.GetPixel(26, 6));
        Assert.Equal(SKColors.Blue, bitmap.GetPixel(19, 6));
    }

    [Fact]
    public void RestoringTheStockLabelRendererCannotReusePixelsFromACustomRenderer()
    {
        using var root = new VisibleRoot { Size = new System.Drawing.Size(50, 24) };
        var label = root.Controls.Add(new Label { Bounds = new System.Drawing.Rectangle(4, 4, 12, 12) });
        label.Style.BackgroundColor = SKColors.Crimson;
        var descendant = label.Controls.Add(new Control { Size = new System.Drawing.Size(2, 2) });
        root.CreateControl();
        using var bitmap = new SKBitmap(50, 24);
        using var canvas = new SKCanvas(bitmap);
        var args = new PaintEventArgs(bitmap.Info, canvas, 1);
        Renderer original = RenderManager.GetRenderer<Renderer>(label)!;
        try
        {
            RenderManager.SetRenderer<Label>(new CustomLabelRenderer());
            root.PaintChildren(args);
            Assert.Equal(SKColors.Blue, bitmap.GetPixel(8, 8));

            RenderManager.SetRenderer<Label>(new LabelRenderer());
            descendant.Invalidate();
            using (new SKAutoCanvasRestore(canvas, true))
            {
                canvas.ClipRect(new SKRect(4, 4, 10, 16));
                root.PaintChildren(args);
            }
            Assert.Equal(SKColors.Blue, label.GetBackBuffer().GetPixel(9, 6));

            label.Left = 24;
            Assert.True(label.NeedsPaint);
            root.PaintChildren(args);
            Assert.Equal(SKColors.Crimson, bitmap.GetPixel(28, 8));
        }
        finally { RenderManager.SetRenderer<Label>(original); }
    }

    private sealed class CustomLabelRenderer : LabelRenderer
    {
        protected override void Render(Label control, PaintEventArgs e) => e.Canvas.Clear(SKColors.Blue);
    }

    private sealed class VisibleRoot : Control
    {
        public override bool Visible { get => true; set => base.Visible = value; }
    }

    private sealed class PositionPainter : Control
    {
        protected override void OnPaint(PaintEventArgs e) =>
            e.Canvas.Clear(Left < 20 ? SKColors.Crimson : SKColors.Blue);
    }

    private sealed class ProbeWindow : WindowBase
    {
        internal readonly List<string> Order = [];
        internal ProbeWindow(IWindowBaseImpl impl) : base(impl) { shown = true; }
        protected override void OnPaintBackground(PaintEventArgs e) {
            Order.Add("background");
            using var paint = new SKPaint { Color = SKColors.Crimson };
            e.Canvas.DrawRect(0, 0, e.Info.Width, e.Info.Height, paint);
        }
        protected override void OnPaint(PaintEventArgs e) { Order.Add("paint"); }
    }
    private class WindowProxy : DispatchProxy
    {
        internal double Scale;
        internal object[] Surfaces = [];
        internal Action<Rect>? Paint;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            switch (method?.Name) {
                case "get_ClientSize": return new Size(20, 16);
                case "get_RenderScaling": case "get_DesktopScaling": return Scale;
                case "get_Surfaces": return Surfaces;
                case "set_Paint": Paint = (Action<Rect>?)args![0]; return null;
            }
            return method is not null && method.ReturnType != typeof(void) && method.ReturnType.IsValueType
                ? Activator.CreateInstance(method.ReturnType) : null;
        }
    }
    private sealed class Backing(int width, int height) : IFramebufferPlatformSurface, IDisposable
    {
        internal SKBitmap Bitmap { get; } = new(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        internal int Unlocks;
        public ILockedFramebuffer Lock() => new LockedFramebuffer(Bitmap.GetPixels(),
            new PixelSize(width, height), Bitmap.RowBytes, new Vector(96, 96), PixelFormat.Bgra8888, () => Unlocks++);
        public void Dispose() => Bitmap.Dispose();
    }
}
