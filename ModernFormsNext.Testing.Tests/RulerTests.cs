using System.Drawing;
using ControlGallery.Panels;
using ModernFormsNext.Accessibility;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class RulerTests
{
    [Fact]
    public void SeededBinaryCoordinatesRoundTripAcrossFiniteExponents()
    {
        var random = new Random(837);
        using var ruler = new Ruler { Width = 240, Height = 160, Offset = 5 };
        ruler.SetRange(double.MinValue, double.MaxValue);
        for (int i = 0; i < 512; i++)
        {
            // Pick exact sixteenths, then change the binary unit. The integer difference
            // stays small even when subtracting the scaled operands would overflow.
            int exponent = i % 8 == 0 ? 1023 : i % 8 == 1 ? -1023 : random.Next(-1022, 1023);
            int start = i % 8 == 0 ? -30 : random.Next(-31, 32);
            int end = i % 8 == 0 ? 30 : random.Next(-31, 32);
            double unit = Math.ScaleB(1, exponent - 4);
            ruler.Zoom = Math.ScaleB(1, -exponent);
            ruler.Origin = start * unit;
            ruler.Orientation = random.Next(2) == 0 ? Orientation.Vertical : Orientation.Horizontal;
            ruler.Mirrored = random.Next(2) == 0;
            int extent = ruler.Orientation == Orientation.Vertical ? 160 : 240;
            double expected = (80 + end - start) / 16d;
            if (ruler.Mirrored) expected = extent - expected;
            Assert.Equal(expected, ruler.ValueToPosition(end * unit));
            Assert.Equal(end * unit, ruler.PositionToValue(expected));
        }
    }

    [Theory]
    [InlineData(Orientation.Horizontal)]
    [InlineData(Orientation.Vertical)]
    public void OversizedLabelsAreOmittedWithoutLosingTicks(Orientation orientation)
    {
        using var host = ModernFormsTestHost.Create();
        string label = new('W', 2048);
        int calls = 0;
        var ruler = new Ruler { Orientation = orientation, Mirrored = true, Marker = RulerMarker.None,
            MajorInterval = double.Epsilon, MinorInterval = double.Epsilon, UnitFormatter = _ => { calls++; return label; } };
        var window = host.Show(ruler, new TestViewport(72, 64, 2.25));
        calls = 0;
        using var oversized = window.CaptureRenderedSnapshot();
        Assert.InRange(calls, 1, 512);
        ruler.UnitFormatter = _ => "";
        using var unlabeled = window.CaptureRenderedSnapshot();
        Assert.Equal(unlabeled.CopyPixels(), oversized.CopyPixels());
        Assert.Contains(ruler.GetVisibleTicks(), tick => tick.IsMajor && tick.Position > 0 && tick.Position < 64);
        Assert.Contains(Enumerable.Range(0, 60), i => orientation == Orientation.Horizontal
            ? oversized.GetPixel(i, oversized.PixelHeight - 2) != oversized.GetPixel(0, 0)
            : oversized.GetPixel(oversized.PixelWidth - 2, i) != oversized.GetPixel(0, 0));
    }

    [Theory]
    [InlineData(false, false, 0.25, -12)]
    [InlineData(true, false, 2.75, -30)]
    [InlineData(false, true, 4.5, 10)]
    [InlineData(true, true, 0.125, -7)]
    public void DecimalOracleIncludesBorderPaddingAndDirection(bool vertical, bool mirrored, double zoom, double origin)
    {
        using var host = ModernFormsTestHost.Create();
        var ruler = new Ruler { Minimum = -100, Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal,
            Origin = origin, Offset = -3.75, Zoom = zoom, Mirrored = mirrored, Padding = new(7, 11, 13, 17) };
        ruler.Style.Border.Left.Width = 2;
        ruler.Style.Border.Top.Width = 3;
        ruler.Style.Border.Right.Width = 4;
        ruler.Style.Border.Bottom.Width = 5;
        host.Show(ruler, new TestViewport(300, 200, 1.25));
        decimal anchor = vertical ? mirrored ? 178 : 14 : mirrored ? 283 : 9;
        double previous = mirrored ? double.PositiveInfinity : double.NegativeInfinity;
        for (int i = -100; i <= 100; i++)
        {
            double expected = (double)(anchor + (mirrored ? -1 : 1) * ((i - (decimal)origin) * (decimal)zoom - 3.75m));
            double position = ruler.ValueToPosition(i);
            Assert.Equal(expected, position, 9);
            Assert.Equal(i, ruler.PositionToValue(expected), 9);
            Assert.True(mirrored ? position < previous : position > previous);
            previous = position;
        }
    }

    [Fact]
    public void HugeCanvasAndSubnormalIntervalsHaveBoundedFrameWork()
    {
        using var ruler = new Ruler { Width = 1200, Origin = 1e12, Minimum = double.MinValue, Maximum = double.MaxValue,
            MinorInterval = double.Epsilon, MajorInterval = 10 };
        var ticks = ruler.GetVisibleTicks().ToArray();
        Assert.Contains(ticks, t => t.IsMajor && t.Value == 1e12 + 40 && t.Position == 40);
        Assert.All(ticks, t => Assert.InRange(t.Position, 0, 1200));
        long before = GC.GetAllocatedBytesForCurrentThread();
        int count = 0;
        for (int frame = 0; frame < 100; frame++)
            foreach (var tick in ruler.GetVisibleTicks()) count++;
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.InRange(count, 12100, 102400);
        Assert.InRange(allocated, 0, 512000);
        foreach (double zoom in new[] { double.Epsilon, 1e-300, 1d, double.MaxValue })
        {
            ruler.Zoom = zoom;
            ruler.Offset = double.MaxValue;
            ruler.Origin = double.MinValue;
            Assert.True(double.IsFinite(ruler.ValueToPosition(double.MaxValue)));
            Assert.True(double.IsFinite(ruler.ValueToPosition(double.MinValue)));
            Assert.True(double.IsFinite(ruler.PositionToValue(double.MinValue)));
            Assert.InRange(ruler.GetVisibleTicks().Count(), 0, 1024);
        }
        ruler.Zoom = 2;
        ruler.Origin = 0;
        Assert.Equal(double.MinValue, ruler.PositionToValue(double.MinValue));
        ruler.Offset = 0;
        ruler.Origin = double.MinValue;
        ruler.Zoom = .25;
        Assert.Equal(double.MaxValue / 2, ruler.ValueToPosition(double.MaxValue));
        ruler.SetRange(-3, -3);
        Assert.Equal(-3, ruler.PositionToValue(90));
        Assert.True(ruler.AccessibilityObject.RangeValue!.Value.IsReadOnly);
        Assert.Throws<ArgumentOutOfRangeException>(() => ruler.SetRange(1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ruler.Zoom = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => ruler.MinorInterval = -1);
        foreach (double invalid in new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ruler.Value = invalid);
            Assert.Throws<ArgumentOutOfRangeException>(() => ruler.Origin = invalid);
            Assert.Throws<ArgumentOutOfRangeException>(() => ruler.Offset = invalid);
            Assert.Throws<ArgumentOutOfRangeException>(() => ruler.MajorInterval = invalid);
            Assert.Throws<ArgumentOutOfRangeException>(() => ruler.ValueToPosition(invalid));
            Assert.Throws<ArgumentOutOfRangeException>(() => ruler.PositionToValue(invalid));
        }
    }

    [Fact]
    public void PassiveRangeVetoAndReentrantMutationsAreAtomic()
    {
        using var host = ModernFormsTestHost.Create();
        var ruler = new Ruler { Minimum = -9, Maximum = 9, MinorInterval = 2, SnapToTicks = true };
        host.Show(ruler, 200, 40);
        var peer = ruler.AccessibilityObject;
        Assert.False(ruler.CanSelect);
        Assert.False(ruler.TabStop);
        Assert.True(peer.RangeValue!.Value.IsReadOnly);
        Assert.False(peer.PerformAction(AccessibleActions.SetValue, 5d));
        ruler.Editable = true;
        Assert.True(ruler.TabStop);
        Assert.False(peer.PerformAction(AccessibleActions.SetValue, double.NaN));
        Assert.True(peer.PerformAction(AccessibleActions.SetValue, -5d));
        Assert.Equal(-6, ruler.Value);
        Assert.True(peer.PerformAction(AccessibleActions.SetValue, 9d));
        Assert.Equal(9, ruler.Value);
        List<double> log = [];
        ruler.ValueChanging += (_, e) => {
            log.Add(e.NewValue);
            if (e.NewValue == 2) e.Cancel = true;
            if (e.NewValue == 4) ruler.Value = 1;
            if (e.NewValue == 6) ruler.Enabled = false;
            if (e.NewValue == 8) ruler.Dispose();
        };
        ruler.ValueChanged += (_, _) => log.Add(100 + ruler.Value);
        ruler.Maximum = 2;
        Assert.Equal(9, ruler.Maximum);
        ruler.Value = 4;
        Assert.Equal(1, ruler.Value);
        Assert.False(peer.PerformAction(AccessibleActions.SetValue, 6d));
        ruler.Enabled = true;
        Assert.False(peer.PerformAction(AccessibleActions.SetValue, 8d));
        Assert.Equal(new double[] { 2, 4, 1, 101, 6, 8 }, log);
    }

    [Fact]
    public void MirroredVerticalInputReleasesCaptureAndLeavesTheWheelAlone()
    {
        using var host = ModernFormsTestHost.Create();
        var ruler = new Ruler { Orientation = Orientation.Vertical, Mirrored = true, Zoom = 2,
            Minimum = -20, Origin = -20, Editable = true, SnapToTicks = true, MinorInterval = 2 };
        var window = host.Show(ruler, new TestViewport(80, 200, 2.25));
        var input = window.Input;
        input.PointerDown(new Point(40, 120));
        Assert.True(ruler.Selected);
        Assert.Equal(20, ruler.Value);
        input.Move(new Point(40, 80));
        Assert.Equal(40, ruler.Value);
        ruler.Enabled = false;
        Assert.False(ruler.Capture);
        input.PointerUp(new Point(40, 40));
        ruler.Enabled = true;
        input.Focus(ruler);
        input.PressKey(Keys.Up);
        Assert.Equal(42, ruler.Value);
        input.PressKey(Keys.PageDown);
        Assert.Equal(32, ruler.Value);
        input.Wheel(new Point(40, 80), new Point(0, 120));
        Assert.Equal(32, ruler.Value);
        input.PressKey(Keys.Home);
        Assert.Equal(-20, ruler.Value);
        input.PressKey(Keys.End);
        Assert.Equal(100, ruler.Value);
        ruler.Editable = false;
        Assert.False(ruler.Selected);
        Assert.False(ruler.TabStop);
    }

    [Theory]
    [InlineData(1d)]
    [InlineData(2.25d)]
    public void GalleryBindsGridAndMovingScaleAcrossPanResizeAndUnits(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new RulerPanel();
        var window = host.Show(panel, new TestViewport(520, 400, scale));
        var axes = panel.Controls.OfType<Ruler>().Where(r => r.Editable).ToArray();
        Assert.Equal(3, axes.Length);
        var input = window.Input;
        input.Click(new Point(196, 90));
        Assert.All(axes, axis => Assert.Equal(30, axis.Value));
        input.PressKey(Keys.Right);
        Assert.All(axes, axis => Assert.Equal(31, axis.Value));
        input.PointerDown(new Point(180, 200));
        input.Move(new Point(200, 212));
        input.PointerUp(new Point(200, 212));
        Assert.Equal(-5, axes[0].Origin, 1);
        Assert.Equal(-3, axes[1].Origin, 1);
        input.Click(new Point(156, 24));
        Assert.All(axes, axis => Assert.Equal("310 t", axis.AccessibilityObject.Value));
        window.Resize(460, 380);
        window.LayoutUntilStable();
        using var image = window.CaptureRenderedSnapshot();
        int Pixel(int n) => (int)Math.Round(n * scale);
        Assert.Equal(Theme.AccentColor, image.GetPixel(Pixel(76) + Pixel(144), Pixel(81)));
        Assert.Equal(Theme.AccentColor, image.GetPixel(Pixel(76) + Pixel(144), Pixel(153)));
        Assert.Equal(Theme.AccentColor, image.GetPixel(Pixel(10), Pixel(116) + Pixel(136)));
        Assert.Equal(Theme.AccentColor, image.GetPixel(Pixel(100), Pixel(116) + Pixel(136)));
        Assert.Equal(186, axes[2].ValueToPosition(31));
        input.PointerDown(new Point(260, 340));
        input.Move(new Point(244, 340));
        input.LoseCapture();
        input.Move(new Point(204, 340));
        Assert.All(axes, axis => Assert.Equal(35, axis.Value));
        Assert.Equal(186, axes[2].ValueToPosition(35));
        input.Click(new Point(265, 23));
        Assert.All(axes, axis => Assert.Equal(25, axis.Value));
        Assert.Equal(0, axes[0].Origin);
    }

    [Theory]
    [InlineData(1d)]
    [InlineData(2.25d)]
    public void MeasuredLabelsSuppressOverlapsAndRedrawDeterministically(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var ruler = new Ruler { MajorInterval = 5, MinorInterval = 1, Marker = RulerMarker.None, UnitFormatter = _ => "888" };
        var window = host.Show(ruler, new TestViewport(94, 56, scale));
        foreach (var theme in new[] { BuiltInThemes.Light, BuiltInThemes.Dark })
        {
            Assert.True(ThemeManager.Current.Apply(theme, new ThemeApplyOptions { TextScale = 1.5, Transition = new ThemeTransitionOptions { Enabled = false } }).Success);
            using var image = window.CaptureRenderedSnapshot();
            window.Invalidate();
            using var again = window.CaptureRenderedSnapshot();
            Assert.Equal(image.CopyPixels(), again.CopyPixels());
            using var font = new SKFont(ruler.CurrentStyle.GetFont(), ruler.LogicalToDeviceUnits(ruler.CurrentStyle.GetFontSize()));
            font.MeasureText("888", out SKRect ink);
            var columns = Enumerable.Range(0, image.PixelWidth).Where(x =>
                Enumerable.Range(0, (int)(45 * scale)).Any(y => image.GetPixel(x, y) != image.GetPixel(0, 0))).ToArray();
            Assert.NotEmpty(columns);
            Assert.True(ink.Width > 0);
            // Every label has identical ink. Dense overprinting would fill the gaps
            // between runs. Compare to a single isolated reading on the same canvas.
            ruler.UnitFormatter = value => value == 45 ? "888" : "";
            using var isolated = window.CaptureRenderedSnapshot();
            int isolatedInk = Enumerable.Range(0, image.PixelWidth).Count(x =>
                Enumerable.Range(0, (int)(45 * scale)).Any(y => isolated.GetPixel(x, y) != isolated.GetPixel(0, 0)));
            Assert.True(isolatedInk > 0);
            int capacity = (int)((image.PixelWidth + 3 * scale) / (ink.Width + 3 * scale));
            Assert.InRange(columns.Length, isolatedInk - 3, capacity * (isolatedInk + 3));
            ruler.UnitFormatter = _ => "888";
        }
    }
}
