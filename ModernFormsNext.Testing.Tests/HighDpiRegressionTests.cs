using System.Drawing;
using System.Reflection;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.WindowKit.Controls.Platform.Surfaces;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;
using Xunit;
using Rect = ModernFormsNext.WindowKit.Rect;

namespace ModernFormsNext.Testing.Tests;

public sealed class HighDpiRegressionTests
{
    public static TheoryData<double> Scales => new() { 1, 1.25, 1.5, 1.75, 2, 2.25, 2.5 };

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task EllipticalCompactDialogRevealsFieldsAndKeepsActionsAvailable(bool apply, bool keyboard)
    {
        using var host = ModernFormsTestHost.Create();
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Dark, new ThemeApplyOptions { TextScale = 1.5 }).Success);
        var owner = host.Show(new Form());
        var source = new Drawing.RadialGradientBrush();
        source.SetRadii(40, 20, Drawing.RadialGradientMappingMode.Absolute);
        using var form = new BrushEditDialogForm(source) { UseSystemDecorations = true };
        var dialog = host.ShowDialog(form, owner, new TestViewport(320, 480, 2.25));
        var viewport = form.Controls.OfType<Panel>().Single();
        var x = viewport.Controls.OfType<TextBox>().Single(f => f.AccessibleName == "Radius X");
        var y = viewport.Controls.OfType<TextBox>().Single(f => f.AccessibleName == "Radius Y");
        Assert.True(dialog.Input.Focus(x));
        dialog.Input.PressKey(Keys.Tab);
        Assert.Same(y, dialog.FocusedControl);
        Assert.True(viewport.TouchScrollPosition.X != 0);
        using var image = dialog.CaptureRenderedSnapshot();
        Point Center(Control target)
        {
            var point = target.PointToScreen(new Point(target.ScaledWidth / 2, target.ScaledHeight / 2));
            return new Point((int)Math.Round((point.X - form.Location.X) / 2.25),
                (int)Math.Round((point.Y - form.Location.Y) / 2.25));
        }
        void Tap(Control target)
        {
            var center = Center(target);
            Assert.True(new Rectangle(Point.Empty, form.ClientSize).Contains(center));
            dialog.Input.Touch(1, ControlSurfacePointerAction.Down, center);
            dialog.Input.Touch(1, ControlSurfacePointerAction.Up, center);
        }
        Tap(x);
        Assert.Same(x, dialog.FocusedControl);
        Tap(y);
        Assert.Same(y, dialog.FocusedControl);
        var action = form.Controls.OfType<Button>().Single(b => b.Text == (apply ? "OK" : "Cancel"));
        Assert.True(action.Top >= viewport.Bottom && action.Bottom <= form.ClientSize.Height);
        if (keyboard)
        {
            Assert.True(dialog.Input.Focus(action));
            dialog.Input.PressKey(Keys.Space);
        }
        else Tap(action);
        Assert.Equal(apply ? DialogResult.OK : DialogResult.Cancel, await dialog.DialogCompletion!.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Theory]
    [InlineData(1.25)]
    [InlineData(2.25)]
    public void AbsoluteBackgroundBorderAndStrokeHaveIndependentPaintOrigins(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        static Drawing.RadialGradientBrush Glow(float x, float y)
        {
            var brush = new Drawing.RadialGradientBrush
            {
                CenterPoint = new(x, y),
                GradientStops = { new Drawing.GradientStop(Color.Black, 0), new Drawing.GradientStop(Color.White, 1) }
            };
            brush.SetRadii(40, 20, Drawing.RadialGradientMappingMode.Absolute);
            return brush;
        }

        var root = new Panel { BackgroundBrush = Glow(40, 20) };
        var retained = root.Controls.Add(new Panel { Bounds = new(101, 11, 240, 210) });
        retained.SetControlBehavior(ControlBehaviors.Transparent);
        var child = retained.Controls.Add(new Control { Bounds = new(7, 9, 160, 80), BackgroundBrush = Glow(40, 20) });
        child.Style.Border.Width = 8;
        child.Style.BorderBrush = Glow(40, 4);
        var shape = retained.Controls.Add(new Ellipse { Bounds = new(7, 101, 160, 80), Stroke = Glow(56, 0), StrokeThickness = 8 });
        var window = host.Show(root, new TestViewport(400, 300, scale));
        window.LayoutUntilStable();
        using var surface = new PersistentSurface(window);
        surface.PaintFull();

        // Child buffers are composed at each ancestor's truncated device origin.
        int Device(int logical) => (int)(logical * scale);
        int left = Device(101) + Device(7), top = Device(11) + Device(9);
        void CheckPixels()
        {
            Assert.InRange(surface.Bitmap.GetPixel(Device(60), Device(20)).Red, (byte)127, (byte)133);
            Assert.InRange(surface.Bitmap.GetPixel(left + Device(60), top + Device(20)).Red, (byte)127, (byte)133);
            Assert.InRange(surface.Bitmap.GetPixel(left + Device(60), top + Device(4)).Red, (byte)127, (byte)133);
            Assert.InRange(surface.Bitmap.GetPixel(left + Device(80), Device(11) + Device(101) + Device(4)).Red, (byte)127, (byte)133);
        }
        CheckPixels();
        window.Backend.ConsumePendingInvalidations();
        shape.Invalidate();
        surface.Paint(Assert.IsType<Rect>(window.Backend.PendingInvalidationRegion));
        CheckPixels();
        var partial = surface.Bitmap.Bytes;
        InvalidateTree(root);
        surface.PaintFull();
        Assert.Equal(surface.Bitmap.Bytes, partial);

        using var bitmap = new SKBitmap(Device(160), Device(80));
        using var canvas = new SKCanvas(bitmap);
        child.RaisePaintBackground(new PaintEventArgs(bitmap.Info, canvas, scale));
        Assert.InRange(bitmap.GetPixel(Device(60), Device(20)).Red, (byte)127, (byte)133);
    }

    [Fact]
    public void NestedBackgroundRestoresOuterOwnerAfterThrownPaint()
    {
        using var host = ModernFormsTestHost.Create();
        var glow = new Drawing.RadialGradientBrush
        {
            CenterPoint = new(40, 20),
            GradientStops = { new Drawing.GradientStop(Color.Black, 0), new Drawing.GradientStop(Color.White, 1) }
        };
        glow.SetRadii(40, 20, Drawing.RadialGradientMappingMode.Absolute);
        using var nested = new FailingBackground { Size = new(120, 80), BackgroundBrush = glow };
        using var bitmap = new SKBitmap(150, 100);
        using var canvas = new SKCanvas(bitmap);
        canvas.Scale(1.25f);
        var outer = new NestedOwner(() =>
        {
            Assert.Throws<InvalidOperationException>(() => nested.RaisePaintBackground(new PaintEventArgs(bitmap.Info, canvas, 1)));
            Assert.InRange(bitmap.GetPixel(75, 25).Red, (byte)127, (byte)133);
        }, glow);
        var window = host.Show(outer, new TestViewport(180, 100, 2.25));
        using var frame = window.CaptureRenderedSnapshot();
        Assert.InRange(frame.GetPixel(135, 45).Red, (byte)127, (byte)133);
    }

    private sealed class FailingBackground : Control
    {
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            throw new InvalidOperationException("Nested preview failed.");
        }
    }

    private sealed class NestedOwner(Action nested, Drawing.RadialGradientBrush glow) : Control
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            nested();
            SkiaExtensions.RenderBrushBackground(e.Canvas, new SKRect(0, 0, ScaledWidth, ScaledHeight), glow, SKColors.Transparent);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(2.25)]
    public void EllipticalGlowUsesOneScaleAndMatchesFullPaint(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var parent = root.Controls.Add(new Panel { Bounds = new(8, 8, 340, 224) });
        var glow = new Drawing.RadialGradientBrush
        {
            CenterPoint = new(60, 40),
            GradientStops = { new Drawing.GradientStop(Color.Black, 0), new Drawing.GradientStop(Color.White, 1) }
        };
        glow.SetRadii(40, 20, Drawing.RadialGradientMappingMode.Absolute);
        var shape = parent.Controls.Add(new Ellipse { Bounds = new(12, 12, 160, 80), Fill = glow, StrokeThickness = 0 });
        var peer = parent.Controls.Add(new Ellipse { Bounds = new(12, 112, 160, 80), Fill = glow, StrokeThickness = 0 });
        var window = host.Show(root, new TestViewport(400, 300, scale));
        window.LayoutUntilStable();
        using var surface = new PersistentSurface(window);
        surface.PaintFull();
        int x = (int)(100 * scale), y = (int)(60 * scale);
        Assert.InRange(surface.Bitmap.GetPixel(x, y).Red, (byte)127, (byte)133);
        shape.Width = 220;
        window.LayoutUntilStable();
        surface.PaintFull();
        Assert.InRange(surface.Bitmap.GetPixel(x, y).Red, (byte)127, (byte)133);
        window.Backend.ConsumePendingInvalidations();
        int layouts = 0;
        parent.Layout += (_, _) => layouts++;
        shape.Layout += (_, _) => layouts++;
        glow.RadiusX = 80;
        var damage = Assert.IsType<Rect>(window.Backend.PendingInvalidationRegion);
        Assert.True(damage.Width < 400 && damage.Height < 300);
        surface.Paint(damage);
        Assert.Equal(0, layouts);
        foreach (int row in new[] { y, y + (int)(100 * scale) })
            Assert.InRange(surface.Bitmap.GetPixel(x, row).Red, (byte)63, (byte)68);
        var partial = surface.Bitmap.Bytes;
        InvalidateTree(root);
        surface.PaintFull();
        Assert.Equal(surface.Bitmap.Bytes, partial);
        peer.Fill = null;
        shape.Dispose();
        surface.PaintFull();
        window.Backend.ConsumePendingInvalidations();
        glow.RadiusY = 10;
        Assert.Null(window.Backend.PendingInvalidationRegion);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EllipticalDialogEditsPreviewWithoutMutatingSource(bool apply)
    {
        using var host = ModernFormsTestHost.Create();
        using var owner = new Form();
        host.Show(owner);
        var original = new Drawing.RadialGradientBrush
        {
            GradientStops = { new Drawing.GradientStop(Color.Black, 0), new Drawing.GradientStop(Color.White, 1) }
        };
        var dialog = new BrushEditDialog { Brush = original };
        var completion = dialog.ShowDialog(owner);
        if (completion.IsFaulted) await completion;
        using var form = Assert.IsType<BrushEditDialogForm>(Application.OpenForms.Single(f => f.Name == "BrushEditDialog"));
        var fields = form.Controls.OfType<Panel>().Single().Controls;
        var preview = fields.OfType<BrushPreviewPanel>().Single();
        using var bitmap = new SKBitmap(preview.Width, preview.Height);
        using var canvas = new SKCanvas(bitmap);
        preview.RaisePaint(new PaintEventArgs(bitmap.Info, canvas, 1));
        byte[] circular = bitmap.Bytes;
        var mapping = fields.OfType<ComboBox>().Single(c => c.AccessibleName == "Radial mapping");
        var x = fields.OfType<TextBox>().Single(c => c.AccessibleName == "Radius X");
        var ok = form.Controls.OfType<Button>().Single(c => c.Text == "OK");
        x.Text = "0.625";
        mapping.SelectedIndex = 2;
        var y = fields.OfType<TextBox>().Single(c => c.AccessibleName == "Radius Y");
        Assert.Equal("0.625", y.Text);
        x.Text = "80";
        y.Text = "0.5";
        mapping.SelectedIndex = 0;
        Assert.Equal("0.625", x.Text);
        mapping.SelectedIndex = 1;
        Assert.Equal("80", x.Text);
        Assert.Equal("0.5", y.Text);
        x.Text = "NaN";
        Assert.False(ok.Enabled);
        x.Text = "0.75";
        Assert.True(ok.Enabled);
        preview.RaisePaint(new PaintEventArgs(bitmap.Info, canvas, 1));
        Assert.NotEqual(circular, bitmap.Bytes);
        Assert.Same(form.SelectedBrush, preview.Brush);
        Assert.Equal(.5f, original.RadiusX);
        (apply ? ok : form.Controls.OfType<Button>().Single(c => c.Text == "Cancel")).PerformClick();
        Assert.Equal(apply ? DialogResult.OK : DialogResult.Cancel, await completion.WaitAsync(TimeSpan.FromSeconds(5)));
        if (apply)
        {
            var edited = Assert.IsType<Drawing.RadialGradientBrush>(dialog.Brush);
            Assert.Equal((.75f, .5f, Drawing.RadialGradientMappingMode.Relative), (edited.RadiusX, edited.RadiusY, edited.MappingMode));
            Assert.Equal(.625f, edited.Radius);
            Assert.False(edited.HasExplicitOrigin);
        }
        else Assert.Same(original, dialog.Brush);
    }


    [Theory]
    [MemberData(nameof(Scales))]
    public void LogicalClientLayoutTextSpacingInputAndFramebufferAgree(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var content = root.Controls.Add(new Panel { Dock = DockStyle.Fill });
        var sidebar = root.Controls.Add(new Panel { Dock = DockStyle.Left, Width = 236 });
        var button = sidebar.Controls.Add(new Button { Bounds = new Rectangle(18, 18, 192, 46),
            Padding = new Padding(48, 0, 10, 0), Text = "Downloads", TextAlign = ContentAlignment.MiddleLeft });
        using var image = new SKBitmap(16, 16);
        image.Erase(SKColors.Crimson);
        var imageButton = sidebar.Controls.Add(new Button { Bounds = new Rectangle(18, 85, 192, 46), Text = "Image spacing",
            Image = image, ImageAlign = ContentAlignment.MiddleLeft, TextAlign = ContentAlignment.MiddleLeft, TextImageRelation = TextImageRelation.ImageBeforeText });
        var icon = button.Controls.Add(new Control { Bounds = new Rectangle(15, 11, 24, 24) });
        var card = content.Controls.Add(new Panel { Size = new Size(660, 380) });
        content.Layout += (_, _) => card.Location = new Point((content.ClientSize.Width - card.Width) / 2,
            (content.ClientSize.Height - card.Height) / 2);
        var window = host.Show(root, new TestViewport(1200, 700, scale));
        window.LayoutUntilStable();
        Assert.Equal(new Size(1200, 700), root.ClientSize);
        Assert.Equal(new Rectangle(236, 0, 964, 700), content.Bounds);
        Assert.Equal(new Point(152, 160), card.Location);
        Assert.True(new Rectangle(Point.Empty, content.ClientSize).Contains(card.Bounds));
        var text = typeof(Control).Assembly.GetType("ModernFormsNext.Layout.TextImageLayoutEngine")!
            .GetMethod("Layout")!.Invoke(null, [button])!;
        var textBounds = (Rectangle)text.GetType().GetField("TextBounds")!.GetValue(text)!;
        Assert.True(textBounds.Left > icon.ScaledBounds.Right);
        Assert.Equal(button.LogicalToDeviceUnits(48), button.PaddedClientRectangle.Left - button.ClientRectangle.Left);
        var imageLayout = typeof(Control).Assembly.GetType("ModernFormsNext.Layout.TextImageLayoutEngine")!
            .GetMethod("Layout")!.Invoke(null, [imageButton])!;
        var imageBounds = (Rectangle)imageLayout.GetType().GetField("ImageBounds")!.GetValue(imageLayout)!;
        var imageTextBounds = (Rectangle)imageLayout.GetType().GetField("TextBounds")!.GetValue(imageLayout)!;
        Assert.Equal((int)(16 * scale), imageBounds.Width);
        Assert.True(imageBounds.Right <= imageTextBounds.Left);
        bool clicked = false;
        button.Click += (_, _) => clicked = true;
        window.Input.Move(button);
        Assert.True(button.IsHovering);
        window.Input.Click(button);
        Assert.True(clicked);
        using var pixels = window.CaptureRenderedSnapshot();
        Assert.Equal((int)(1200 * scale), pixels.PixelWidth);
        Assert.Equal((int)(700 * scale), pixels.PixelHeight);
        Assert.Equal(pixels.PixelWidth * 4, pixels.RowBytes);
        window.Resize(1400, 800);
        Assert.Equal(new Point(252, 210), card.Location);
    }

    [Theory]
    [MemberData(nameof(Scales))]
    public void LocalDamageMatchesFullPaintWithOverlapAndRetainedAncestorBuffers(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new ColorPanel(SKColors.Navy);
        var parent = root.Controls.Add(new ColorPanel(SKColors.Beige) { Bounds = new Rectangle(10, 10, 350, 250) });
        var changing = parent.Controls.Add(new ColorPanel(SKColors.Red) { Bounds = new Rectangle(30, 20, 80, 60) });
        parent.Controls.Add(new ColorPanel(new SKColor(0, 0, 255, 120)) { Bounds = new Rectangle(65, 45, 70, 50) });
        var untouched = parent.Controls.Add(new ColorPanel(SKColors.Yellow) { Bounds = new Rectangle(220, 150, 60, 40) });
        var window = host.Show(root, new TestViewport(400, 300, scale));
        window.LayoutUntilStable();
        using var surface = new PersistentSurface(window);
        surface.PaintFull();
        int rootPaints = root.PaintCalls;
        surface.PaintFull();
        Assert.Equal(rootPaints, root.PaintCalls); // Hidden implicit scrollbars must not keep ancestors dirty.
        window.Backend.ConsumePendingInvalidations();
        int prior = untouched.PaintCalls;
        changing.Color = SKColors.Green;
        changing.Invalidate();
        var damage = Assert.IsType<Rect>(window.Backend.PendingInvalidationRegion);
        Assert.True(damage.Width * damage.Height < 400 * 300 / 10);
        using var profiler = PerformanceProfiler.Start();
        surface.Paint(damage);
        var frame = Assert.Single(profiler.Capture().Frames);
        Assert.Equal(PerformanceRedraw.PartialSurface, frame.RenderInfo.Redraw);
        Assert.Equal(0, frame.Work.SurfaceAllocations);
        Assert.Equal(0, frame.Work.LayoutPasses);
        Assert.Equal(prior, untouched.PaintCalls);
        var partial = surface.Bitmap.Bytes;
        InvalidateTree(root);
        surface.PaintFull();
        Assert.Equal(surface.Bitmap.Bytes, partial);
        // Old pixels must also be removed when the control moves outside the parent,
        // becomes hidden, or a render transform returns to identity.
        foreach (Action mutation in new Action[] { () => changing.Rotation = 25,
            () => changing.Rotation = 0, () => changing.Left = 600,
            () => changing.Left = 30, () => changing.Visible = false, () => changing.Visible = true }) {
            window.Backend.ConsumePendingInvalidations();
            mutation();
            surface.Paint(Assert.IsType<Rect>(window.Backend.PendingInvalidationRegion));
            partial = surface.Bitmap.Bytes;
            InvalidateTree(root);
            surface.PaintFull();
            Assert.Equal(surface.Bitmap.Bytes, partial);
        }
    }

    [Theory]
    [MemberData(nameof(Scales))]
    public void AnchorFlowAutoSizeScrollCaptureAndDpiTransitionPreserveLogicalLayout(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel { Size = new Size(400, 300) };
        var anchored = root.Controls.Add(new Button { Bounds = new Rectangle(280, 260, 100, 30), Anchor = AnchorStyles.Right | AnchorStyles.Bottom });
        var flow = root.Controls.Add(new FlowLayoutPanel { Bounds = new Rectangle(10, 10, 220, 140), AutoScroll = true,
            FlowDirection = FlowDirection.TopDown, WrapContents = false });
        var label = flow.Controls.Add(new Label { Size = new Size(140, 24), Text = "Logical label" });
        for (int index = 0; index < 8; index++) flow.Controls.Add(new Button { Size = new Size(170, 35), Text = $"Item {index}" });
        var autoSize = root.Controls.Add(new Panel { AutoSize = true, Bounds = new Rectangle(250, 60, 120, 40) });
        var autoChild = autoSize.Controls.Add(new Label { Size = new Size(130, 24), Margin = new Padding(0), Text = "Growing content" });
        var text = root.Controls.Add(new TextBox { Bounds = new Rectangle(10, 170, 180, 34), Text = "DPI text cache" });
        var window = host.Show(root, new TestViewport(400, 300, 1));
        window.LayoutUntilStable();
        Assert.Equal(130, autoSize.Width);
        var labelSize = label.Size;
        var itemBounds = flow.Controls[1].Bounds;
        using var before = window.CaptureRenderedSnapshot();
        window.SetRenderScale(scale);
        window.LayoutUntilStable();
        Assert.Equal(new Size(400, 300), root.ClientSize);
        Assert.InRange(Math.Abs(label.Width - labelSize.Width), 0, 2); // Font hinting may round one logical pixel differently.
        Assert.Equal(itemBounds.Size, flow.Controls[1].Size);
        Assert.Equal(130, autoSize.Width);
        autoChild.Width = 180;
        window.LayoutUntilStable();
        Assert.Equal(180, autoSize.Width);
        window.Resize(500, 400);
        Assert.Equal(new Rectangle(380, 360, 100, 30), anchored.Bounds);
        int scroll = flow.VerticalScrollProperties.Value;
        window.Input.Wheel(new Point(30, 40), new Point(0, -1));
        Assert.True(flow.VerticalScrollProperties.Value > scroll);
        window.Input.Move(anchored);
        window.Input.PointerDown(new Point(400, 370));
        Assert.True(anchored.Capture);
        window.Input.Move(new Point(520, 410));
        window.Input.PointerUp(new Point(520, 410));
        Assert.False(anchored.Capture);
        using var after = window.CaptureRenderedSnapshot();
        Assert.Equal((int)(500 * scale), after.PixelWidth);
        window.SetRenderScale(1);
        window.LayoutUntilStable();
        Assert.Equal(labelSize, label.Size);
        Assert.Equal(180, autoSize.Width);
        Assert.Equal("DPI text cache", text.Text);
        window.Input.Click(anchored);
    }

    [Fact]
    public void FiveKEquivalentUsesExactPhysicalBufferAt225Percent()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var window = host.Show(root, new TestViewport(2275, 1280, 2.25));
        window.Backend.Resize(new ModernFormsNext.WindowKit.Size(5120 / 2.25, 2880 / 2.25));
        using var snapshot = window.Backend.CaptureRenderedSnapshot(16_777_216);
        Assert.Equal(5120, snapshot.PixelWidth);
        Assert.Equal(2880, snapshot.PixelHeight);
        Assert.Equal(20480, snapshot.RowBytes);
        Assert.Equal(58_982_400, (long)snapshot.RowBytes * snapshot.PixelHeight);
    }

    private static void InvalidateTree(Control control)
    {
        control.Invalidate();
        foreach (var child in control.Controls) InvalidateTree(child);
    }

    private sealed class ColorPanel(SKColor color) : Panel
    {
        internal SKColor Color = color;
        internal int PaintCalls;
        protected override void OnPaintBackground(PaintEventArgs e) { PaintCalls++; e.Canvas.Clear(Color); }
    }

    // TestHost's public snapshots intentionally allocate fresh backing. This test instead
    // lends one persistent surface to its existing production Paint callback to verify that
    // damaged pixels can change without losing pixels outside the native-like dirty region.
    internal sealed class PersistentSurface : IFramebufferPlatformSurface, IDisposable
    {
        private static readonly FieldInfo SurfaceField = typeof(HeadlessWindowImpl).GetField("renderingSurfaces", BindingFlags.Instance | BindingFlags.NonPublic)!;
        private readonly TestWindowHost window;
        internal SKBitmap Bitmap { get; }
        internal PersistentSurface(TestWindowHost window)
        {
            this.window = window;
            Bitmap = new SKBitmap((int)(window.Backend.ClientSize.Width * window.Backend.RenderScaling),
                (int)(window.Backend.ClientSize.Height * window.Backend.RenderScaling), SKColorType.Bgra8888, SKAlphaType.Premul);
            SurfaceField.SetValue(window.Backend, new object[] { this });
        }
        public ILockedFramebuffer Lock() => new LockedFramebuffer(Bitmap.GetPixels(),
            new ModernFormsNext.WindowKit.PixelSize(Bitmap.Width, Bitmap.Height), Bitmap.RowBytes,
            new ModernFormsNext.WindowKit.Vector(96 * window.Backend.RenderScaling, 96 * window.Backend.RenderScaling),
            PixelFormat.Bgra8888, () => { });
        internal void Paint(Rect damage) => window.Backend.Paint!(damage);
        internal void PaintFull() => Paint(new Rect(window.Backend.ClientSize));
        public void Dispose() { SurfaceField.SetValue(window.Backend, Array.Empty<object>()); Bitmap.Dispose(); }
    }
}
