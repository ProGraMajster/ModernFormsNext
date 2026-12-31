using System.Drawing;

namespace ModernFormsNext;

public sealed partial class CalendarHeatmap
{
    private int firstWeek, firstRow;

    /// <summary>Returns the rendered square in client device pixels.</summary>
    /// <param name="date">Date to locate.</param>
    /// <returns>Empty if outside the range or viewport.</returns>
    public Rectangle GetDayBounds(DateOnly date) => Grid.Bounds(date);

    /// <summary>Finds the date under a pointer.</summary>
    /// <param name="point">Client device pixels, as supplied by mouse events.</param>
    /// <returns>Null for gaps, captions, padding or outside the client.</returns>
    public DateOnly? HitTestDate(Point point) => Grid.Hit(point);

    internal DayGrid Grid
    {
        get
        {
            var area = ClientRectangle;
            int side = Math.Max(1, LogicalToDeviceUnits(cellSize));
            int pitch = side + LogicalToDeviceUnits(gap);
            int font = Math.Max(1, LogicalToDeviceUnits(CurrentStyle.GetFontSize()));
            bool across = orientation == Orientation.Horizontal;
            int left = (across ? weekdays : months) && area.Width >= 4 * font + side ? 4 * font : 0;
            int top = (across ? months : weekdays) && area.Height >= 2 * font + side ? 2 * font : 0;
            int bottom = legend && area.Height >= top + side + 2 * font ? 2 * font : 0;
            int width = area.Width - left, height = area.Height - top - bottom;
            int weekStart = (int)(firstDay ?? culture.DateTimeFormat.FirstDayOfWeek);
            // Keep padding as virtual day numbers, including negative days before year one.
            int origin = start.DayNumber - ((int)start.DayOfWeek + 7 - weekStart) % 7;
            int total = (end.DayNumber - origin) / 7 + 1;
            int Capacity(int length) => length < side ? 0 : 1 + (length - side) / pitch;
            int weeks = Math.Min(Math.Min(total, 104), Capacity(across ? width : height));
            int rows = Math.Min(7, Capacity(across ? height : width));
            int focus = cursor.DayNumber - origin;
            static int Reveal(int offset, int target, int count, int total) =>
                count == 0 ? 0 : Math.Clamp(offset, Math.Max(0, target - count + 1), Math.Min(target, total - count));
            firstWeek = Reveal(firstWeek, focus / 7, weeks, total);
            firstRow = Reveal(firstRow, focus % 7, rows, 7);
            return new(area, left, top, bottom, side, pitch, font, across, RightToLeft == RightToLeft.Yes,
                start.DayNumber, end.DayNumber, origin + firstWeek * 7 + firstRow, weeks, rows, (weekStart + firstRow) % 7);
        }
    }

    internal readonly record struct DayGrid(Rectangle Area, int Left, int Top, int Bottom, int Side, int Pitch,
        int Font, bool Across, bool Rtl, int Start, int End, int Origin, int Weeks, int Days, int FirstDay)
    {
        internal int Columns => Across ? Weeks : Days;
        internal int Rows => Across ? Days : Weeks;
        internal DateOnly? At(int column, int row)
        {
            if ((uint)column >= Columns || (uint)row >= Rows) return null;
            if (Rtl) column = Columns - 1 - column;
            int n = Origin + (Across ? column * 7 + row : row * 7 + column);
            return n >= Start && n <= End ? DateOnly.FromDayNumber(n) : null;
        }

        internal Rectangle Square(int week, int day)
        {
            int x = Left + (Across ? week : day) * Pitch;
            int y = Top + (Across ? day : week) * Pitch;
            return new(Rtl ? Area.Right - x - Side : Area.X + x, Area.Y + y, Side, Side);
        }

        internal Rectangle Bounds(DateOnly date)
        {
            int n = date.DayNumber - Origin;
            return date.DayNumber < Start || date.DayNumber > End || n < 0 || n / 7 >= Weeks || n % 7 >= Days
                ? Rectangle.Empty : Square(n / 7, n % 7);
        }

        internal DateOnly? Hit(Point point)
        {
            int x = (Rtl ? Area.Right - 1 - point.X : point.X - Area.X) - Left;
            int y = point.Y - Area.Y - Top;
            if (x < 0 || y < 0 || x % Pitch >= Side || y % Pitch >= Side) return null;
            return At(Rtl ? Columns - 1 - x / Pitch : x / Pitch, y / Pitch);
        }
    }
}
