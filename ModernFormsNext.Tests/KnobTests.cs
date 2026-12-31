using ModernFormsNext.DataBinding;
using System.Drawing;
using ModernFormsNext.Accessibility;
using Xunit;
using static ModernFormsNext.ControlSurfacePointerAction;

namespace ModernFormsNext.Tests;

public sealed class KnobTests
{
    [Fact]
    public void SameValueAndReentrantProgrammaticReplacementDoNotCommit()
    {
        using var root = new Root { Size = new(240, 220) };
        var knob = root.Controls.Add(new Knob { Size = new(200, 200), SweepAngle = 360, Maximum = 360 });
        var changes = new List<decimal>();
        int commits = 0;
        knob.ValueCommitted += (_, _) => commits++;
        knob.ValueChanged += (_, _) =>
        {
            changes.Add(knob.Value);
            if (knob.Value == 90) knob.Value = 41;
        };
        root.RaiseMouseDown(Mouse(180, 100));
        root.RaiseMouseMove(Mouse(100, 180));
        root.RaiseMouseMove(Mouse(20, 100));
        root.RaiseMouseUp(Mouse(20, 100));
        knob.Value = 41;
        Assert.Equal([90m, 41m], changes);
        Assert.Equal(0, commits);
        Assert.False(knob.Capture);
    }

    [Fact]
    public void SiblingTouchDoesNotCommitOrStealTheOldRotation()
    {
        using var root = new Panel();
        var first = root.Controls.Add(new Knob { Size = new(160, 160), Maximum = 360, SweepAngle = 360 });
        var second = root.Controls.Add(new Knob { Bounds = new(160, 0, 160, 160), Maximum = 360, SweepAngle = 360 });
        using var surface = new SkiaControlSurface(root);
        surface.Resize(320, 160);
        int firstCommits = 0, secondCommits = 0;
        first.ValueCommitted += (_, _) => firstCommits++;
        second.ValueCommitted += (_, _) => secondCommits++;
        surface.ProcessPointer(1, Down, 140, 80);
        surface.ProcessPointer(1, Move, 80, 140);
        surface.ProcessPointer(2, Down, 300, 80);
        surface.ProcessPointer(1, Move, 20, 80);
        surface.ProcessPointer(1, Up, 20, 80);
        surface.ProcessPointer(2, Move, 240, 140);
        surface.ProcessPointer(2, Up, 240, 140);
        Assert.Equal((90m, 0), (first.Value, firstCommits));
        Assert.Equal((90m, 1), (second.Value, secondCommits));
        Assert.False(root.Capture);
    }

    [Fact]
    public void FullSpanAndOneUnitRangesHaveFiniteMeaningfulMidpoints()
    {
        var full = new KnobRange(decimal.MinValue, decimal.MaxValue);
        Assert.Equal(0, full.At(.5, 0));
        Assert.Equal(decimal.MaxValue, full.Change(decimal.MaxValue, 1, 0));
        Assert.Equal(decimal.MinValue, full.Change(decimal.MinValue, -1, 0));
        var tiny = new KnobRange(-1e-28m, 1e-28m);
        Assert.Equal(0, tiny.At(.5, 0));
        Assert.Equal(1e-28m, tiny.At(.75, 1e-28m));
        var narrow = new KnobRange(decimal.MaxValue - 1, decimal.MaxValue);
        Assert.Equal(decimal.MaxValue - 1, narrow.At(.25, 0));
        Assert.Equal(decimal.MaxValue, narrow.At(.75, 0));
    }

    [Fact]
    public void DecimalExtremaNarrowStepsAndPartialEndUseExactStops()
    {
        using var knob = new Knob { Minimum = decimal.MinValue, Maximum = decimal.MaxValue, Value = 0 };
        Assert.Equal(.5, knob.Position);
        knob.ShowTicks = true;
        knob.TickFrequency = 1e-28m;
        Assert.Equal(128, knob.TickPositions.Length);
        knob.Minimum = decimal.MaxValue - 4;
        knob.Value = decimal.MaxValue - 3;
        Assert.Equal(.25, knob.Position);
        knob.SmallChange = 2;
        knob.SnapToSteps = true;
        Assert.Equal(decimal.MaxValue - 2, knob.Value);
        knob.Minimum = -1;
        knob.Maximum = 1;
        knob.SmallChange = .6m;
        for (int i = -110; i <= 110; i++)
        {
            decimal requested = i / 100m;
            knob.Value = requested;
            decimal[] stops = [-1, -.4m, .2m, .8m, 1];
            Assert.Equal(stops.OrderBy(x => Math.Abs(x - requested)).ThenByDescending(x => x).First(), knob.Value);
        }
        knob.Maximum = -1;
        Assert.Equal(-1, knob.Value);
        Assert.Equal(0, knob.Position);
        Assert.True(knob.AccessibilityObject.RangeValue!.Value.IsReadOnly);
        knob.StartAngle = -420;
        Assert.Equal(300, knob.StartAngle);
        foreach (double invalid in new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity })
            Assert.Throws<ArgumentOutOfRangeException>(() => knob.StartAngle = invalid);
        foreach (double invalid in new[] { double.NaN, -1, 0, 361 })
            Assert.Throws<ArgumentOutOfRangeException>(() => knob.SweepAngle = invalid);
        Assert.Throws<ArgumentOutOfRangeException>(() => knob.SmallChange = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => knob.LargeChange = -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => knob.TickFrequency = 0);
    }

    [Theory]
    [InlineData(KnobStyle.Arc, true)]
    [InlineData(KnobStyle.Dial, true)]
    [InlineData(KnobStyle.Arc, false)]
    [InlineData(KnobStyle.Dial, false)]
    public void CapturedMouseCrossesZeroAndRebaselinesAfterCenter(KnobStyle style, bool clockwise)
    {
        using var root = new Root { Size = new(300, 220) };
        var knob = root.Controls.Add(new Knob { Size = new(300, 200), KnobStyle = style, Maximum = 120,
            Value = 59, StartAngle = 300, SweepAngle = 120, Clockwise = clockwise });
        var calls = new List<string>();
        knob.ValueChanged += (_, _) => calls.Add("change");
        knob.ValueCommitted += (_, _) => calls.Add("commit");
        Assert.False(knob.HitTestClient(new(40, 100)));
        Assert.True(knob.HitTestClient(new(50, 100)));
        root.RaiseMouseDown(Mouse(207, 99));
        Assert.True(knob.Capture);
        Assert.Equal(59, knob.Value);
        root.RaiseMouseMove(Mouse(207, 101));
        Assert.InRange(Math.Abs(knob.Value - (clockwise ? 61 : 57)), 0, .02m);
        decimal before = knob.Value;
        root.RaiseMouseMove(Mouse(151, 102));
        root.RaiseMouseMove(Mouse(0, 100));
        Assert.Equal(before, knob.Value);
        root.RaiseMouseUp(Mouse(0, 100));
        Assert.False(knob.Capture);
        Assert.Equal(["change", "commit"], calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TouchGapAtEitherEndClampsThenReversesAndCancelNeverCommits(bool upper)
    {
        using var root = new Panel { AutoScroll = true };
        var knob = root.Controls.Add(new Knob { Size = new(200, 200), Maximum = 120, StartAngle = 300,
            SweepAngle = 120, Value = upper ? 120 : 0 });
        using var surface = new SkiaControlSurface(root);
        surface.Resize(220, 220);
        int commits = 0;
        knob.ValueCommitted += (_, _) => commits++;
        surface.ProcessPointer(8, Down, 140, upper ? 169 : 31);
        Assert.True(knob.Capture);
        surface.ProcessPointer(8, Move, 100, upper ? 180 : 20);
        Assert.Equal(upper ? 120 : 0, knob.Value);
        surface.ProcessPointer(8, Move, 140, upper ? 169 : 31);
        Assert.InRange(Math.Abs(knob.Value - (upper ? 90 : 30)), 0, .2m);
        surface.ProcessPointer(8, Cancel, 100, 100);
        surface.ProcessPointer(8, Up, 100, 100);
        Assert.False(knob.Capture);
        Assert.Equal(0, commits);
    }

    [Theory]
    [InlineData("hide")]
    [InlineData("detach")]
    [InlineData("dispose")]
    [InlineData("disable")]
    [InlineData("resize")]
    [InlineData("replace")]
    [InlineData("throw")]
    [InlineData("second")]
    public void TouchInterruptionCannotResumeOldGesture(string interruption)
    {
        using var root = new Panel();
        using var knob = root.Controls.Add(new Knob { Size = new(200, 200), Maximum = 360, SweepAngle = 360 });
        using var surface = new SkiaControlSurface(root);
        surface.Resize(300, 300);
        int commits = 0;
        knob.ValueCommitted += (_, _) => commits++;
        knob.ValueChanged += Changed;
        void Changed(object? sender, EventArgs e)
        {
            knob.ValueChanged -= Changed;
            switch (interruption)
            {
                case "hide": knob.Visible = false; knob.Visible = true; break;
                case "detach": root.Controls.Remove(knob); root.Controls.Add(knob); break;
                case "dispose": knob.Dispose(); break;
                case "disable": knob.Enabled = false; knob.Enabled = true; break;
                case "resize": knob.Width++; break;
                case "replace": surface.ProcessPointer(4, Down, 180, 100); break;
                case "throw": throw new InvalidOperationException("Rejected edit");
                case "second": surface.ProcessPointer(5, Down, 180, 100); break;
            }
        }
        surface.ProcessPointer(4, Down, 180, 100);
        if (interruption == "throw")
            Assert.Throws<InvalidOperationException>(() => surface.ProcessPointer(4, Move, 100, 180));
        else surface.ProcessPointer(4, Move, 100, 180);
        Assert.Equal(90, knob.Value);
        if (interruption == "replace")
        {
            Assert.True(knob.Capture);
            surface.ProcessPointer(4, Move, 100, 180);
            Assert.Equal(180, knob.Value);
        }
        surface.ProcessPointer(4, Up, 100, 180);
        surface.ProcessPointer(5, Up, 100, 180);
        Assert.Equal(interruption == "replace" ? 1 : 0, commits);
        Assert.False(knob.Capture);
    }

    [Fact]
    public void KeyboardWheelBindingAndAccessibilityShareAnEditContract()
    {
        using var root = new Root { BindingContext = new BindingContext() };
        var knob = root.Controls.Add(new Knob { Maximum = 10, SmallChange = 3, SnapToSteps = true });
        var source = new Source { Amount = 6 };
        knob.DataBindings.Add(nameof(Knob.Value), source, nameof(Source.Amount), true, DataSourceUpdateMode.OnPropertyChanged);
        Assert.Equal(6, knob.Value);
        int commits = 0;
        knob.ValueCommitted += (_, _) => commits++;
        knob.RaiseKeyDown(new(Keys.End));
        Assert.Equal(10, source.Amount);
        knob.RaiseKeyDown(new(Keys.Subtract));
        Assert.Equal(9, knob.Value);
        knob.RightToLeft = RightToLeft.Yes;
        knob.RaiseKeyDown(new(Keys.Right));
        Assert.Equal(6, knob.Value);
        knob.RaiseMouseWheel(new(MouseButtons.None, 0, 50, 50, new(0, 120)));
        Assert.Equal(9, knob.Value);
        knob.RaiseKeyDown(new(Keys.Home));
        knob.RaiseKeyDown(new(Keys.PageUp));
        knob.RaiseKeyDown(new(Keys.PageDown));
        Assert.Equal(0, knob.Value);
        Assert.Equal(7, commits);
        knob.ReadOnly = true;
        var accessible = knob.AccessibilityObject;
        Assert.True(accessible.RangeValue!.Value.IsReadOnly);
        Assert.False(accessible.PerformAction(AccessibleActions.Increment));
        Assert.False(accessible.PerformAction(AccessibleActions.SetValue, 3d));
        knob.Value = 3;
        knob.RaiseKeyDown(new(Keys.Add));
        Assert.Equal(3, knob.Value);
        Assert.Equal(7, commits);
        knob.ReadOnly = false;
        knob.SnapToSteps = false;
        knob.Minimum = decimal.MinValue;
        knob.Maximum = decimal.MaxValue;
        Assert.True(accessible.PerformAction(AccessibleActions.SetValue, (double)decimal.MaxValue));
        Assert.Equal(decimal.MaxValue, knob.Value);
        Assert.True(accessible.PerformAction(AccessibleActions.SetValue, (double)decimal.MinValue));
        Assert.Equal(decimal.MinValue, knob.Value);
        Assert.False(accessible.PerformAction(AccessibleActions.SetValue, double.NaN));
        Assert.False(accessible.PerformAction(AccessibleActions.SetValue, Math.BitIncrement((double)decimal.MaxValue)));
    }

    [Fact]
    public void UnrelatedButtonReleaseDoesNotEndLeftDrag()
    {
        using var root = new Root { Size = new(160, 160) };
        var knob = root.Controls.Add(new Knob { Size = root.Size, Maximum = 360, SweepAngle = 360 });
        int commits = 0;
        knob.ValueCommitted += (_, _) => commits++;
        root.RaiseMouseDown(Mouse(140, 80));
        root.RaiseMouseUp(new MouseEventArgs(MouseButtons.Right, 1, 140, 80, Point.Empty));
        Assert.True(knob.Capture);
        root.RaiseMouseMove(Mouse(80, 140));
        root.RaiseMouseUp(Mouse(80, 140));
        Assert.Equal((90m, 1, false), (knob.Value, commits, knob.Capture));
    }

    [Theory]
    [InlineData("down")]
    [InlineData("up")]
    [InlineData("visual")]
    public void ReentrantPressOwnsTheNextRotation(string trigger)
    {
        using var root = new Panel();
        var knob = root.Controls.Add(new Knob { Size = new(160, 160), Maximum = 360, SweepAngle = 360 });
        using var surface = new SkiaControlSurface(root);
        surface.Resize(320, 200);
        var commits = new List<decimal>();
        knob.ValueCommitted += (_, _) => commits.Add(knob.Value);
        bool replaced = false;
        void Replace()
        {
            if (replaced) return;
            replaced = true;
            surface.ProcessPointer(7, Down, 80, 140);
        }
        if (trigger == "down") knob.MouseDown += (_, _) => Replace();
        if (trigger == "up") knob.MouseUp += (_, _) => Replace();
        surface.ProcessPointer(7, Down, 140, 80);
        if (trigger != "down")
        {
            surface.ProcessPointer(7, Move, 80, 140);
            if (trigger == "up") surface.ProcessPointer(7, Up, 80, 140);
            else
            {
                knob.Invalidated += (_, _) => Replace();
                knob.ShowTicks = true;
            }
        }
        Assert.True(replaced);
        Assert.True(knob.Capture);
        surface.ProcessPointer(7, Move, 20, 80);
        surface.ProcessPointer(7, Up, 20, 80);
        Assert.Equal(trigger == "down" ? 90m : 180m, Assert.Single(commits));
        Assert.False(knob.Capture);
    }

    private sealed class Source { public decimal Amount { get; set; } }
    private static MouseEventArgs Mouse(int x, int y) => new(MouseButtons.Left, 1, x, y, Point.Empty);
    private sealed class Root : Control { public override bool Visible { get => true; set { } } }
}
