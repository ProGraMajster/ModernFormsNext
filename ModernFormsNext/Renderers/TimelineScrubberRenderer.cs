using System.Drawing;
using ModernFormsNext.WindowKit;
using ModernFormsNext.WindowKit.Platform;

namespace ModernFormsNext.Renderers;

/// <summary>Draws the visible portion of a timeline using bounded tick and marker groups.</summary>
public sealed class TimelineScrubberRenderer : Renderer<TimelineScrubber>
{
    /// <inheritdoc/>
    protected override void Render(TimelineScrubber control, PaintEventArgs e)
    {
        int w = control.ScaledWidth, h = control.ScaledHeight;
        if (w < 4 || h < 4) return;
        var axis = control.Geometry;
        int D(int units) => Math.Max(1, control.LogicalToDeviceUnits(units));
        int y = h / 2;
        bool contrast = AvaloniaGlobals.GetService<IPlatformSettings>()?.GetColorValues().ContrastPreference == ColorContrastPreference.High;
        var ink = control.Enabled ? control.CurrentStyle.GetForegroundColor() : Theme.ForegroundDisabledColor;
        var accent = contrast || !control.Enabled ? ink : Theme.AccentColor;
        e.Canvas.FillRectangle(new Rectangle(axis.Margin, y, axis.Width, D(2)), ink);

        // Advance by a pixel bucket, never by the number of overlapping source points.
        var points = control.Markers;
        int stop = control.Bound(axis.Last, true);
        int gap = Math.Max(D(9), axis.Width / 512 + 1);
        for (int i = control.Bound(axis.First); i < stop;)
        {
            var item = points[i];
            int x = axis.Pixel(item.Time.Ticks);
            long nextTime = axis.Time((int)Math.Clamp((long)x + (axis.Reverse ? -gap : gap), 0, w));
            int next = Math.Min(stop, control.Bound(nextTime, true));
            int width = next > i + 1 ? D(6) : D(3);
            var color = contrast || !control.Enabled ? ink : item.Color ?? accent;
            e.Canvas.FillRectangle(new Rectangle(x - width / 2, h / 4, width, Math.Max(1, h / 5)), color);
            i = next;
        }
        string? caption = null;
        if (control.SelectedMarker is { } selected && selected.Time >= control.VisibleStart && selected.Time <= control.VisibleEnd)
        {
            int x = axis.Pixel(selected.Time.Ticks);
            e.Canvas.DrawRectangle(new Rectangle(x - D(5), h / 4, D(10), Math.Max(1, h / 5)), ink);
            caption = selected.Label ?? selected.Id;
        }
        if (control.SelectionEnabled)
        {
            long first = control.Display(TimelinePart.Start), last = control.Display(TimelinePart.End);
            int a = axis.Pixel(first), b = axis.Pixel(last);
            if (a != b) e.Canvas.FillRectangle(new Rectangle(Math.Min(a, b), y, Math.Abs(a - b), D(5)), accent);
            Handle(TimelinePart.Start, first, a, (int)(h * 7L / 10));
            Handle(TimelinePart.End, last, b, (int)(h * 9L / 10));
        }
        void Handle(TimelinePart part, long time, int x, int cy)
        {
            if (time < axis.First || time > axis.Last) return;
            e.Canvas.DrawLine(x, y, x, cy, ink);
            var box = new Rectangle(x - D(7), cy - D(5), D(14), D(10));
            e.Canvas.FillRectangle(box, control.Active == part ? accent : Theme.ControlMidColor);
            e.Canvas.DrawRectangle(box, ink);
        }
        long playhead = control.Display(TimelinePart.Position);
        if (playhead >= axis.First && playhead <= axis.Last)
        {
            int x = axis.Pixel(playhead);
            e.Canvas.FillRectangle(new Rectangle(x - D(2), h / 3, D(4), Math.Max(1, h / 4)), accent);
            e.Canvas.FillRectangle(new Rectangle(x - D(6), h / 3, D(12), D(7)), ink);
        }
        if (control.Selected && control.ShowFocusCues)
            e.Canvas.DrawRectangle(new Rectangle(0, 0, w - 1, h - 1), ink);

        int slots = Math.Clamp(axis.Width / D(Math.Max(92, control.Style.GetFontSize() * 10)), 1, 32);
        if (axis.Length < slots) slots = checked((int)axis.Length + 1);
        long stamp = control.Revision;
        for (int i = 0; i < slots; i++)
        {
            long ticks = slots == 1 ? axis.First : checked((long)(axis.First + axis.Length * i / (slots - 1)));
            string text = i == slots / 2 && caption != null ? caption : control.FormatTick(TimeSpan.FromTicks(ticks));
            if (!control.Current(stamp)) return;
            int x = axis.Pixel(ticks);
            int width = w / slots;
            e.Canvas.DrawLine(x, y - D(5), x, y, ink);
            int column = axis.Reverse ? slots - i - 1 : i;
            var align = column == 0 ? ContentAlignment.MiddleLeft :
                column == slots - 1 ? ContentAlignment.MiddleRight : ContentAlignment.MiddleCenter;
            e.Canvas.DrawText(text, new Rectangle(column * width, 0, width, Math.Max(1, h / 4)),
                control, align, maxLines: 1, ellipsis: true);
        }
    }
}
