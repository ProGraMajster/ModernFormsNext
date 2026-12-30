using System;
using System.Drawing;
using System.Linq;

namespace ModernFormsNext;

public partial class MenuDropDown
{
    private Rectangle previousButton;
    private Rectangle nextButton;
    private int pressedPage;
    private int currentPage;
    private int lastPage;
    private int[] pages = [];
    private Size[] sizes = [];
    private double measuredScale;

    private void LayoutToolbarRows()
    {
        // Item/typography changes dismiss the popup. Reuse the same measurements for
        // subsequent paints and page changes during this showing.
        if (!Visible || sizes.Length != Items.Count || measuredScale != Scaling) {
            sizes = Items.Select(i => i.GetPreferredSize(Size.Empty)).ToArray();
            measuredScale = Scaling;
        }
        var border = CurrentStyle.Border;
        int vertical = LogicalToDeviceUnits(border.Top.GetWidth()) + LogicalToDeviceUnits(border.Bottom.GetWidth());
        width = sizes.Max(s => s.Width) + LogicalToDeviceUnits(border.Left.GetWidth()) + LogicalToDeviceUnits(border.Right.GetWidth());
        height = vertical;
        for (int i = 0; i < Items.Count; i++) {
            var margin = Items[i].Margin;
            height += sizes[i].Height + Math.Max(0, margin.Vertical);
        }
        // Show first measures the desired window. Only the backend knows how much
        // space is actually available after positioning, DPI conversion and clipping.
        if (!Visible) return;
        var viewport = ClientRectangle;
        int band = 0;
        if (height - vertical > viewport.Height) {
            int room = Math.Max(0, (viewport.Height - sizes.Max(s => s.Height)) / 2);
            band = Math.Min(LogicalToDeviceUnits(30), Math.Min(viewport.Height / 3, Math.Max(room, LogicalToDeviceUnits(8))));
        }
        previousButton = new Rectangle(viewport.Left, viewport.Top, viewport.Width, band);
        nextButton = new Rectangle(viewport.Left, viewport.Bottom - band, viewport.Width, band);
        viewport.Inflate(0, -band);
        if (pages.Length != Items.Count) pages = new int[Items.Count];
        Array.Fill(pages, -1);
        int page = 0, y = viewport.Top;
        int separator = -1;
        for (int i = 0; i < Items.Count; i++) {
            var item = Items[i];
            item.SetBounds(0, 0, 0, 0);
            if (item is MenuSeparatorItem) {
                if (y > viewport.Top) separator = i;
                continue;
            }
            int gap = separator < 0 ? 0 : sizes[separator].Height;
            int row = Math.Min(viewport.Height, sizes[i].Height);
            int margin = Math.Clamp(item.Margin.Vertical, 0, Math.Max(0, viewport.Height - row));
            if (y > viewport.Top && y + gap + row + margin > viewport.Bottom) {
                page++;
                y = viewport.Top;
                gap = 0;
            }
            pages[i] = page;
            if (currentPage == page && viewport.Width > 0 && row > 0) {
                if (gap > 0) Items[separator].SetBounds(viewport.Left, y, viewport.Width, gap);
                // Reduce margins before sacrificing a command's entire hit area.
                int spare = Math.Max(0, viewport.Width - sizes[i].Width);
                int left = Math.Clamp(item.Margin.Left, 0, spare);
                int right = Math.Clamp(item.Margin.Right, 0, spare - left);
                item.SetBounds(viewport.Left + left, y + gap + Math.Clamp(item.Margin.Top, 0, margin),
                    viewport.Width - left - right, row);
            }
            y += gap + row + margin;
            separator = -1;
        }
        lastPage = page;
        if (currentPage > lastPage) {
            currentPage = lastPage;
            LayoutToolbarRows();
        }
    }

    /// <inheritdoc/>
    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (Visible && RootItem.Toolbar is { AllowOverflow: true } && Items.Count > 0) {
            CancelMenuPress();
            pressedPage = 0;
            LayoutToolbarRows();
        }
    }

    internal bool CanPage => Visible && lastPage > 0;

    internal bool Reveal(MenuItem item)
    {
        if (!CanPage) return !item.Bounds.IsEmpty;
        int index = Items.IndexOf(item);
        if (index < 0 || index >= pages.Length || pages[index] < 0) return false;
        MoveToPage(pages[index]);
        return !item.Bounds.IsEmpty;
    }

    private bool MoveToPage(int page)
    {
        if (!CanPage || page < 0 || page > lastPage || page == currentPage) return false;
        CancelMenuPress();
        pressedPage = 0;
        SetHover(null);
        foreach (var item in Items)
            if (item.IsDropDownOpened) item.HideDropDown();
        currentPage = page;
        LayoutToolbarRows();
        RootItem.Toolbar?.PageChanged(this);
        Invalidate();
        return true;
    }

    /// <inheritdoc/>
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!e.Handled && CanPage && e.Delta.Y != 0)
            e.Handled = MoveToPage(currentPage - Math.Sign(e.Delta.Y));
    }

    private int PageAt(Point location) => !CanPage ? 0 :
        previousButton.Contains(location) ? -1 : nextButton.Contains(location) ? 1 : 0;

    /// <inheritdoc/>
    protected override void OnMouseDown(MouseEventArgs e)
    {
        pressedPage = PageAt(e.Location);
        base.OnMouseDown(e);
    }

    private bool HandlePageClick(Point location)
    {
        int step = pressedPage;
        pressedPage = 0;
        if (step == 0) return false;
        if (step == PageAt(location)) MoveToPage(currentPage + step);
        return true;
    }

    internal void DrawPageButtons(PaintEventArgs e)
    {
        if (!CanPage) return;
        Draw(previousButton, ArrowDirection.Up, currentPage > 0);
        Draw(nextButton, ArrowDirection.Down, currentPage < lastPage);

        void Draw(Rectangle bounds, ArrowDirection direction, bool available)
        {
            e.Canvas.FillRectangle(bounds, Theme.ControlMidColor);
            var arrow = DrawingExtensions.CenterSquare(bounds, Math.Min(bounds.Height, e.LogicalToDeviceUnits(16)));
            ControlPaint.DrawArrowGlyph(e, arrow, available ? Theme.ForegroundColor : Theme.ForegroundDisabledColor, direction);
        }
    }
}
