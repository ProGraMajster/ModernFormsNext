using ModernFormsNext.DataBinding;
using ControlGallery.Panels;
using ModernFormsNext.WindowKit.Input;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class LayoutPanelGalleryTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2.25)]
    public void LayoutPanelGallerySwapsAndRendersWithoutLosingTabOrderOrBindings(double scale)
    {
        // The Linux headless host may supply an empty default typeface without a readable stream.
        using var face = OperatingSystem.IsLinux() ? SkiaSharp.SKTypeface.FromFamilyName("DejaVu Sans") : null;
        using var host = ModernFormsTestHost.Create(new TestViewport(600, 500, scale));
        var sample = new LayoutPanelPanel { BindingContext = new BindingContext() };
        if (face != null)
            foreach (var group in sample.Controls)
                foreach (var child in group.Controls)
                    child.StyleHover.Font = child.Style.Font = face;
        var window = host.Show(sample);
        var tiles = Assert.IsType<LayoutPanel>(sample.Controls[0]);
        var toggle = Assert.IsType<Button>(sample.Controls[1].Controls[0]);
        var gap = Assert.IsType<Button>(sample.Controls[1].Controls[1]);
        var children = tiles.Controls.ToArray();
        var first = children[0];
        var second = children[1];
        var source = new Caption();
        var binding = first.DataBindings.Add(nameof(Control.Text), source, nameof(Caption.Value), true);
        Assert.Equal("Bound", first.Text);
        Assert.Equal(new System.Drawing.Rectangle(12, 12, 160, 56), first.Bounds);
        Assert.Equal(76, second.Top);
        using var stack = window.CaptureRenderedSnapshot();
        Assert.Equal(scale, stack.RenderScale);
        host.Input.Click(gap);
        Assert.Equal(84, second.Top);
        host.Input.Click(toggle);
        Assert.Equal(576, first.Width);
        Assert.Equal(140, second.Top);
        Assert.Equal(308, children[2].Left);
        host.Input.Click(gap);
        Assert.Equal(132, second.Top);
        Assert.Equal(304, children[2].Left);
        using var featured = window.CaptureRenderedSnapshot();
        Assert.False(stack.CopyPixels().AsSpan().SequenceEqual(featured.CopyPixels()));
        host.Input.Click(second);
        Assert.Same(second, host.FocusedControl);
        toggle.PerformClick();
        Assert.Same(second, host.FocusedControl);
        host.Input.PressKey(Keys.Tab);
        Assert.Same(children[2], host.FocusedControl);
        Assert.Equal(children, tiles.Controls.ToArray());
        Assert.All(children, child => Assert.Same(tiles, child.Parent));
        Assert.Same(binding, Assert.Single(first.DataBindings));
        Assert.Equal(160, first.Width);
        Assert.Equal(76, second.Top);
        Assert.Empty(host.Dispatcher.UnhandledExceptions);
    }

    private sealed class Caption
    {
        public string Value { get; set; } = "Bound";
    }
}
