using System.Drawing;
using ModernFormsNext.Accessibility;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class ConstrainedBoxHostTests
{
    [Fact]
    public void RuntimeDpiUsesTheSameBoundsForPixelsPointerFocusAndAccessibility()
    {
        using var host = ModernFormsTestHost.Create();
        var child = new PaintedButton { Margin = Padding.Empty, Text = "Preview", AccessibleName = "Preview" };
        var box = new ConstrainedBox { Dock = DockStyle.Fill, AspectRatio = new(1, 1),
            SizeIncrement = new(4, 4), Content = child };
        var window = host.Show(box, 203, 121);
        int clicks = 0;
        child.Click += (_, _) => clicks++;
        foreach (double scale in new[] { 1, 1.5, 2.25, 1 }) {
            window.SetRenderScale(scale);
            window.LayoutUntilStable();
            Assert.Equal(new Rectangle(41, 0, 120, 120), child.Bounds);
            var peer = child.AccessibilityObject;
            var screen = peer.Bounds;
            Assert.Equal(new Size((int)(120 * scale), (int)(120 * scale)), screen.Size);
            Assert.Same(peer, box.AccessibilityObject.HitTest(screen.Left + 1, screen.Top + 10));
            Assert.NotSame(peer, box.AccessibilityObject.HitTest(screen.Right + 1, screen.Top + 10));
            using var frame = window.CaptureRenderedSnapshot();
            int row = (int)(60 * scale);
            Assert.Equal(SKColors.Lime, frame.GetPixel((int)(42 * scale), row));
            Assert.NotEqual(SKColors.Lime, frame.GetPixel((int)(39 * scale), row));
            Assert.NotEqual(SKColors.Lime, frame.GetPixel((int)(163 * scale), row));
            int before = clicks;
            window.Input.Click(new Point(39, 60));
            Assert.Equal(before, clicks);
            window.Input.Click(new Point(42, 60));
            Assert.Equal(before + 1, clicks);
            Assert.True(child.Focused);
            window.Input.PressKey(Keys.Space);
            Assert.Equal(before + 2, clicks);
            Assert.True(peer.PerformAction(AccessibleActions.Invoke));
            Assert.Equal(before + 3, clicks);
        }
    }

    [Fact]
    public void CollapsedSlotRetiresPointerAndAccessibleHitGeometry()
    {
        using var host = ModernFormsTestHost.Create();
        var child = new Button { Margin = Padding.Empty, Text = "Go" };
        var box = new ConstrainedBox { Dock = DockStyle.Fill, Content = child };
        var window = host.Show(box, new TestViewport(120, 80, 2.25));
        int clicks = 0;
        child.Click += (_, _) => clicks++;
        var peer = child.AccessibilityObject;
        var center = child.PointToScreen(new Point(135, 90));
        Assert.Same(peer, box.AccessibilityObject.HitTest(center.X, center.Y));
        box.Padding = new Padding(60);
        Assert.Equal(Size.Empty, child.Size);
        Assert.Equal(Size.Empty, peer.Bounds.Size);
        Assert.NotSame(peer, box.AccessibilityObject.HitTest(center.X, center.Y));
        Assert.Null(peer.HitTest(center.X, center.Y));
        window.Input.Click(new Point(60, 40));
        Assert.Equal(0, clicks);
        box.Padding = Padding.Empty;
        window.Input.Click(new Point(60, 40));
        Assert.Equal(1, clicks);
    }

    [Fact]
    public void GalleryResizesActivatesAndResetsThePreview()
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new ControlGallery.Panels.ConstrainedBoxPanel { Dock = DockStyle.Fill };
        var window = host.Show(panel, 580, 420);
        var box = panel.Controls.OfType<ConstrainedBox>().Single();
        var toolbar = panel.Controls.OfType<FlowLayoutPanel>().Single();
        var status = panel.Controls.OfType<Label>().Single();
        var preview = Assert.IsType<Button>(box.Content);
        void Choose(string text)
        {
            window.Input.Click(toolbar.Controls.Single(c => c.Text == text));
            window.LayoutUntilStable();
        }
        Assert.Equal(box.Width - 32, preview.Width);
        Choose("16:9");
        Assert.True(preview.Width > 0);
        Assert.Equal(preview.Width * 9, preview.Height * 16);
        Assert.Equal(0, preview.Width % 32);
        int width = preview.Width;
        window.Resize(400, 310);
        window.LayoutUntilStable();
        Assert.True(preview.Width < width);
        Assert.Equal(preview.Width * 9, preview.Height * 16);
        Choose("Square");
        Assert.Equal(preview.Width, preview.Height);
        Assert.Equal(box.Width - 16, preview.Right);
        window.Input.Click(preview);
        Assert.True(preview.Focused);
        Assert.Contains("Activations 1", status.Text);
        Choose("Reset");
        Assert.Equal(new Rectangle(16, 16, box.Width - 32, box.Height - 32), preview.Bounds);
    }

    private sealed class PaintedButton : Button
    {
        protected override void OnPaintBackground(PaintEventArgs e) => e.Canvas.Clear(SKColors.Lime);
        protected override void OnPaint(PaintEventArgs e) => e.Canvas.Clear(SKColors.Lime);
    }
}
