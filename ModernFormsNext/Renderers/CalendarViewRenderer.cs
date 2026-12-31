using System;
using System.Drawing;
using SkiaSharp;

namespace ModernFormsNext.Renderers
{
    internal class CalendarViewRenderer : Renderer<CalendarView>
    {
        protected override void Render (CalendarView control, PaintEventArgs e)
        {
            var canvas = e.Canvas;

            using var backgroundPaint = new SKPaint {
                IsAntialias = true,
                Style = SKPaintStyle.Fill,
                Color = control.CurrentStyle.BackgroundColor ?? SKColors.White
            };

            using var borderPaint = new SKPaint {
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 1,
                Color = control.CurrentStyle.Border.Color ?? new SKColor (180, 180, 180)
            };

            using var textPaint = CreateTextPaint (control, control.MonthLabel);
            using var mutedTextPaint = CreateTextPaint (control, "pon.");
            mutedTextPaint.Paint.Color = mutedTextPaint.Paint.Color.WithAlpha (150);

            using var accentPaint = new SKPaint {
                IsAntialias = true,
                Style = SKPaintStyle.Fill,
                Color = Theme.AccentColor
            };

            using var hoverPaint = new SKPaint {
                IsAntialias = true,
                Style = SKPaintStyle.Fill,
                Color = Blend (control.CurrentStyle.BackgroundColor ?? SKColors.White, SKColors.Black, 0.06f)
            };

            using var todayOutlinePaint = new SKPaint {
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 2 * control.ScaleFactor.Height,
                Color = Theme.AccentColor
            };

            canvas.DrawRect (new SKRect (0, 0, control.ScaledWidth, control.ScaledHeight), backgroundPaint);
            canvas.DrawRect (new SKRect (0, 0, control.ScaledWidth, control.ScaledHeight), borderPaint);

            if (!control.HasGridSpace) return;
            DrawHeader (control, canvas, textPaint, hoverPaint);

            switch (control.DisplayUnit) {
                case CalendarUnit.Day:
                    if (control.ShowGroupLabels) DrawDayHeaders (control, canvas, mutedTextPaint);
                    DrawDayCells (control, canvas, textPaint, mutedTextPaint, accentPaint, hoverPaint, borderPaint, todayOutlinePaint);
                    DrawTodayButton (control, canvas, textPaint, hoverPaint, borderPaint);
                    break;

                case CalendarUnit.Month:
                case CalendarUnit.Year:
                    DrawPeriods(control, canvas, textPaint, hoverPaint, borderPaint, accentPaint);
                    break;
            }
            DrawKeyboardFocus(control, canvas);
        }

        private static void DrawHeader (CalendarView control, SKCanvas canvas, TextPaintResources textPaint, SKPaint hoverPaint)
        {
            DrawButton (canvas, control.RightToLeft == RightToLeft.Yes ? ">" : "<", control.PreviousButtonRectangle, textPaint, hoverPaint, control.HoveredRectangle == control.PreviousButtonRectangle);
            DrawButton (canvas, control.RightToLeft == RightToLeft.Yes ? "<" : ">", control.NextButtonRectangle, textPaint, hoverPaint, control.HoveredRectangle == control.NextButtonRectangle);

            string monthText = control.MonthLabel;
            string yearText = control.YearLabel;

            if (control.HoveredRectangle == control.MonthTitleRectangle)
                canvas.DrawRect (ToSKRect (control.MonthTitleRectangle), hoverPaint);

            if (control.HoveredRectangle == control.YearTitleRectangle)
                canvas.DrawRect (ToSKRect (control.YearTitleRectangle), hoverPaint);

            using var monthPaint = CreateTextPaintFrom (textPaint, monthText);
            using var yearPaint = CreateTextPaintFrom (textPaint, yearText);

            DrawCenteredText (canvas, monthText, control.MonthTitleRectangle, monthPaint);
            DrawCenteredText (canvas, yearText, control.YearTitleRectangle, yearPaint);
        }

        private static void DrawDayHeaders (CalendarView control, SKCanvas canvas, TextPaintResources textPaint)
        {
            var names = control.Culture.DateTimeFormat.ShortestDayNames;

            int firstDay = (int)control.WeekStart;

            for (int i = 0; i < 7; i++) {
                int index = (firstDay + i) % 7;
                var rect = control.DayHeaderRectangle(i);
                DrawCenteredText (canvas, names[index], rect, textPaint);
            }
        }

        private static void DrawDayCells (
            CalendarView control,
            SKCanvas canvas,
            TextPaintResources textPaint,
            TextPaintResources mutedTextPaint,
            SKPaint accentPaint,
            SKPaint hoverPaint,
            SKPaint borderPaint,
            SKPaint todayOutlinePaint)
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            using var marker = new SKPaint { IsAntialias = true };
            for (int i = 0; i < control.CellCount; i++) {
                if (control.Cell(i) is not { } item) continue;
                var rect = control.DayCellRectangles[i];
                var date = item.Start.ToDateTime(TimeOnly.MinValue);
                var calendar = control.Culture.DateTimeFormat.Calendar;
                int day = date >= calendar.MinSupportedDateTime.Date && date <= calendar.MaxSupportedDateTime.Date
                    ? calendar.GetDayOfMonth(date) : date.Day;
                string label = day.ToString(control.Culture);
                bool isCurrentMonth = control.IsCurrentMonth(i);
                bool isSelected = control.IsSelected(i);
                bool isToday = item.Start == today;
                bool isEnabled = control.IsCalendarCellEnabled(i);
                bool isHovered = control.HoveredRectangle == rect;

                if (isHovered && !isSelected)
                    canvas.DrawRect (ToSKRect (rect), hoverPaint);

                if (isSelected)
                    canvas.DrawRect (ToSKRect (rect), accentPaint);

                canvas.DrawRect (ToSKRect (rect), borderPaint);

                if (isToday && !isSelected)
                    canvas.DrawRect (ToSKRect (rect).Deflate (2 * control.ScaleFactor.Width, 2 * control.ScaleFactor.Height), todayOutlinePaint);

                var basePaint = isCurrentMonth ? textPaint : mutedTextPaint;
                using var cellPaint = CreateTextPaintFrom (basePaint, label);

                if (!isEnabled)
                    cellPaint.Paint.Color = cellPaint.Paint.Color.WithAlpha (90);
                else if (isSelected)
                    cellPaint.Paint.Color = SKColors.White;

                DrawCenteredText (canvas, label, rect, cellPaint);
                if (control.Marker(item.Start) is { } color)
                {
                    float radius = Math.Min(2 * control.ScaleFactor.Height, Math.Min(rect.Width, rect.Height) / 5f);
                    float x = rect.Left + rect.Width / 2f, y = rect.Bottom - 2 * radius;
                    // Keep an authored color legible even when it matches the theme or selection.
                    marker.Color = color.Red * 299 + color.Green * 587 + color.Blue * 114 > 128000 ? SKColors.Black : SKColors.White;
                    canvas.DrawCircle(x, y, radius * 1.5f, marker);
                    marker.Color = color;
                    canvas.DrawCircle(x, y, radius, marker);
                }
            }
        }

        private static void DrawPeriods(CalendarView control, SKCanvas canvas, TextPaintResources textPaint, SKPaint hoverPaint, SKPaint borderPaint, SKPaint accentPaint)
        {
            bool months = control.DisplayUnit == CalendarUnit.Month;
            var bounds = months ? control.MonthCellRectangles : control.YearCellRectangles;
            for (int i = 0; i < control.CellCount; i++)
            {
                if (control.Cell(i) is not { } item) continue;
                var rect = bounds[i];
                bool selected = control.IsSelected(i);
                if (selected || control.HoveredRectangle == rect)
                    canvas.DrawRect(ToSKRect(rect), selected ? accentPaint : hoverPaint);
                canvas.DrawRect(ToSKRect(rect), borderPaint);
                string text = months ? item.Start.ToDateTime(TimeOnly.MinValue).ToString("MMM", control.Culture) : control.FormatPeriod(item);
                using var paint = CreateTextPaintFrom(textPaint, text);
                if (selected) paint.Paint.Color = SKColors.White;
                if (!control.IsCalendarCellEnabled(i)) paint.Paint.Color = paint.Paint.Color.WithAlpha(90);
                DrawCenteredText(canvas, text, rect, paint);
            }
        }

        private static void DrawTodayButton (CalendarView control, SKCanvas canvas, TextPaintResources textPaint, SKPaint hoverPaint, SKPaint borderPaint)
        {
            bool hovered = control.HoveredRectangle == control.TodayButtonRectangle;

            if (hovered)
                canvas.DrawRect (ToSKRect (control.TodayButtonRectangle), hoverPaint);

            canvas.DrawRect (ToSKRect (control.TodayButtonRectangle), borderPaint);

            string text = control.Culture.TwoLetterISOLanguageName == "pl" ? "Dzisiaj" : "Today";
            using var paint = CreateTextPaintFrom (textPaint, text);
            DrawCenteredText (canvas, text, control.TodayButtonRectangle, paint);
        }

        private static void DrawButton (SKCanvas canvas, string text, Rectangle rect, TextPaintResources textPaint, SKPaint hoverPaint, bool hovered)
        {
            if (hovered)
                canvas.DrawRect (ToSKRect (rect), hoverPaint);

            using var paint = CreateTextPaintFrom (textPaint, text);
            DrawCenteredText (canvas, text, rect, paint);
        }

        private static TextPaintResources CreateTextPaint (CalendarView control, string sampleText)
        {
            var paint = new SKPaint {
                IsAntialias = true,
                Color = control.CurrentStyle.ForegroundColor ?? SKColors.Black
            };
            var font = new SKFont (
                ResolveTypeface (control.CurrentStyle.Font ?? Theme.UIFont, sampleText),
                (control.CurrentStyle.FontSize ?? Theme.FontSize) * control.ScaleFactor.Height);
            return new TextPaintResources (paint, font);
        }

        private static void DrawKeyboardFocus(CalendarView control, SKCanvas canvas)
        {
            if (!control.Focused || !control.ShowFocusCues) return;
            int index = control.FocusedCell;
            var cells = control.DisplayUnit == CalendarUnit.Day ? control.DayCellRectangles
                : control.DisplayUnit == CalendarUnit.Month ? control.MonthCellRectangles : control.YearCellRectangles;
            if (index < 0 || index >= cells.Length) return;
            using var dash = SKPathEffect.CreateDash([2 * control.ScaleFactor.Width, 2 * control.ScaleFactor.Width], 0);
            using var paint = new SKPaint { Color = control.CurrentStyle.ForegroundColor ?? Theme.ForegroundColor,
                Style = SKPaintStyle.Stroke, StrokeWidth = control.ScaleFactor.Width, PathEffect = dash };
            canvas.DrawRect(ToSKRect(cells[index]).Deflate(2, 2), paint);
        }

        private static TextPaintResources CreateTextPaintFrom (TextPaintResources source, string text)
        {
            var paint = new SKPaint {
                IsAntialias = source.Paint.IsAntialias,
                Color = source.Paint.Color
            };
            var font = new SKFont (
                ResolveTypeface (source.Font.Typeface, text),
                source.Font.Size);
            return new TextPaintResources (paint, font);
        }

        private static SKTypeface? ResolveTypeface (SKTypeface? preferred, string text)
        {
            if (preferred is not null && SupportsText (preferred, text))
                return preferred;

            var segoe = Theme.CreateTypefaceOrDefault(
                "Segoe UI",
                SKFontStyleWeight.Normal,
                SKFontStyleSlant.Upright);
            if (SupportsText (segoe, text))
                return segoe;

            return Theme.UIFont;
        }

        private static bool SupportsText (SKTypeface typeface, string text)
        {
            foreach (char c in text) {
                if (char.IsWhiteSpace (c) || char.IsPunctuation (c) || char.IsDigit (c))
                    continue;

                if (typeface.GetGlyphs (c.ToString ())[0] == 0)
                    return false;
            }

            return true;
        }

        private static void DrawCenteredText (SKCanvas canvas, string text, Rectangle rect, TextPaintResources textPaint)
        {
            if (rect.Width <= 0 || rect.Height <= 0) return;
            using var clip = new SKAutoCanvasRestore(canvas);
            canvas.ClipRect(ToSKRect(rect));
            var metrics = textPaint.Font.Metrics;
            float x = rect.Left + (rect.Width - textPaint.Font.MeasureText (text)) / 2f;
            float y = rect.Top + ((rect.Height - (metrics.Descent - metrics.Ascent)) / 2f) - metrics.Ascent;
            canvas.DrawText (text, x, y, SKTextAlign.Left, textPaint.Font, textPaint.Paint);
        }

        private sealed class TextPaintResources : IDisposable
        {
            public TextPaintResources (SKPaint paint, SKFont font)
            {
                Paint = paint;
                Font = font;
            }

            public SKPaint Paint { get; }

            public SKFont Font { get; }

            public void Dispose ()
            {
                Font.Dispose ();
                Paint.Dispose ();
            }
        }

        private static SKRect ToSKRect (Rectangle rect)
            => new (rect.Left, rect.Top, rect.Right, rect.Bottom);

        private static SKColor Blend (SKColor from, SKColor to, float amount)
        {
            amount = Math.Max (0f, Math.Min (1f, amount));

            byte r = (byte)(from.Red + ((to.Red - from.Red) * amount));
            byte g = (byte)(from.Green + ((to.Green - from.Green) * amount));
            byte b = (byte)(from.Blue + ((to.Blue - from.Blue) * amount));
            byte a = (byte)(from.Alpha + ((to.Alpha - from.Alpha) * amount));

            return new SKColor (r, g, b, a);
        }
    }

    internal static class SkRectExtensions
    {
        public static SKRect Deflate (this SKRect rect, float dx, float dy)
            => new (rect.Left + dx, rect.Top + dy, rect.Right - dx, rect.Bottom - dy);
    }
}
