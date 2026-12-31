using System.Drawing;
using System.Numerics;
using ModernFormsNext.Animations;
using ModernFormsNext.Drawing;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Tests;

public sealed class EllipticalGradientTests
{
    private static RadialGradientBrush Gradient() => new()
    {
        GradientStops = { new GradientStop(Color.Black, 0), new GradientStop(Color.White, 1) }
    };

    [Fact]
    public void PairIsAtomicAndWritingSavedRadiusResetsMapping()
    {
        var brush = Gradient();
        int count = 0;
        brush.Changed += (_, _) => count++;
        brush.SetRadii(80, 40, RadialGradientMappingMode.Absolute);
        brush.SetRadii(80, 40, RadialGradientMappingMode.Absolute);
        foreach (float value in new[] { float.NaN, float.PositiveInfinity, -1f })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => brush.SetRadii(3, value));
            Assert.Throws<ArgumentOutOfRangeException>(() => brush.RadiusX = value);
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => brush.MappingMode = (RadialGradientMappingMode)99);
        Assert.Throws<ArgumentException>(() => brush.SetRadii(4, 2, RadialGradientMappingMode.Circular));
        Assert.Equal((80f, 40f, RadialGradientMappingMode.Absolute, 1),
            (brush.RadiusX, brush.RadiusY, brush.MappingMode, count));
        brush.Radius = .5f;
        Assert.Equal((.5f, .5f, RadialGradientMappingMode.Circular, 2),
            (brush.RadiusX, brush.RadiusY, brush.MappingMode, count));
        brush.RadiusY = .5f;
        Assert.Equal(RadialGradientMappingMode.Relative, brush.MappingMode);
        Assert.Equal(3, count);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CircularPresetMatchesOriginalSkiaPixels(bool pinned, bool move)
    {
        var brush = Gradient();
        if (pinned) brush.GradientOrigin = brush.CenterPoint;
        if (move) brush.CenterPoint = new(.6f, .4f);
        brush.SetRadii(0, 0);
        brush.Radius = .75f;
        brush.SpreadMode = GradientSpreadMode.Reflect;
        brush.Transform = Matrix3x2.CreateTranslation(3, 2);
        using var actual = Render(brush);
        using var expected = new SKBitmap(160, 80);
        using var canvas = new SKCanvas(expected);
        SKColor[] colors = [SKColors.Black, SKColors.White];
        float[] stops = [0, 1];
        using var original = move
            ? SKShader.CreateTwoPointConicalGradient(new(80, 40), 0, new(96, 32), 60, colors, stops, SKShaderTileMode.Mirror)
            : SKShader.CreateRadialGradient(new(80, 40), 60, colors, stops, SKShaderTileMode.Mirror);
        using var shader = original.WithLocalMatrix(SKMatrix.CreateTranslation(3, 2));
        using var paint = new SKPaint { Shader = shader, IsAntialias = true };
        canvas.DrawRect(new SKRect(0, 0, 160, 80), paint);
        Assert.Equal(expected.Bytes, actual.Bytes);
    }

    [Theory]
    [InlineData(GradientSpreadMode.Pad)]
    [InlineData(GradientSpreadMode.Repeat)]
    [InlineData(GradientSpreadMode.Reflect)]
    public void TransformedFocalPixelsFollowRayIntersection(GradientSpreadMode spread)
    {
        var brush = Gradient();
        brush.SpreadMode = spread;
        brush.SetRadii(.25f, .25f);
        brush.Transform = new Matrix3x2(.95f, .13f, -.2f, 1.04f, 8.25f, -7.5f);
        Assert.True(Matrix3x2.Invert(brush.Transform, out var inverse));
        foreach (float focus in new[] { 0f, -.4f, 1.5f })
        {
            brush.GradientOrigin = new(.5f + focus * .25f, .5f);
            using var pixels = Render(brush);
            double f = focus > 1 ? .999 : focus;
            foreach (var (x, y) in new[] { (63, 33), (80, 44), (22, 28), (36, 16) })
            {
                var p = Vector2.Transform(new(x + .5f, y + .5f), inverse);
                double dx = (p.X - 80) / 40 - f, dy = (p.Y - 40) / 20;
                // Intersect the ray from the focus with the ellipse. The sample's
                // distance divided by the boundary distance is its gradient parameter.
                double a = dx * dx + dy * dy, b = dx * f;
                double hit = (-b + Math.Sqrt(b * b + a * (1 - f * f))) / a;
                double t = 1 / hit;
                double level = spread switch
                {
                    GradientSpreadMode.Repeat => t % 1,
                    GradientSpreadMode.Reflect => 1 - Math.Abs(t % 2 - 1),
                    _ => Math.Min(1, t)
                };
                Assert.InRange(Math.Abs(pixels.GetPixel(x, y).Red - 255 * level), 0, 3);
            }
        }
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(float.Epsilon, 1)]
    [InlineData(1, float.MaxValue)]
    public void UnrepresentableAxesUseLastStop(float x, float y)
    {
        var brush = Gradient();
        brush.SetRadii(x, y);
        using var bitmap = Render(brush);
        Assert.All(bitmap.Pixels, pixel => Assert.Equal(SKColors.White, pixel));
    }

    [Fact]
    public void InterpolationRetainsGeometryAndRejectsMixedUnits()
    {
        var start = Gradient();
        var end = Gradient();
        start.SetRadii(10, 20, RadialGradientMappingMode.Absolute);
        end.SetRadii(70, 40, RadialGradientMappingMode.Absolute);
        end.CenterPoint = new(40, 50);
        var plan = BrushAnimationPlan.CreateLocal(start, end);
        var mid = Assert.IsType<RadialGradientBrush>(plan.Interpolate(.5f));
        Assert.Equal((40f, 30f, RadialGradientMappingMode.Absolute), (mid.RadiusX, mid.RadiusY, mid.MappingMode));
        Assert.False(mid.HasExplicitOrigin);
        end.MappingMode = RadialGradientMappingMode.Relative;
        Assert.False(BrushAnimationPlan.TryCreateLocal(start, end, out _));
        Assert.Throws<ArgumentException>(() => BrushAnimationPlan.Create(start, end, mid));
        Assert.Throws<ArgumentException>(() => AnimationInterpolators.CreateBrushInterpolator().Interpolate(start, end, .5f));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ThemePreservesPinnedAndFollowingOrigins(bool pinned)
    {
        var theme = new ThemeDefinition("test.glow", "Glow");
        var source = Gradient();
        if (pinned) source.GradientOrigin = source.CenterPoint;
        theme.Brushes["Glow"] = source;
        var serializer = new ThemeJsonSerializer();
        string legacy = serializer.Serialize(theme);
        Assert.DoesNotContain("radiusX", legacy);
        Assert.DoesNotContain("mappingMode", legacy);
        Assert.Equal(legacy, serializer.Serialize(serializer.Deserialize(legacy)));
        source.SetRadii(80, 40, RadialGradientMappingMode.Absolute);
        string json = serializer.Serialize(theme);
        var copy = Assert.IsType<RadialGradientBrush>(serializer.Deserialize(json).Brushes["Glow"]);
        Assert.Equal((80f, 40f, RadialGradientMappingMode.Absolute), (copy.RadiusX, copy.RadiusY, copy.MappingMode));
        copy.CenterPoint = new(100, 50);
        Assert.Equal(pinned ? new PointF(.5f, .5f) : copy.CenterPoint, copy.GradientOrigin);
        Assert.Throws<ThemeSerializationException>(() => serializer.Deserialize(json.Replace("radiusY", "unknown")));
    }

    [Fact]
    public void AbsoluteOffsetsStartAtFractionalBoundsAndIgnoreTheCanvasTranslation()
    {
        var brush = Gradient();
        brush.CenterPoint = new(20, 10);
        brush.SetRadii(20, 10, RadialGradientMappingMode.Absolute);
        using var bitmap = new SKBitmap(120, 60);
        using var canvas = new SKCanvas(bitmap);
        canvas.Translate(7, 3);
        SkiaExtensions.RenderBrushBackground(canvas, new SKRect(12.5f, 5.5f, 99, 49), brush, SKColors.Transparent);
        Assert.Equal(SKColors.Black, bitmap.GetPixel(39, 18));
        Assert.InRange(bitmap.GetPixel(49, 18).Red, (byte)126, (byte)129);
        Assert.InRange(bitmap.GetPixel(39, 23).Red, (byte)126, (byte)129);
    }

    [Fact]
    public void SharedEllipseDoesNotRetainAnAbandonedShape()
    {
        var brush = Gradient();
        brush.SetRadii(.4f, .3f);
        var weak = Subscribe(brush);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        brush.RadiusX = .6f;
        Assert.False(weak.IsAlive);

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static WeakReference Subscribe(RadialGradientBrush fill) => new(new Ellipse { Fill = fill });
    }

    private static SKBitmap Render(RadialGradientBrush brush)
    {
        var bitmap = new SKBitmap(160, 80);
        using var canvas = new SKCanvas(bitmap);
        SkiaExtensions.RenderBrushBackground(canvas, new SKRect(0, 0, 160, 80), brush, SKColors.Transparent);
        return bitmap;
    }
}
