using System.Drawing;
using ModernFormsNext.Renderers;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Tests;

public sealed class TrackBarTests
{
    [Theory]
    [InlineData(0, int.MaxValue, 1, Keys.Right)]
    [InlineData(int.MinValue, 0, -1, Keys.Left)]
    [InlineData(int.MinValue, int.MaxValue, 1, Keys.PageUp)]
    [InlineData(int.MinValue, int.MaxValue, -1, Keys.PageDown)]
    [InlineData(0, 10, 1, Keys.Right)]
    public void KeyAndWheelSaturateOnce(int minimum, int maximum, int direction, Keys key)
    {
        int end = direction > 0 ? maximum : minimum;
        using var bar = new TrackBar
        {
            Minimum = minimum, Maximum = maximum, SmallChange = 2, LargeChange = int.MaxValue
        };
        var events = new List<string>();
        bar.Scroll += (_, _) => events.Add($"scroll {bar.Value}");
        bar.ValueChanged += (_, _) => events.Add($"value {bar.Value}");

        foreach (bool wheel in new[] { false, true })
        {
            bar.Value = end - direction;
            events.Clear();
            for (int i = 0; i < 2; i++)
            {
                if (wheel)
                {
                    var args = new MouseEventArgs(MouseButtons.None, 0, 0, 0, new Point(0, direction));
                    bar.RaiseMouseWheel(args);
                    Assert.Equal(i == 0, args.Handled);
                }
                else
                {
                    var args = new KeyEventArgs(key);
                    bar.RaiseKeyDown(args);
                    Assert.True(args.Handled);
                }
                Assert.Equal(end, bar.Value);
            }
            Assert.Equal(new[] { $"scroll {end}", $"value {end}" }, events);
        }
    }

    [Theory]
    [InlineData(1, int.MaxValue - 1)]
    [InlineData(int.MaxValue, int.MaxValue - 1)]
    [InlineData(1000000000, 1852516352)]
    public void SnappedStepsReachAndLeaveMaximum(int frequency, int previous)
    {
        using var bar = new TrackBar
        {
            Minimum = int.MinValue, Maximum = int.MaxValue, Orientation = Orientation.Vertical,
            TickFrequency = frequency, SnapToTicks = true, Value = previous
        };
        Assert.Equal(previous, bar.Value);
        var changes = new List<int>();
        bar.ValueChanged += (_, _) => changes.Add(bar.Value);
        foreach (var key in new[] { Keys.Up, Keys.Up, Keys.Down, Keys.Home, Keys.Down })
            bar.RaiseKeyDown(new KeyEventArgs(key));
        Assert.Equal(new[] { int.MaxValue, previous, int.MinValue }, changes);
    }

    [Fact]
    public void ResnappingOnlyRaisesValueChanged()
    {
        using var bar = new TrackBar
        {
            Minimum = int.MinValue, Maximum = int.MaxValue, TickFrequency = 10, Value = 0
        };
        var changes = new List<int>();
        bar.Scroll += (_, _) => Assert.Fail("Configuration raised Scroll.");
        bar.ValueChanged += (_, _) => changes.Add(bar.Value);
        bar.SnapToTicks = true;
        bar.TickFrequency = 5;
        bar.TickFrequency = int.MaxValue;
        Assert.Equal(new[] { 2, -1 }, changes);
    }

    [Theory]
    [InlineData(int.MaxValue - 1, int.MaxValue, 1, 0, 10)]
    [InlineData(int.MinValue, int.MaxValue, 1, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10)]
    [InlineData(int.MinValue, int.MaxValue, int.MaxValue, 0, 5, 10)]
    [InlineData(int.MinValue, int.MaxValue, 1000000000, 0, 2, 5, 7, 9, 10)]
    [InlineData(0, 10, 5, 0, 5, 10)]
    [InlineData(0, 10, 3, 0, 3, 6, 9, 10)]
    [InlineData(0, 0, 1, 0)]
    public void TicksVisitEachPixelOnce(int minimum, int maximum, int frequency, params int[] offsets)
    {
        var renderer = new TrackBarRenderer();
        foreach (var orientation in new[] { Orientation.Horizontal, Orientation.Vertical })
        {
            using var bar = new TrackBar
            {
                Orientation = orientation, AutoSize = false, Size = new Size(38, 38),
                Maximum = maximum, Minimum = minimum, TickFrequency = frequency
            };
            var track = renderer.GetTrackBounds(bar);
            using var bitmap = new SKBitmap(38, 38);
            using var canvas = new SKCanvas(bitmap);
            var positions = renderer.GetTickPositions(bar, new PaintEventArgs(bitmap.Info, canvas, 1), track);
            bool reverse = orientation == Orientation.Vertical && maximum != minimum;
            // Stop at the first unexpected tick even if advancing past MaxValue wraps.
            Assert.Equal(offsets.Select(i => reverse ? 24 - i : 14 + i), positions.Take(offsets.Length + 1));
        }
    }

    [Theory]
    [InlineData(Orientation.Horizontal, 1)]
    [InlineData(Orientation.Vertical, 1)]
    [InlineData(Orientation.Horizontal, 100000)]
    [InlineData(Orientation.Vertical, 100000)]
    public void ClippedTrackSkipsOffscreenTicks(Orientation orientation, int frequency)
    {
        using var bar = new TrackBar
        {
            AutoSize = false, Orientation = orientation, Size = new Size(100028, 100028),
            Minimum = int.MinValue, Maximum = int.MaxValue, TickFrequency = frequency
        };
        var renderer = new TrackBarRenderer();
        using var bitmap = new SKBitmap(20, 20);
        using var canvas = new SKCanvas(bitmap);
        canvas.Translate(-50000, -50000);
        var paint = new PaintEventArgs(bitmap.Info, canvas, 1);
        var ticks = renderer.GetTickPositions(bar, paint, renderer.GetTrackBounds(bar)).Take(25).ToArray();
        Assert.InRange(ticks.Length, 8, 24);
        Assert.All(ticks, tick => Assert.InRange(tick, 49999, 50021));
        Assert.Equal(ticks.Length, ticks.Distinct().Count());
    }

    [Fact]
    public void SnappedWheelReportsDistinctValuesEvenOnTheSamePixel()
    {
        using var bar = new TrackBar
        {
            Minimum = int.MinValue, Maximum = int.MaxValue, TickFrequency = int.MaxValue,
            SnapToTicks = true, Value = int.MaxValue
        };
        var renderer = new TrackBarRenderer();
        var end = renderer.GetThumbBounds(bar);
        var events = new List<string>();
        bar.Scroll += (_, _) => events.Add($"scroll {bar.Value}");
        bar.ValueChanged += (_, _) => events.Add($"value {bar.Value}");
        bar.RaiseMouseWheel(new MouseEventArgs(MouseButtons.None, 0, 0, 0, new Point(0, -1)));
        Assert.Equal(end, renderer.GetThumbBounds(bar));
        bar.RaiseMouseWheel(new MouseEventArgs(MouseButtons.None, 0, 0, 0, new Point(0, 1)));
        bar.Value = int.MaxValue;
        Assert.Equal(new[]
        {
            "scroll 2147483646", "value 2147483646",
            "scroll 2147483647", "value 2147483647"
        }, events);
    }
}
