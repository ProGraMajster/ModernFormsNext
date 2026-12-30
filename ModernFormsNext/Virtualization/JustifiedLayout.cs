using System.Drawing;

namespace ModernFormsNext.Virtualization;

// Only the host's arrange transaction can call user code. All geometry queries
// (including capture during a source notification) read the last complete index.
internal sealed class JustifiedLayout : VirtualizingLayout
{
    private double[]? ratios;
    private Rectangle[] cells = [];
    private readonly List<int> starts = [];
    private int fullWidth = -1, fullHeight, packedWidth = -1, height, publishedHeight;

    internal long MetadataReads { get; private set; }
    internal long ItemsPacked { get; private set; }
    internal void Invalidate() => ratios = null;
    // A collapsed viewport has no index to restore against. Keep the occurrence
    // pending until a positive usable width returns, even if scrollbars reset.
    internal bool Ready => ratios is not null && packedWidth > 0;

    internal bool Prepare(int count, Size available, int gutter, JustifiedLayoutOptions options,
        ItemsControl owner, long version)
    {
        if (ratios is null)
        {
            var values = new double[count];
            if (options.AspectRatio is { } lookup)
            {
                for (int i = 0; i < count; i++)
                {
                    MetadataReads++;
                    var ratio = lookup(i);
                    if (!owner.IsRatioLookupCurrent(version, count)) return false;
                    values[i] = ratio is >= 0.125 and <= 8 ? ratio.Value : 1;
                }
            }
            else Array.Fill(values, 1);
            ratios = values;
            fullWidth = packedWidth = -1;
        }

        // Decide overflow at the width WITHOUT a scrollbar. Narrowing an image
        // can shorten a row enough to remove the bar and cause endless toggling.
        if (fullWidth != available.Width)
        {
            Pack(available.Width, options);
            fullWidth = available.Width;
            fullHeight = height;
        }
        bool overflow = fullHeight > available.Height;
        int width = overflow ? Math.Max(0, fullWidth - gutter) : fullWidth;
        if (width != packedWidth) Pack(width, options);
        publishedHeight = overflow ? Math.Max(height, checked(available.Height + 1)) : height;
        return true;
    }

    private void Pack(int width, JustifiedLayoutOptions options)
    {
        packedWidth = -1;
        var values = ratios!;
        if (cells.Length != values.Length) cells = new Rectangle[values.Length];
        starts.Clear();
        height = 0;
        if (width > 0)
        {
            int gap = options.Spacing;
            for (int start = 0; start < cells.Length;)
            {
                starts.Add(start);
                if (start > 0) height = checked(height + gap);
                int end = start + 1;
                double sum = values[start];
                int room = width;
                while (end < cells.Length && sum * options.TargetHeight < room)
                {
                    double next = sum + values[end];
                    int remaining = room - gap;
                    // Leave one logical pixel per occurrence even for tiny target heights.
                    if (remaining < end - start + 1 || next * options.MinimumHeight > remaining) break;
                    if (next * options.TargetHeight > remaining &&
                        room / sum <= options.MaximumHeight &&
                        room / sum - options.TargetHeight < options.TargetHeight - remaining / next) break;
                    room = remaining;
                    sum = next;
                    end++;
                }
                double ideal = Math.Min(room / sum, end == cells.Length ? options.TargetHeight : options.MaximumHeight);
                int rowHeight = Math.Max(1, checked((int)Math.Round(ideal)));
                int used = 0;
                double edge = 0;
                for (int i = start; i < end; i++)
                {
                    // Round shared edges, not independent widths. This keeps every
                    // gutter exact and prevents accumulated rounding overflow.
                    edge += values[i] * ideal;
                    int right = (int)Math.Clamp(Math.Round(edge), used + 1, room - (end - i - 1));
                    cells[i] = new(used + (i - start) * gap, height, right - used, rowHeight);
                    used = right;
                }
                height = checked(height + rowHeight);
                start = end;
            }
            ItemsPacked += cells.Length;
        }
        packedWidth = width;
    }

    public override SizeF GetExtent(in VirtualizationContext context)
        => context.ItemCount == 0 ? SizeF.Empty : new(Math.Max(0, packedWidth), publishedHeight);

    public override RectangleF GetItemBounds(in VirtualizationContext context, int index)
    {
        ValidateIndex(context, index);
        return starts.Count != 0 && index < cells.Length ? cells[index] : Rectangle.Empty;
    }

    private int FirstRowAfter(double top)
    {
        int low = 0, high = starts.Count;
        while (low < high)
        {
            int mid = low + (high - low) / 2;
            if (cells[starts[mid]].Bottom <= top) low = mid + 1;
            else high = mid;
        }
        return low;
    }

    private int Start(int row) => row < starts.Count ? starts[row] : cells.Length;

    public override RealizedRange GetRealizedRange(in VirtualizationContext context)
    {
        if (context.Viewport.Height <= 0 || starts.Count == 0 || cells.Length != context.ItemCount)
            return RealizedRange.Empty;
        int first = FirstRowAfter(context.Viewport.Top);
        int last = FirstRowAfter(context.Viewport.Bottom);
        if (last < starts.Count && cells[starts[last]].Top < context.Viewport.Bottom) last++;
        return context.AddCache(Start(first), Start(last));
    }

    internal int Adjacent(int index, int direction)
    {
        if (index < 0) return 0;
        if (!Ready || starts.Count == 0 || index >= cells.Length) return index;
        int row = FirstRowAfter(cells[index].Top) + direction;
        if ((uint)row >= (uint)starts.Count) return index;
        static long Center(Rectangle cell) => (long)cell.Left + cell.Right;
        long center = Center(cells[index]);
        int low = Start(row), high = Start(row + 1) - 1;
        while (low < high)
        {
            int mid = low + (high - low) / 2;
            if (Center(cells[mid]) + Center(cells[mid + 1]) < 2 * center) low = mid + 1;
            else high = mid;
        }
        return low;
    }
}
