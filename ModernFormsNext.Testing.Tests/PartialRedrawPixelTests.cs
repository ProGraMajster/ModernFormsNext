using System.Drawing;
using ModernFormsNext.Animations;
using ModernFormsNext.Diagnostics;
using SkiaSharp;
using Xunit;
using Rect = ModernFormsNext.WindowKit.Rect;
using PersistentSurface = ModernFormsNext.Testing.Tests.HighDpiRegressionTests.PersistentSurface;

namespace ModernFormsNext.Testing.Tests;

public sealed class PartialRedrawPixelTests
{
    public static TheoryData<double> Scales => HighDpiRegressionTests.Scales;

    [Fact]
    public void CardGradientImageAndScrolledFooterRespectExplicitMinimum()
    {
        using var host = ModernFormsTestHost.Create();
        using var icon = new SKBitmap(24, 24);
        icon.Erase(SKColors.Lime);
        var gradient = new Drawing.LinearGradientBrush { End = new PointF(1, 0) };
        gradient.GradientStops.Add(new Drawing.GradientStop(Color.Red, 0));
        gradient.GradientStops.Add(new Drawing.GradientStop(Color.Blue, 1));
        var root = new ColorPanel(SKColors.White);
        var card = root.Controls.Add(new Card { Bounds = new(16, 16, 200, 110), AutoScroll = true,
            Text = "Details", LeadingImage = icon, BackgroundBrush = gradient,
            AutoScrollMinSize = new Size(0, 240) });
        var body = card.Controls.Add(new Panel { Dock = DockStyle.Fill, Height = 66 });
        var footer = card.Controls.Add(new Button { Dock = DockStyle.Bottom, Height = 32, Text = "Action" });
        int calls = 0;
        footer.Click += (_, _) => calls++;
        var window = host.Show(root, new TestViewport(360, 320, 2.25));
        using var surface = new PersistentSurface(window);
        surface.PaintFull();
        SKColor Pixel(int x, int y) => surface.Bitmap.GetPixel((int)(x * 2.25), (int)(y * 2.25));
        Assert.Equal(SKColors.Lime, Pixel(42, 42));
        Assert.True(Pixel(40, 23).Red > Pixel(40, 23).Blue);
        Assert.True(Pixel(176, 23).Blue > Pixel(176, 23).Red);
        Assert.Equal(132, card.VerticalScrollProperties.Maximum);
        Assert.Equal(body.Bottom, footer.Top);
        Assert.True(body.Height >= 66);
        CheckMutation(root, window, surface, () => window.Input.Wheel(new Point(40, 40), new Point(0, -100)));
        Assert.Equal(97, footer.Bottom);
        CheckMutation(root, window, surface, () => window.Input.Click(footer));
        Assert.Equal(1, calls);
        CheckMutation(root, window, surface, () => card.Subtitle = "A much longer summary that needs several lines.");
        Assert.Equal(new Size(0, 240), card.AutoScrollMinSize);
        Assert.Equal(body.Bottom, footer.Top);
        Assert.True(body.Height >= 66);
        CheckMutation(root, window, surface, () => card.Size = new Size(300, 290));
        Assert.Equal(0, card.VerticalScrollProperties.Value);
        Assert.Equal(new Size(0, 240), card.AutoScrollMinSize);
        Assert.Throws<ArgumentOutOfRangeException>(() => card.AutoScrollMinSize = new Size(-1, 0));
    }

    [Fact]
    public void CardScrollReachesLastPaintedLineAndResetsAfterResizeAt225Percent()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new ColorPanel(SKColors.White);
        var card = root.Controls.Add(new Card { Bounds = new(12, 12, 120, 80), AutoScroll = true,
            Text = "Large wrapping title", Subtitle = "Extra details below\nEND" });
        card.Style.FontSize = 22;
        card.Style.ForegroundColor = SKColors.Black;
        card.Style.BackgroundColor = SKColors.White;
        var window = host.Show(root, new TestViewport(540, 300, 2.25));
        using var surface = new PersistentSurface(window);
        surface.PaintFull();
        Assert.Empty(card.Controls);
        void Wheel() => window.Input.Wheel(new Point(50, 40), new Point(0, -1));
        CheckMutation(root, window, surface, Wheel);
        Assert.True(card.VerticalScrollProperties.Value > 0);
        CheckMutation(root, window, surface, () =>
        {
            for (int tick = 0; tick < 240 && card.VerticalScrollProperties.Value < card.VerticalScrollProperties.Maximum; tick++)
                Wheel();
        });
        Assert.Equal(card.VerticalScrollProperties.Maximum, card.VerticalScrollProperties.Value);
        // The final line ends eight logical units before the lower padding.
        int ink = 0;
        for (int y = 48 * 225 / 100; y < 71 * 225 / 100; y++)
            for (int x = 26 * 225 / 100; x < 91 * 225 / 100; x++)
                if (surface.Bitmap.GetPixel(x, y).Red < 80) ink++;
        Assert.True(ink > 60);
        for (int cycle = 0; cycle < 3; cycle++)
        {
            CheckMutation(root, window, surface, () => card.Size = new Size(480, 260));
            Assert.Equal(0, card.VerticalScrollProperties.Value);
            Assert.Equal(454, card.DisplayRectangle.Width);
            CheckMutation(root, window, surface, () => card.Size = new Size(120, 80));
            Assert.Equal(79, card.DisplayRectangle.Width);
            CheckMutation(root, window, surface, Wheel);
            Assert.True(card.VerticalScrollProperties.Value > 0);
        }
        CheckMutation(root, window, surface, () => { card.Text = ""; card.Subtitle = ""; });
        Assert.Equal(0, card.VerticalScrollProperties.Value);
        Assert.Equal(new Rectangle(13, 13, 94, 54), card.DisplayRectangle);
        Assert.Equal(Size.Empty, card.AutoScrollMinSize);

        // 40 image + 8 gap + 24 padding + 2 border. A one-unit change toggles chrome.
        using var icon = new SKBitmap(40, 40);
        icon.Erase(SKColors.Coral);
        CheckMutation(root, window, surface, () => card.LeadingImage = icon);
        for (int cycle = 0; cycle < 3; cycle++)
        {
            CheckMutation(root, window, surface, () => card.Height = 73);
            Assert.Equal(79, card.DisplayRectangle.Width);
            Assert.Equal(1, card.VerticalScrollProperties.Maximum);
            CheckMutation(root, window, surface, Wheel);
            Assert.Equal(1, card.VerticalScrollProperties.Value);
            CheckMutation(root, window, surface, () => card.Height = 74);
            Assert.Equal(94, card.DisplayRectangle.Width);
            Assert.Equal(0, card.VerticalScrollProperties.Value);
        }
        card.LeadingImage = null;
    }

    [Fact]
    public void CardAnimatedWrappingAndReentrantVariantKeepRetainedLayoutAt225Percent()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new ColorPanel(SKColors.White);
        var card = root.Controls.Add(new Card { Bounds = new(20, 20, 224, 320), Interactive = true,
            Text = "A multi line heading with several words" });
        card.Style.FontSize = 12;
        card.StyleHover.FontSize = 28;
        card.StyleTransitions.Add(VisualState.Normal, VisualState.Hover,
            new VisualStateTransition { Duration = TimeSpan.FromMilliseconds(120), Easing = Easings.Linear });
        var body = card.Controls.Add(new Button { Dock = DockStyle.Fill, Text = "Body" });
        int clicks = 0;
        body.Click += (_, _) => clicks++;
        var window = host.Show(root, new TestViewport(300, 370, 2.25));
        using var surface = new PersistentSurface(window);
        surface.PaintFull();
        int start = body.Top;
        CheckMutation(root, window, surface, () => window.Input.Move(new Point(45, 40)));
        for (int i = 0; i < 3; i++)
        {
            CheckMutation(root, window, surface, () => host.Clock.Advance(TimeSpan.FromMilliseconds(40)));
            Assert.Equal(card.DisplayRectangle, body.Bounds);
        }
        Assert.True(body.Top > start);
        Assert.Equal(28, card.CurrentStyle.GetFontSize());
        CheckMutation(root, window, surface, () => window.Input.Click(body));
        Assert.True(body.Focused);
        Assert.Equal(1, clicks);
        bool changed = false;
        root.Invalidated += (_, _) =>
        {
            if (changed) return;
            changed = true;
            card.Variant = CardVariant.Outlined;
        };
        CheckMutation(root, window, surface, () => card.Variant = CardVariant.Elevated);
        Assert.True(changed);
        Assert.Equal(CardVariant.Outlined, card.Variant);
        Assert.Null(card.Shadow);
        Assert.Equal(1, card.Style.Border.GetWidth());
        Assert.Equal(card.DisplayRectangle, body.Bounds);
    }

    [Theory]
    [InlineData(1d)]
    [InlineData(2.25d)]
    public void CardArtworkFocusAndShadowMatchFullFramesAndReuseOneFilter(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        using var image = new SKBitmap(40, 40);
        image.Erase(SKColors.Red);
        var root = new ColorPanel(SKColors.White);
        var card = root.Controls.Add(new Card { Variant = CardVariant.Elevated, Padding = Padding.Empty,
            LeadingImage = image, Text = "Summary", Bounds = new(24, 24, 208, 152), Interactive = true });
        card.Style.BackgroundColor = SKColors.White;
        card.Style.Border.Radius = 18;
        var child = card.Controls.Add(new Button { Dock = DockStyle.Bottom, Height = 38 });
        var window = host.Show(root, new TestViewport(330, 235, scale));
        using var surface = new PersistentSurface(window);
        surface.PaintFull();
        SKColor Pixel(int x, int y) => surface.Bitmap.GetPixel((int)(x * scale), (int)(y * scale));
        Assert.NotEqual(SKColors.Red, Pixel(25, 25));
        Assert.Equal(SKColors.Red, Pixel(44, 44));
        Assert.NotEqual(SKColors.White, Pixel(125, 178));
        var filter = typeof(Control).GetField("shadowMaskFilter", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var first = filter.GetValue(card);
        Assert.NotNull(first);
        CheckMutation(root, window, surface, () => card.RightToLeft = RightToLeft.Yes);
        Assert.Equal(SKColors.Red, Pixel(212, 44));
        CheckMutation(root, window, surface, () => window.Input.Click(child));
        Assert.True(child.Focused);
        CheckMutation(root, window, surface, () => card.IsSelected = true);
        CheckMutation(root, window, surface, () => card.Width = 260);
        Assert.Same(first, filter.GetValue(card));
        CheckMutation(root, window, surface, () => card.Variant = CardVariant.Flat);
        Assert.Null(filter.GetValue(card));
        Assert.Equal(SKColors.White, Pixel(125, 178));
        card.LeadingImage = null;
        card.Dispose();
        Assert.Equal(SKColors.Red, image.GetPixel(10, 10));
    }

    [Theory]
    [MemberData(nameof(Scales))]
    public void GeometryVisibilityRemovalAndReparentRestoreExposedPixels(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new ColorPanel(SKColors.Navy);
        var parent = root.Controls.Add(new ColorPanel(SKColors.Beige) { Bounds = new(10, 10, 300, 230) });
        var other = root.Controls.Add(new ColorPanel(SKColors.Green) { Bounds = new(320, 10, 130, 230) });
        var child = parent.Controls.Add(new Button { Bounds = new(20, 20, 110, 60), Text = "Move me" });
        var window = host.Show(root, new TestViewport(470, 280, scale));
        using var surface = new PersistentSurface(window);
        surface.PaintFull();
        Check(() => child.Location = new(170, 100));
        Assert.Equal(SKColors.Beige, Pixel(50, 50)); // The old button interior is now parent background.
        Assert.NotEqual(SKColors.Beige, Pixel(200, 130));
        Check(() => child.Size = new(60, 30));
        Assert.Equal(SKColors.Beige, Pixel(270, 155)); // Area exposed by shrinking.
        Check(() => child.Visible = false);
        Assert.Equal(SKColors.Beige, Pixel(200, 130));
        Check(() => child.Visible = true);
        Check(() => parent.Controls.Remove(child));
        Assert.Equal(SKColors.Beige, Pixel(200, 130));
        Check(() => parent.Controls.Add(child));
        Check(() => { child.Location = new(20, 20); other.Controls.Add(child); });
        Assert.Equal(SKColors.Beige, Pixel(200, 130));
        Assert.NotEqual(SKColors.Green, Pixel(360, 50));
        Check(() => child.Bounds = new(40, 80, 70, 50));
        Check(() => child.Anchor = AnchorStyles.Right | AnchorStyles.Bottom);
        Check(() => other.Size = new(140, 240));
        Check(() => child.Dock = DockStyle.Bottom);
        Check(() => other.Size = new(130, 230));

        void Check(Action change) => CheckMutation(root, window, surface, change);
        SKColor Pixel(int x, int y) => surface.Bitmap.GetPixel((int)(x * scale), (int)(y * scale));
    }

    [Theory]
    [MemberData(nameof(Scales))]
    public void MovingTranslucentTransformedSiblingRestoresUnderlyingContent(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new ColorPanel(SKColors.Navy);
        var parent = root.Controls.Add(new ColorPanel(SKColors.Beige) { Bounds = new(10, 10, 350, 230) });
        parent.Controls.Add(new ColorPanel(SKColors.Gold) { Bounds = new(20, 20, 230, 160) });
        var moving = parent.Controls.Add(new ColorPanel(new SKColor(255, 0, 0, 160)) { Bounds = new(40, 40, 90, 60) });
        var window = host.Show(root, new TestViewport(400, 280, scale));
        using var surface = new PersistentSurface(window);
        surface.PaintFull();
        foreach (Action change in new Action[] {
            () => moving.Location = new(180, 130), () => moving.Size = new(45, 30),
            () => moving.Rotation = 29, () => moving.ScaleX = 1.5f,
            () => moving.TranslationX = -240, () => moving.TranslationX = 600,
            () => { moving.TranslationX = 0; moving.Rotation = 0; moving.ScaleX = 1; },
            () => moving.Visible = false, () => moving.Visible = true })
            CheckMutation(root, window, surface, change);
        Assert.Equal(SKColors.Gold, surface.Bitmap.GetPixel((int)(75 * scale), (int)(75 * scale)));
    }

    [Theory]
    [MemberData(nameof(Scales))]
    public void TestClockIntermediateLayoutAndTransformFramesLeaveNoOldGeometry(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new ColorPanel(SKColors.Beige);
        var target = root.Controls.Add(new ColorPanel(SKColors.Crimson) { Bounds = new(20, 20, 80, 50) });
        var window = host.Show(root, new TestViewport(400, 280, scale));
        using var surface = new PersistentSurface(window);
        surface.PaintFull();
        var animation = AnimationScheduler.Default.Start(target, "pixel-movement", progress => {
            target.TranslationX = 210 * progress;
            target.TranslationY = 80 * progress;
            target.Rotation = 35 * progress;
        }, new AnimationOptions { Duration = TimeSpan.FromSeconds(1), Easing = Easings.Linear });
        for (int frame = 0; frame < 4; frame++)
            CheckMutation(root, window, surface, () => host.Clock.Advance(TimeSpan.FromMilliseconds(250)));
        Assert.Equal(AnimationState.Completed, animation.State);
        CheckMutation(root, window, surface, () => { target.TranslationX = 0; target.TranslationY = 0; target.Rotation = 0; });
        target.LayoutTransition = new LayoutTransition { Duration = TimeSpan.FromSeconds(1), Easing = Easings.Linear };
        CheckMutation(root, window, surface, () => target.Bounds = new(230, 160, 40, 30));
        for (int frame = 0; frame < 4; frame++)
            CheckMutation(root, window, surface, () => host.Clock.Advance(TimeSpan.FromMilliseconds(250)));
        Assert.Equal(SKColors.Beige, surface.Bitmap.GetPixel((int)(50 * scale), (int)(45 * scale)));
        Assert.Equal(SKColors.Crimson, surface.Bitmap.GetPixel((int)(245 * scale), (int)(175 * scale)));
    }

    [Theory]
    [MemberData(nameof(Scales))]
    public void GridAndScrollablePanelRepaintRowsAndExposedViewport(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new ColorPanel(SKColors.Navy);
        var grid = root.Controls.Add(new DataGridView { Bounds = new(200, 150, 250, 150) });
        grid.Columns.Add("Row", 130); grid.Columns.Add("Value", 150);
        for (int row = 0; row < 30; row++) grid.Rows.Add($"Unique row {row:00}", $"Value {row * 17}");
        var flow = root.Controls.Add(new FlowLayoutPanel { Bounds = new(10, 10, 160, 240), AutoScroll = true,
            FlowDirection = FlowDirection.TopDown, WrapContents = false });
        for (int row = 0; row < 12; row++) flow.Controls.Add(new Button { Size = new(120, 40), Text = $"Item {row}" });
        var window = host.Show(root, new TestViewport(480, 340, scale));
        window.LayoutUntilStable();
        using var surface = new PersistentSurface(window);
        surface.PaintFull();
        byte[] before = surface.Bitmap.Bytes;
        foreach (int row in new[] { 1, 6, 17, 3, 0 })
            CheckMutation(root, window, surface, () => grid.FirstDisplayedScrollingRowIndex = row);
        Assert.Equal(before, surface.Bitmap.Bytes);
        foreach (int value in new[] { 40, 110, 180, 20, 0 })
            CheckMutation(root, window, surface, () => flow.VerticalScrollProperties.Value = value);
        Assert.Equal(before, surface.Bitmap.Bytes);
    }

    [Fact]
    public void FiveKHoverKeepsBoundedDamageAndReusesFramebuffer()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new ColorPanel(SKColors.Beige);
        var button = root.Controls.Add(new Button { Bounds = new(200, 150, 180, 40), Text = "Hover" });
        var window = host.Show(root, new TestViewport(2275, 1280, 2.25));
        window.Backend.Resize(new ModernFormsNext.WindowKit.Size(5120 / 2.25, 2880 / 2.25));
        using var surface = new PersistentSurface(window);
        surface.PaintFull();
        window.Backend.ConsumePendingInvalidations();
        window.Input.Move(button);
        var damage = Assert.IsType<Rect>(window.Backend.PendingInvalidationRegion);
        Assert.True(damage.Width * damage.Height < window.Backend.ClientSize.Width * window.Backend.ClientSize.Height / 100);
        using var profiler = PerformanceProfiler.Start();
        surface.Paint(damage);
        var frame = Assert.Single(profiler.Capture().Frames);
        Assert.Equal(PerformanceRedraw.PartialSurface, frame.RenderInfo.Redraw);
        Assert.Equal(0, frame.Work.SurfaceAllocations);
        Assert.Equal(0, frame.Work.LayoutPasses);
        Assert.Equal(5120, surface.Bitmap.Width);
        Assert.Equal(2880, surface.Bitmap.Height);
        AssertMatchesFull(root, surface);
    }

    [Theory]
    [MemberData(nameof(Scales))]
    public void ShadowRippleBorderAndFocusStayInsideTheirCompositedDamage(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new ColorPanel(SKColors.Beige);
        var group = root.Controls.Add(new GroupBox { Bounds = new(20, 20, 160, 120), Text = "Shadow",
            ShowShadow = true, ShadowBlur = 5, ShadowOffset = new Point(4, 6) });
        var button = root.Controls.Add(new Button { Bounds = new(210, 150, 130, 45), Text = "Ripple",
            Ripple = new RippleEffect { Duration = TimeSpan.FromSeconds(1), Color = Color.FromArgb(140, 255, 0, 0) } });
        button.StyleFocused.Border.Width = 2;
        button.StyleFocused.Border.Color = SKColors.Blue;
        var window = host.Show(root, new TestViewport(400, 280, scale));
        using var surface = new PersistentSurface(window);
        surface.PaintFull();
        CheckMutation(root, window, surface, () => group.Location = new(50, 45));
        CheckMutation(root, window, surface, () => group.Size = new(120, 80));
        CheckMutation(root, window, surface, () => window.Input.Click(button));
        for (int frame = 0; frame < 4; frame++)
            CheckMutation(root, window, surface, () => host.Clock.Advance(TimeSpan.FromMilliseconds(250)));
        CheckMutation(root, window, surface, () => group.Visible = false);
    }

    [Theory]
    [InlineData(1d)]
    [InlineData(1.25d)]
    [InlineData(2d)]
    public void ThemeAndDynamicCaptionRepaintInsideClippedViewport(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var immediate = new ThemeApplyOptions { Transition = new ThemeTransitionOptions { Enabled = false } };
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Light, immediate).Success);
        var root = new ColorPanel(SKColors.Navy);
        var viewport = root.Controls.Add(new ColorPanel(SKColors.Beige) { Bounds = new(20, 20, 130, 64) });
        const string key = "S02B.Caption";
        viewport.Resources[key] = "Before";
        var caption = viewport.Controls.Add(new Label { Bounds = new(4, 4, 190, 26) });
        caption.SetResourceReference(nameof(Label.Text), key);
        viewport.Controls.Add(new Button { Text = "Save", Bounds = new(40, 32, 140, 30) });
        var window = host.Show(root, new TestViewport(240, 120, scale));
        using var surface = new PersistentSurface(window);
        surface.PaintFull();
        byte[] initial = surface.Bitmap.Bytes;

        CheckMutation(root, window, surface, () => viewport.Resources[key] = "Zażółć 123");
        Assert.Equal("Zażółć 123", caption.Text);
        byte[] updated = surface.Bitmap.Bytes;
        Assert.False(initial.AsSpan().SequenceEqual(updated));
        CheckMutation(root, window, surface, () => Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Dark, immediate).Success));
        Assert.False(updated.AsSpan().SequenceEqual(surface.Bitmap.Bytes));
        Assert.Equal(new Rectangle(4, 4, 190, 26), caption.Bounds);
        Assert.Equal(SKColors.Navy, surface.Bitmap.GetPixel((int)(155 * scale), (int)(65 * scale)));
    }

    private static void CheckMutation(Control root, TestWindowHost window, PersistentSurface surface, Action change)
    {
        window.Backend.ConsumePendingInvalidations();
        change();
        // Paint precisely the requested region into the same backing as the previous frame.
        // Comparing dirty rectangles alone cannot detect stale cached/presented pixels.
        if (window.Backend.PendingInvalidationRegion is { } damage)
            surface.Paint(damage);
        AssertMatchesFull(root, surface);
    }

    private static void AssertMatchesFull(Control root, PersistentSurface surface)
    {
        byte[] partial = surface.Bitmap.Bytes;
        Dirty(root);
        surface.PaintFull();
        Assert.Equal(surface.Bitmap.Bytes, partial);
    }

    private static void Dirty(Control control)
    {
        control.Invalidate();
        foreach (var child in control.Controls) Dirty(child);
    }

    private sealed class ColorPanel(SKColor color) : Panel
    {
        protected override void OnPaintBackground(PaintEventArgs e) => e.Canvas.Clear(color);
    }
}
