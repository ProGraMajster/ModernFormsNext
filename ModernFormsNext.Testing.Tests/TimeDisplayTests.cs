using System.ComponentModel;
using System.Globalization;
using ControlGallery.Panels;
using ModernFormsNext.Accessibility;
using ModernFormsNext.WindowKit.Backend.Lifecycle;
using ModernFormsNext.WindowKit.Platform;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class TimeDisplayTests
{
    private sealed class Source : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 3, 8, 6, 59, 59, 999, TimeSpan.Zero);
        public long Stamp;
        public int Reads;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() { Reads++; return Stamp; }
        public override DateTimeOffset GetUtcNow() { Reads++; return Now; }
    }

    [Fact]
    public void MinuteBoundariesGapFoldAndBlockedDispatcherUseActualWallTime()
    {
        using var host = ModernFormsTestHost.Create();
        var time = new Source();
        var clock = new ClockView(time) { TimeZone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York"), Separator = ":" };
        Assert.Equal(0, time.Reads);
        host.Show(clock);
        Assert.Equal("01:59", clock.DisplayText);
        time.Now = time.Now.AddMilliseconds(1);
        host.Clock.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal("03:00", clock.DisplayText);
        int reads = time.Reads;
        host.Clock.Advance(TimeSpan.FromSeconds(59));
        Assert.Equal(reads, time.Reads);
        time.Now = new(2026, 11, 1, 5, 59, 0, TimeSpan.Zero);
        host.Clock.Advance(TimeSpan.FromMinutes(4));
        Assert.Equal("01:59", clock.DisplayText);
        time.Now = time.Now.AddMinutes(1);
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal("01:00", clock.DisplayText);
        time.Now = time.Now.AddHours(-2);
        clock.Culture = CultureInfo.GetCultureInfo("en-US");
        clock.Use24Hour = false;
        Assert.Equal("12:00 AM", clock.DisplayText);
        clock.TimeZone = TimeZoneInfo.Utc;
        Assert.Equal("04:00 AM", clock.AccessibilityObject.Value);
    }

    [Fact]
    public void BlockedIntervalPauseWallCorrectionAndDeadlineResumeUseIndependentOrigins()
    {
        using var host = ModernFormsTestHost.Create();
        var source = new Source();
        var timer = new CountdownView(source) { ShowSeconds = true, Separator = ":" };
        host.Show(timer);
        int done = 0;
        timer.Completed += (_, _) => done++;
        timer.Start(TimeSpan.FromSeconds(60) + TimeSpan.FromTicks(1));
        Assert.Equal("00:01:01", timer.DisplayText);
        source.Stamp = 1;
        host.Clock.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal("00:01:00", timer.DisplayText);
        source.Stamp += 372_500_000;
        source.Now = source.Now.AddDays(-10);
        host.Clock.Advance(TimeSpan.FromSeconds(37));
        Assert.Equal("00:00:23", timer.DisplayText);
        timer.Pause();
        Assert.False(timer.Scheduled);
        source.Stamp += TimeSpan.TicksPerDay;
        source.Now = source.Now.AddDays(20);
        timer.Resume();
        Assert.Equal(TimeSpan.FromMilliseconds(22750), timer.Remaining);
        timer.StartUntil(source.Now.AddSeconds(8));
        source.Now = source.Now.AddSeconds(-4);
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal("00:00:12", timer.DisplayText);
        timer.Pause();
        source.Now = source.Now.AddDays(1);
        timer.Resume();
        Assert.Equal(1, done);
        Assert.False(timer.Scheduled);
        timer.Restart();
        Assert.Equal(2, done);
        timer.Start(TimeSpan.FromSeconds(1));
        timer.Stop();
        source.Stamp += TimeSpan.TicksPerDay;
        host.Clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(2, done);
    }

    [Fact]
    public void ExtremeIntervalsAndDaysRoundUpWithoutOverflow()
    {
        using var host = ModernFormsTestHost.Create();
        var source = new Source();
        var timer = new CountdownView(source) { ShowDays = true, DayLabel = "d", HourLabel = "h", MinuteLabel = "m", Separator = " " };
        host.Show(timer);
        Assert.Throws<ArgumentOutOfRangeException>(() => timer.Start(TimeSpan.FromTicks(-1)));
        timer.Start(TimeSpan.MaxValue);
        Assert.Equal("10675199d 02h 49m", timer.DisplayText);
        source.Stamp = long.MaxValue - 1;
        timer.RefreshTime();
        Assert.Equal(TimeSpan.FromTicks(1), timer.Remaining);
        Assert.Equal("00d 00h 01m", timer.DisplayText);
        source.Stamp++;
        timer.RefreshTime();
        Assert.Equal("00d 00h 00m", timer.DisplayText);
        timer.Start(TimeSpan.FromDays(1) - TimeSpan.FromTicks(1));
        Assert.Equal("01d 00h 00m", timer.DisplayText);
        timer.ShowDays = false;
        Assert.Equal("24h 00m", timer.DisplayText);
    }

    [Fact]
    public void HiddenDetachedAndSuspendedMissedDeadlinePublishesOnceWhenPresented()
    {
        using var host = ModernFormsTestHost.Create();
        var source = new Source();
        var root = new Panel();
        var container = root.Controls.Add(new Panel());
        var timer = container.Controls.Add(new CountdownView(source));
        int calls = 0;
        timer.Completed += (_, _) => calls++;
        host.Show(root);
        timer.StartUntil(source.Now.AddMinutes(2));
        container.Hide();
        Assert.False(timer.Scheduled);
        source.Now = source.Now.AddHours(2);
        host.Clock.Advance(TimeSpan.FromHours(2));
        Assert.Equal(0, calls);
        container.Show();
        Assert.Equal(1, calls);
        timer.Start(TimeSpan.FromSeconds(3));
        root.Controls.Remove(container);
        Assert.False(timer.Scheduled);
        source.Stamp = TimeSpan.TicksPerMinute;
        root.Controls.Add(container);
        Assert.Equal(2, calls);
        timer.Start(TimeSpan.FromMinutes(1));
        host.Services.Lifecycle.Publish(new(PlatformApplicationPhase.Suspended, PlatformApplicationLifecycleState.Background,
            isActive: false, hostCount: 1, hostGeneration: 1));
        Assert.False(timer.Scheduled);
        source.Stamp += TimeSpan.TicksPerDay;
        host.Services.Lifecycle.Publish(new(PlatformApplicationPhase.Running, PlatformApplicationLifecycleState.Foreground,
            isActive: true, hostCount: 1, hostGeneration: 1));
        Assert.Equal(3, calls);
        timer.RefreshTime();
        Assert.Equal(3, calls);
    }

    [Theory]
    [InlineData("cancel")]
    [InlineData("restart")]
    [InlineData("dispose")]
    [InlineData("detach")]
    public void ZeroCallbackCannotPublishStaleRun(string operation)
    {
        using var host = ModernFormsTestHost.Create();
        var source = new Source();
        var panel = new Panel();
        using var timer = panel.Controls.Add(new CountdownView(source));
        host.Show(panel);
        int done = 0;
        timer.Completed += (_, _) => { done++; timer.Stop(); };
        timer.Start(TimeSpan.FromSeconds(1));
        timer.DisplayChanged += (_, _) =>
        {
            if (timer.Remaining != TimeSpan.Zero) return;
            switch (operation)
            {
                case "cancel": timer.Stop(); break;
                case "restart": timer.Restart(); break;
                case "dispose": timer.Dispose(); break;
                case "detach": panel.Controls.Remove(timer); break;
            }
        };
        source.Stamp = TimeSpan.TicksPerSecond;
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(0, done);
        Assert.Equal(operation == "restart", timer.Scheduled);
        if (operation == "detach")
        {
            panel.Controls.Add(timer);
            Assert.Equal(1, done);
        }
    }

    [Fact]
    public void StaticDesignerAndDisposalDoNotReadProvider()
    {
        using var host = ModernFormsTestHost.Create();
        var source = new Source();
        var root = new Panel();
        root.Site = new Preview(root);
        var clock = root.Controls.Add(new ClockView(source) { Separator = ":" });
        var timer = root.Controls.Add(new CountdownView(source));
        host.Show(root);
        timer.Start(TimeSpan.FromHours(1));
        clock.RefreshTime();
        Assert.Equal("12:00", clock.DisplayText);
        Assert.Equal(0, source.Reads);
        root.Site = null;
        clock.RefreshTime();
        Assert.True(clock.Scheduled);
        clock.Dispose();
        int count = source.Reads;
        host.Clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(count, source.Reads);
        Assert.False(clock.Scheduled);
    }

    private sealed class Preview(IComponent component) : ISite
    {
        public IComponent Component => component;
        public IContainer? Container => null;
        public bool DesignMode => true;
        public string? Name { get; set; }
        public object? GetService(Type type) => null;
    }

    [Fact]
    public void WindowlessValueIsQuietUntilOptedInCompletionAndUnmountStopsWork()
    {
        using var host = ModernFormsTestHost.Create();
        var source = new Source();
        using var timer = new CountdownView(source) { ShowSeconds = true, AnnounceCompletion = true, Separator = ":" };
        using var surface = new SkiaControlSurface(timer);
        List<int> events = [];
        timer.AccessibilityObject.ClientNotification += (_, e) => events.Add((int)e.EventId);
        timer.Start(TimeSpan.FromSeconds(2));
        source.Stamp = TimeSpan.TicksPerSecond;
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal("00:00:01", timer.AccessibilityObject.Value);
        Assert.Empty(events);
        source.Stamp *= 2;
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal((int)AccessibleEvents.ValueChange, Assert.Single(events));
        timer.Restart();
        surface.Dispose();
        Assert.False(timer.Scheduled);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2.25)]
    public void MountedGalleryButtonsAndRetainedFramesMatchFullPaint(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var source = new Source();
        var panel = new TimeDisplaysPanel(source);
        var window = host.Show(panel, new TestViewport(520, 460, scale));
        var timer = panel.Controls.OfType<CountdownView>().Single();
        var clocks = panel.Controls.OfType<ClockView>().ToArray();
        Assert.Equal("06:59:59 AM", clocks[1].DisplayText);
        Assert.False(clocks[0].ShowSeconds);
        void Click(string text) => host.Input.Click(panel.Controls.OfType<Button>().Single(b => b.Text == text));
        Click("Interval");
        Assert.Equal(TimeSpan.FromSeconds(30), timer.Remaining);
        Click("Pause");
        Assert.True(timer.IsPaused);
        Click("Resume");
        Assert.True(timer.Scheduled);
        Click("Deadline");
        Assert.Equal(TimeSpan.FromSeconds(15), timer.Remaining);
        using var surface = new HighDpiRegressionTests.PersistentSurface(window);
        surface.PaintFull();
        foreach (var style in new[] { TimePresentation.Segmented, TimePresentation.Text, TimePresentation.Flip })
        {
            Assert.Equal(style, timer.Presentation);
            surface.PaintFull();
            var before = surface.Bitmap.Bytes;
            window.Backend.ConsumePendingInvalidations();
            source.Now = source.Now.AddSeconds(1);
            host.Clock.Advance(TimeSpan.FromSeconds(1));
            surface.Paint(Assert.IsType<WindowKit.Rect>(window.Backend.PendingInvalidationRegion));
            var partial = surface.Bitmap.Bytes;
            Assert.False(before.AsSpan().SequenceEqual(partial));
            foreach (Control child in panel.Controls) child.Invalidate();
            panel.Invalidate();
            surface.PaintFull();
            Assert.True(surface.Bitmap.Bytes.AsSpan().SequenceEqual(partial), style.ToString());
            Click("Style");
        }
        Click("Stop");
        Assert.False(timer.Scheduled);
        Click("Restart");
        Assert.Equal(TimeSpan.FromSeconds(12), timer.Remaining);
    }

    [Fact]
    public void FlipHonorsReducedMotionContrastAndTeardown()
    {
        using var host = ModernFormsTestHost.Create();
        var source = new Source();
        var clock = new ClockView(source) { Presentation = TimePresentation.Flip, ShowSeconds = true };
        host.Show(clock);
        void Step()
        {
            source.Now = source.Now.AddSeconds(1);
            host.Clock.Advance(TimeSpan.FromSeconds(1));
        }
        Step();
        Assert.True(clock.IsFlipping);
        host.Services.Settings.SetPreferences(new PlatformColorValues { ContrastPreference = ColorContrastPreference.High });
        Assert.False(clock.IsFlipping);
        Step();
        Assert.False(clock.IsFlipping);
        host.Services.Settings.SetPreferences(new PlatformColorValues());
        host.Services.AnimationSettings.SetPreferences(reducedMotion: true);
        Step();
        Assert.False(clock.IsFlipping);
        host.Services.AnimationSettings.SetPreferences(reducedMotion: false);
        Step();
        Assert.True(clock.IsFlipping);
        clock.Dispose();
        Assert.Equal(0, host.GetDiagnostics().ActiveAnimationCount);
    }

    [Fact]
    public void CompletionCommitsFirstAndAllowsReplacementWithoutStaleAnnouncement()
    {
        using var host = ModernFormsTestHost.Create();
        var source = new Source();
        var countdown = new CountdownView(source) { ShowSeconds = true, Separator = ":", AnnounceCompletion = true };
        host.Show(countdown);
        countdown.Start(TimeSpan.FromSeconds(3));
        List<string> events = [];
        countdown.AccessibilityObject.ClientNotification += (_, e) =>
        {
            if (e.EventId == AccessibleEvents.ValueChange) events.Add("announcement");
        };
        countdown.DisplayChanged += (_, _) => events.Add(countdown.DisplayText);
        countdown.Completed += (_, _) =>
        {
            Assert.False(countdown.Scheduled);
            Assert.False(countdown.IsRunning);
            Assert.Equal(TimeSpan.Zero, countdown.Remaining);
            events.Add("completed");
            countdown.Start(TimeSpan.FromSeconds(7));
        };
        countdown.StartUntil(source.Now.AddMinutes(-1));
        Assert.Equal(new[] { "00:00:00", "completed", "00:00:07" }, events);
        Assert.True(countdown.Scheduled);
        countdown.Stop();
        countdown.Start(TimeSpan.Zero);
        Assert.Equal(2, events.Count(e => e == "completed"));
        Assert.DoesNotContain("announcement", events);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2.25)]
    public void NarrowRtlCellsStayInsideTheirBoundsAndKeepTheAccessibleValue(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new Panel { RightToLeft = RightToLeft.Yes };
        var timer = panel.Controls.Add(new CountdownView(new Source())
        {
            Bounds = new(24, 20, 88, 40), ShowSeconds = true, DigitWidth = 22, Separator = "-",
            DigitColor = SkiaSharp.SKColors.Red, Presentation = TimePresentation.Segmented
        });
        var window = host.Show(panel, new TestViewport(180, 100, scale));
        timer.Start(TimeSpan.FromSeconds(68));
        using var narrow = window.CaptureRenderedSnapshot();
        Assert.Equal("00-01-08", timer.AccessibilityObject.Value);
        Assert.False(timer.CanSelect);
        int pixels = 0;
        for (int y = 0; y < narrow.PixelHeight; y++)
        for (int x = 0; x < narrow.PixelWidth; x++)
        {
            if (narrow.GetPixel(x, y) != SkiaSharp.SKColors.Red) continue;
            Assert.InRange(x, (int)(24 * scale), (int)(112 * scale) - 1);
            Assert.InRange(y, (int)(20 * scale), (int)(60 * scale) - 1);
            pixels++;
        }
        Assert.True(pixels > 0);
        timer.Width = 152;
        using var wide = window.CaptureRenderedSnapshot();
        Assert.False(wide.CopyPixels().AsSpan().SequenceEqual(narrow.CopyPixels()));
        Assert.Equal("00-01-08", timer.AccessibilityObject.Value);
    }

    private sealed class ReentrantSource : TimeProvider
    {
        public Action? Wall, Zone, Stamp, Frequency;
        public long Ticks;
        public DateTimeOffset Utc = DateTimeOffset.UnixEpoch;
        private static void Call(ref Action? callback) => Interlocked.Exchange(ref callback, null)?.Invoke();
        public override DateTimeOffset GetUtcNow() { var value = Utc; Call(ref Wall); return value; }
        public override TimeZoneInfo LocalTimeZone { get { Call(ref Zone); return TimeZoneInfo.Utc; } }
        public override long GetTimestamp() { long value = Ticks; Call(ref Stamp); return value; }
        public override long TimestampFrequency { get { Call(ref Frequency); return TimeSpan.TicksPerSecond; } }
    }

    [Theory]
    [InlineData("wall")]
    [InlineData("stamp")]
    [InlineData("frequency")]
    [InlineData("start")]
    [InlineData("resume")]
    [InlineData("pause")]
    public void SynchronousSourceCannotReplaceTheNewerRun(string path)
    {
        using var host = ModernFormsTestHost.Create();
        var source = new ReentrantSource();
        var timer = new CountdownView(source) { ShowSeconds = true, Separator = ":" };
        host.Show(timer);
        int done = 0;
        timer.Completed += (_, _) => done++;
        if (path == "wall") timer.StartUntil(source.Utc.AddSeconds(2));
        else timer.Start(TimeSpan.FromSeconds(2));
        if (path == "resume") timer.Pause();
        source.Utc = source.Utc.AddMinutes(1);
        source.Ticks = TimeSpan.TicksPerMinute;
        void Replace() => timer.Start(TimeSpan.FromSeconds(37));
        if (path == "wall") source.Wall = Replace;
        else if (path == "frequency") source.Frequency = Replace;
        else source.Stamp = Replace;
        switch (path)
        {
            case "start": timer.Start(TimeSpan.FromMinutes(4)); break;
            case "resume": timer.Resume(); break;
            case "pause": timer.Pause(); break;
            default: timer.RefreshTime(); break;
        }
        Assert.Equal(TimeSpan.FromSeconds(37), timer.Remaining);
        Assert.Equal("00:00:37", timer.DisplayText);
        Assert.True(timer.IsRunning && timer.Scheduled);
        source.Ticks += TimeSpan.TicksPerSecond;
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal("00:00:36", timer.DisplayText);
        Assert.Equal(0, done);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReentrantZoneOrWallReadCannotRestoreStaleLocalTime(bool zone)
    {
        using var host = ModernFormsTestHost.Create();
        var source = new ReentrantSource();
        var panel = new Panel();
        var clock = panel.Controls.Add(new ClockView(source) { Separator = ":" });
        host.Show(panel);
        void Replace()
        {
            source.Utc = source.Utc.AddHours(5);
            clock.RefreshTime();
            panel.Controls.Remove(clock);
        }
        if (zone) source.Zone = Replace;
        else source.Wall = Replace;
        clock.RefreshTime();
        clock.Separator = ".";
        Assert.Equal("05.00", clock.DisplayText);
        Assert.False(clock.Scheduled);
        clock.Dispose();
    }

    [Fact]
    public void ProviderStopDisposeAndRestartSupersedeOuterOperation()
    {
        using var host = ModernFormsTestHost.Create();
        var source = new ReentrantSource();
        var timer = new CountdownView(source) { ShowSeconds = true };
        host.Show(timer);
        int done = 0;
        timer.Completed += (_, _) => done++;
        timer.Start(TimeSpan.FromSeconds(4));
        source.Stamp = timer.Stop;
        timer.Start(TimeSpan.FromSeconds(20));
        Assert.False(timer.IsRunning || timer.Scheduled);
        timer.Restart();
        source.Ticks = TimeSpan.TicksPerMinute;
        source.Frequency = timer.Restart;
        timer.RefreshTime();
        Assert.Equal(TimeSpan.FromSeconds(4), timer.Remaining);
        source.Stamp = timer.Pause;
        timer.RefreshTime();
        Assert.True(timer.IsPaused);
        source.Stamp = timer.Dispose;
        timer.Resume();
        Assert.False(timer.Scheduled);
        Assert.Equal(0, done);
    }

    [Fact]
    public void SamplingAndObserverFailuresStopUntilExplicitRecovery()
    {
        using var host = ModernFormsTestHost.Create();
        var source = new ReentrantSource();
        var timer = new CountdownView(source) { ShowSeconds = true };
        host.Show(timer);
        timer.Start(TimeSpan.FromSeconds(5));
        source.Stamp = () => throw new InvalidOperationException("sample");
        Assert.Throws<InvalidOperationException>(timer.RefreshTime);
        Assert.False(timer.Scheduled);
        timer.RefreshTime();
        Assert.True(timer.Scheduled);
        int done = 0;
        timer.Completed += (_, _) => done++;
        void Fail(object? sender, EventArgs e) => throw new InvalidOperationException("observer");
        timer.DisplayChanged += Fail;
        source.Ticks = TimeSpan.TicksPerSecond;
        Assert.Throws<InvalidOperationException>(timer.RefreshTime);
        Assert.False(timer.Scheduled);
        source.Ticks = TimeSpan.TicksPerMinute;
        Assert.Throws<InvalidOperationException>(timer.RefreshTime);
        Assert.Equal(0, done);
        timer.DisplayChanged -= Fail;
        timer.RefreshTime();
        timer.RefreshTime();
        Assert.Equal(1, done);
    }

    [Theory]
    [InlineData(TimePresentation.Text)]
    [InlineData(TimePresentation.Flip)]
    [InlineData(TimePresentation.Segmented)]
    public void LiteralDigitsUseLabelInkAndKeepCompleteValueWhenClipped(TimePresentation presentation)
    {
        using var host = ModernFormsTestHost.Create();
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.AMDesignator = "7";
        var clock = new ClockView(new ReentrantSource())
        {
            Use24Hour = false, Culture = culture, HourLabel = "8", Separator = "9",
            DigitColor = SkiaSharp.SKColors.Red, CardColor = SkiaSharp.SKColors.Black,
            Presentation = presentation, DigitWidth = 32
        };
        clock.Style.ForegroundColor = SkiaSharp.SKColors.Blue;
        clock.Style.BackgroundColor = SkiaSharp.SKColors.White;
        clock.Style.FontSize = 24;
        var window = host.Show(clock, 360, 80);
        Assert.Equal("128900 7", clock.AccessibilityObject.Value);
        using var snapshot = window.CaptureRenderedSnapshot();
        int labelPixels = 0;
        for (int x = 0; x < snapshot.PixelWidth; x++)
        for (int y = 0; y < snapshot.PixelHeight; y++)
        {
            var color = snapshot.GetPixel(x, y);
            if (color.Blue > color.Red + 80 && color.Blue > color.Green + 80) labelPixels++;
        }
        Assert.True(labelPixels > 0);
        clock.HourLabel = new string('8', 100_000);
        window.Resize(90, 48);
        using var narrow = window.CaptureRenderedSnapshot();
        Assert.Equal("12" + clock.HourLabel + "900 7", clock.AccessibilityObject.Value);
    }

    [Fact]
    public void LiveMotionChangeSettlesTheFlipAndDetachReleasesServiceReferences()
    {
        using var host = ModernFormsTestHost.Create();
        var parent = new Panel();
        host.Show(parent);
        var reference = ReleaseClock(host, parent);
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        for (int i = 0; i < 3; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
        Assert.False(reference.IsAlive);
        GC.KeepAlive(parent);
        GC.KeepAlive(host);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference ReleaseClock(ModernFormsTestHost host, Panel parent)
    {
        var source = new Source();
        var clock = parent.Controls.Add(new ClockView(source) { ShowSeconds = true, Presentation = TimePresentation.Flip });
        source.Now = source.Now.AddSeconds(1);
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(clock.IsFlipping);
        host.Services.AnimationSettings.SetPreferences(reducedMotion: true);
        Assert.False(clock.IsFlipping);
        Assert.Equal(0, host.GetDiagnostics().ActiveAnimationCount);
        clock.Hide();
        Assert.False(clock.Scheduled);
        parent.Controls.Remove(clock);
        return new WeakReference(clock);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public void ScheduledTickFailureStopsOnlyTheFailingRunAndCanRecover(bool provider, bool replace)
    {
        using var host = ModernFormsTestHost.Create();
        var source = new ReentrantSource();
        var timer = new CountdownView(source) { ShowSeconds = true, Separator = ":" };
        host.Show(timer);
        int completed = 0;
        timer.Completed += (_, _) => completed++;
        timer.Start(TimeSpan.FromSeconds(3));
        // DispatcherTimer owns its asynchronous operation and captures callback
        // faults on that task. Count the throw at its origin, then check recovery.
        int faults = 0;
        void Fail()
        {
            if (replace) timer.Start(TimeSpan.FromSeconds(12));
            faults++;
            throw new InvalidOperationException("scheduled callback");
        }
        void Observer(object? sender, EventArgs e)
        {
            timer.DisplayChanged -= Observer;
            Fail();
        }
        if (provider) source.Stamp = Fail;
        else timer.DisplayChanged += Observer;
        source.Ticks = TimeSpan.TicksPerSecond;
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, faults);
        Assert.Equal(replace, timer.HasTimer);
        Assert.Equal(replace, timer.Scheduled);
        Assert.Equal(0, completed);
        source.Ticks += TimeSpan.TicksPerSecond;
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        if (replace) Assert.Equal("00:00:11", timer.DisplayText);
        else
        {
            Assert.Equal(provider ? "00:00:03" : "00:00:02", timer.DisplayText);
            timer.RefreshTime();
            Assert.True(timer.Scheduled);
            Assert.Equal("00:00:01", timer.DisplayText);
        }
        source.Ticks += TimeSpan.TicksPerMinute;
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(1, completed);
        Assert.False(timer.Scheduled);
        Assert.Equal(1, faults);
    }

    [Theory]
    [InlineData("stop", true)]
    [InlineData("dispose", true)]
    [InlineData("replace", true)]
    [InlineData("stop", false)]
    [InlineData("dispose", false)]
    [InlineData("replace", false)]
    public void InvalidatedDuringFlipCannotReviveTheSupersededFrame(string action, bool settling)
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new Panel();
        var source = new Source();
        var timer = panel.Controls.Add(new CountdownView(source)
        {
            ShowSeconds = true, Presentation = TimePresentation.Flip, Separator = ":", Bounds = new(10, 12, 220, 52)
        });
        var window = host.Show(panel, 320, 160);
        Animations.AnimationScheduler.Default.Policy.DurationScale = 10;
        int completed = 0;
        timer.Completed += (_, _) => completed++;
        timer.Start(TimeSpan.FromSeconds(2));
        void Step()
        {
            source.Stamp += TimeSpan.TicksPerSecond;
            host.Clock.Advance(TimeSpan.FromSeconds(1));
        }
        if (settling)
        {
            Step();
            Assert.True(timer.IsFlipping);
        }
        using var surface = new HighDpiRegressionTests.PersistentSurface(window);
        surface.PaintFull();
        window.Backend.ConsumePendingInvalidations();
        bool invoked = false;
        timer.Invalidated += (_, _) =>
        {
            if (invoked || timer.IsFlipping == settling) return;
            invoked = true;
            if (action == "stop") timer.Stop();
            else if (action == "dispose") timer.Dispose();
            else timer.Start(TimeSpan.FromSeconds(30));
        };
        Step();
        Assert.True(invoked);
        Assert.Equal(0, completed);
        Assert.False(timer.IsFlipping);
        Assert.Equal(0, host.GetDiagnostics().ActiveAnimationCount);
        Assert.Equal(action == "replace", timer.Scheduled);
        surface.Paint(Assert.IsType<WindowKit.Rect>(window.Backend.PendingInvalidationRegion));
        var retained = surface.Bitmap.Bytes;
        if (action != "dispose") timer.Invalidate();
        panel.Invalidate();
        surface.PaintFull();
        Assert.True(surface.Bitmap.Bytes.AsSpan().SequenceEqual(retained));
        Step();
        Assert.Equal(0, completed);
        if (action == "replace") Assert.Equal("00:00:29", timer.DisplayText);
    }
}
