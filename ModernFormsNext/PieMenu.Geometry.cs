using System.Drawing;

namespace ModernFormsNext;

public sealed partial class PieMenu
{
    // Logical angles increase clockwise. Mirroring the x coordinate preserves the same
    // half-open boundary rule in RTL, including at the seam of a complete circle.
    internal readonly record struct Sector(double Start, double End)
    {
        internal double Span => End - Start;
    }

    internal static double Normalize(double angle)
    {
        double remainder = angle % 360;
        return remainder < 0 ? remainder + 360 : remainder;
    }

    internal static Sector[] Divide(MenuItemCollection items, double sweep, double gap)
    {
        if (items.Count > MaxSectors) return [];
        var result = new Sector[items.Count];
        double total = 0;
        int count = 0;
        foreach (var item in items)
        {
            if (Weight(item) <= 0) continue;
            total += Weight(item);
            count++;
        }
        if (count == 0) return result;
        // Half a gap at each endpoint keeps a ring's seam identical to every other gap.
        double space = Math.Max(0, sweep - count * gap);
        double sum = 0;
        int ordinal = 0;
        for (int i = 0; i < items.Count; i++)
        {
            double weight = Weight(items[i]);
            if (weight <= 0) continue;
            double start = space * (sum / total) + ordinal * gap + gap / 2;
            sum += weight;
            double end = space * (sum / total) + ordinal++ * gap + gap / 2;
            result[i] = new(start, end);
        }
        return result;

        static double Weight(MenuItem item) => item switch
        {
            MenuSeparatorItem => 0,
            PieMenuItem sector => sector.Weight,
            _ => 1
        };
    }

    internal readonly record struct RingLayout(int Width, int Height, Point Center, int Inner, int Outer,
        bool Rtl, bool List, int Row, int Rows, int Top, int Footer)
    {
        internal bool ForcedList { get; init; }

        internal bool CanUseFooter(int action, int count) => action switch
        {
            Toggle => !ForcedList,
            Previous => List && Top > 0,
            Next => List && Top < count - Rows,
            Return => true,
            _ => false
        };

        internal int Hit(Point point, Sector[] sectors, double start, int count, int previous = -1)
        {
            if (point.X < 0 || point.X >= Width || point.Y < 0 || point.Y >= Height) return None;
            if (point.Y >= Footer)
            {
                int x = Rtl ? Width - 1 - point.X : point.X;
                int action = Toggle - (int)((long)x * 4 / Width);
                return !List && action is Previous or Next ? None : action;
            }
            if (List)
            {
                int row = point.Y / Row;
                return row < Rows && row + Top < count ? row + Top : None;
            }
            double xDelta = (double)point.X - Center.X;
            double yDelta = (double)point.Y - Center.Y;
            double squared = xDelta * xDelta + yDelta * yDelta;
            if (squared < (double)Inner * Inner || squared >= (double)Outer * Outer || squared == 0) return None;
            double angle = Normalize(Math.Atan2(yDelta, Rtl ? -xDelta : xDelta) * (180 / Math.PI) - start);
            for (int i = 0; i < sectors.Length; i++)
            {
                var sector = sectors[i];
                if (angle < sector.Start || angle >= sector.End) continue;
                // Sticky preview only across adjacent sectors. A gap or dead zone always clears it.
                if ((uint)previous < sectors.Length && previous != i)
                {
                    var old = sectors[previous];
                    double margin = Math.Min(3, sector.Span / 3);
                    if ((Normalize(old.End - sector.Start) == 0 && angle - sector.Start < margin) ||
                        (Normalize(old.Start - sector.End) == 0 && sector.End - angle < margin))
                        return previous;
                }
                return i;
            }
            return None;
        }

        internal Rectangle Button(int action)
        {
            int index = Toggle - action;
            // Mirror the rounded edges, not the ordinal. Odd widths allocate the
            // remainder to different buttons when the rounding order is reversed.
            int left = (int)(((long)Width * index + 3) / 4);
            int right = (int)(((long)Width * (index + 1) + 3) / 4);
            return Rtl ? Rectangle.FromLTRB(Width - right, Footer, Width - left, Height)
                : Rectangle.FromLTRB(left, Footer, right, Height);
        }

        internal RingLayout Rescale(int from, int to)
        {
            if (from == to) return this;
            int Scale(int pixels) => (int)Math.Round((double)pixels * to / from);
            return new(Scale(Width), Scale(Height), new(Scale(Center.X), Scale(Center.Y)),
                Scale(Inner), Scale(Outer), Rtl, List, Math.Max(1, Scale(Row)), Rows, Top, Scale(Footer)) { ForcedList = ForcedList };
        }
    }

    private RingLayout Measure()
    {
        var size = ScaledSize;
        int width = Math.Max(0, size.Width), height = Math.Max(0, size.Height);
        int row = Math.Max(1, LogicalToDeviceUnits(Math.Max(40, CurrentStyle.GetFontSize() + 16)));
        int footer = height - Math.Min(height / 2, row);
        int radius = Math.Min(LogicalToDeviceUnits(OuterRadius), Math.Min(width, footer) / 2);
        int inner = LogicalToDeviceUnits(InnerRadius);
        var center = anchor is Point p ? new Point(LogicalToDeviceUnits(p.X), LogicalToDeviceUnits(p.Y)) :
            new Point(width / 2, footer / 2);
        center = new(Math.Clamp(center.X, radius, width - radius), Math.Clamp(center.Y, radius, footer - radius));
        int rows = Math.Clamp(footer / row, 1, MaxSectors);
        int top = Math.Clamp(first, 0, Math.Max(0, Current.Count - rows));
        if (preview >= 0) top = Math.Clamp(top, Math.Max(0, preview - rows + 1), preview);
        bool forced = radius <= inner || Current.Count > MaxSectors || !Sectors.Any(s => s.Span > 0);
        return new(width, height, center, inner, radius, RightToLeft == RightToLeft.Yes, ListMode || forced,
            Math.Max(1, Math.Min(row, footer)), rows, top, footer) { ForcedList = forced };
    }
}
