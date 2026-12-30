using System.Drawing;
using SkiaSharp;

namespace ModernFormsNext.Renderers;

internal static class TelemetryRenderer
{
    internal static void Draw(TelemetryIndicator control, PaintEventArgs e)
    {
        var bounds = control.PaddedClientRectangle;
        if (bounds.Width < 2 || bounds.Height < 2) return;
        var canvas = e.Canvas;
        using var restore = new SKAutoCanvasRestore(canvas);
        canvas.ClipRect(new SKRect(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom));
        var ink = !control.Enabled ? Theme.ForegroundDisabledColor
            : control.HighContrast ? Theme.ForegroundColor : control.OutlineColor ?? Theme.ForegroundColor;
        var fill = !control.Enabled || control.HighContrast ? ink
            : control.Low || control.Value <= control.LowThreshold ? control.LowColor ?? Theme.WarningHighlightColor
            : control.Value <= control.MediumThreshold ? control.MediumColor ?? Theme.AccentColor
            : control.HighColor ?? Theme.AccentColor2;

        if (control.ShowValue)
        {
            var text = control.DisplayValue;
            var face = control.CurrentStyle.GetFont();
            int size = Math.Max(1, e.LogicalToDeviceUnits(control.CurrentStyle.GetFontSize()));
            using var font = new SKFont(face, size);
            int width = (int)Math.Ceiling(font.MeasureText(text)) + size;
            // Prefer the complete pictogram to an ellipsized status at large text scales.
            if (bounds.Width - width >= size * 2 && bounds.Height >= size * 1.5)
            {
                canvas.DrawText(text, face, size,
                    new Rectangle(bounds.Right - width, bounds.Top, width, bounds.Height),
                    ink, ContentAlignment.MiddleCenter, maxLines: 1);
                bounds.Width -= width;
            }
        }

        canvas.Translate(bounds.Left, bounds.Top);
        float w = bounds.Width, h = bounds.Height;
        using var paint = new SKPaint { IsAntialias = true, Color = ink, IsStroke = true };
        float stroke = Math.Min(e.LogicalToDeviceUnits(control.StrokeWidth), Math.Min(w, h) / 6);
        paint.StrokeWidth = Math.Max(.5f, stroke);
        if (control.State != TelemetryState.Available)
        {
            Marker(canvas, paint, control.State, w / 2, h / 2, Math.Min(w, h) * .38f);
            return;
        }

        if (control.Orientation == Orientation.Vertical)
        {
            canvas.Translate(0, h);
            canvas.RotateDegrees(-90);
            (w, h) = (h, w);
        }

        // A subpixel bar loses its hollow center and becomes indistinguishable from a
        // filled bar. Reduce the displayed resolution while preserving the exact reading.
        float extent = control is SignalIndicator { Presentation: SignalStyle.Arcs }
            ? Math.Min(w / 2, h) : w;
        int minimumPitch = control is SignalIndicator { Presentation: SignalStyle.Bars } ? 8 : 4;
        int n = Math.Min(control.SegmentCount, Math.Max(1, (int)(extent / minimumPitch)));
        // Compare with each exact boundary instead of rounding an almost-integral product.
        int active = 0;
        while (active < n && control.Value > 100d * active / n) active++;
        float gap = e.LogicalToDeviceUnits(control.Spacing);
        if (control is BatteryIndicator)
        {
            float flag = Math.Min(h * .6f, w * .18f);
            if (control.IsCharging || control.Low)
            {
                paint.StrokeWidth = Math.Min(stroke, flag / 7);
                if (control.IsCharging)
                {
                    w -= flag;
                    canvas.DrawLine(w + flag * .65f, h / 2 - flag / 2, w + flag * .2f, h / 2, paint);
                    canvas.DrawLine(w + flag * .2f, h / 2, w + flag * .8f, h / 2, paint);
                    canvas.DrawLine(w + flag * .8f, h / 2, w + flag * .35f, h / 2 + flag / 2, paint);
                }
                if (control.Low)
                {
                    w -= flag;
                    canvas.DrawLine(w + flag / 2, h / 2 - flag / 2, w + flag / 2, h / 2 + flag * .15f, paint);
                    canvas.DrawLine(w + flag / 2, h / 2 + flag * .3f, w + flag / 2, h / 2 + flag / 2, paint);
                }
            }

            stroke = Math.Min(stroke, w / 8);
            paint.StrokeWidth = stroke;
            canvas.DrawRect(stroke / 2, stroke / 2, w - 2 * stroke, h - stroke, paint);
            canvas.DrawLine(w - stroke / 2, h * .3f, w - stroke / 2, h * .7f, paint);
            float pitch = (w - 4 * stroke) / n;
            gap = Math.Min(gap, pitch / 2);
            paint.Color = fill;
            paint.IsStroke = false;
            for (int i = 0; i < active; i++)
                canvas.DrawRect(1.5f * stroke + pitch * i + gap / 2, 1.5f * stroke,
                    pitch - gap, h - 3 * stroke, paint);
        }
        else if (control is SignalIndicator { Presentation: SignalStyle.Arcs })
        {
            float pitch = Math.Min(w / 2, h) / n;
            paint.StrokeWidth = Math.Min(stroke, pitch - Math.Min(gap, pitch / 2));
            for (int i = 0; i < n; i++)
            {
                float r = (i + .5f) * pitch;
                paint.Color = i < active ? fill : ink;
                // Short end ticks retain the empty fan silhouette even in monochrome.
                var oval = new SKRect(w / 2 - r, h - r, w / 2 + r, h + r);
                canvas.DrawArc(oval, 210, i < active ? 120 : 14, false, paint);
                if (i >= active) canvas.DrawArc(oval, 316, 14, false, paint);
            }
        }
        else
        {
            float pitch = w / n;
            gap = Math.Min(gap, pitch / 2);
            float line = Math.Min(stroke, Math.Min(pitch - gap, h / n) / 4);
            paint.StrokeWidth = line;
            for (int i = 0; i < n; i++)
            {
                float height = h * (i + 1) / n;
                paint.IsStroke = i >= active;
                paint.Color = i < active ? fill : ink;
                float inset = paint.IsStroke ? line : 0;
                canvas.DrawRect(i * pitch + (gap + inset) / 2, h - height + inset / 2,
                    pitch - gap - inset, height - inset, paint);
            }
        }
    }

    private static void Marker(SKCanvas canvas, SKPaint paint, TelemetryState state, float x, float y, float r)
    {
        if (state == TelemetryState.Unknown)
        {
            paint.IsStroke = false;
            canvas.DrawCircle(x - .65f * r, y, r / 6, paint);
            canvas.DrawCircle(x, y, r / 6, paint);
            canvas.DrawCircle(x + .65f * r, y, r / 6, paint);
        }
        else if (state == TelemetryState.Unavailable)
        {
            canvas.DrawCircle(x, y, r, paint);
            canvas.DrawLine(x - .65f * r, y, x + .65f * r, y, paint);
        }
        else
        {
            canvas.DrawLine(x - r, y - r, x + r, y + r, paint);
            canvas.DrawLine(x + r, y - r, x - r, y + r, paint);
        }
    }
}
