using ControlGallery.Panels;
using ModernFormsNext.Animations;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class EasingPlaybackTests
{
    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void SchedulerUsesElapsedTimeEvenAcrossUnequalTickIntervals(int hz)
    {
        using var host = ModernFormsTestHost.Create();
        var values = new List<float>();
        var handle = AnimationScheduler.Default.Start(this, "curve", values.Add, new AnimationOptions
        {
            Duration = TimeSpan.FromSeconds(1),
            Easing = EasingCurve.Power(EasingDirection.InOut, 5).Sample
        });
        for (int i = 1; i <= hz; i++)
        {
            var elapsed = TimeSpan.FromTicks(TimeSpan.TicksPerSecond * i / hz);
            host.Clock.Advance(elapsed - host.Clock.CurrentTime);
            double t = elapsed.TotalSeconds;
            double expected = t <= 0.5 ? 16 * Math.Pow(t, 5) : 1 - 16 * Math.Pow(1 - t, 5);
            Assert.Equal(i, values.Count);
            Assert.InRange(Math.Abs(expected - values[^1]), 0, 2e-7);
        }
        Assert.Equal(AnimationState.Completed, handle.State);
        Assert.False(AnimationScheduler.Default.GetDiagnostics().IsTickSourceRunning);
    }

    [Fact]
    public void GeometryAndOpacityStayValidWhileRotationCanOvershoot()
    {
        using var host = ModernFormsTestHost.Create();
        using var root = new Panel();
        var button = root.Controls.Add(new Button { Bounds = new(10, 20, 160, 80) });
        using var window = host.Show(root, 300, 200);
        var curve = EasingCurve.Back(EasingDirection.Out, 4);
        var options = new AnimationOptions { Easing = curve.Sample, Duration = TimeSpan.FromSeconds(1) };
        var geometry = root.Controls.Add(new Control { Bounds = button.Bounds });
        geometry.LayoutTransition = new LayoutTransition { Easing = curve.Sample, Duration = options.Duration };
        geometry.Bounds = new(20, 30, 10, 10);
        button.FadeTo(0, options).Start();
        button.RotateTo(100, options).Start();
        using var effect = new AnimationRecipeEffect("Click\nScale 0.5 1000 Back:Out:4");
        button.InteractionEffects.Add(effect);
        button.PerformClick();
        host.Clock.Advance(TimeSpan.FromMilliseconds(500));
        Assert.Equal(0, button.Opacity);
        Assert.Equal(137.5f, button.Rotation);
        Assert.Equal(0.5f, button.ScaleX);
        Assert.Equal(10, geometry.AccessibilityObject.Bounds.Width);
        host.Clock.Advance(TimeSpan.FromMilliseconds(500));
        Assert.Equal(100, button.Rotation);
    }

    [Fact]
    public void ClickReentryDetachAndCustomReplacementReleaseRuns()
    {
        using var host = ModernFormsTestHost.Create();
        using var button = new Button();
        using var window = host.Show(button);
        using var effect = new AnimationRecipeEffect("Click\nRotation 160 1000 Power:In:4");
        button.InteractionEffects.Add(effect);
        button.PerformClick();
        host.Clock.Advance(TimeSpan.FromMilliseconds(500));
        Assert.Equal(10, button.Rotation);
        button.PerformClick();
        host.Clock.Advance(TimeSpan.FromMilliseconds(500));
        Assert.Equal(19.375f, button.Rotation);
        button.InteractionEffects.Remove(effect);
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(19.375f, button.Rotation);
        var options = new AnimationOptions { Easing = t => t / 2, Duration = TimeSpan.FromSeconds(1) };
        button.RotateTo(0, options).Start();
        host.Clock.Advance(TimeSpan.FromMilliseconds(500));
        Assert.Equal(14.53125f, button.Rotation);
        button.Dispose();
        Assert.Equal(0, AnimationScheduler.Default.GetDiagnostics().ActiveAnimationCount);
    }

    [Fact]
    public void GalleryPageOwnsComparisonAndUnloadsItsRun()
    {
        using var host = ModernFormsTestHost.Create();
        using var page = new AnimationsAndInteractionEffectsPanel();
        using var window = host.Show(page, 920, 1080);
        var comparison = Assert.Single(page.Controls.OfType<EasingComparison>());
        var play = Assert.IsType<Button>(Assert.Single(comparison.Controls.Find("PlayCurve", true)));
        window.Input.Click(play);
        host.Clock.Advance(TimeSpan.FromMilliseconds(500));
        Assert.All(comparison.Controls.OfType<EasingComparison.Plot>(), plot => Assert.Equal(0.25f, plot.Progress));
        page.UnloadPanel();
        Assert.False(AnimationScheduler.Default.GetDiagnostics().IsTickSourceRunning);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2.25)]
    public void MountedGalleryPlotsShareClockAndRespondToEditsAndReversal(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        using var root = new Panel();
        var view = root.Controls.Add(new EasingComparison());
        using var window = host.Show(root, new TestViewport(800, 360, scale));
        T Find<T>(string name) where T : Control => Assert.IsType<T>(Assert.Single(view.Controls.Find(name, true)));
        var curve = Find<EasingComparison.Plot>("SelectedPlot");
        var reference = view.Controls.OfType<EasingComparison.Plot>().Single(x => x != curve);
        window.Input.Click(Find<Button>("PlayCurve"));
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(0.5f, reference.Progress);
        Assert.Equal(0.0625f, curve.Sample(curve.Progress));
        using var before = window.CaptureRenderedSnapshot();
        Find<NumericUpDown>("Exponent").Value = 5;
        Find<ComboBox>("Direction").SelectedIndex = 1;
        Assert.Equal("Power:Out:5", curve.AccessibleName);
        Assert.Equal(0.96875f, curve.Sample(curve.Progress));
        using var after = window.CaptureRenderedSnapshot();
        int x = (int)Math.Round((curve.Left + 182) * scale);
        int y = (int)Math.Round((curve.Top + 180 * (0.65 - 0.0625 * 0.30)) * scale);
        Assert.NotEqual(before.GetPixel(x, y), after.GetPixel(x, y));
        Find<ComboBox>("Family").SelectedIndex = 5;
        Find<NumericUpDown>("Amplitude").Value = 1;
        Find<NumericUpDown>("Cycles / bounces").Value = 4;
        Assert.Equal("Elastic:Out:1:4", curve.AccessibleName);
        window.Resize(820, 380);
        var reverse = Find<Button>("ReverseCurve");
        Assert.True(window.Input.Focus(reverse));
        Assert.True(reverse.Focused);
        window.Input.PressKey(Keys.Space);
        host.Clock.Advance(TimeSpan.FromMilliseconds(500));
        Assert.Equal(0.25f, curve.Progress);
        root.Controls.Remove(view);
        Assert.Equal(0, AnimationScheduler.Default.GetDiagnostics().ActiveAnimationCount);
        root.Controls.Add(view);
        AnimationScheduler.Default.Policy.ReducedMotion = true;
        reverse.PerformClick();
        Assert.Equal(1, curve.Progress);
        Assert.False(AnimationScheduler.Default.GetDiagnostics().IsTickSourceRunning);
    }
}
