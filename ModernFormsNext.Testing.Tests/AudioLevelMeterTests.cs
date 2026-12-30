using ModernFormsNext.Accessibility;
using ModernFormsNext.Animations;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class AudioLevelMeterTests
{
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void BlockedUiRetainsOnlyLeftImpulseAndLatestStereo(bool reduced, bool enabled)
    {
        using var host = ModernFormsTestHost.Create();
        AnimationScheduler.Default.Policy.ReducedMotion = reduced;
        AnimationScheduler.Default.Policy.AnimationsEnabled = enabled;
        var meter = new AudioLevelMeter { Attack = 100, ClipThreshold = 1, PeakHold = 300 };
        using var window = host.Show(meter, 250, 80);
        long token = meter.Reset("Left", "Right");
        float[] data = [.25f, .25f];
        Assert.True(meter.TrySubmit(token, TimeSpan.Zero, data));
        data[0] = 1;
        Assert.True(meter.TrySubmit(token, TimeSpan.FromTicks(1), data));
        data[0] = .25f;
        Assert.True(meter.TrySubmit(token, TimeSpan.FromTicks(2), data));
        Array.Fill(data, 1);
        host.Dispatcher.Drain();
        Assert.Equal((.25f, reduced || !enabled ? .25f : 0, 1f, true), meter.GetChannel(0));
        Assert.Equal(.25f, meter.GetChannel(1).Peak);
        Assert.False(meter.GetChannel(1).Clipped);
        Assert.Equal("Left 25% CLIP, Right 25%", meter.AccessibilityObject.Value);
        Assert.True(meter.AccessibilityObject.State.HasFlag(AccessibleStates.ReadOnly));
        Assert.False(meter.CanSelect);
        Assert.False(meter.TabStop);
        host.Clock.Advance(TimeSpan.FromMilliseconds(300));
        Assert.Equal("Left 25%, Right 25%", meter.ValueText);
        host.Clock.Advance(TimeSpan.FromMilliseconds(250));
        Assert.Equal(reduced || !enabled ? .25f : .75f, meter.GetChannel(0).Peak);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    [InlineData(0)]
    public void ElapsedEnvelopeCrossesHoldBoundaryAndFreezesDuringPause(int rate)
    {
        using var host = ModernFormsTestHost.Create();
        var meter = new AudioLevelMeter { RefreshRate = 240, Attack = 400, Release = 500, PeakHold = 250, PeakDecay = 1000 };
        using var window = host.Show(meter, 240, 60);
        Assert.True(meter.TrySubmit(0, TimeSpan.Zero, [1]));
        Advance(200);
        Assert.Equal(.5f, meter.GetChannel(0).Display, 5);
        Advance(200);
        Assert.Equal(1, meter.GetChannel(0).Display);
        Assert.True(meter.TrySubmit(0, TimeSpan.FromSeconds(1), [0]));
        Advance(125);
        Assert.Equal(.75f, meter.GetChannel(0).Display, 5);
        meter.Paused = true;
        Assert.False(meter.TrySubmit(0, TimeSpan.MaxValue, [1]));
        host.Clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(.75f, meter.GetChannel(0).Display, 5);
        meter.Paused = false;
        Advance(375);
        Assert.Equal(0, meter.GetChannel(0).Display, 5);
        Assert.Equal(.5f, meter.GetChannel(0).Peak, 5);

        void Advance(int ms)
        {
            int steps = rate == 0 ? 3 : (int)Math.Ceiling(ms * rate / 1000d);
            long previous = 0;
            for (int i = 1; i <= steps; i++)
            {
                long end = TimeSpan.FromMilliseconds(ms).Ticks;
                long next = rate == 0 ? i switch { 1 => 70000, 2 => 750000, _ => end } : end * i / steps;
                host.Clock.Advance(TimeSpan.FromTicks(next - previous));
                previous = next;
            }
        }
    }

    [Fact]
    public void InvalidFramesDoNotConsumeTimeAndReplacementDropsBufferedClip()
    {
        using var host = ModernFormsTestHost.Create();
        var meter = new AudioLevelMeter();
        using var window = host.Show(meter, 240, 60);
        Assert.True(meter.TrySubmit(0, TimeSpan.Zero, [1]));
        long token = meter.Reset("A", "B");
        Assert.False(meter.TrySubmit(0, TimeSpan.MaxValue, [1]));
        Assert.False(meter.TrySubmit(token, TimeSpan.MinValue, [1, 1]));
        Assert.False(meter.TrySubmit(token, TimeSpan.Zero, [1]));
        Assert.False(meter.TrySubmit(token, TimeSpan.Zero, [1, float.NaN]));
        Assert.False(meter.TrySubmit(token, TimeSpan.Zero, [1, 1], [float.PositiveInfinity]));
        Assert.False(meter.TrySubmit(token, TimeSpan.Zero, [1, 1], new float[129]));
        Assert.True(meter.TrySubmit(token, TimeSpan.FromTicks(2), [-20, -96], unit: AudioLevelUnit.Decibels));
        Assert.False(meter.TrySubmit(token, TimeSpan.FromTicks(2), [1, 1]));
        Assert.False(meter.TrySubmit(token, TimeSpan.Zero, [1, 1]));
        host.Dispatcher.Drain();
        Assert.Equal("A 10%, B 0%", meter.ValueText);
        Assert.Equal(.1f, meter.GetChannel(0).Peak, 6);
        Assert.True(meter.TrySubmit(token, TimeSpan.MaxValue, [float.MinValue, float.MaxValue], unit: AudioLevelUnit.Decibels));
        host.Clock.Advance(TimeSpan.FromMilliseconds(20));
        Assert.Equal("A 0%, B 100% CLIP", meter.ValueText);
        meter.Reset();
        Assert.Equal("A 0%, B 0%", meter.ValueText);
        Assert.Throws<ArgumentOutOfRangeException>(() => meter.ClipThreshold = float.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => meter.RefreshRate = 0);
        Assert.Throws<ArgumentException>(() => meter.Reset(" "));
    }

    [Fact]
    public void ProducerWorkIsBoundedAcrossDelayReplacementHidingAndDisposal()
    {
        using var host = ModernFormsTestHost.Create();
        var meter = new AudioLevelMeter { RefreshRate = 10 };
        using var window = host.Show(meter, 240, 60);
        int baseline = host.Dispatcher.PendingWorkCount;
        float[] frame = [.25f];
        Assert.True(meter.TrySubmit(0, TimeSpan.Zero, frame));
        long before = GC.GetAllocatedBytesForCurrentThread();
        int accepted = 0;
        for (int i = 1; i <= 100000; i++)
            if (meter.TrySubmit(0, TimeSpan.FromTicks(i), frame))
                accepted++;
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(100000, accepted);
        Assert.InRange(bytes, 0, 1024);
        Assert.Equal(baseline + 1, host.Dispatcher.PendingWorkCount);
        host.Dispatcher.Drain();
        Assert.Equal(.25f, meter.GetChannel(0).Level);
        Assert.True(meter.TrySubmit(0, TimeSpan.MaxValue, [1]));
        host.Clock.Advance(TimeSpan.FromMilliseconds(99));
        Assert.Equal(.25f, meter.GetChannel(0).Level);
        host.Clock.Advance(TimeSpan.FromMilliseconds(1));
        Assert.True(meter.GetChannel(0).Clipped);

        long old = meter.Reset();
        using var start = new ManualResetEventSlim();
        var worker = new Thread(() =>
        {
            start.Wait();
            Parallel.For(0, 10000, i => meter.TrySubmit(old, TimeSpan.FromTicks(i), [1]));
        });
        worker.Start();
        start.Set();
        long current = meter.Reset();
        worker.Join();
        meter.Visible = false;
        Assert.True(meter.TrySubmit(current, TimeSpan.Zero, [.5f]));
        host.Dispatcher.Drain();
        Assert.Equal(0, meter.GetChannel(0).Level);
        meter.Visible = true;
        host.Dispatcher.Drain();
        Assert.Equal((.5f, .5f, .5f, false), meter.GetChannel(0));
        Assert.True(meter.TrySubmit(current, TimeSpan.MaxValue, [1]));
        meter.Dispose();
        int invalidations = 0;
        meter.Invalidated += (_, _) => invalidations++;
        host.Clock.Advance(TimeSpan.FromSeconds(2));
        Assert.False(meter.TrySubmit(current, TimeSpan.MaxValue, [1]));
        Assert.Equal(0, invalidations);
        Assert.Empty(host.Dispatcher.UnhandledExceptions);
    }

    [Theory]
    [InlineData(1, Orientation.Horizontal)]
    [InlineData(1, Orientation.Vertical)]
    [InlineData(2.25, Orientation.Horizontal)]
    [InlineData(2.25, Orientation.Vertical)]
    public void RenderedThresholdsAndMirroredBandsFollowAxisAndScale(double scale, Orientation axis)
    {
        using var host = ModernFormsTestHost.Create();
        var meter = new AudioLevelMeter
        {
            Dock = DockStyle.Fill, Orientation = axis, ShowLabels = false, LevelColor = SKColors.Blue,
            WarningColor = SKColors.Yellow, ClipColor = SKColors.Red, WarningThreshold = .5f,
            SegmentSpacing = 0, Segments = 10, Gradient = false
        };
        using var window = host.Show(meter, new TestViewport(100, 100, scale));
        float[] bands = [.5f, 1];
        Assert.True(meter.TrySubmit(0, TimeSpan.Zero, [1], bands));
        Array.Clear(bands);
        using var bars = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Blue, Pixel(bars, 25, 25));
        Assert.Equal(SKColors.Yellow, Pixel(bars, 75, 25));
        Assert.Equal(SKColors.Red, Pixel(bars, 99, 25));
        meter.MirroredSpectrum = true;
        using var spectrum = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Blue, Pixel(spectrum, 35, 25));
        Assert.Equal(SKColors.Blue, Pixel(spectrum, 65, 25));
        Assert.Equal(Theme.ControlMidColor, Pixel(spectrum, 15, 25));
        Assert.Equal(SKColors.Yellow, Pixel(spectrum, 15, 75));
        Assert.Equal(SKColors.Yellow, Pixel(spectrum, 85, 75));

        SKColor Pixel(RenderedSnapshot image, int along, int across) => axis == Orientation.Horizontal
            ? image.GetPixel((int)(along * scale), (int)(across * scale))
            : image.GetPixel((int)(across * scale), (int)((100 - along) * scale));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2.25)]
    public void GalleryRespondsToSimulatedInputThemeScaleAndReset(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new ControlGallery.Panels.AudioLevelMeterPanel { Dock = DockStyle.Fill };
        using var window = host.Show(panel, new TestViewport(400, 340, scale));
        var meters = panel.Controls.OfType<AudioLevelMeter>().ToArray();
        var bars = meters.Single(m => !m.MirroredSpectrum);
        var spectrum = meters.Single(m => m.MirroredSpectrum);
        Button Find(string text) => panel.Controls.OfType<Button>().Single(b => b.Text == text);
        Assert.Equal("Left 25%, Right 0%", bars.ValueText);
        Theme.SetBuiltInTheme(BuiltInTheme.Light);
        using var light = window.CaptureRenderedSnapshot();
        Assert.Equal(Theme.ControlMidColor, light.GetPixel((int)(200 * scale), (int)(76 * scale)));
        window.Input.Click(Find("Next reading"));
        host.Clock.Advance(TimeSpan.FromMilliseconds(40));
        Assert.Equal("Left 100% CLIP, Right 20%", bars.ValueText);
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Dark, new ThemeApplyOptions { TextScale = 1.5 }).Success);
        using var dark = window.CaptureRenderedSnapshot();
        Assert.Equal(Theme.ControlMidColor, dark.GetPixel((int)(200 * scale), (int)(76 * scale)));
        Assert.NotEqual(light.GetPixel((int)(200 * scale), (int)(76 * scale)), dark.GetPixel((int)(200 * scale), (int)(76 * scale)));
        window.Input.Click(Find("Pause"));
        Assert.True(bars.Paused && spectrum.Paused);
        Assert.False(Find("Next reading").Enabled);
        window.Input.Click(Find("Resume"));
        window.Input.Click(Find("Rotate spectrum"));
        Assert.Equal(Orientation.Horizontal, spectrum.Orientation);
        window.Input.Click(Find("Reset"));
        Assert.Equal("Left 0%, Right 0%", bars.ValueText);
        window.Input.Tab();
        Assert.False(bars.Selected || spectrum.Selected);
        bars.Width = 12;
        bars.Height = 8;
        window.Resize(120, 130);
        using var narrow = window.CaptureRenderedSnapshot();
        Assert.Equal((int)(120 * scale), narrow.PixelWidth);
        Assert.Empty(host.Dispatcher.UnhandledExceptions);
    }

    [Fact]
    public void ConcurrentProducersPreserveNewestTimeAndDoNotRetainBuffers()
    {
        using var host = ModernFormsTestHost.Create();
        var meter = new AudioLevelMeter();
        using var window = host.Show(meter, 240, 60);
        int baseline = host.Dispatcher.PendingWorkCount;
        var worker = new Thread(() => Parallel.For(0, 10000, i =>
            meter.TrySubmit(0, TimeSpan.FromTicks(i), [i == 9999 ? .75f : .25f])));
        worker.Start();
        worker.Join();
        Assert.Equal(baseline + 1, host.Dispatcher.PendingWorkCount);
        host.Dispatcher.Drain();
        Assert.Equal(.75f, meter.GetChannel(0).Level);
        var memory = SubmitBuffers(meter);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(memory.Levels.IsAlive);
        Assert.False(memory.Bands.IsAlive);
        host.Clock.Advance(TimeSpan.FromMilliseconds(50));
        Assert.Equal(.5f, meter.GetChannel(0).Level);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static (WeakReference Levels, WeakReference Bands) SubmitBuffers(AudioLevelMeter meter)
    {
        float[] levels = [.5f];
        float[] bands = [.25f, .75f];
        Assert.True(meter.TrySubmit(0, TimeSpan.MaxValue, levels, bands));
        return (new(levels), new(bands));
    }

    [Fact]
    public void AccessibilityNotificationsObserveAppliedValuesAtBoundedRate()
    {
        using var host = ModernFormsTestHost.Create();
        using var meter = new AudioLevelMeter();
        using var surface = new SkiaControlSurface(meter);
        surface.Resize(240, 60);
        var values = new List<string?>();
        meter.AccessibilityObject.ClientNotification +=
            (_, e) =>
            {
                if (e.EventId == AccessibleEvents.ValueChange)
                    values.Add(meter.AccessibilityObject.Value);
            };
        for (int i = 1; i <= 10; i++)
        {
            Assert.True(meter.TrySubmit(0, TimeSpan.FromMilliseconds(i), [i / 10f]));
            host.Clock.Advance(TimeSpan.FromMilliseconds(20));
        }
        Assert.Equal("Level 10%", Assert.Single(values));
        host.Clock.Advance(TimeSpan.FromMilliseconds(50));
        Assert.Equal(["Level 10%", "Level 100% CLIP"], values);
        Assert.Equal(meter.ValueText, meter.AccessibilityObject.Description);
        host.Clock.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(2, values.Count);
    }

    [Fact]
    public void LogarithmicScaleAndSegmentGapsDoNotChangeLinearClipping()
    {
        using var host = ModernFormsTestHost.Create();
        var meter = new AudioLevelMeter
        {
            Dock = DockStyle.Fill, Logarithmic = true, ShowLabels = false, ClipThreshold = .25f,
            Segments = 10, SegmentSpacing = 2, LevelColor = SKColors.Blue, WarningColor = SKColors.Yellow,
            ClipColor = SKColors.Red
        };
        using var window = host.Show(meter, 100, 24);
        Assert.True(meter.TrySubmit(0, TimeSpan.Zero, [.25f]));
        using var image = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Blue, image.GetPixel(2, 10));
        Assert.Equal(Theme.ControlMidColor, image.GetPixel(9, 10));
        // A quarter of full scale spans approximately 51 pixels on this logarithmic axis.
        Assert.NotEqual(Theme.ControlMidColor, image.GetPixel(44, 10));
        Assert.NotEqual(SKColors.Blue, image.GetPixel(44, 10));
        Assert.Equal(Theme.ControlMidColor, image.GetPixel(54, 10));
        Assert.Equal(SKColors.Red, image.GetPixel(99, 10));
        Assert.Equal("Level 25% CLIP", meter.ValueText);
    }

    [Fact]
    public void DetachedHiddenAndReparentedSubtreesSuspendWorkAndKeepOnlyBufferedState()
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        var left = form.Controls.Add(new Panel());
        var nested = left.Controls.Add(new Panel());
        var right = form.Controls.Add(new Panel());
        var meter = nested.Controls.Add(new AudioLevelMeter { Release = 0 });
        using var window = host.Show(form, 480, 160);
        int invalidations = 0;
        meter.Invalidated += (_, _) => invalidations++;
        meter.TrySubmit(0, TimeSpan.Zero, [1]);
        host.Dispatcher.Drain();
        Assert.True(meter.GetChannel(0).Clipped);

        nested.Controls.Remove(meter);
        Assert.False(meter.Visible);
        AssertSuspended(1, .25f);
        nested.Controls.Add(meter);
        host.Dispatcher.Drain();
        Assert.Equal(.25f, meter.GetChannel(0).Level);
        left.Visible = false;
        AssertSuspended(2, .5f);
        left.Visible = true;
        host.Dispatcher.Drain();
        Assert.Equal(.5f, meter.GetChannel(0).Level);
        left.Controls.Remove(nested);
        AssertSuspended(3, .75f);
        right.Controls.Add(nested);
        host.Dispatcher.Drain();
        Assert.Equal(.75f, meter.GetChannel(0).Level);
        form.Hide();
        AssertSuspended(4, 0);
        form.Show();
        host.Dispatcher.Drain();
        Assert.Equal(0, meter.GetChannel(0).Level);

        void AssertSuspended(int time, float level)
        {
            host.Dispatcher.Drain();
            var before = meter.GetChannel(0);
            int count = invalidations;
            int queued = host.Dispatcher.PendingWorkCount;
            Assert.True(meter.TrySubmit(0, TimeSpan.FromSeconds(time), [level]));
            Assert.Equal(queued, host.Dispatcher.PendingWorkCount);
            host.Clock.Advance(TimeSpan.FromSeconds(5));
            Assert.Equal(before, meter.GetChannel(0));
            Assert.Equal(count, invalidations);
        }
    }

    [Fact]
    public void RemovalRetiresActiveDeadlineWithoutRequiringDisposal()
    {
        using var host = ModernFormsTestHost.Create();
        var parent = new Panel();
        using var window = host.Show(parent, 300, 100);
        int baseline = host.Dispatcher.PendingWorkCount;
        var weak = AttachThenRemove(parent, host);
        host.Dispatcher.Drain();
        Assert.Equal(baseline, host.Dispatcher.PendingWorkCount);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(weak.IsAlive);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference AttachThenRemove(Panel parent, ModernFormsTestHost host)
    {
        var meter = parent.Controls.Add(new AudioLevelMeter { Attack = 1000 });
        meter.TrySubmit(0, TimeSpan.Zero, [1]);
        host.Dispatcher.Drain();
        Assert.True(meter.GetChannel(0).Clipped);
        parent.Controls.Remove(meter);
        return new WeakReference(meter);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LivePolicyChangeSnapsMotionWithoutDroppingAnImpulse(bool reduce)
    {
        using var host = ModernFormsTestHost.Create();
        var meter = new AudioLevelMeter { Attack = 1000, PeakHold = 500 };
        using var window = host.Show(meter, 240, 80);
        meter.TrySubmit(0, TimeSpan.Zero, [1]);
        meter.TrySubmit(0, TimeSpan.FromTicks(1), [.5f]);
        host.Clock.Advance(TimeSpan.FromMilliseconds(100));
        Assert.Equal(.1f, meter.GetChannel(0).Display, 5);
        var policy = AnimationScheduler.Default.Policy;
        if (reduce)
            policy.ReducedMotion = true;
        else
            policy.AnimationsEnabled = false;
        host.Clock.Advance(TimeSpan.FromMilliseconds(100));
        Assert.Equal((.5f, .5f, 1f, true), meter.GetChannel(0));
        host.Clock.Advance(TimeSpan.FromMilliseconds(300));
        Assert.Equal((.5f, .5f, .5f, false), meter.GetChannel(0));
        policy.ReducedMotion = false;
        policy.AnimationsEnabled = true;
        meter.TrySubmit(0, TimeSpan.FromTicks(2), [1]);
        host.Clock.Advance(TimeSpan.FromMilliseconds(100));
        Assert.Equal(.6f, meter.GetChannel(0).Display, 5);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1000)]
    public void SustainedClipDoesNotRenewItsHoldOnDecorativeFrames(int attack)
    {
        using var host = ModernFormsTestHost.Create();
        var meter = new AudioLevelMeter { Attack = attack, Release = 0, PeakHold = 250 };
        using var window = host.Show(meter, 240, 60);
        meter.TrySubmit(0, TimeSpan.Zero, [1]);
        host.Clock.Advance(TimeSpan.FromSeconds(30));
        Assert.Equal((1f, 1f, 1f, true), meter.GetChannel(0));
        Assert.Equal("Level 100% CLIP", meter.ValueText);
        meter.TrySubmit(0, TimeSpan.FromSeconds(30), [0]);
        host.Clock.Advance(TimeSpan.FromMilliseconds(50));
        Assert.Equal((0f, 0f, .95f, false), meter.GetChannel(0));
        Assert.Equal("Level 0%", meter.ValueText);
    }
}
