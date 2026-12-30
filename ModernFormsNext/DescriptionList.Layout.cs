using System.ComponentModel;
using System.Drawing;
using ModernFormsNext.Layout;
using SkiaSharp;

namespace ModernFormsNext;

public sealed partial class DescriptionList
{
    private int columns, minimumColumnWidth = 280, gap = 8, labelPercent;
    private bool stacked, showColon, showBorder, showSeparators;
    private ContentAlignment valueAlignment = ContentAlignment.TopLeft;
    private readonly List<int> separators = [];
    private bool arranging;

    /// <summary>Gets or sets the optional heading. Null and empty suppress it.</summary>
    [DefaultValue("")]
    public string Title
    {
        get => heading.Text;
        set
        {
            Verify();
            if (Title == (value ?? "")) return;
            heading.Text = value ?? "";
            if (Title.Length == 0) Controls.Remove(heading);
            else if (heading.Parent == null) Controls.Insert(0, heading);
            PerformLayout();
        }
    }

    /// <summary>Gets or sets the requested columns, zero for automatic (default), otherwise 1–64.</summary>
    /// <remarks>Fixed counts also collapse when the minimum column width cannot fit.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside 0–64.</exception>
    [DefaultValue(0)]
    public int Columns { get => columns; set => SetNumber(ref columns, value, 0, 64); }

    /// <summary>Gets or sets the minimum logical width per column, 48–4096. Defaults to 280.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside 48–4096.</exception>
    [DefaultValue(280)]
    public int MinimumColumnWidth { get => minimumColumnWidth; set => SetNumber(ref minimumColumnWidth, value, 48, 4096); }

    /// <summary>Gets or sets the logical gap between rows, columns and field parts, 0–128. Defaults to 8.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside 0–128.</exception>
    [DefaultValue(8)]
    public int Gap { get => gap; set => SetNumber(ref gap, value, 0, 128); }

    /// <summary>Gets or sets the horizontal label share, zero for measured (default) or 1–99 percent.</summary>
    /// <remarks>Shares that cannot accommodate text switch to a stacked arrangement.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside 0–99.</exception>
    [DefaultValue(0)]
    public int LabelPercent { get => labelPercent; set => SetNumber(ref labelPercent, value, 0, 99); }

    /// <summary>Gets or sets whether labels always precede values vertically. Defaults to false.</summary>
    [DefaultValue(false)]
    public bool Stacked { get => stacked; set => Set(ref stacked, value); }

    /// <summary>Gets or sets whether a colon follows each visible caption. Defaults to false.</summary>
    [DefaultValue(false)]
    public bool ShowColon
    {
        get => showColon;
        set
        {
            Verify();
            if (showColon == value) return;
            showColon = value;
            foreach (var row in rows) row.Caption.Text = row.Field.Label + (value ? ":" : "");
            PerformLayout();
        }
    }

    /// <summary>Gets or sets whether to draw a one-unit outline. Defaults to false.</summary>
    [DefaultValue(false)]
    public bool ShowBorder { get => showBorder; set => Set(ref showBorder, value); }

    /// <summary>Gets or sets whether to separate rows with a line. Defaults to false.</summary>
    [DefaultValue(false)]
    public bool ShowSeparators { get => showSeparators; set => Set(ref showSeparators, value); }

    /// <summary>Gets or sets physical alignment for standard text values. Defaults to top left.</summary>
    /// <exception cref="InvalidEnumArgumentException">The alignment is undefined.</exception>
    [DefaultValue(ContentAlignment.TopLeft)]
    public ContentAlignment ValueAlignment
    {
        get => valueAlignment;
        set
        {
            if (!Enum.IsDefined(value)) throw new InvalidEnumArgumentException(nameof(value), (int)value, typeof(ContentAlignment));
            Set(ref valueAlignment, value);
        }
    }

    private void SetNumber(ref int storage, int value, int minimum, int maximum)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, minimum);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, maximum);
        Set(ref storage, value);
    }

    private void Set<T>(ref T storage, T value)
    {
        Verify();
        if (EqualityComparer<T>.Default.Equals(storage, value)) return;
        storage = value;
        PerformLayout();
        Invalidate();
    }

    private sealed class DetailsLayout : LayoutEngine
    {
        internal static readonly DetailsLayout Instance = new();

        private protected override bool LayoutCore(IArrangedElement container, LayoutEventArgs args)
        {
            var list = (DescriptionList)container;
            if (list.rows == null || list.retired) return false;
            var bounds = list.DisplayRectangle;
            int height;
            list.arranging = true;
            try { height = list.Arrange(bounds, true); }
            finally { list.arranging = false; }
            // The columns always fit their viewport. Publishing its old width as a minimum
            // would request a horizontal scrollbar when a vertical one first appears.
            CommonProperties.SetLayoutBounds(list, new(0, height));
            return list.AutoSize;
        }
    }

    /// <inheritdoc/>
    protected override void OnLayout(LayoutEventArgs e)
    {
        int width = DisplayRectangle.Width;
        base.OnLayout(e);
        // ScrollableControl commits chrome after the engine publishes content height.
        // Reconcile a changed viewport once, including removal of the last scrollbar.
        if (!retired && DisplayRectangle.Width != width) base.OnLayout(e);
    }

    /// <inheritdoc/>
    public override LayoutEngine LayoutEngine => DetailsLayout.Instance;

    /// <summary>Measures the wrapped record at a proposed logical width without moving children.</summary>
    /// <param name="proposedSize">Width constraint, or zero for the current width. Height is unconstrained.</param>
    /// <returns>The logical width and required height including padding and outline.</returns>
    /// <remarks>Use AutoSize inside a flow layout for a content-sized height. Use a bounded height
    /// and AutoScroll for a viewport. When the vertical scrollbar changes visibility, a second
    /// layout pass fits the columns to the committed viewport.</remarks>
    public override Size GetPreferredSize(Size proposedSize)
    {
        int width = proposedSize.Width is <= 0 or int.MaxValue ? Width : proposedSize.Width;
        return new(width, Arrange(new(0, 0, Math.Max(0, width - PresentationPadding.Horizontal), 0), false)
            + PresentationPadding.Vertical);
    }

    private int Arrange(Rectangle bounds, bool apply)
    {
        if (apply) separators.Clear();
        int inset = ShowBorder ? 2 : 0;
        int width = Math.Max(0, bounds.Width - 2 * inset);
        int count = Math.Clamp((width + Gap) / (MinimumColumnWidth + Gap), 1, Columns == 0 ? 64 : Columns);
        int rowGap = Math.Max(ShowSeparators ? 1 : 0, Gap);
        int y = bounds.Top + inset, col = 0, bottom = y;
        bool rtl = RightToLeft == RightToLeft.Yes;
        int measured = 0;
        if (Title.Length > 0)
        {
            int height = HeightFor(heading, width);
            Place(heading, 0, y, width, height);
            y += height + (rows.Count == 0 ? 0 : rowGap);
            bottom = y;
        }
        if (!Stacked && LabelPercent == 0)
            foreach (var row in rows)
                measured = Math.Max(measured, Natural(row.Caption) + (row.Field.Icon?.Width ?? 0));

        foreach (var row in rows)
        {
            if (retired) break;
            int span = row.Field.FullWidth ? count : Math.Min(count, row.Field.Span);
            if (col + span > count)
            {
                if (apply && ShowSeparators) separators.Add(bottom + rowGap / 2 - bounds.Top);
                y = bottom + rowGap;
                col = 0;
            }
            // Round shared edges, never each cell independently. The last edge consumes the remainder.
            int x = Edge(col);
            int cell = Edge(col + span) - Gap - x;
            col += span;
            int label = LabelPercent == 0 ? Math.Min(measured, cell / 2) : cell * LabelPercent / 100;
            int budget = Math.Max(40, row.Caption.CurrentStyle.GetFontSize() * 3);
            bool vertical = Stacked || label < Math.Min(budget, measured == 0 ? budget : measured)
                || label < (row.Field.Icon?.Width ?? 0) + 8 || cell - label - Gap < budget;
            if (vertical) label = cell;
            if (apply)
            {
                row.Caption.TextAlign = rtl ? ContentAlignment.TopRight : ContentAlignment.TopLeft;
                row.Caption.TextImageRelation = rtl ? TextImageRelation.TextBeforeImage : TextImageRelation.ImageBeforeText;
                if (row.Field.ContentFactory == null) ((Label)row.Value).TextAlign = ValueAlignment;
            }
            int captionHeight = HeightFor(row.Caption, Math.Max(1, label - (row.Field.Icon?.Width ?? 0) - 4));
            captionHeight = Math.Max(captionHeight, row.Field.Icon?.Height ?? 0);
            Place(row.Caption, x, y, label, captionHeight);
            int offset = vertical ? 0 : label + Gap;
            int valueY = vertical ? y + captionHeight + Gap : y;
            int valueWidth = cell - offset;
            int valueHeight = HeightFor(row.Value, valueWidth);
            int lineHeight = vertical ? valueHeight : Math.Max(captionHeight, valueHeight);
            Place(row.Value, x + offset, valueY, valueWidth, lineHeight);

            int end = valueY + lineHeight;
            if (row.Copy != null || row.Action != null)
            {
                int buttonX = 0, buttonY = end + Gap;
                foreach (var button in new[] { row.Copy, row.Action })
                {
                    if (button == null) continue;
                    int w = Math.Min(cell, Math.Max(48, Natural(button) + 24));
                    int h = Math.Max(44, TextHeight(button, w) + 12);
                    if (buttonX > 0 && buttonX + w > cell)
                    {
                        buttonY = end + Gap;
                        buttonX = 0;
                    }
                    Place(button, x + buttonX, buttonY, w, h);
                    end = Math.Max(end, buttonY + h);
                    buttonX += w + Gap;
                }
            }
            bottom = Math.Max(bottom, end);
        }
        return bottom - bounds.Top + inset;

        int Edge(int index) => (int)((long)index * (width + Gap) / count);

        void Place(Control control, int left, int top, int w, int h)
        {
            if (!apply || retired) return;
            int position = bounds.Left + inset + (rtl ? width - left - w : left);
            if (control.Bounds != new Rectangle(position, top, w, h))
                control.SetBounds(position, top, w, h);
        }
    }

    private static int Natural(Control control)
        => (int)Math.Ceiling(TextMeasurer.MeasureText(control.Text, control).Width / control.ScaleFactor.Width) + 2;

    private static int HeightFor(Control control, int width)
    {
        int height = TextHeight(control, width);
        return control is Label or Button ? Math.Max(height, control is Button ? 44 : 0)
            : Math.Max(height, control.GetPreferredSize(new(width, 0)).Height);
    }

    private static int TextHeight(Control control, int width)
    {
        int deviceWidth = Math.Max(1, control.LogicalToDeviceUnits(Math.Max(1, width - 2)));
        var size = TextMeasurer.MeasureText(control.Text, control, new(deviceWidth, int.MaxValue));
        return (int)Math.Ceiling(size.Height / control.ScaleFactor.Height) + 2;
    }

    /// <inheritdoc/>
    protected internal override void OnThemeChanged(EventArgs e)
    {
        base.OnThemeChanged(e);
        PerformLayout();
    }

    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (!ShowBorder && !ShowSeparators) return;
        using var paint = new SKPaint { Color = Theme.BorderLowColor, Style = SKPaintStyle.Stroke,
            StrokeWidth = Math.Max(1, e.LogicalToDeviceUnits(1)) };
        float edge = paint.StrokeWidth / 2;
        if (ShowBorder) e.Canvas.DrawRect(edge, edge, ScaledWidth - 2 * edge, ScaledHeight - 2 * edge, paint);
        if (ShowSeparators)
        {
            var viewport = DisplayRectangle;
            foreach (int offset in separators)
            {
                int y = e.LogicalToDeviceUnits(viewport.Top + offset);
                e.Canvas.DrawLine(e.LogicalToDeviceUnits(viewport.Left), y, e.LogicalToDeviceUnits(viewport.Right), y, paint);
            }
        }
    }
}
