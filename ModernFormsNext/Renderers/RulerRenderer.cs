using SkiaSharp;

namespace ModernFormsNext.Renderers;

internal sealed class RulerRenderer : Renderer<Ruler>
{
    protected override void Render(Ruler control, PaintEventArgs e)
    {
        var r = control.PaddedClientRectangle;
        if (r.Width <= 0 || r.Height <= 0) return;
        var canvas = e.Canvas;
        using var restore = new SKAutoCanvasRestore(canvas);
        canvas.ClipRect(new SKRect(r.Left, r.Top, r.Right, r.Bottom));
        using var paint = new SKPaint { Color = control.Enabled ? control.CurrentStyle.GetForegroundColor() : Theme.ForegroundDisabledColor };
        using var font = new SKFont(control.CurrentStyle.GetFont(), control.LogicalToDeviceUnits(control.CurrentStyle.GetFontSize()));
        bool horizontal = control.Orientation == Orientation.Horizontal;
        float start = horizontal ? r.Left : r.Top, end = horizontal ? r.Right : r.Bottom;
        float edge = horizontal ? r.Bottom : r.Right;
        float extent = horizontal ? r.Height : r.Width;
        // Android already scales its borrowed canvas. Desktop uses device-space client bounds.
        float scale = control.ScaleFactor.Width;
        float length = Math.Min(9 * scale, extent / 3);
        float last = control.Mirrored ? end : start;
        SKPoint Point(float axis, float cross) => horizontal ? new(axis, cross) : new(cross, axis);
        float Pixel(double logical) => Math.Clamp((float)Math.Round(logical * scale), start, end - 1) + .5f;

        foreach (var tick in control.GetVisibleTicks())
        {
            float at = Pixel(tick.Position);
            canvas.DrawLine(Point(at, edge), Point(at, edge - (tick.IsMajor ? length : length / 2)), paint);
            if (!tick.IsMajor) continue;
            string label = control.Format(tick.Value);
            if (string.IsNullOrEmpty(label)) continue;
            font.MeasureText(label, out SKRect ink, paint);
            float x = horizontal ? at - ink.MidX : edge - length - 2 * scale - ink.Right;
            float y = horizontal ? edge - length - 2 * scale - ink.Bottom : at - ink.MidY;
            ink.Offset(x, y);
            float low = horizontal ? ink.Left : ink.Top, high = horizontal ? ink.Right : ink.Bottom;
            if (ink.Left < r.Left || ink.Top < r.Top || ink.Right > r.Right || ink.Bottom > r.Bottom ||
                (control.Mirrored ? high > last : low < last)) continue;
            canvas.DrawText(label, x, y, SKTextAlign.Left, font, paint);
            last = control.Mirrored ? low - 3 * scale : high + 3 * scale;
        }

        paint.Color = control.Enabled ? Theme.AccentColor : Theme.ForegroundDisabledColor;
        double marker = control.ValueToPosition(control.Value);
        var bounds = control.LogicalPaddedClientRectangle;
        if (marker >= (horizontal ? bounds.Left : bounds.Top) && marker <= (horizontal ? bounds.Right : bounds.Bottom))
        {
            float at = Pixel(marker);
            if (control.Marker == RulerMarker.Line)
            {
                paint.StrokeWidth = Math.Max(1, scale * 1.5f);
                canvas.DrawLine(Point(at, edge), Point(at, edge - extent), paint);
            }
            else if (control.Marker == RulerMarker.Triangle)
            {
                using var path = new SKPathBuilder();
                path.MoveTo(Point(at, edge - length));
                path.LineTo(Point(at - length / 2, edge));
                path.LineTo(Point(at + length / 2, edge));
                path.Close();
                using var triangle = path.Detach();
                canvas.DrawPath(triangle, paint);
            }
        }
        if (control.Selected && control.ShowFocusCues) canvas.DrawFocusRectangle(r);
    }
}
