using System.Drawing;
using ModernFormsNext.Drawing;
using ModernFormsNext.Virtualization;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class PipsPagerInteractionTests
{
    [System.Runtime.CompilerServices.UnsafeAccessor(System.Runtime.CompilerServices.UnsafeAccessorKind.Field,
        Name = "explicitSelectionRequest")]
    private static extern ref long RequestSerial(CarouselView source);

    [Theory]
    [InlineData(false, "selection")]
    [InlineData(true, "selection")]
    [InlineData(true, "replacement")]
    [InlineData(false, "replacement")]
    [InlineData(true, "resize")]
    [InlineData(false, "rtl")]
    [InlineData(true, "shrink-expand")]
    public void PointerCannotRetargetAfterDown(bool touch, string change)
    {
        using var host = ModernFormsTestHost.Create();
        using var source = new CarouselView { ItemsSource = Enumerable.Range(0, 20).ToArray(), SelectedIndex = 9 };
        var pager = new PipsPager { Carousel = source, Spacing = 0, MaxVisibleIndicators = 5 };
        var window = host.Show(pager, 220, 44);
        var point = new Point(154, 22);
        if (touch) window.Input.Touch(8, ControlSurfacePointerAction.Down, point);
        else window.Input.PointerDown(point);
        switch (change)
        {
            case "selection": source.SelectedIndex = 14; break;
            case "replacement": source.ItemsSource = Enumerable.Range(20, 20).ToArray(); source.SelectedIndex = 9; break;
            case "resize": window.Resize(176, 44); break;
            case "rtl": pager.RightToLeft = RightToLeft.Yes; break;
            case "shrink-expand": pager.MaxVisibleIndicators = 1; pager.MaxVisibleIndicators = 5; break;
        }
        long serial = RequestSerial(source);
        int expected = source.SelectedIndex;
        if (touch) window.Input.Touch(8, ControlSurfacePointerAction.Up, point);
        else window.Input.PointerUp(point);
        Assert.Equal(serial, RequestSerial(source));
        Assert.Equal(expected, pager.SelectedIndex);
        window.Input.Click(point);
        Assert.Equal(serial + 1, RequestSerial(source));
    }

    [Theory]
    [InlineData(1d)]
    [InlineData(2.25d)]
    public void FocusTouchRtlVerticalAndSelectedPixelsShareTheTarget(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var pager = new PipsPager { PageCount = 5, SelectedIndex = 2, Spacing = 0, RightToLeft = RightToLeft.Yes,
            SelectedIndicatorShape = PipShape.Square, SelectedIndicatorBrush = new SolidColorBrush(Color.Crimson) };
        var window = host.Show(pager, new TestViewport(220, 44, scale));
        using var render = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Crimson, render.GetPixel((int)(110 * scale), (int)(22 * scale)));
        window.Input.Touch(3, ControlSurfacePointerAction.Down, new(22, 22));
        window.Input.Touch(3, ControlSurfacePointerAction.Up, new(22, 22));
        Assert.Equal(4, pager.SelectedIndex);
        Assert.True(pager.Focused);
        window.Input.PressKey(Keys.Right);
        Assert.Equal(3, pager.SelectedIndex);
        window.Input.PressKey(Keys.Home);
        Assert.Equal(0, pager.SelectedIndex);
        window.Input.PressKey(Keys.End);
        Assert.Equal(4, pager.SelectedIndex);
        pager.Orientation = Orientation.Vertical;
        window.Input.PressKey(Keys.Up);
        Assert.Equal(3, pager.SelectedIndex);
        window.Input.PressKey(Keys.Down);
        Assert.Equal(4, pager.SelectedIndex);
        pager.Enabled = false;
        window.Input.Click(new Point(110, 22));
        Assert.Equal(4, pager.SelectedIndex);
    }

    [Fact]
    public void VerticalTapIgnoresRtlAndAutoArrowTracksAvailability()
    {
        using var host = ModernFormsTestHost.Create();
        var pager = new PipsPager { Orientation = Orientation.Vertical, RightToLeft = RightToLeft.Yes,
            PageCount = 3, SelectedIndex = 0, Spacing = 0, PreviousButton = PipButtonPolicy.Auto, NextButton = PipButtonPolicy.Auto };
        var window = host.Show(pager, 44, 220);
        Assert.Equal(4, pager.AccessibilityObject.GetChildCount());
        window.Input.Click(new Point(22, 88));
        Assert.Equal(1, pager.SelectedIndex);
        Assert.Equal(5, pager.AccessibilityObject.GetChildCount());
        window.Input.Click(new Point(22, 198));
        Assert.Equal(2, pager.SelectedIndex);
        Assert.Equal(4, pager.AccessibilityObject.GetChildCount());
        window.Input.Click(new Point(22, 44));
        Assert.Equal(1, pager.SelectedIndex);
    }

    [Fact]
    public void OverlayDoesNotInterceptThePageCommand()
    {
        using var host = ModernFormsTestHost.Create();
        var factory = new Pages();
        var carousel = new CarouselView { ItemTemplate = factory, ItemsSource = new[] { "A", "B" }, ShowNavigationButtons = true };
        var window = host.Show(carousel, 320, 180);
        window.Input.Click(new Point(160, 90));
        Assert.Equal((1, 0), (factory.Actions, carousel.SelectedIndex));
        window.Input.Click(new Point(298, 90));
        Assert.Equal((1, 1), (factory.Actions, carousel.SelectedIndex));
        window.Input.Click(new Point(160, 90));
        Assert.Equal((2, 1), (factory.Actions, carousel.SelectedIndex));
    }

    private sealed class Pages : IItemContainerFactory<Control>
    {
        internal int Actions;
        public Control CreateContainer() => new Button { Command = new DelegateCommand(() => Actions++) };
        public void PrepareContainer(Control container, int index) => container.Text = $"Open {index}";
        public void ClearContainer(Control container, int previousIndex) => container.Text = "";
        public void DiscardContainer(Control container) => container.Dispose();
    }
}
