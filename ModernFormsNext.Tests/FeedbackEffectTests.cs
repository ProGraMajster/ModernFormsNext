using System.ComponentModel;
using System.Drawing;
using System.Runtime.CompilerServices;
using ModernFormsNext.Animations;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Tests;

[Collection(DefaultAnimationSchedulerCollection.Name)]
public sealed class FeedbackEffectTests
{
    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    [InlineData(2)]
    public void EqualElapsedTimeGivesSameBallisticPositionAndFade(int rate)
    {
        using var harness = new AnimationSchedulerTestHarness();
        using var panel = new Panel { AnimationSchedulerOverride = harness.Scheduler };
        using var surface = new SkiaControlSurface(panel);
        surface.Resize(120, 100);
        using var effect = new FeedbackEffect();
        panel.InteractionEffects.Add(effect);
        Color[] colors = [Color.Red];
        var options = new FeedbackOptions
        {
            Origin = new(20, 20), Count = 1, Direction = 0, Spread = 0,
            Velocity = 80, Gravity = 160, Palette = colors
        };
        colors[0] = Color.Blue;
        Assert.True(effect.Play(options));
        long time = 0;
        for (int frame = 1; frame <= rate / 2; frame++)
        {
            long next = TimeSpan.TicksPerSecond * frame / rate;
            harness.AdvanceAndTick(TimeSpan.FromTicks(next - time));
            time = next;
        }

        // Half a second moves 40 units right and drops 20 units.
        using var image = Render(panel);
        Assert.Equal(new SKColor(255, 0, 0, 128), image.GetPixel(60, 40));
        Assert.Equal(0, image.GetPixel(20, 20).Alpha);
        harness.AdvanceAndTick(TimeSpan.FromSeconds(3));
        Assert.False(effect.IsPlaying);
        Assert.False(harness.TickSource.IsRunning);
        using var final = Render(panel);
        Assert.All(final.Pixels, color => Assert.Equal(0, color.Alpha));
    }

    [Theory]
    [InlineData(true, true, 45, 128)]
    [InlineData(false, false, 60, 255)]
    public void BorrowedIconFollowsCueTravelAndRemainsUsable(bool ease, bool fade, int y, int alpha)
    {
        using var harness = new AnimationSchedulerTestHarness();
        using var panel = new Panel { AnimationSchedulerOverride = harness.Scheduler };
        using var surface = new SkiaControlSurface(panel);
        surface.Resize(120, 120);
        using var icon = new SKBitmap(8, 8);
        icon.Erase(SKColors.Green);
        using var effect = new FeedbackEffect();
        panel.InteractionEffects.Add(effect);
        Assert.True(effect.Play(new FeedbackOptions
        {
            Origin = new(40, 80), Count = 0, Icon = icon, Offset = new(0, -40), EaseOut = ease, Fade = fade
        }));
        harness.AdvanceAndTick(TimeSpan.FromMilliseconds(500));
        using var frame = Render(panel);
        Assert.Equal(alpha, frame.GetPixel(40, y).Alpha);
        Assert.Equal(0, frame.GetPixel(40, 80).Alpha);
        effect.Cancel();
        Assert.Equal(SKColors.Green, icon.GetPixel(0, 0));
    }

    [Fact]
    public void SeedReplaysAfterDelayedFrameAndSurfaceDensityIsAppliedOnlyOnce()
    {
        using var harness = new AnimationSchedulerTestHarness();
        using var panel = new Panel { AnimationSchedulerOverride = harness.Scheduler };
        using var surface = new SkiaControlSurface(panel);
        surface.Resize(160, 160);
        using var effect = new FeedbackEffect();
        panel.InteractionEffects.Add(effect);
        byte[] Burst(int seed, int frames)
        {
            Assert.True(effect.Play(new FeedbackOptions { Seed = seed, Palette = [Color.Magenta] }));
            for (int i = 0; i < frames; i++)
                harness.AdvanceAndTick(TimeSpan.FromMilliseconds(300 / frames));
            using var frame = Render(panel);
            Assert.Contains(frame.Pixels, c => c.Alpha > 0);
            return frame.Bytes;
        }
        byte[] first = Burst(790, 1);
        Assert.Equal(first, Burst(790, 30));
        Assert.NotEqual(first, Burst(791, 30));
        Assert.True(effect.Play(new FeedbackOptions { Count = 1, Origin = new(32, 40), Palette = [Color.Magenta] }));
        using var image = new SKBitmap(360, 360);
        using var canvas = new SKCanvas(image);
        canvas.Scale(2.25f);
        surface.Render(canvas, 2.25);
        Assert.Equal(SKColors.Magenta, image.GetPixel(72, 90));
        Assert.NotEqual(SKColors.Magenta, image.GetPixel(162, 202));
    }

    [Fact]
    public void QueuedTicksStayBoundedAndCannotReviveCanceledOrReplacedOwners()
    {
        var dispatcher = new QueuedAnimationDispatcher();
        using var harness = new AnimationSchedulerTestHarness(dispatcher);
        using var panel = new Panel { AnimationSchedulerOverride = harness.Scheduler };
        using var surface = new SkiaControlSurface(panel);
        surface.Resize(100, 100);
        using var first = new FeedbackEffect();
        using var second = new FeedbackEffect();
        panel.InteractionEffects.Add(first);
        panel.InteractionEffects.Add(second);
        var options = new FeedbackOptions { Count = 128 };
        for (int i = 0; i < 200; i++)
        {
            Assert.True(first.Play(options));
            harness.AdvanceAndTick(TimeSpan.FromMilliseconds(1));
        }
        Assert.Equal(1, dispatcher.PendingCount);
        Assert.True(second.Play());
        Assert.False(first.IsPlaying);
        Assert.Equal(1, harness.Scheduler.GetDiagnostics().ActiveAnimationCount);
        second.Cancel();
        second.Cancel();
        int calls = 0;
        panel.Invalidated += (_, _) => calls++;
        dispatcher.Drain();
        Assert.Equal(0, calls);
        Assert.False(harness.TickSource.IsRunning);
    }

    [Fact]
    public void InvalidRequestsPreserveCurrentRunAndPreviewCannotStart()
    {
        using var harness = new AnimationSchedulerTestHarness();
        using var panel = new Panel { AnimationSchedulerOverride = harness.Scheduler };
        using var effect = new FeedbackEffect();
        panel.InteractionEffects.Add(effect);
        Assert.False(effect.Play());
        using var surface = new SkiaControlSurface(panel);
        surface.Resize(100, 100);
        panel.Site = new DesignSite(panel);
        Assert.False(effect.Play());
        Assert.False(harness.TickSource.IsRunning);
        panel.Site = null;
        Assert.True(effect.Play());
        FeedbackOptions[] invalid =
        [
            new() { Origin = new(float.NaN, 0) }, new() { Offset = new(0, float.PositiveInfinity) },
            new() { Direction = 361 }, new() { Spread = -1 }, new() { Velocity = float.NaN },
            new() { Gravity = -4097 }, new() { Lifetime = TimeSpan.Zero },
            new() { Lifetime = TimeSpan.MaxValue }, new() { Count = 129 }, new() { Count = 0 },
            new() { Shape = (ConfettiShape)17 }, new() { Text = "a\nb" }, new() { Text = new string('a', 65) }
        ];
        foreach (var value in invalid)
            Assert.Throws<ArgumentOutOfRangeException>(() => effect.Play(value));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FeedbackOptions { Palette = [] });
        Assert.Throws<ArgumentOutOfRangeException>(() => new FeedbackOptions { Palette = new Color[17] });
        Assert.True(effect.IsPlaying);
        Assert.Equal(1, harness.Scheduler.GetDiagnostics().ActiveAnimationCount);
    }

    [Theory]
    [InlineData("replace", false)]
    [InlineData("replace", true)]
    [InlineData("cancel", false)]
    [InlineData("cancel", true)]
    [InlineData("disable", false)]
    [InlineData("disable", true)]
    [InlineData("remove", false)]
    [InlineData("remove", true)]
    [InlineData("dispose", false)]
    [InlineData("dispose", true)]
    [InlineData("reparent", false)]
    [InlineData("reparent", true)]
    [InlineData("nested failure", false)]
    [InlineData("nested failure", true)]
    public void InlineFirstTickRetiresTheOuterEntryBeforeReturning(string action, bool useSecondInstance)
    {
        var clock = new ManualAnimationClock();
        var source = new InlineStart();
        using var scheduler = new AnimationScheduler(clock, new ImmediateAnimationDispatcher(), source, new AnimationPolicy());
        using var root = new Panel();
        var panel = root.Controls.Add(new Panel { AnimationSchedulerOverride = scheduler });
        var otherParent = root.Controls.Add(new Panel());
        using var surface = new SkiaControlSurface(root);
        surface.Resize(240, 120);
        using var effect = new FeedbackEffect();
        using var other = new FeedbackEffect();
        panel.InteractionEffects.Add(effect);
        panel.InteractionEffects.Add(other);
        var inner = useSecondInstance ? other : effect;
        var shortRun = new FeedbackOptions { Lifetime = TimeSpan.FromMilliseconds(20) };
        var error = new InvalidOperationException("nested");
        Exception? observed = null;
        int calls = 0, liveInside = -1;
        panel.Invalidated += (_, _) =>
        {
            if (++calls != 1)
            {
                if (action == "nested failure" && calls == 2)
                    throw error;
                return;
            }
            try
            {
                if (useSecondInstance || action is "replace" or "nested failure")
                    inner.Play(shortRun);
                switch (action)
                {
                    case "cancel": inner.Cancel(); break;
                    case "disable": inner.Enabled = false; break;
                    case "remove": panel.InteractionEffects.Remove(inner); break;
                    case "dispose": inner.Dispose(); break;
                    case "reparent": otherParent.Controls.Add(panel); break;
                }
            }
            catch (Exception failure) { observed = failure; }
            liveInside = scheduler.GetDiagnostics().ActiveAnimationCount;
        };

        Assert.False(effect.Play());
        Assert.Same(action == "nested failure" ? error : null, observed);
        bool replaced = action == "replace";
        Assert.Equal(replaced ? 1 : 0, liveInside);
        Assert.Equal(liveInside, scheduler.GetDiagnostics().ActiveAnimationCount);
        Assert.Equal(replaced, source.IsRunning);
        Assert.Equal(replaced && !useSecondInstance, effect.IsPlaying);
        Assert.Equal(replaced && useSecondInstance, other.IsPlaying);
        clock.Advance(shortRun.Lifetime);
        source.Fire();
        Assert.False(source.IsRunning);
        Assert.Equal(0, scheduler.GetDiagnostics().ActiveAnimationCount);
        Assert.False(effect.IsPlaying);
        Assert.False(other.IsPlaying);
    }

    [Fact]
    public void NestedPreviewAndDetachedVisibleRootCannotStartFeedback()
    {
        using var harness = new AnimationSchedulerTestHarness();
        using var root = new Panel();
        var panel = root.Controls.Add(new Panel { AnimationSchedulerOverride = harness.Scheduler });
        using var effect = new FeedbackEffect();
        panel.InteractionEffects.Add(effect);
        using (var surface = new SkiaControlSurface(root))
        {
            surface.Resize(120, 120);
            root.Site = new DesignSite(root);
            Assert.False(effect.Play());
            root.Site = null;
            Assert.True(effect.Play());
        }
        using var detached = new VisibleRoot();
        detached.Controls.Add(root);
        Assert.False(effect.Play());
        Assert.False(harness.TickSource.IsRunning);
    }

    private sealed class InlineStart : IAnimationTickSource
    {
        private Action? callback;
        public bool IsRunning => callback is not null;
        public void Start(Action tickRequested)
        {
            if (IsRunning) return;
            callback = tickRequested;
            Fire();
        }
        public void Fire() => callback?.Invoke();
        public void Stop() => callback = null;
        public void Dispose() => Stop();
    }

    [Fact]
    public void SchedulerDoesNotRootAbandonedHost()
    {
        using var harness = new AnimationSchedulerTestHarness();
        var reference = Abandon(harness.Scheduler);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(reference.IsAlive);
        harness.AdvanceAndTick(TimeSpan.FromMilliseconds(1));
        Assert.False(harness.TickSource.IsRunning);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference Abandon(AnimationScheduler scheduler)
    {
        var panel = new Panel { AnimationSchedulerOverride = scheduler };
        var surface = new SkiaControlSurface(panel);
        surface.Resize(100, 100);
        var effect = new FeedbackEffect();
        panel.InteractionEffects.Add(effect);
        Assert.True(effect.Play());
        return new WeakReference(panel);
    }

    private sealed class VisibleRoot : Control
    {
        public override bool Visible { get => true; set { } }
    }

    private sealed class DesignSite(IComponent component) : ISite
    {
        public IComponent Component => component;
        public IContainer? Container => null;
        public bool DesignMode => true;
        public string? Name { get; set; }
        public object? GetService(Type serviceType) => null;
    }

    private static SKBitmap Render(Control target)
    {
        var bitmap = new SKBitmap(target.Width, target.Height);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        target.RenderInteractionEffects(InteractionEffectLayer.AboveContent, new PaintEventArgs(bitmap.Info, canvas, 1));
        return bitmap;
    }
}
