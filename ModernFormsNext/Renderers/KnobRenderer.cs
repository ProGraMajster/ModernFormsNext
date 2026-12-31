using System.Drawing;
using SkiaSharp;

namespace ModernFormsNext.Renderers;

/// <summary>Paints a centered circular <see cref="Knob"/> in scaled client coordinates.</summary>
public class KnobRenderer : Renderer<Knob>
{
    /// <summary>Creates a renderer that borrows the paint event canvas.</summary>
    public KnobRenderer() { }

    private static (float X, float Y, float Radius) Geometry(Rectangle bounds)
        => (bounds.Left + bounds.Width / 2f, bounds.Top + bounds.Height / 2f, Math.Min(bounds.Width, bounds.Height) / 2f);

    internal static bool InCircle(Rectangle bounds, PointF point)
    {
        var (x, y, radius) = Geometry(bounds);
        return radius > 0 && Math.Pow(point.X - x, 2) + Math.Pow(point.Y - y, 2) <= radius * radius;
    }

    internal static double? Angle(Rectangle bounds, Point point)
    {
        var (x, y, radius) = Geometry(bounds);
        double dx = point.X - x, dy = point.Y - y;
        return dx * dx + dy * dy <= radius * radius / 25 ? null : Math.Atan2(dy, dx) * (180 / Math.PI);
    }

    /// <inheritdoc/>
    protected override void Render(Knob control, PaintEventArgs e)
    {
        var (x, y, radius) = Geometry(control.ClientRectangle);
        if (radius < 2) return;
        float track = radius * (control.ShowTicks ? .72f : .81f);
        float width = Math.Max(1, radius * .105f);
        var bounds = new SKRect(x - track, y - track, x + track, y + track);
        var foreground = control.Enabled ? control.CurrentStyle.GetForegroundColor() : Theme.ForegroundDisabledColor;
        var accent = control.Enabled && !control.ReadOnly ? Theme.AccentColor : foreground;
        float start = (float)control.StartAngle;
        float sweep = (float)(control.Clockwise ? control.SweepAngle : -control.SweepAngle);
        float filled = sweep * (float)control.Position;
        var canvas = e.Canvas;
        using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = width,
            StrokeCap = SKStrokeCap.Round, Color = Theme.ControlMidHighColor };
        if (control.KnobStyle == KnobStyle.Arc)
        {
            canvas.DrawArc(bounds, start, sweep, false, paint);
            paint.Color = accent;
            if (filled != 0) canvas.DrawArc(bounds, start, filled, false, paint);
        }
        else
        {
            paint.StrokeWidth = Math.Max(1, width / 3);
            paint.Color = foreground;
            canvas.DrawCircle(x, y, track, paint);
        }

        if (control.ShowTicks)
        {
            paint.Color = foreground;
            paint.StrokeWidth = Math.Max(1, radius / 42);
            foreach (float tick in control.TickPositions)
            {
                var (sin, cos) = MathF.SinCos((start + sweep * tick) * (MathF.PI / 180));
                canvas.DrawLine(x + .84f * radius * cos, y + .84f * radius * sin,
                    x + .94f * radius * cos, y + .94f * radius * sin, paint);
            }
        }

        if (control.ShowPointer)
        {
            var (sin, cos) = MathF.SinCos((start + filled) * (MathF.PI / 180));
            paint.Color = foreground;
            if (control.KnobStyle == KnobStyle.Dial)
            {
                paint.StrokeWidth = width;
                canvas.DrawLine(x + track * .63f * cos, y + track * .63f * sin, x + track * cos, y + track * sin, paint);
            }
            else
            {
                paint.Style = SKPaintStyle.Fill;
                canvas.DrawCircle(x + track * cos, y + track * sin, width * 1.15f, paint);
                paint.Color = accent;
                canvas.DrawCircle(x + track * cos, y + track * sin, width * .68f, paint);
            }
        }

        if (control.ShowValue && radius >= 16 * control.ScaleFactor.Width)
        {
            var text = Rectangle.Round(new RectangleF(x - track * .57f, y - track * .32f, track * 1.14f, track * .64f));
            canvas.DrawText(control.DisplayValue, text, control, ContentAlignment.MiddleCenter, maxLines: 1, ellipsis: true);
        }
        if (control.Selected && control.ShowFocusCues)
            canvas.DrawFocusRectangle(control.ClientRectangle, 0);
    }
}
