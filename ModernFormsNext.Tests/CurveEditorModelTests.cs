using Xunit;

namespace ModernFormsNext.Tests;

public sealed class CurveEditorModelTests
{
    [Fact]
    public void SnapshotsSortOwnAndConstrainEachPoint()
    {
        CurvePoint[] source = [new(2, 1, 1), new(1, 0, 0)];
        var original = new CurveModel(source);
        source[0] = default;
        var split = original.Add(new(3, .5, .2));
        Assert.Equal(new long[] { 1, 3, 2 }, split.Points.Select(p => p.Id));
        Assert.Equal(2, original.Points.Count);
        Assert.Equal(new CurvePoint(3, Math.BitDecrement(1), 0), split.Move(3, 4, -1).Points[1]);
        Assert.Equal(new CurvePoint(1, 0, 1), split.Move(1, .25, 5).Points[0]);
        Assert.Same(split, split.Remove(1));
        Assert.Equal(original.Points, split.Remove(3).Points);
        var unlocked = new CurveModel(split.Points, lockEndpoints: false);
        Assert.Equal(.25, unlocked.Move(1, .25, 1).Points[0].X);
        Assert.Equal(.2, unlocked.Remove(1).Evaluate(-1));
        Assert.Throws<ArgumentException>(() => split.Add(new(4, .5, 0)));
        Assert.Throws<ArgumentException>(() => split.Add(new(3, .25, 0)));
        Assert.Throws<ArgumentException>(() => split.Move(3, double.NaN, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => split.Evaluate(double.PositiveInfinity));
        Assert.Throws<ArgumentException>(() => new CurveModel(split.Points, minX: double.NegativeInfinity));
        Assert.Throws<ArgumentException>(() => new CurveModel(split.Points, maxY: 0));
        Assert.Throws<ArgumentException>(() => new CurveModel(split.Points, interpolation: (CurveInterpolation)77));
    }

    [Theory]
    [InlineData(CurveInterpolation.Linear, .25)]
    [InlineData(CurveInterpolation.Smooth, .15625)]
    public void InterpolationMatchesQuarterSegmentAndNeverOvershoots(CurveInterpolation mode, double quarter)
    {
        var model = new CurveModel([new(1, -2, 0), new(2, 2, 1), new(3, 10, 0)], -2, 10, interpolation: mode);
        Assert.Equal(quarter, model.Evaluate(-1));
        Assert.Equal(1 - quarter, model.Evaluate(4));
        Assert.Equal(1, model.Evaluate(2));
        for (int i = 0; i <= 1200; i++) Assert.InRange(model.Evaluate(-2 + i / 100d), 0, 1);
    }

    [Fact]
    public void OppositeExtremesAndSubnormalGapsRemainFinite()
    {
        const double m = double.MaxValue;
        var large = new CurveModel([new(1, -m, m), new(2, m, -m)], -m, m, -m, m, CurveInterpolation.Smooth);
        Assert.Equal(0, large.Evaluate(0));
        Assert.Equal(m, large.Evaluate(-m));
        Assert.Equal(-m, large.Evaluate(m));
        var narrow = new CurveModel([new(1, 0, 0), new(2, 2 * double.Epsilon, 1)], 0, 2 * double.Epsilon);
        Assert.Equal(.5, narrow.Evaluate(double.Epsilon));
        var tight = narrow.Add(new(5, double.Epsilon, 1));
        Assert.Same(tight, tight.Move(5, m, 1));
    }

    [Fact]
    public void InvalidDesignerLiteralAndOverlayLeaveOriginalStateIntact()
    {
        using var editor = new CurveEditor();
        var before = editor.Curve;
        Assert.Throws<FormatException>(() => editor.CurveData = "RunCallback()");
        Assert.Throws<ArgumentException>(() => editor.CurveData = "0,1,0,1,True;1,0,0;2,1,NaN");
        Assert.Same(before, editor.Curve);
        double[] bins = [.5];
        editor.Histogram = bins;
        bins[0] = 1;
        Assert.Equal(.5, editor.Histogram[0]);
        Assert.Throws<ArgumentException>(() => editor.Histogram = new double[4097]);
        Assert.Throws<ArgumentException>(() => editor.Histogram = [double.NaN]);
        Assert.Throws<ArgumentOutOfRangeException>(() => editor.SnapX = double.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => editor.Zoom = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => editor.PanY = 1.01);
    }
}
