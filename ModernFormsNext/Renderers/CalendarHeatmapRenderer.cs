using ModernFormsNext.WindowKit;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;

namespace ModernFormsNext.Renderers;

internal sealed class CalendarHeatmapRenderer : Renderer<CalendarHeatmap>
{
    protected override void Render(CalendarHeatmap control, PaintEventArgs e)
    {
        var grid = control.Grid;
        var canvas = e.Canvas;
        var colors = AvaloniaGlobals.GetService<IPlatformSettings>()?.GetColorValues();
        bool contrast = colors?.ContrastPreference == ColorContrastPreference.High;
        SKColor ink = contrast && colors?.ForegroundColor is { } fg ? new(fg.R, fg.G, fg.B)
            : control.CurrentStyle.GetForegroundColor();
        SKColor paper = contrast && colors?.BackgroundColor is { } bg ? new(bg.R, bg.G, bg.B)
            : control.CurrentStyle.GetBackgroundColor();
        using var paint = new SKPaint { Color = paper };
        using var font = new SKFont(control.CurrentStyle.GetFont(), grid.Font);
        using var text = new SKPaint { Color = ink, IsAntialias = true };
        var area = grid.Area;
        canvas.DrawRect(area.X, area.Y, area.Width, area.Height, paint);
        if (grid.Weeks == 0 || grid.Days == 0) return;

        void Caption(string label, float x, float y, float available)
        {
            if (font.MeasureText(label) <= available)
                canvas.DrawText(label, x, y - (font.Metrics.Ascent + font.Metrics.Descent) / 2, SKTextAlign.Center, font, text);
        }

        void Sample(float x, float y, float side, int? level)
        {
            paint.Style = SKPaintStyle.Fill;
            if (level is > 0)
            {
                paint.Color = contrast ? ink : control.Palette?[level.Value - 1]
                    ?? Theme.AccentColor.WithAlpha((byte)(55 + 50 * level.Value));
                float height = contrast ? side * level.Value / 4 : side;
                canvas.DrawRect(x, y + side - height, side, height, paint);
            }
            else
            {
                paint.Style = SKPaintStyle.Stroke;
                paint.StrokeWidth = Math.Max(1, side / 12);
                paint.Color = ink;
                float pad = side * .2f;
                if (level == 0) canvas.DrawCircle(x + side / 2, y + side / 2, side * .3f, paint);
                else
                {
                    paint.Color = contrast ? ink : ink.WithAlpha(110);
                    canvas.DrawLine(x + pad, y + side - pad, x + side - pad, y + pad, paint);
                }
            }
        }

        float side = grid.Side;
        for (int i = 0; i < grid.Weeks; ++i)
        for (int j = 0; j < grid.Days; ++j)
        {
            int n = grid.Origin + i * 7 + j;
            if (n < grid.Start || n > grid.End) continue;
            var date = DateOnly.FromDayNumber(n);
            var rect = grid.Square(i, j);
            Sample(rect.X, rect.Y, side, control.GetLevel(date));
            bool focused = control.Focused && control.FocusedDate == date;
            bool selected = control.SelectedDate == date;
            if (focused || selected || control.HoveredDate == date)
            {
                paint.Style = SKPaintStyle.Stroke;
                float stroke = Math.Max(1, side / 10);
                paint.StrokeWidth = stroke;
                paint.Color = ink;
                canvas.DrawRect(rect.X + stroke / 2, rect.Y + stroke / 2, side - stroke, side - stroke, paint);
                paint.Color = paper;
                canvas.DrawRect(rect.X + 1.5f * stroke, rect.Y + 1.5f * stroke, side - 3 * stroke, side - 3 * stroke, paint);
                paint.Color = ink;
                if (focused) canvas.DrawRect(rect.X + 2.5f * stroke, rect.Y + 2.5f * stroke, side - 5 * stroke, side - 5 * stroke, paint);
                if (selected)
                {
                    paint.Style = SKPaintStyle.Fill;
                    canvas.DrawCircle(rect.X + side / 2, rect.Y + side / 2, side * .13f, paint);
                }
            }
        }

        float edge = grid.Rtl ? area.Right - grid.Left / 2f : area.Left + grid.Left / 2f;
        if (grid.Across ? grid.Left > 0 : grid.Top > 0)
        {
            for (int d = 0; d < grid.Days; d += grid.Pitch < grid.Font * 1.3f ? 2 : 1)
            {
                var cell = grid.Square(0, d);
                var weekday = (DayOfWeek)((grid.FirstDay + d) % 7);
                string name = control.Culture.DateTimeFormat.GetAbbreviatedDayName(weekday);
                if (grid.Across) Caption(name, edge, cell.Y + side / 2, grid.Left);
                else Caption(control.Culture.DateTimeFormat.GetShortestDayName(weekday),
                    cell.X + side / 2, area.Top + grid.Top / 2f, grid.Pitch);
            }
        }
        if (grid.Across ? grid.Top > 0 : grid.Left > 0)
        {
            int previous = -1;
            float last = float.NegativeInfinity;
            for (int w = 0; w < grid.Weeks; ++w)
            {
                // Anchor the incoming month in the week containing its first visible day,
                // including partial weeks and a clipped weekday axis.
                int first = grid.Origin + w * 7;
                if (first > grid.End) break;
                int number = Math.Min(grid.End, first + grid.Days - 1);
                if (number < grid.Start) continue;
                var date = DateOnly.FromDayNumber(number);
                if (date.Month == previous) continue;
                previous = date.Month;
                string label = control.MonthName(date);
                var cell = grid.Square(w, 0);
                float width = font.MeasureText(label);
                float position = w * grid.Pitch;
                if (position < last) continue;
                if (grid.Across)
                {
                    float x = grid.Rtl ? cell.Right - width / 2 : cell.Left + width / 2;
                    if (x - width / 2 >= area.Left && x + width / 2 <= area.Right)
                        Caption(label, x, area.Top + grid.Top / 2f, width);
                    last = position + width + 3;
                }
                else
                {
                    Caption(label, edge, cell.Y + side / 2, grid.Left);
                    last = position + grid.Font * 1.3f;
                }
            }
        }

        if (grid.Bottom == 0) return;
        float unit = grid.Font;
        float center = area.Bottom - unit;
        float missingWidth = font.MeasureText(control.NoDataText);
        float length = missingWidth + 11 * unit;
        if (length > area.Width) return;
        float X(float offset) => grid.Rtl ? area.Right - offset - unit : area.Left + offset;
        Sample(X(0), center - unit / 2, unit, null);
        Caption(control.NoDataText, X(unit + missingWidth / 2) + unit / 2, center, missingWidth);
        Sample(X(missingWidth + 2 * unit), center - unit / 2, unit, 0);
        Caption("0", X(missingWidth + 3.5f * unit) + unit / 2, center, unit);
        string intervals = control.IntervalText;
        if (intervals.Length == 0) return;
        for (int i = 0; i < 4; ++i)
            Sample(X(missingWidth + (5 + i * 1.5f) * unit), center - unit / 2, unit, i + 1);
        float intervalWidth = font.MeasureText(intervals);
        if (length + intervalWidth <= area.Width)
            Caption(intervals, grid.Rtl ? area.Right - length - intervalWidth / 2 : area.Left + length + intervalWidth / 2,
                center, intervalWidth);
    }
}
