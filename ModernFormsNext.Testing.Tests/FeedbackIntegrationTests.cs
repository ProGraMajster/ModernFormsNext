using System.Drawing;
using System.Reflection;
using ModernFormsNext.Animations;
using ModernFormsNext.WindowKit.Controls.Platform.Surfaces;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;
using Xunit;
using Rect = ModernFormsNext.WindowKit.Rect;
using PixelSize = ModernFormsNext.WindowKit.PixelSize;

namespace ModernFormsNext.Testing.Tests;

public sealed class FeedbackIntegrationTests
{
    [Theory]
    [InlineData(1d)]
    [InlineData(1.25d)]
    [InlineData(2.25d)]
    public void ScrolledTransparentHostMatchesFullRepaintAndLeavesSiblingInteractive(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        using var form = new Form { UseSystemDecorations = true };
        var viewport = form.Controls.Add(new ScrollableControl { Bounds = new(16, 16, 220, 140), AutoScroll = true });
        viewport.Style.BackgroundColor = SKColors.Blue;
        var button = viewport.Controls.Add(new Button { Bounds = new(120, 80, 64, 40), Text = "Go" });
        var stage = viewport.Controls.Add(new Panel { Bounds = new(16, 64, 180, 160), TabStop = false });
        stage.Style.BackgroundColor = SKColors.Transparent;
        button.BringToFront();
        var window = host.Show(form, new TestViewport(320, 240, scale));
        viewport.VerticalScrollProperties.Value = 32;
        host.LayoutUntilStable();
        Assert.Equal(32, stage.Top);
        int clicks = 0;
        button.Click += (_, _) => clicks++;
        button.Select();
        int peers = stage.AccessibilityObject.GetChildCount();
        using var feedback = new FeedbackEffect { Clip = null };
        stage.InteractionEffects.Add(feedback);
        using var baseline = window.CaptureRenderedSnapshot();
        var origin = stage.PointToScreen(Point.Empty);
        int x = origin.X - form.Location.X + (int)(40 * scale);
        int y = origin.Y - form.Location.Y + (int)(32 * scale);
        Assert.Equal(SKColors.Blue, baseline.GetPixel(x, y));
        using var buffer = new SKBitmap(baseline.PixelWidth, baseline.PixelHeight, SKColorType.Bgra8888, SKAlphaType.Premul);
        // Keep the same framebuffer across real Paint callbacks. Snapshot capture normally
        // allocates a fresh target for every frame and would hide stale damage.
        var surfaces = typeof(HeadlessWindowImpl).GetField("renderingSurfaces", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var backend = window.Backend;
        surfaces.SetValue(backend, new object[] { new Backing(buffer, scale) });
        try
        {
            backend.Paint!(new Rect(0, 0, 320, 240));
            backend.ConsumePendingInvalidations();
            Assert.True(feedback.Play(new FeedbackOptions
            {
                Count = 1, Origin = new(20, 32), Direction = 0, Spread = 0,
                Velocity = 40, Gravity = 0, Palette = [Color.Red]
            }));
            PaintDamage();
            host.Clock.Advance(TimeSpan.FromMilliseconds(500));
            PaintDamage();
            var center = buffer.GetPixel(x, y);
            Assert.InRange(center.Red, (byte)127, (byte)129);
            Assert.InRange(center.Blue, (byte)126, (byte)128);
            Assert.Equal(SKColors.Blue, buffer.GetPixel(x - (int)(20 * scale), y));
            var retained = buffer.Bytes;
            buffer.Erase(SKColors.Lime);
            stage.Invalidate();
            viewport.Invalidate();
            backend.Paint(new Rect(0, 0, 320, 240));
            Assert.Equal(retained, buffer.Bytes);
        }
        finally { surfaces.SetValue(backend, Array.Empty<object>()); }

        Assert.True(feedback.Play(new FeedbackOptions { Origin = new(-2, 32), Count = 1, Palette = [Color.Red] }));
        using var clipped = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Blue, clipped.GetPixel(x - (int)(42 * scale), y));
        Assert.True(feedback.Play(new FeedbackOptions { Origin = new(136, 36), Count = 1 }));
        Assert.True(button.Focused);
        Assert.Equal(peers, stage.AccessibilityObject.GetChildCount());
        Assert.Empty(stage.Controls);
        window.Input.Click(button);
        window.Input.PressKey(Keys.Space);
        Assert.Equal(2, clicks);
        Assert.True(button.Focused);
        Assert.True(feedback.IsPlaying);
        window.Resize(360, 280);
        Assert.True(feedback.IsPlaying);
        window.Close();
        Assert.False(feedback.IsPlaying);

        void PaintDamage()
        {
            var region = Assert.IsType<Rect>(backend.PendingInvalidationRegion);
            Assert.True(region.Width < 320 && region.Height < 240);
            backend.ConsumePendingInvalidations();
            backend.Paint!(region);
        }
    }

    [Theory]
    [InlineData("window")]
    [InlineData("invalidate")]
    [InlineData("hide parent")]
    [InlineData("disable parent")]
    [InlineData("dispose")]
    [InlineData("remove")]
    public void ThrowingObserverCannotStrandSiblingFeedback(string action)
    {
        using var host = ModernFormsTestHost.Create();
        using var form = new Form();
        var root = form.Controls.Add(new Panel { Dock = DockStyle.Fill });
        var first = root.Controls.Add(new Panel { Bounds = new(0, 0, 100, 100) });
        var second = root.Controls.Add(new Panel { Bounds = new(110, 0, 100, 100) });
        using var a = new FeedbackEffect();
        using var b = new FeedbackEffect();
        first.InteractionEffects.Add(a);
        second.InteractionEffects.Add(b);
        host.Show(form);
        var error = new InvalidOperationException("observer");
        void Fail(object? sender, EventArgs args)
        {
            form.VisibleChanged -= Fail;
            first.Invalidated -= Fail;
            throw error;
        }
        if (action == "window")
            form.VisibleChanged += Fail;
        Assert.True(a.Play());
        Assert.True(b.Play());
        if (action != "window")
            first.Invalidated += Fail;

        var actual = Record.Exception(() =>
        {
            if (action == "dispose") root.Dispose();
            else if (action == "remove") form.Controls.Remove(root);
            else if (action == "hide parent") root.Visible = false;
            else if (action == "disable parent") root.Enabled = false;
            else form.Hide();
        });
        Assert.Same(error, actual);
        Assert.False(a.IsPlaying);
        Assert.False(b.IsPlaying);
        Assert.Equal(0, host.GetDiagnostics().ActiveAnimationCount);
        Assert.False(AnimationScheduler.Default.GetDiagnostics().IsTickSourceRunning);
        if (action == "dispose") return;
        if (action == "remove") form.Controls.Add(root);
        else if (action == "hide parent") root.Visible = true;
        else if (action == "disable parent") root.Enabled = true;
        else form.Show();
        Assert.True(b.Play());
        b.Cancel();
        Assert.Equal(0, host.GetDiagnostics().ActiveAnimationCount);
    }

    [Fact]
    public void WindowHideAndRemovalDuringInvalidationCannotRestartAnOldRun()
    {
        using var host = ModernFormsTestHost.Create();
        using var form = new Form();
        var stage = form.Controls.Add(new Panel { Dock = DockStyle.Fill });
        using var effect = new FeedbackEffect();
        stage.InteractionEffects.Add(effect);
        Assert.False(effect.Play());
        host.Show(form);
        Assert.True(effect.Play());
        form.Hide();
        Assert.False(effect.IsPlaying);
        Assert.False(effect.Play());
        form.Show();
        Assert.False(effect.IsPlaying);
        Assert.True(effect.Play());
        bool? restarted = null;
        stage.Invalidated += (_, _) =>
        {
            if (!stage.InteractionEffects.Contains(effect) && effect.Target is not null)
                restarted = effect.Play();
        };
        stage.InteractionEffects.Remove(effect);
        Assert.False(restarted);
        Assert.Null(effect.Target);
        Assert.Equal(0, host.GetDiagnostics().ActiveAnimationCount);
    }

    [Fact]
    public void ReuseAvailabilityAndPolicyRetireOnlyTheIntendedWork()
    {
        using var host = ModernFormsTestHost.Create();
        using var root = new Panel();
        var parent = root.Controls.Add(new Panel { Bounds = new(0, 0, 120, 120) });
        var stage = parent.Controls.Add(new Panel { Dock = DockStyle.Fill });
        var status = root.Controls.Add(new Label { Text = "Saved", Bounds = new(130, 0, 120, 40) });
        host.Show(root, 320, 240);
        var effect = new FeedbackEffect();
        var independent = new FeedbackEffect();
        stage.InteractionEffects.Add(effect);
        status.InteractionEffects.Add(independent);
        Assert.True(independent.Play());
        Assert.True(effect.Play());
        Assert.Equal(2, host.GetDiagnostics().ActiveAnimationCount);
        parent.Visible = false;
        Assert.False(effect.IsPlaying);
        Assert.False(effect.Play());
        Assert.True(independent.IsPlaying);
        parent.Visible = true;
        Assert.True(effect.Play());
        parent.Enabled = false;
        Assert.False(effect.IsPlaying);
        parent.Enabled = true;
        Assert.True(effect.Play());
        root.Controls.Remove(parent);
        Assert.False(effect.IsPlaying);
        root.Controls.Add(parent);
        Assert.True(effect.Play());
        root.Controls.Add(stage);
        Assert.False(effect.IsPlaying);
        Assert.True(effect.Play());
        effect.Enabled = false;
        Assert.False(effect.IsPlaying);
        effect.Enabled = true;
        Assert.True(effect.Play());
        AnimationScheduler.Default.Policy.ReducedMotion = true;
        host.ProcessPendingWork();
        Assert.False(effect.IsPlaying);
        Assert.False(independent.IsPlaying);
        Assert.False(effect.Play());
        Assert.Equal("Saved", status.Text);
        Assert.Equal(0, host.GetDiagnostics().ActiveAnimationCount);
        AnimationScheduler.Default.Policy.ReducedMotion = false;
        Assert.True(effect.Play());
        root.Dispose();
        Assert.False(effect.IsPlaying);
        Assert.Null(effect.Target);
        Assert.Equal(0, host.GetDiagnostics().ActiveAnimationCount);
    }

    [Fact]
    public void ReentryAndInvalidationFailureCannotLeaveOrReviveAFrame()
    {
        using var host = ModernFormsTestHost.Create();
        using var panel = new Panel();
        host.Show(panel, 200, 100);
        using var effect = new FeedbackEffect();
        panel.InteractionEffects.Add(effect);
        int calls = 0;
        panel.Invalidated += (_, _) =>
        {
            if (++calls == 1)
            {
                Assert.True(effect.Play(new FeedbackOptions { Lifetime = TimeSpan.FromMilliseconds(20) }));
                Assert.Equal(1, host.GetDiagnostics().ActiveAnimationCount);
            }
        };
        Assert.False(effect.Play());
        Assert.True(effect.IsPlaying);
        host.Clock.Advance(TimeSpan.FromMilliseconds(20));
        Assert.False(effect.IsPlaying);
        Assert.Equal(0, host.GetDiagnostics().ActiveAnimationCount);
        Assert.False(AnimationScheduler.Default.GetDiagnostics().IsTickSourceRunning);
        int terminal = calls;
        host.Clock.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(terminal, calls);
        panel.Invalidated += Fail;
        try { Assert.Throws<InvalidOperationException>(() => effect.Play()); }
        finally { panel.Invalidated -= Fail; }
        Assert.False(effect.IsPlaying);
        Assert.Equal(0, host.GetDiagnostics().ActiveAnimationCount);
        static void Fail(object? sender, EventArgs<Rectangle> args) => throw new InvalidOperationException("observer");
    }

    private sealed class Backing(SKBitmap bitmap, double scale) : IFramebufferPlatformSurface
    {
        public ILockedFramebuffer Lock() => new LockedFramebuffer(bitmap.GetPixels(),
            new PixelSize(bitmap.Width, bitmap.Height), bitmap.RowBytes,
            new ModernFormsNext.WindowKit.Vector(96 * scale, 96 * scale), PixelFormat.Bgra8888, () => { });
    }
}
