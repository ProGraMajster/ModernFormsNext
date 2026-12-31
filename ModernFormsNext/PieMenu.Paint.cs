using System.Drawing;
using SkiaSharp;

namespace ModernFormsNext;

public sealed partial class PieMenu
{
    // Retain the layout in the original DPI, converting directly from that snapshot
    // on each transition to avoid accumulating rounding drift.
    private RingLayout Display => press is { } held ? held.View.Rescale(held.Dpi, DeviceDpi) : Measure();
    private string Caption(RingLayout view, int action) => action switch
    {
        Toggle when view.ForcedList => "List only",
        Toggle => view.List ? "Ring" : "List",
        Previous => "Prev",
        Next => "Next",
        Return => level == root ? "Close" : "Back",
        _ => string.Empty
    };

    private Rectangle LabelBounds(RingLayout view, int index)
    {
        if (index < None) return view.Button(index);
        if (view.List)
            return index < view.Top || index >= view.Top + view.Rows ? Rectangle.Empty :
                new(0, (index - view.Top) * view.Row, view.Width, view.Row);
        var sector = Sectors[index];
        if (sector.Span <= 0) return Rectangle.Empty;
        double angle = (Normalize(start) + sector.Start + sector.Span / 2) * Math.PI / 180;
        double middle = (view.Inner + view.Outer) / 2d;
        int x = view.Center.X + (int)Math.Round(middle * Math.Cos(angle)) * (view.Rtl ? -1 : 1);
        int y = view.Center.Y + (int)Math.Round(middle * Math.Sin(angle));
        int half = Math.Max(1, (int)Math.Min((view.Outer - view.Inner) / 2d,
            middle * Math.Sin(Math.Min(180, sector.Span) * Math.PI / 360)));
        return new(x - half, y - half, 2 * half, 2 * half);
    }

    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e)
    {
        var view = Display;
        var canvas = e.Canvas;
        using var paint = new SKPaint { IsAntialias = true, StrokeWidth = Math.Max(1, LogicalToDeviceUnits(1)) };
        using var builder = new SKPathBuilder();
        int from = view.List ? view.Top : 0;
        int end = view.List ? Math.Min(Current.Count, from + view.Rows) : Current.Count;
        for (int i = from; i < end; i++)
        {
            var item = Current[i];
            var rect = LabelBounds(view, i);
            if (rect.IsEmpty) continue;
            bool hot = preview == i && item.Enabled;
            var ink = !item.Enabled ? Theme.ForegroundDisabledColor : hot ? Theme.BackgroundColor : Theme.ForegroundColor;
            var fill = hot ? Theme.ForegroundColor : Theme.BackgroundColor;
            using var restore = new SKAutoCanvasRestore(canvas);
            if (view.List)
                canvas.FillRectangle(rect, fill);
            else
            {
                var sector = Sectors[i];
                float angle = (float)(Normalize(start) + sector.Start);
                float span = (float)sector.Span;
                if (view.Rtl) { angle = 180 - angle; span = -span; }
                SKRect Circle(int r) => new(view.Center.X - r, view.Center.Y - r, view.Center.X + r, view.Center.Y + r);
                // Two arcs also describe 360 degrees, where a single arc has coincident endpoints.
                builder.ArcTo(Circle(view.Outer), angle, span / 2, true);
                builder.ArcTo(Circle(view.Outer), angle + span / 2, span / 2, false);
                if (view.Inner == 0) builder.LineTo(view.Center.X, view.Center.Y);
                else
                {
                    builder.ArcTo(Circle(view.Inner), angle + span, -span / 2, false);
                    builder.ArcTo(Circle(view.Inner), angle + span / 2, -span / 2, false);
                }
                builder.Close();
                using var path = builder.Detach();
                paint.Color = fill;
                paint.Style = SKPaintStyle.Fill;
                canvas.DrawPath(path, paint);
                paint.Color = Theme.ForegroundColor;
                paint.Style = SKPaintStyle.Stroke;
                canvas.DrawPath(path, paint);
                canvas.ClipPath(path);
            }
            if (item.Image is { } image)
            {
                int side = Math.Min(LogicalToDeviceUnits(20), Math.Min(rect.Width / 3, rect.Height));
                if (!view.List && rect.Height >= side + LogicalToDeviceUnits(CurrentStyle.GetFontSize() * 2))
                {
                    // Use the radial label's vertical room so that an icon does not
                    // consume the horizontal space needed by the submenu indicator.
                    int x = rect.Left + (rect.Width - side) / 2;
                    int y = rect.Top + rect.Height / 2 - side;
                    canvas.DrawBitmap(image, new Rectangle(x, y, side, side), !item.Enabled);
                    rect.Y += rect.Height / 2;
                    rect.Height /= 2;
                }
                else
                {
                    int x = view.Rtl ? rect.Right - side : rect.Left;
                    canvas.DrawBitmap(image, new Rectangle(x, rect.Top + (rect.Height - side) / 2, side, side), !item.Enabled);
                    if (!view.Rtl) rect.X += side;
                    rect.Width -= side;
                }
            }
            string label = item.Text;
            if (item.Checked) label = "✓ " + label;
            if (item.HasItems) label += view.Rtl ? " ‹" : " ›";
            TextIn(rect, label, ink);
        }
        for (int action = Toggle; action >= Return; action--)
        {
            if (!view.List && action is Previous or Next) continue;
            var rect = view.Button(action);
            bool available = Enabled && view.CanUseFooter(action, Current.Count);
            bool hot = available && preview == action;
            canvas.FillRectangle(rect, hot ? Theme.ForegroundColor : Theme.ControlLowColor);
            TextIn(rect, Caption(view, action), !available ? Theme.ForegroundDisabledColor :
                hot ? Theme.BackgroundColor : Theme.ForegroundColor);
        }
        if (!view.List && PreviewItem is { } current)
        {
            var strip = Rectangle.Union(view.Button(Previous), view.Button(Next));
            TextIn(strip, current.Text, current.Enabled ? Theme.ForegroundColor : Theme.ForegroundDisabledColor);
        }
        if (Focused)
        {
            paint.Style = SKPaintStyle.Stroke;
            paint.Color = Theme.ForegroundColor;
            canvas.DrawRect(1, 1, view.Width - 2, view.Height - 2, paint);
        }
        base.OnPaint(e);

        void TextIn(Rectangle rect, string text, SKColor color)
        {
            if (rect.Width <= 0 || rect.Height <= 0) return;
            using var restore = new SKAutoCanvasRestore(canvas);
            canvas.ClipRect(new SKRect(rect.Left, rect.Top, rect.Right, rect.Bottom));
            canvas.DrawText(text, CurrentStyle.GetFont(), LogicalToDeviceUnits(CurrentStyle.GetFontSize()),
                rect, color, ContentAlignment.MiddleCenter, maxLines: 1, ellipsis: true);
        }
    }
}
