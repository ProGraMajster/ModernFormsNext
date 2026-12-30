using System.ComponentModel;
using System.Drawing;
using System.Reflection;
using ControlGallery.Panels;
using SkiaSharp;
using Xunit;
using PersistentSurface = ModernFormsNext.Testing.Tests.HighDpiRegressionTests.PersistentSurface;

namespace ModernFormsNext.Testing.Tests;

public sealed class WatermarkTests
{
    private sealed class Sheet(SKColor color) : Panel
    {
        protected override void OnPaintBackground(PaintEventArgs e) => e.Canvas.Clear(color);
    }

    private static WatermarkLayer Red() => new() {
        Text = null, Rotation = 0, Opacity = 1, TileSize = new(16, 16), Gap = new(16, 16),
        Painter = static (canvas, bounds) => {
            using var ink = new SKPaint { Color = SKColors.Red };
            canvas.DrawRect(bounds, ink);
        }
    };

    [Theory]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(2.25)]
    public void AboveChildrenInsideAncestorAndPaddingWithNoGhostAfterMoveOrDetach(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Sheet(SKColors.Navy);
        var parent = root.Controls.Add(new Sheet(SKColors.White) { Bounds = new(8, 8, 100, 100) });
        var target = parent.Controls.Add(new Sheet(SKColors.White) { Bounds = new(8, 8, 140, 80), Padding = new(8) });
        target.Controls.Add(new Sheet(SKColors.Green) { Bounds = new(0, 0, 140, 80) });
        var window = host.Show(root, new TestViewport(320, 180, scale));
        using var surface = new PersistentSurface(window);
        SKColor At(int x, int y) => surface.Bitmap.GetPixel((int)(x * scale), (int)(y * scale));
        surface.PaintFull();
        Assert.Equal(SKColors.Green, At(32, 32));
        target.Watermark = Red() with { Phase = new(4, 4) };
        surface.PaintFull();
        Assert.Equal(SKColors.Green, At(20, 20));
        Assert.Equal(SKColors.Red, At(32, 32));
        Assert.Equal(SKColors.Green, At(48, 32));
        Assert.Equal(SKColors.Red, At(64, 32));
        Assert.Equal(SKColors.Navy, At(128, 32));
        target.Watermark = Red() with { Repeat = false, Alignment = ContentAlignment.BottomRight };
        target.Size = new(80, 80);
        surface.PaintFull();
        Assert.Equal(SKColors.Green, At(32, 32));
        Assert.Equal(SKColors.Red, At(80, 80));
        target.TranslationX = 8;
        surface.PaintFull();
        Assert.Equal(SKColors.Green, At(76, 80));
        Assert.Equal(SKColors.Red, At(92, 80));
        target.TranslationX = 0;
        root.Controls.Add(target);
        target.Location = new(160, 16);
        surface.PaintFull();
        Assert.Equal(SKColors.White, At(80, 80));
        Assert.Equal(SKColors.Red, At(224, 80));
        target.Watermark = null;
        surface.PaintFull();
        Assert.Equal(SKColors.Green, At(224, 80));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2.25)]
    public void NestedScrollSubtractsOnlyLocalOffsetOnce(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var outer = new Sheet(SKColors.White) { AutoScroll = true };
        var inner = outer.Controls.Add(new Sheet(SKColors.White) { Bounds = new(40, 48, 160, 140), AutoScroll = true });
        outer.Controls.Add(new Control { Bounds = new(500, 500, 20, 20) });
        inner.Controls.Add(new Control { Bounds = new(400, 400, 20, 20) });
        inner.Watermark = Red() with { Repeat = false, Phase = new(56, 56) };
        var window = host.Show(outer, new TestViewport(260, 220, scale));
        host.LayoutUntilStable();
        using var surface = new PersistentSurface(window);
        SKColor At(int x, int y) => surface.Bitmap.GetPixel((int)(x * scale), (int)(y * scale));
        surface.PaintFull();
        Assert.Equal(SKColors.Red, At(104, 112));
        outer.HorizontalScrollProperties.Value = 16;
        outer.VerticalScrollProperties.Value = 24;
        inner.HorizontalScrollProperties.Value = 32;
        inner.VerticalScrollProperties.Value = 40;
        surface.PaintFull();
        Assert.Equal(SKColors.Red, At(88, 88));
        Assert.Equal(SKColors.White, At(56, 48));
        inner.Watermark = inner.Watermark with { ScrollWithContent = true };
        surface.PaintFull();
        Assert.Equal(SKColors.White, At(88, 88));
        Assert.Equal(SKColors.Red, At(56, 48));
        inner.VerticalScrollProperties.Value = 16;
        surface.PaintFull();
        Assert.Equal(SKColors.White, At(56, 48));
        Assert.Equal(SKColors.Red, At(56, 72));
    }

    [Fact]
    public void RotationAlphaReplacementAndDisposalPreserveBorrowedImages()
    {
        using var bitmap = new SKBitmap(2, 2);
        bitmap.Erase(SKColors.Red);
        using var red = SKImage.FromBitmap(bitmap);
        bitmap.Erase(SKColors.Blue);
        using var blue = SKImage.FromBitmap(bitmap);
        using var target = new Sheet(SKColors.White) { Size = new(64, 64) };
        using var output = new SKBitmap(64, 64);
        using var canvas = new SKCanvas(output);
        var args = new PaintEventArgs(output.Info, canvas, 1);
        void Paint() => target.RaisePaint(args, true);
        target.Watermark = Red() with { Image = red, Painter = null, Opacity = .5f };
        Paint();
        Assert.Equal(new SKColor(255, 127, 127), output.GetPixel(8, 8));
        target.Watermark = target.Watermark with { Image = blue, Opacity = 1 };
        Paint();
        Assert.Equal(SKColors.Blue, output.GetPixel(8, 8));
        target.Watermark = Red() with {
            Rotation = 90, Painter = (c, _) => {
                using var paint = new SKPaint { Color = SKColors.Red };
                c.DrawRect(0, 0, 8, 16, paint);
            }
        };
        Paint();
        Assert.Equal(SKColors.Red, output.GetPixel(12, 4));
        Assert.Equal(SKColors.White, output.GetPixel(4, 12));
        target.Watermark = target.Watermark with { Opacity = 0 };
        Paint();
        Assert.Equal(SKColors.White, output.GetPixel(12, 4));
        target.Dispose();
        Assert.Null(target.Watermark);
        Assert.Equal(2, red.Width);
        Assert.Equal(2, blue.Width);
    }

    [Fact]
    public void TinyTilesReuseOneRasterAndBoundHotAllocationsAndLargeCells()
    {
        using var target = new Control { Size = new(2048, 1024) };
        using var output = new SKBitmap(2048, 1024);
        using var canvas = new SKCanvas(output);
        var args = new PaintEventArgs(output.Info, canvas, 1);
        int paints = 0;
        target.Watermark = Red() with {
            TileSize = new(1, 1), Gap = SizeF.Empty,
            Painter = (c, _) => {
                paints++;
                Assert.InRange(c.DeviceClipBounds.Width, 1, 1024);
                Assert.InRange(c.DeviceClipBounds.Height, 1, 1024);
                c.Clear(SKColors.Red);
            }
        };
        target.RaisePaint(args);
        Assert.Equal(SKColors.Red, output.GetPixel(2047, 1023));
        canvas.ClipRect(SKRect.Create(32, 32));
        for (int i = 0; i < 20; ++i) target.RaisePaint(args);
        var cached = PaintOf(target);
        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; ++i) target.RaisePaint(args);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
        Assert.InRange(bytes, 0, 65536);
        Assert.Same(cached, PaintOf(target));
        Assert.Equal(1, paints);
        target.InvalidateWatermark();
        target.RaisePaint(args);
        Assert.Equal(2, paints);
        target.Watermark = target.Watermark with { TileSize = new(4096, 4096), Text = new string('W', 1024), FontSize = 256 };
        target.RaisePaint(args);
        Assert.Equal(3, paints);
    }

    [Fact]
    public void PainterFailureAndReplacementCannotCorruptParentOrPublishStalePixels()
    {
        using var target = new Control { Size = new(64, 64) };
        using var bitmap = new SKBitmap(64, 64);
        using var canvas = new SKCanvas(bitmap);
        var args = new PaintEventArgs(bitmap.Info, canvas, 1);
        int count = canvas.SaveCount;
        target.Watermark = Red() with { Painter = (c, _) => { c.Save(); c.Translate(4, 4); throw new InvalidOperationException(); } };
        Assert.Throws<InvalidOperationException>(() => target.RaisePaint(args));
        Assert.Equal(count, canvas.SaveCount);
        Assert.Equal(SKMatrix.Identity, canvas.TotalMatrix);
        target.Watermark = Red() with { Painter = (c, _) => {
            c.Clear(SKColors.Blue);
            target.RaisePaint(args);
            target.Watermark = Red();
        } };
        canvas.Clear(SKColors.White);
        target.RaisePaint(args);
        Assert.Equal(SKColors.White, bitmap.GetPixel(4, 4));
        target.RaisePaint(args);
        Assert.Equal(SKColors.Red, bitmap.GetPixel(4, 4));
    }

    [Fact]
    public void DirtyDescendantDoesNotCompoundAlphaAndScaleRetiresTheOwnedPaint()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Sheet(SKColors.White);
        var target = root.Controls.Add(new Sheet(SKColors.White) { Bounds = new(8, 8, 144, 100) });
        var child = target.Controls.Add(new Sheet(SKColors.White) { Bounds = new(4, 4, 16, 16) });
        var window = host.Show(root, new TestViewport(200, 160, 1));
        using (var surface = new PersistentSurface(window)) {
            surface.PaintFull();
            void Damage(Action change)
            {
                window.Backend.ConsumePendingInvalidations();
                change();
                Assert.True(window.Backend.PendingInvalidationRegion.HasValue);
                surface.Paint(window.Backend.PendingInvalidationRegion.Value);
            }
            Damage(() => target.Watermark = Red() with { Opacity = .5f });
            Assert.Equal(new SKColor(255, 127, 127), surface.Bitmap.GetPixel(16, 16));
            var first = surface.Bitmap.Bytes;
            var cached = PaintOf(target);
            Damage(child.Invalidate);
            Assert.Equal(first, surface.Bitmap.Bytes);
            Assert.Same(cached, PaintOf(target));
            Damage(() => target.Visible = false);
            Assert.Equal(SKColors.White, surface.Bitmap.GetPixel(16, 16));
            Damage(() => target.Visible = true);
            Assert.Equal(first, surface.Bitmap.Bytes);
        }
        var old = PaintOf(target);
        window.SetRenderScale(2.25);
        using var scaled = new PersistentSurface(window);
        scaled.PaintFull();
        Assert.Equal(new SKColor(255, 127, 127), scaled.Bitmap.GetPixel(36, 36));
        Assert.Equal(IntPtr.Zero, old.Handle);
        var live = PaintOf(target);
        Assert.NotEqual(IntPtr.Zero, live.Handle);
        target.Dispose();
        Assert.Equal(IntPtr.Zero, live.Handle);
        Assert.Throws<ObjectDisposedException>(() => target.Watermark = Red());
    }

    // Observe the actual native wrapper lifetime separately from painter invocation counts.
    private static SKPaint PaintOf(Control control)
    {
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var renderer = typeof(Control).GetField("watermarkRenderer", fields)!.GetValue(control)!;
        return Assert.IsType<SKPaint>(renderer.GetType().GetField("paint", fields)!.GetValue(renderer));
    }

    [Fact]
    public void AppliedThemeScaleChangesBothLinesAndDetachedBrushStopsInvalidating()
    {
        using var host = ModernFormsTestHost.Create();
        var theme = ThemeManager.Current;
        Assert.True(theme.Apply(BuiltInThemes.Light, new ThemeApplyOptions { TextScale = 1 }).Success);
        var root = new Sheet(SKColors.White);
        var brush = new ModernFormsNext.Drawing.SolidColorBrush(SKColors.Red);
        root.Watermark = new WatermarkLayer {
            TextBrush = brush, SecondaryText = "COPY", TileSize = new(280, 160), Repeat = false,
            Rotation = 0, Opacity = 1, FontSize = 20
        };
        var window = host.Show(root, 280, 160);
        using var surface = new PersistentSurface(window);
        surface.PaintFull();
        int Ink(int start, int end)
        {
            int count = 0;
            for (int y = start; y < end; ++y)
                for (int x = 0; x < 280; ++x) {
                    var pixel = surface.Bitmap.GetPixel(x, y);
                    if (pixel.Red > pixel.Green + 60) ++count;
                }
            return count;
        }
        int primary = Ink(0, 81), secondary = Ink(81, 160);
        Assert.True(primary > 40 && secondary > 15);
        Assert.True(theme.Apply(BuiltInThemes.Dark, new ThemeApplyOptions { TextScale = 1.5 }).Success);
        surface.PaintFull();
        Assert.True(Ink(0, 81) > primary);
        Assert.True(Ink(81, 160) > secondary);
        root.Watermark = null;
        window.Backend.ConsumePendingInvalidations();
        brush.Color = SKColors.Blue;
        Assert.Null(window.Backend.PendingInvalidationRegion);
    }

    [Fact]
    public void GalleryPreservesInputFocusAndAccessibleChildren()
    {
        using var host = ModernFormsTestHost.Create();
        var page = new WatermarkPanel();
        var window = host.Show(page, 480, 450);
        using var surface = new PersistentSurface(window);
        surface.PaintFull();
        var preview = page.Controls.OfType<Panel>().Single(p => p.AutoScroll);
        var action = preview.Controls.OfType<Button>().Single();
        var peer = preview.AccessibilityObject;
        var children = Enumerable.Range(0, peer.GetChildCount()).Select(peer.GetChild).ToArray();
        Assert.NotEmpty(children);
        var mark = preview.Watermark;
        Assert.NotNull(mark);
        int clicks = 0;
        foreach (var layer in new WatermarkLayer?[] { null, mark }) {
            preview.Watermark = layer;
            surface.PaintFull();
            window.Input.Click(action);
            Assert.True(action.Focused);
            Assert.Equal($"Clicks: {++clicks}", action.Text);
            window.Input.PressKey(Keys.Space);
            Assert.Equal($"Clicks: {++clicks}", action.Text);
            window.Input.PressKey(Keys.Tab);
            Assert.True(preview.Controls.OfType<TextBox>().Single().Focused);
            Assert.Equal(children, Enumerable.Range(0, peer.GetChildCount()).Select(peer.GetChild).ToArray());
        }
        window.Input.Click(page.Controls.OfType<Button>().Single(b => b.Text == "Pin to viewport"));
        Assert.False(preview.Watermark!.ScrollWithContent);
        window.Input.Click(page.Controls.OfType<Button>().Single(b => b.Text == "Hide annotation"));
        Assert.Null(preview.Watermark);
    }

    [Fact]
    public void InvalidValuesFailBeforeAttachmentAndDesignerExcludesLayer()
    {
        foreach (float bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1, float.MaxValue }) {
            Assert.Throws<ArgumentOutOfRangeException>(() => new WatermarkLayer { TileSize = new(1, bad) });
            Assert.Throws<ArgumentOutOfRangeException>(() => new WatermarkLayer { Gap = new(bad, 1) });
            Assert.Throws<ArgumentOutOfRangeException>(() => new WatermarkLayer { Opacity = bad });
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => new WatermarkLayer { TileSize = SizeF.Empty });
        Assert.Throws<ArgumentOutOfRangeException>(() => new WatermarkLayer { Phase = new(float.NaN, 0) });
        Assert.Throws<ArgumentOutOfRangeException>(() => new WatermarkLayer { Rotation = 361 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new WatermarkLayer { FontSize = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new WatermarkLayer { Text = new string('a', 1025) });
        Assert.Throws<ArgumentOutOfRangeException>(() => new WatermarkLayer { Alignment = (ContentAlignment)0 });
        var property = TypeDescriptor.GetProperties(typeof(Control))[nameof(Control.Watermark)]!;
        Assert.False(property.IsBrowsable);
        Assert.Equal(DesignerSerializationVisibility.Hidden, property.SerializationVisibility);
    }
}
