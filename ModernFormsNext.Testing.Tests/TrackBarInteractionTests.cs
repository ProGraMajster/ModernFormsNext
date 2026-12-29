using System.Drawing;
using ModernFormsNext.Renderers;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class TrackBarInteractionTests
{
    [Theory]
    [InlineData(Orientation.Horizontal)]
    [InlineData(Orientation.Vertical)]
    public void FullRangeDragMapsPixelsAndSnapsWithoutDuplicateEvents(Orientation orientation)
    {
        using var host = ModernFormsTestHost.Create();
        var bar = new TrackBar
        {
            AutoSize = false, Orientation = orientation, Minimum = int.MinValue, Maximum = int.MaxValue,
            Value = int.MinValue, TickStyle = TickStyle.None
        };
        using var window = host.Show(bar, 128, 128);
        var renderer = new TrackBarRenderer();
        bool horizontal = orientation == Orientation.Horizontal;
        Point At(int pixel) => horizontal ? new Point(14 + pixel, 64) : new Point(64, 114 - pixel);
        var values = new List<int>();
        bar.ValueChanged += (_, _) => values.Add(bar.Value);

        window.Input.PointerDown(At(0));
        Assert.Same(bar, window.FocusedControl);
        for (int i = 1; i <= 100; i++)
        {
            window.Input.Move(At(i));
            Assert.Equal((int)(int.MinValue + Math.Round(i * 4294967295d / 100)), bar.Value);
            var thumb = renderer.GetThumbBounds(bar);
            Assert.Equal(At(i), new Point(thumb.Left + thumb.Width / 2, thumb.Top + thumb.Height / 2));
            Assert.Equal(bar.Value, renderer.PositionToValue(bar, At(i)));
        }
        window.Input.PointerUp(At(100));
        Assert.Equal(100, values.Count);

        bar.TickFrequency = 1000000000;
        bar.SnapToTicks = true;
        values.Clear();
        window.Input.PointerDown(At(100));
        for (int i = 99; i >= 0; i--)
            window.Input.Move(At(i));
        window.Input.PointerUp(At(0));
        Assert.Equal(new[] { 1852516352, 852516352, -147483648, -1147483648, int.MinValue }, values);
    }

    [Theory]
    [InlineData(Orientation.Horizontal, 2)]
    [InlineData(Orientation.Horizontal, 3)]
    [InlineData(Orientation.Vertical, 2)]
    [InlineData(Orientation.Vertical, 3)]
    public void WideAndOrdinaryRangesPaintIdenticalTicksAndThumb(Orientation orientation, int frequency)
    {
        using var host = ModernFormsTestHost.Create();
        var bar = new TrackBar
        {
            AutoSize = false, Orientation = orientation, Maximum = 8, Value = 4,
            TickStyle = TickStyle.Both, TickFrequency = frequency
        };
        using var window = host.Show(bar, 128, 128);
        using var ordinary = window.CaptureRenderedSnapshot();

        // The span exceeds Int32.MaxValue but a step beyond zero still fits
        // in Int32, so a regression in the old iterator cannot hang paint.
        bar.Minimum = int.MinValue;
        bar.Maximum = 0;
        bar.Value = int.MinValue / 2;
        bar.TickFrequency = frequency << 28;
        using var wide = window.CaptureRenderedSnapshot();
        Assert.Equal(ordinary.CopyPixels(), wide.CopyPixels());

        bar.TickStyle = TickStyle.None;
        using var hidden = window.CaptureRenderedSnapshot();
        Assert.NotEqual(wide.CopyPixels(), hidden.CopyPixels());
    }
}
