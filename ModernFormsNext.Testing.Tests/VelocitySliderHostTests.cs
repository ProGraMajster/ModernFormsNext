using ControlGallery.Panels;
using ModernFormsNext.Accessibility;
using ModernFormsNext.WindowKit.Platform;
using ModernFormsNext.WindowKit.Backend.Lifecycle;
using SkiaSharp;
using System.Drawing;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class VelocitySliderHostTests
{
    [Theory]
    [InlineData(60)]
    [InlineData(144)]
    public void RealDispatcherIntegratesBlockedFramesAndRetiresAfterBackground(int hz)
    {
        using var host = ModernFormsTestHost.Create();
        var slider = new VelocitySlider();
        var window = host.Show(slider, 200, 40);
        slider.Select();
        double total = 0;
        int calls = 0;
        slider.Repeat += (_, e) => { total += e.Distance; calls++; };
        window.Input.KeyDown(Keys.End);
        for (int frame = 1; frame <= hz; frame++)
        {
            if (frame > hz / 4 && frame < 3 * hz / 4) continue;
            host.Clock.Advance(TimeSpan.FromTicks(TimeSpan.TicksPerSecond * frame / hz) - host.Clock.CurrentTime);
        }
        Assert.True(calls > 1);
        window.Input.KeyUp(Keys.End);
        Assert.Equal(1, total, 8);
        window.Input.KeyDown(Keys.Home);
        host.Clock.Advance(TimeSpan.FromMilliseconds(250));
        Assert.Equal(.75, total, 8);
        host.Services.Lifecycle.SetState(PlatformApplicationLifecycleState.Background);
        Assert.Equal(0, slider.Rate);
        host.Services.Lifecycle.SetState(PlatformApplicationLifecycleState.Foreground);
        host.Clock.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(.75, total, 8);
        Assert.Empty(host.Dispatcher.UnhandledExceptions);
    }

    [Fact]
    public void CaptureSetterAndDeactivationRetirePendingTimers()
    {
        using var host = ModernFormsTestHost.Create();
        var slider = new VelocitySlider();
        var window = host.Show(slider, 200, 40);
        int calls = 0;
        slider.Repeat += (_, _) => calls++;
        window.Input.PointerDown(new(193, 20));
        Assert.Equal(1, slider.Rate);
        slider.Capture = false;
        Assert.Equal(0, slider.Rate);
        window.Input.PointerUp(new(193, 20));
        window.Input.KeyDown(Keys.Right);
        Assert.Equal(.1, slider.Rate);
        window.SetActive(false);
        Assert.Equal(0, slider.Rate);
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(0, calls);
    }

    [Theory]
    [InlineData(1d)]
    [InlineData(2.25d)]
    public void MouseCaptureRtlAxisAndRendering(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var slider = new VelocitySlider { ThumbColor = SKColors.Magenta };
        var window = host.Show(slider, new TestViewport(200, 40, scale));
        using var image = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Magenta, image.GetPixel(image.PixelWidth / 2, image.PixelHeight / 2));
        window.Input.PointerDown(new(193, 20));
        Assert.Equal(1, slider.Rate);
        window.Input.Move(new Point(7, 20));
        Assert.Equal(-1, slider.Rate);
        window.Input.LoseCapture();
        Assert.False(slider.Capture);
        Assert.Equal(0, slider.Rate);
        window.Input.PointerUp(new(7, 20));
        slider.RightToLeft = RightToLeft.Yes;
        window.Input.PointerDown(new(193, 20));
        Assert.Equal(-1, slider.Rate);
        window.Input.PointerUp(new(193, 20));
        Assert.Equal(0, slider.Rate);
        slider.Orientation = Orientation.Vertical;
        slider.Inverted = true;
        window.Input.PointerDown(new(100, 7));
        Assert.Equal(-1, slider.Rate);
        window.Input.PointerUp(new(100, 7));
        Assert.Equal(0, slider.Rate);
    }

    [Fact]
    public void SpringHasNoOutputAndReducedMotionSettlesImmediately()
    {
        using var host = ModernFormsTestHost.Create();
        var slider = new VelocitySlider { ThumbColor = SKColors.Magenta };
        var window = host.Show(slider, 200, 40);
        int repeats = 0;
        slider.Repeat += (_, _) => repeats++;
        window.Input.PointerDown(new(193, 20));
        window.Input.PointerUp(new(193, 20));
        int released = repeats;
        Assert.Equal(0, slider.Rate);
        Assert.True(slider.ThumbPosition > 0);
        host.Clock.Advance(TimeSpan.FromMilliseconds(200));
        Assert.Equal(0, slider.ThumbPosition);
        Assert.Equal(released, repeats);
        host.Services.AnimationSettings.SetPreferences(reducedMotion: true);
        host.Services.Settings.SetPreferences(new PlatformColorValues
        {
            ContrastPreference = ColorContrastPreference.High,
            BackgroundColor = Color.Black, ForegroundColor = Color.White
        }, 1.5);
        window.Input.PointerDown(new(193, 20));
        window.Input.PointerUp(new(193, 20));
        Assert.Equal(0, slider.ThumbPosition);
        using var image = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.White, image.GetPixel(100, 20));
    }

    [Fact]
    public void MountedGalleryScrollsAndSeeksIndependently()
    {
        using var host = ModernFormsTestHost.Create();
        var gallery = new VelocitySliderPanel();
        var window = host.Show(gallery, 480, 440);
        var axis = gallery.List.VerticalScrollProperties;
        Assert.Equal(0, axis.Value);
        Assert.True(gallery.ScrollRate.AccessibilityObject.PerformAction(AccessibleActions.Increment));
        Assert.Equal(3, axis.Value);
        Assert.Equal(60, gallery.Timeline.Value);
        Assert.True(gallery.PreviewRate.AccessibilityObject.PerformAction(AccessibleActions.Decrement));
        Assert.Equal(59, gallery.Timeline.Value);
        Assert.Equal(0, gallery.PreviewRate.Rate);
        window.Input.PointerDown(new(176, 364));
        window.Input.Move(new Point(334, 364));
        Assert.Equal(1, gallery.PreviewRate.Rate);
        host.Clock.Advance(TimeSpan.FromMilliseconds(500));
        Assert.Equal(74, gallery.Timeline.Value);
        window.Input.PointerUp(new(334, 364));
        window.Input.PointerDown(new(176, 224));
        window.Input.Move(new Point(334, 224));
        host.Clock.Advance(TimeSpan.FromMilliseconds(500));
        window.Input.PointerUp(new(334, 224));
        Assert.Equal(133, axis.Value);
        Assert.Equal(0, gallery.PreviewRate.Rate);
    }
}
