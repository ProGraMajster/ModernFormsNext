using System.Drawing;
using ControlGallery.Panels;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class JustifiedGalleryHostTests
{
    [Fact]
    public void GalleryRendersMixedPrintsAndGapsAtChangingScaleAndWidth()
    {
        using var host = ModernFormsTestHost.Create();
        using var panel = new JustifiedGalleryPanel();
        var window = host.Show(panel, 320, 480);
        var view = Assert.IsType<CollectionView>(panel.Controls[0]);
        foreach (double scale in new[] { 1d, 2.25, 1.5 })
        {
            window.SetRenderScale(scale);
            host.LayoutUntilStable();
            Assert.Equal(new Rectangle(0, 0, 60, 120), view.GetItemContainer(0)!.Bounds);
            Assert.Equal(new Rectangle(65, 0, 240, 120), view.GetItemContainer(1)!.Bounds);
            using var pixels = window.CaptureRenderedSnapshot();
            SKColor At(int x) => pixels.GetPixel((int)(x * scale), (int)(10 * scale));
            Assert.Equal(new SKColor(32, 85, 113), At(10));
            Assert.Equal(new SKColor(193, 87, 62), At(70));
            Assert.NotEqual(At(10), At(62));
            Assert.NotEqual(At(70), At(62));
        }
        window.Resize(1024, 550);
        host.LayoutUntilStable();
        Assert.Equal(0, view.GetItemContainer(4)!.Top);
        Assert.Equal(10_000, view.GetVirtualizationSnapshot().AspectRatioReadCount);
    }

    [Theory]
    [InlineData(1d)]
    [InlineData(2.25d)]
    public void GalleryRoutesTouchMouseAndVisualRowKeysThroughRecycledPrints(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        using var panel = new JustifiedGalleryPanel();
        var window = host.Show(panel, new TestViewport(320, 480, scale));
        var view = Assert.IsType<CollectionView>(panel.Controls[0]);
        window.Input.Touch(1, ControlSurfacePointerAction.Down, new(30, 40));
        window.Input.Touch(1, ControlSurfacePointerAction.Up, new(30, 40));
        Assert.Equal(0, view.SelectedIndex);
        window.Input.Click(view.GetItemContainer(1)!);
        Assert.Equal(1, view.SelectedIndex);
        window.Input.PressKey(Keys.Down);
        Assert.Equal(3, view.SelectedIndex);
        Assert.Same(view.GetItemContainer(3), window.FocusedControl);
        window.Input.PressKey(Keys.Up);
        Assert.Equal(1, view.SelectedIndex);
        window.Input.PressKey(Keys.Left);
        Assert.Equal(0, view.SelectedIndex);
        window.Input.PressKey(Keys.End);
        Assert.Equal(9999, view.SelectedIndex);
        Assert.NotNull(view.GetItemContainer(9999));
        window.Input.PressKey(Keys.Home);
        Assert.Equal(0, view.SelectedIndex);
        window.Input.Touch(2, ControlSurfacePointerAction.Down, new(150, 100));
        window.Input.Touch(2, ControlSurfacePointerAction.Move, new(150, 20));
        window.Input.Touch(2, ControlSurfacePointerAction.Up, new(150, 20));
        Assert.True(view.GetItemContainer(0)!.Top < 0);
        Assert.Equal(0, view.SelectedIndex);
        Assert.Empty(host.Dispatcher.UnhandledExceptions);
    }
}
