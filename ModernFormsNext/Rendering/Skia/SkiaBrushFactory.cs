using System;
using System.Numerics;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.Drawing;
using SkiaSharp;

namespace ModernFormsNext.Rendering.Skia;

/// <summary>
/// Converts shared framework brushes into short-lived, bounds-specific Skia shaders.
/// </summary>
/// <remarks>
/// Callers own and must dispose the returned shader. The factory intentionally does not cache
/// native shaders because their coordinates depend on current bounds and a brush can be shared by
/// controls of different sizes. Gradient stop ordering is cached by <see cref="GradientBrush"/>.
/// </remarks>
internal static class SkiaBrushFactory
{
    // Paint callbacks are synchronous. Restore the outer owner across nested surfaces and
    // exceptions. Reading the canvas matrix here would count presentation transforms as DPI.
    [ThreadStatic]
    private static Control? paintOwner;

    internal readonly ref struct PaintScope
    {
        private readonly Control? previous;

        internal PaintScope(Control? owner)
        {
            previous = paintOwner;
            paintOwner = owner;
        }

        public void Dispose() => paintOwner = previous;
    }

    public static SKShader? CreateGradientShader(GradientBrush brush, SKRect bounds)
    {
        SKShader? shader = CreateUntransformedGradientShader(brush, bounds);
        return shader is null ? null : ApplyTransform(shader, brush.Transform);
    }

    // Rendering callers use this ownership-aware variant. The raw factory above stays
    // useful to callers that explicitly own SKShader themselves, outside our counters.
    internal static SkiaShaderScope CreateOwnedGradientShader(GradientBrush brush, SKRect bounds)
    {
        using var measurement = PerformanceRecorder.Measure(PerformanceActivityKind.ShaderCreation);
        var shader = new SkiaShaderScope(CreateUntransformedGradientShader(brush, bounds));
        SkiaShaderScope result = ApplyOwnedTransform(shader, brush.Transform);
        measurement.Complete();
        return result;
    }

    internal static SkiaShaderScope CreateOwnedLinearGradient(
        SKPoint start, SKPoint end, SKColor[] colors, float[]? positions,
        SKShaderTileMode tileMode, Matrix3x2 transform)
    {
        using var measurement = PerformanceRecorder.Measure(PerformanceActivityKind.ShaderCreation);
        var shader = new SkiaShaderScope(SKShader.CreateLinearGradient(start, end, colors, positions, tileMode));
        SkiaShaderScope result = ApplyOwnedTransform(shader, transform);
        measurement.Complete();
        return result;
    }

    private static SKShader? CreateUntransformedGradientShader(GradientBrush brush, SKRect bounds)
    {
        ArgumentNullException.ThrowIfNull(brush);
        GradientStop[] stops = brush.GetOrderedStops();
        if (stops.Length < 2 || bounds.Width <= 0f || bounds.Height <= 0f)
            return null;

        SKColor[] colors = new SKColor[stops.Length];
        float[] positions = new float[stops.Length];
        for (int index = 0; index < stops.Length; index++)
        {
            colors[index] = ApplyOpacity(stops[index].Color, brush.Opacity);
            positions[index] = stops[index].Offset;
        }

        SKShaderTileMode tileMode = MapSpreadMode(brush.SpreadMode);
        SKShader? shader = brush switch
        {
            LinearGradientBrush linear => CreateLinearGradient(linear, bounds, colors, positions, tileMode),
            RadialGradientBrush radial => CreateRadialGradient(radial, bounds, colors, positions, tileMode),
            SweepGradientBrush sweep => CreateSweepGradient(sweep, bounds, colors, positions, tileMode),
            _ => null
        };

        return shader;
    }

    public static SKColor ApplyOpacity(SKColor color, float opacity)
    {
        byte alpha = (byte)Math.Clamp((int)MathF.Round(color.Alpha * opacity), byte.MinValue, byte.MaxValue);
        return new SKColor(color.Red, color.Green, color.Blue, alpha);
    }

    public static SKShaderTileMode MapSpreadMode(GradientSpreadMode spreadMode)
        => spreadMode switch
        {
            GradientSpreadMode.Pad => SKShaderTileMode.Clamp,
            GradientSpreadMode.Repeat => SKShaderTileMode.Repeat,
            GradientSpreadMode.Reflect => SKShaderTileMode.Mirror,
            _ => throw new ArgumentOutOfRangeException(nameof(spreadMode), spreadMode, "The gradient spread mode is not defined.")
        };

    public static SKPoint ResolveRelativePoint(System.Drawing.PointF point, SKRect bounds)
        => new(bounds.Left + (bounds.Width * point.X), bounds.Top + (bounds.Height * point.Y));

    public static SKShader ApplyTransform(SKShader shader, Matrix3x2 transform)
    {
        ArgumentNullException.ThrowIfNull(shader);
        if (transform.IsIdentity)
            return shader;

        try
        {
            return shader.WithLocalMatrix(ToSkiaMatrix(transform));
        }
        finally
        {
            // Applying a transform consumes the original shader even if native creation fails.
            shader.Dispose();
        }
    }

    private static SkiaShaderScope ApplyOwnedTransform(SkiaShaderScope shader, Matrix3x2 transform)
    {
        if (shader.Shader is null || transform.IsIdentity)
            return shader;

        try
        {
            return new SkiaShaderScope(shader.Shader.WithLocalMatrix(ToSkiaMatrix(transform)));
        }
        finally
        {
            shader.Dispose();
        }
    }

    private static SKMatrix ToSkiaMatrix(Matrix3x2 transform)
        => new(
            transform.M11,
            transform.M21,
            transform.M31,
            transform.M12,
            transform.M22,
            transform.M32,
            0f,
            0f,
            1f);

    private static SKShader CreateLinearGradient(
        LinearGradientBrush brush,
        SKRect bounds,
        SKColor[] colors,
        float[] positions,
        SKShaderTileMode tileMode)
        => SKShader.CreateLinearGradient(
            ResolveRelativePoint(brush.Start, bounds),
            ResolveRelativePoint(brush.End, bounds),
            colors,
            positions,
            tileMode);

    private static SKShader? CreateRadialGradient(
        RadialGradientBrush brush,
        SKRect bounds,
        SKColor[] colors,
        float[] positions,
        SKShaderTileMode tileMode)
    {
        if (brush.MappingMode != RadialGradientMappingMode.Circular)
            return CreateEllipse(brush, bounds, colors, positions, tileMode);

        float radius = MathF.Min(bounds.Width, bounds.Height) * brush.Radius;
        if (radius <= 0f)
            return null;

        SKPoint center = ResolveRelativePoint(brush.CenterPoint, bounds);
        SKPoint origin = ResolveRelativePoint(brush.GradientOrigin, bounds);
        if (center == origin)
            return SKShader.CreateRadialGradient(center, radius, colors, positions, tileMode);

        return SKShader.CreateTwoPointConicalGradient(origin, 0f, center, radius, colors, positions, tileMode);
    }

    private static SKShader CreateEllipse(RadialGradientBrush brush, SKRect bounds,
        SKColor[] colors, float[] positions, SKShaderTileMode tileMode)
    {
        bool absolute = brush.MappingMode == RadialGradientMappingMode.Absolute;
        double scale = absolute ? paintOwner?.ScaleFactor.Width ?? 1f : 1f;
        double sx = absolute ? scale : bounds.Width;
        double sy = absolute ? scale : bounds.Height;
        double cx = bounds.Left + sx * brush.CenterPoint.X;
        double cy = bounds.Top + sy * brush.CenterPoint.Y;
        double rx = sx * brush.RadiusX;
        double ry = sy * brush.RadiusY;

        // Keep the local matrix, determinant and inverse in Skia's usable float range.
        // The same constant shader also covers border paints, which have no solid-stop branch.
        if (rx is < 1e-6 or > 1e15 || ry is < 1e-6 or > 1e15 ||
            Math.Abs(cx) > 1e15 || Math.Abs(cy) > 1e15)
            return SKShader.CreateColor(colors[^1]);

        double fx = ((double)brush.GradientOrigin.X - brush.CenterPoint.X) / brush.RadiusX;
        double fy = ((double)brush.GradientOrigin.Y - brush.CenterPoint.Y) / brush.RadiusY;
        double length = Math.Sqrt(fx * fx + fy * fy);
        // A cone with an exterior apex leaves pixels undefined. Keep the authored focus
        // intact and project only the shader focus just inside the unit circle.
        if (length >= 1)
        {
            fx *= 0.999 / length;
            fy *= 0.999 / length;
        }

        using var unit = length == 0
            ? SKShader.CreateRadialGradient(SKPoint.Empty, 1f, colors, positions, tileMode)
            : SKShader.CreateTwoPointConicalGradient(new SKPoint((float)fx, (float)fy), 0f,
                SKPoint.Empty, 1f, colors, positions, tileMode);
        return unit?.WithLocalMatrix(new SKMatrix((float)rx, 0, (float)cx, 0, (float)ry, (float)cy, 0, 0, 1))
            ?? SKShader.CreateColor(colors[^1]);
    }

    private static SKShader CreateSweepGradient(
        SweepGradientBrush brush,
        SKRect bounds,
        SKColor[] colors,
        float[] positions,
        SKShaderTileMode tileMode)
        => SKShader.CreateSweepGradient(
            ResolveRelativePoint(brush.CenterPoint, bounds),
            colors,
            positions,
            tileMode,
            brush.StartAngle,
            brush.EndAngle);
}
