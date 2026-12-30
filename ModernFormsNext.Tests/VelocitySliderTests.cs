using ModernFormsNext.Accessibility;
using Xunit;
using static ModernFormsNext.ControlSurfacePointerAction;

namespace ModernFormsNext.Tests;

public sealed class VelocitySliderTests
{
    [Theory]
    [InlineData(60)]
    [InlineData(144)]
    public void SignedIntervalsIncludeStalledUiAndReleaseTail(int hz)
    {
        var clock = new ManualAnimationClock();
        using var slider = new VelocitySlider(clock) { AnimateReturn = false };
        using var surface = new SkiaControlSurface(slider);
        surface.Resize(200, 40);
        slider.Select();
        double total = 0;
        var events = new List<string>();
        slider.Started += (_, _) => events.Add("start");
        slider.RateChanged += (_, _) => events.Add(Math.Sign(slider.Rate).ToString());
        slider.Repeat += (_, e) => total += e.Distance;
        slider.Ended += (_, _) => events.Add("end");
        surface.ProcessKeyDown(Keys.End);
        for (int i = 1; i <= hz; i++)
        {
            clock.Advance(TimeSpan.FromTicks(TimeSpan.TicksPerSecond * i / hz) - clock.CurrentTime);
            if (i <= hz / 4 || i > hz * 3 / 4) slider.Tick();
        }
        Assert.Equal(1, total, 9);
        clock.Advance(TimeSpan.FromMilliseconds(250));
        surface.ProcessKeyDown(Keys.Home);
        surface.ProcessKeyUp(Keys.End);
        Assert.Equal(-1, slider.Rate);
        clock.Advance(TimeSpan.FromMilliseconds(500));
        surface.ProcessKeyUp(Keys.Home);
        Assert.Equal(.75, total, 9);
        Assert.Equal(new[] { "start", "1", "-1", "0", "end" }, events);
        clock.Advance(TimeSpan.FromDays(1));
        slider.Tick();
        Assert.Equal(.75, total, 9);
    }

    [Fact]
    public void DeadZoneCurveQuantizationAndExtrema()
    {
        using var slider = new VelocitySlider { DeadZone = .25, ResponseExponent = 2 };
        Assert.Equal(0, slider.Map(-.25));
        Assert.Equal(.25, slider.Map(.625));
        Assert.Equal(-.25, slider.Map(-.625));
        slider.Step = .2;
        Assert.Equal(.2, slider.Map(.625));
        Assert.Equal(1, slider.Map(1));
        Assert.Equal(-1, slider.Map(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => slider.DeadZone = 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => slider.ResponseExponent = double.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => slider.KeyboardStep = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => slider.Step = -1);
    }

    [Theory]
    [InlineData("reset")]
    [InlineData("disable")]
    [InlineData("detach")]
    [InlineData("dispose")]
    [InlineData("throw")]
    [InlineData("focus")]
    public void CancelInsideRepeatStopsRemainingSubscribersAndRecycledHost(string mode)
    {
        var clock = new ManualAnimationClock();
        using var root = new Panel();
        using var slider = root.Controls.Add(new VelocitySlider(clock) { Bounds = new(0, 0, 200, 40) });
        var button = root.Controls.Add(new Button { Top = 60 });
        using var surface = new SkiaControlSurface(root);
        surface.Resize(240, 120);
        int zeros = 0, ends = 0, calls = 0;
        slider.RateChanged += (_, _) => { if (slider.Rate == 0) zeros++; };
        slider.Ended += (_, _) => ends++;
        slider.Repeat += (_, _) =>
        {
            calls++;
            switch (mode)
            {
                case "reset": slider.Reset(); break;
                case "disable": root.Enabled = false; break;
                case "detach": root.Controls.Remove(slider); root.Controls.Add(slider); break;
                case "dispose": slider.Dispose(); break;
                case "throw": throw new InvalidOperationException("observer");
                case "focus": button.Select(); break;
            }
        };
        slider.Repeat += (_, _) => throw new Exception("late subscriber");
        surface.ProcessPointer(7, Down, 198, 18);
        Assert.Equal(1, slider.Rate);
        clock.Advance(TimeSpan.FromSeconds(1));
        if (mode == "throw") Assert.Throws<InvalidOperationException>(slider.Tick);
        else slider.Tick();
        slider.Tick();
        surface.ProcessPointer(7, Up, 198, 18);
        Assert.Equal((1, 1, 1), (calls, zeros, ends));
        Assert.Equal(0, slider.Rate);
        Assert.False(root.Capture);
    }

    [Fact]
    public void SameTargetIgnoresSecondFingerAndRetiresOwner()
    {
        using var slider = new VelocitySlider(new ManualAnimationClock()) { AnimateReturn = false };
        using var surface = new SkiaControlSurface(slider);
        surface.Resize(200, 40);
        surface.ProcessPointer(3, Down, 198, 20);
        surface.ProcessPointer(5, Down, 2, 20);
        surface.ProcessPointer(5, Move, 0, 20);
        Assert.Equal(1, slider.Rate);
        surface.ProcessPointer(3, Up, 198, 20);
        Assert.Equal(0, slider.Rate);
        Assert.False(slider.Capture);
        surface.ProcessPointer(5, Up, 0, 20);
        Assert.Equal(0, surface.ActivePointerCount);
    }

    [Fact]
    public void DominantDragWinsOrYieldsToScroll()
    {
        using var panel = new Panel { AutoScroll = true };
        var slider = panel.Controls.Add(new VelocitySlider(new ManualAnimationClock()) { Bounds = new(0, 0, 200, 40) });
        panel.Controls.Add(new Button { Top = 500 });
        using var surface = new SkiaControlSurface(panel);
        surface.Resize(240, 120);
        surface.ProcessPointer(Down, 150, 20);
        Assert.Equal(0, slider.Rate);
        surface.ProcessPointer(Move, 198, 20);
        Assert.Equal(1, slider.Rate);
        surface.ProcessPointer(Cancel, 0, 0);
        Assert.Equal(0, slider.Rate);
        surface.ProcessPointer(Down, 150, 20);
        surface.ProcessPointer(Move, 150, -40);
        surface.ProcessPointer(Move, 150, -80);
        Assert.True(panel.VerticalScrollProperties.Value > 0);
        Assert.Equal(0, slider.Rate);
        surface.ProcessPointer(Cancel, 0, 0);
    }

    [Fact]
    public void AdaptersRejectInvalidTargetsAndSpeeds()
    {
        using var panel = new Panel();
        Assert.Throws<ArgumentNullException>(() => VelocityAdapters.Scroll(null!, 1));
        Assert.Throws<ArgumentNullException>(() => VelocityAdapters.SeekPreview(null!, 1));
        Assert.Throws<ArgumentOutOfRangeException>("unitsPerSecond",
            () => VelocityAdapters.Scroll(panel.VerticalScrollProperties, double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>("secondsPerSecond",
            () => VelocityAdapters.SeekPreview(_ => { }, 0));
    }

    [Fact]
    public void AccessibleNudgeIsFiniteAndRangeCannotLatch()
    {
        using var slider = new VelocitySlider(new ManualAnimationClock()) { KeyboardStep = .25 };
        using var surface = new SkiaControlSurface(slider);
        var peer = slider.AccessibilityObject;
        Assert.True(peer.RangeValue!.Value.IsReadOnly);
        Assert.False(peer.PerformAction(AccessibleActions.SetValue, 1));
        TimeSpan moved = default;
        slider.Repeat += VelocityAdapters.SeekPreview(delta => moved += delta, 20);
        Assert.True(peer.PerformAction(AccessibleActions.Decrement));
        Assert.Equal(TimeSpan.FromMilliseconds(-500), moved);
        Assert.Equal(0, slider.Rate);
        Assert.True(peer.PerformAction(AccessibleActions.Increment));
        Assert.Equal(TimeSpan.Zero, moved);
    }

    [Fact]
    public void ReentrantEndStartsIndependentRequestAndCanceledKeyRetiresIt()
    {
        var clock = new ManualAnimationClock();
        using var slider = new VelocitySlider(clock);
        using var surface = new SkiaControlSurface(slider);
        surface.Resize(200, 40);
        slider.Select();
        var trace = new List<double>();
        int ends = 0;
        slider.RateChanged += (_, _) => trace.Add(slider.Rate);
        slider.Ended += (_, _) => { if (++ends == 1) surface.ProcessKeyDown(Keys.Home); };
        surface.ProcessKeyDown(Keys.End);
        surface.ProcessKeyUp(Keys.End);
        Assert.Equal(-1, slider.Rate);
        Assert.Equal(-1, slider.ThumbPosition);
        surface.TryProcessKeyUp(new KeyEventArgs(Keys.Home), isCanceled: true);
        Assert.Equal(new[] { 1d, 0d, -1d, 0d }, trace);
        Assert.Equal(2, ends);
        Assert.Equal(0, slider.ThumbPosition);
    }

    [Fact]
    public void BlockedHandlerTimeIsCreditedOnceAndDeadZoneDoesNotDuplicateZero()
    {
        var clock = new ManualAnimationClock();
        using var slider = new VelocitySlider(clock) { AnimateReturn = false };
        using var surface = new SkiaControlSurface(slider);
        surface.Resize(200, 40);
        var intervals = new List<double>();
        var changes = new List<double>();
        slider.RateChanged += (_, _) => changes.Add(slider.Rate);
        slider.Repeat += (_, e) =>
        {
            intervals.Add(e.Distance);
            if (intervals.Count == 1) clock.Advance(TimeSpan.FromMilliseconds(400));
        };
        surface.ProcessPointer(Down, 198, 20);
        clock.Advance(TimeSpan.FromMilliseconds(100));
        slider.Tick();
        surface.ProcessPointer(Move, 100, 20);
        surface.ProcessPointer(Up, 100, 20);
        Assert.Equal(new[] { .1, .4 }, intervals);
        Assert.Equal(new[] { 1d, 0d }, changes);
    }

    [Theory]
    [InlineData("start")]
    [InlineData("rate")]
    [InlineData("zero")]
    [InlineData("end")]
    public void ThrowingObserversCannotStrandCaptureOrRate(string phase)
    {
        var clock = new ManualAnimationClock();
        using var slider = new VelocitySlider(clock) { AnimateReturn = false };
        using var surface = new SkiaControlSurface(slider);
        surface.Resize(200, 40);
        int ends = 0, zeros = 0;
        void Check(string stage) { if (phase == stage) throw new InvalidOperationException(stage); }
        slider.Started += (_, _) => Check("start");
        slider.RateChanged += (_, _) =>
        {
            if (slider.Rate == 0) zeros++;
            Check(slider.Rate == 0 ? "zero" : "rate");
        };
        slider.Ended += (_, _) => { ends++; Check("end"); };
        var error = Assert.Throws<InvalidOperationException>(() =>
        {
            surface.ProcessPointer(Down, 198, 20);
            surface.ProcessPointer(Up, 198, 20);
        });
        Assert.Equal(phase, error.Message);
        Assert.Equal((1, 1), (zeros, ends));
        Assert.False(slider.Capture);
        Assert.Equal(0, slider.Rate);
    }


    [Fact]
    public void NestedOwnerReversalAndReleaseSettleTheOriginalIntervalBeforeTheNewOne()
    {
        var clock = new ManualAnimationClock();
        using var slider = new VelocitySlider(clock) { AnimateReturn = false };
        using var surface = new SkiaControlSurface(slider);
        surface.Resize(200, 40);
        List<double> intervals = [];
        var states = new List<double>();
        slider.RateChanged += (_, _) => states.Add(slider.Rate);
        slider.Repeat += (_, e) =>
        {
            intervals.Add(e.Distance);
            if (intervals.Count != 1) return;
            clock.Advance(TimeSpan.FromMilliseconds(400));
            surface.ProcessPointer(3, Move, 2, 20);
            clock.Advance(TimeSpan.FromMilliseconds(200));
            surface.ProcessPointer(3, Up, 2, 20);
        };
        surface.ProcessPointer(3, Down, 198, 20);
        clock.Advance(TimeSpan.FromMilliseconds(100));
        slider.Tick();
        Assert.Equal(new[] { .1, .4, -.2 }, intervals);
        Assert.Equal(.3, intervals.Sum(), 9);
        Assert.Equal(new[] { 1d, -1d, 0d }, states);
        Assert.False(slider.Capture);
        Assert.Equal(0, slider.Rate);
    }

    [Fact]
    public void OldEndSubscribersCannotObserveAReplacementAsTheOldTerminalState()
    {
        using var slider = new VelocitySlider(new ManualAnimationClock()) { AnimateReturn = false };
        using var surface = new SkiaControlSurface(slider);
        surface.Resize(200, 40);
        slider.Select();
        int ends = 0;
        List<double> observed = [];
        slider.Ended += (_, _) => { if (++ends == 1) surface.ProcessKeyDown(Keys.Home); };
        slider.Ended += (_, _) => observed.Add(slider.Rate);
        surface.ProcessKeyDown(Keys.End);
        surface.ProcessKeyUp(Keys.End);
        Assert.Equal(-1, slider.Rate);
        surface.ProcessKeyUp(Keys.Home);
        Assert.Equal(2, ends);
        Assert.Equal(new[] { 0d }, observed);
    }

    [Fact]
    public void TerminalZeroCannotStartAReplacementBeforeEnd()
    {
        using var slider = new VelocitySlider(new ManualAnimationClock()) { AnimateReturn = false };
        using var surface = new SkiaControlSurface(slider);
        surface.Resize(200, 40);
        slider.Select();
        List<double> rates = [];
        int starts = 0, ends = 0;
        slider.Started += (_, _) => starts++;
        slider.RateChanged += (_, _) => { if (slider.Rate == 0) surface.ProcessKeyDown(Keys.Home); };
        slider.RateChanged += (_, _) => rates.Add(slider.Rate);
        slider.Ended += (_, _) => ends++;
        surface.ProcessKeyDown(Keys.End);
        surface.ProcessKeyUp(Keys.End);
        Assert.Equal(new[] { 1d, 0d }, rates);
        Assert.Equal((1, 1), (starts, ends));
        Assert.Equal(0, slider.Rate);
    }

    [Fact]
    public void CleanupFailuresRetainOriginalRepeatErrorFirst()
    {
        var clock = new ManualAnimationClock();
        using var slider = new VelocitySlider(clock);
        using var surface = new SkiaControlSurface(slider);
        surface.Resize(200, 40);
        slider.Repeat += (_, _) => throw new InvalidOperationException("repeat");
        slider.RateChanged += (_, _) => { if (slider.Rate == 0) throw new InvalidOperationException("zero"); };
        slider.Ended += (_, _) => throw new InvalidOperationException("end");
        surface.ProcessPointer(Down, 198, 20);
        clock.Advance(TimeSpan.FromMilliseconds(30));
        var failure = Assert.Throws<AggregateException>(slider.Tick);
        Assert.Equal(new[] { "repeat", "zero", "end" }, failure.Flatten().InnerExceptions.Select(e => e.Message));
        Assert.Equal(0, slider.Rate);
        Assert.False(slider.Capture);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RetiredSurfaceCannotDriveBorrowedSubtree(bool pointer)
    {
        var clock = new ManualAnimationClock();
        using var root = new Panel();
        var group = root.Controls.Add(new Panel { Bounds = new(0, 0, 200, 40) });
        var slider = group.Controls.Add(new VelocitySlider(clock) { Bounds = new(0, 0, 200, 40) });
        int repeats = 0, ends = 0;
        slider.Repeat += (_, _) => repeats++;
        slider.Ended += (_, _) => ends++;
        using (var surface = new SkiaControlSurface(root))
        {
            surface.Resize(240, 80);
            slider.Select();
            if (pointer) surface.ProcessPointer(Down, 198, 20);
            else surface.ProcessKeyDown(Keys.End);
            Assert.Equal(1, slider.Rate);
        }
        Assert.False(slider.Focused);
        Assert.False(slider.Capture);
        Assert.Equal(0, slider.Rate);
        Assert.False(slider.AccessibilityObject.PerformAction(AccessibleActions.Increment));
        clock.Advance(TimeSpan.FromSeconds(1));
        slider.Tick();
        Assert.Equal((0, 1), (repeats, ends));
        using var replacement = new SkiaControlSurface(root);
        replacement.Resize(240, 80);
        Assert.True(slider.AccessibilityObject.PerformAction(AccessibleActions.Increment));
        Assert.Equal((1, 2), (repeats, ends));
    }
}
