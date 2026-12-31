using System.Drawing;
using ModernFormsNext.Animations;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Tests;

[Collection(DefaultAnimationSchedulerCollection.Name)]
public sealed class EasingConsumerTests
{
    private static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan Half = Duration / 2;

    [Fact]
    public void CustomLayoutRetainsValidPositionAndSizeOvershoot()
    {
        using var harness = new AnimationSchedulerTestHarness();
        using var root = new Panel { Size = new(400, 200) };
        var child = root.Controls.Add(new Control { Bounds = new(0, 0, 40, 30) });
        using var surface = new SkiaControlSurface(root);
        child.AnimationSchedulerOverride = harness.Scheduler;
        child.LayoutTransition = new LayoutTransition { Duration = Duration, Easing = _ => 1.1f };
        child.Left = 100;
        harness.AdvanceAndTick(Half);
        Assert.Equal(new RectangleF(110, 0, 40, 30), child.PresentationBounds);
        harness.AdvanceAndTick(Half);
        Assert.Equal(100, child.PresentationBounds.X);
        child.Width = 140;
        harness.AdvanceAndTick(Half);
        Assert.Equal(150, child.PresentationBounds.Width);
    }

    [Fact]
    public void CustomPressRetainsValidPositiveOvershoot()
    {
        using var harness = new AnimationSchedulerTestHarness();
        using var button = new TestButton { AnimationSchedulerOverride = harness.Scheduler };
        button.PressEffect = new PressScaleEffect
        {
            PressedScale = 0.5f, PressDuration = Duration, Easing = _ => 1.1f
        };
        button.Press();
        harness.AdvanceAndTick(Half);
        Assert.Equal(0.45f, button.EffectiveScaleX, 5);
    }

    [Fact]
    public void CustomRippleRetainsValidRadiusOvershoot()
    {
        using var harness = new AnimationSchedulerTestHarness();
        using var button = new TestButton { AnimationSchedulerOverride = harness.Scheduler, Size = new(120, 100) };
        button.Ripple = new RippleEffect
        {
            StartFromPointer = false, Duration = Duration,
            RadiusMode = RippleRadiusMode.Fixed, FixedRadius = 40, Easing = _ => 1.1f
        };
        button.Release();
        harness.AdvanceAndTick(Half);
        using var image = button.DrawRipple();
        Assert.NotEqual(0, image.GetPixel(102, 50).Alpha);
        Assert.Equal(0, image.GetPixel(106, 50).Alpha);
    }

    [Fact]
    public void CustomStyleRetainsValidBorderAndOpacityOvershoot()
    {
        using var harness = new AnimationSchedulerTestHarness();
        using var button = new TestButton { AnimationSchedulerOverride = harness.Scheduler };
        button.Style.Border.Width = 10;
        button.StyleHover.Border.Width = 20;
        button.Style.Opacity = 1;
        button.StyleHover.Opacity = 0.5f;
        button.StyleTransitions.Add(VisualState.Normal, VisualState.Hover,
            new VisualStateTransition { Duration = Duration, Easing = _ => 1.1f });
        button.HoverForTest();
        harness.AdvanceAndTick(Half);
        Assert.Equal(21, button.CurrentStyle.Border.GetWidth());
        Assert.Equal(0.45f, button.EffectiveOpacity, 5);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InvalidDimensionsFallBackWithoutClippingIndependentMotion(bool extreme)
    {
        using var harness = new AnimationSchedulerTestHarness();
        using var root = new Panel { Size = new(400, 200) };
        var child = root.Controls.Add(new Control { Bounds = new(0, 0, 160, 30) });
        using var surface = new SkiaControlSurface(root);
        child.AnimationSchedulerOverride = harness.Scheduler;
        child.LayoutTransition = new LayoutTransition
        {
            Duration = Duration,
            Easing = extreme ? _ => float.MaxValue : EasingCurve.Back(EasingDirection.Out, 4).Sample
        };
        child.Bounds = new(100, 0, 10, 30);
        harness.AdvanceAndTick(Half);
        Assert.Equal(new RectangleF(extreme ? 100 : 137.5f, 0, 10, 30), child.PresentationBounds);
        harness.AdvanceAndTick(Half);
        Assert.Equal(new RectangleF(100, 0, 10, 30), child.PresentationBounds);
        Assert.False(harness.TickSource.IsRunning);
    }

    [Fact]
    public void InvalidStyleValuesRespectDomainsAndKeepExistingRadiusLimit()
    {
        using var harness = new AnimationSchedulerTestHarness();
        using var button = new TestButton { AnimationSchedulerOverride = harness.Scheduler };
        button.Style.Border.Width = 20;
        button.StyleHover.Border.Width = 1;
        button.Style.Border.Radius = 2;
        button.StyleHover.Border.Radius = 10;
        button.Style.Opacity = 1;
        button.StyleHover.Opacity = 0.1f;
        button.StyleTransitions.Add(VisualState.Normal, VisualState.Hover, new VisualStateTransition
        {
            Duration = Duration, Easing = EasingCurve.Back(EasingDirection.Out, 4).Sample
        });
        button.HoverForTest();
        harness.AdvanceAndTick(Half);
        Assert.Equal(0, button.CurrentStyle.Border.GetWidth());
        Assert.Equal(0, button.CurrentStyle.Border.Left.GetWidth());
        Assert.Equal(10, button.CurrentStyle.Border.Radius);
        Assert.Equal(0, button.EffectiveOpacity);
    }

    [Theory]
    [InlineData(float.MaxValue)]
    [InlineData(-2f)]
    [InlineData(float.NaN)]
    [InlineData(float.NegativeInfinity)]
    public void OverflowAndNonfiniteResultsCannotPublishInvalidGeometry(float value)
    {
        using var harness = new AnimationSchedulerTestHarness();
        using var button = new TestButton { AnimationSchedulerOverride = harness.Scheduler, Size = new(100, 100) };
        button.PressEffect = new PressScaleEffect { PressedScale = 4, PressDuration = Duration, Easing = _ => value };
        button.Press();
        harness.AdvanceAndTick(Half);
        Assert.Equal(4, button.EffectiveScaleX);
        button.Ripple = new RippleEffect
        {
            Duration = Duration, StartFromPointer = false,
            RadiusMode = RippleRadiusMode.Fixed, FixedRadius = 40, Easing = _ => value
        };
        button.PressEffect = null;
        button.Release();
        harness.AdvanceAndTick(Half);
        using var image = button.DrawRipple();
        Assert.Equal(0, image.GetPixel(50, 50).Alpha);
        Assert.Equal(float.IsFinite(value) ? 0 : 2, harness.Scheduler.GetDiagnostics().FaultedCount);
        if (!float.IsFinite(value)) Assert.Equal(0, button.Ripple.ActiveRippleCount);
        harness.AdvanceAndTick(Half);
        Assert.False(harness.TickSource.IsRunning);
    }

    [Fact]
    public void RetiredPressCallbackCannotRestoreStaleScaleAfterDetachment()
    {
        using var harness = new AnimationSchedulerTestHarness();
        using var button = new TestButton { AnimationSchedulerOverride = harness.Scheduler };
        button.PressEffect = new PressScaleEffect
        {
            PressDuration = Duration, PressedScale = 0.5f,
            Easing = _ => { button.PressEffect = null; return float.NaN; }
        };
        button.Press();
        harness.AdvanceAndTick(Half);
        Assert.Equal(1, button.EffectiveScaleX);
        Assert.False(harness.TickSource.IsRunning);
    }

    private sealed class TestButton : Button
    {
        internal void Press() => RaiseKeyDown(new KeyEventArgs(Keys.Space));
        internal void Release() => RaiseKeyUp(new KeyEventArgs(Keys.Space));
        internal void HoverForTest() => OnMouseEnter(new MouseEventArgs(MouseButtons.None, 0, 0, 0, Point.Empty));

        internal SKBitmap DrawRipple()
        {
            var bitmap = new SKBitmap(Width, Height);
            bitmap.Erase(SKColors.Transparent);
            using var canvas = new SKCanvas(bitmap);
            RenderInteractionEffects(InteractionEffectLayer.AboveBackgroundBelowContent,
                new PaintEventArgs(bitmap.Info, canvas, 1));
            canvas.Flush();
            return bitmap;
        }
    }
}
