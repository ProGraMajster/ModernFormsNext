using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Virtualization;

namespace ModernFormsNext;

public sealed partial class RecordComparisonView
{
    /// <inheritdoc/>
    protected override Size DefaultSize => new(480, 360);

    private bool stacked;
    private int line, target;

    private void UpdateMetrics()
    {
        if (list is null || list.IsDisposed || IsDisposed || Disposing) return;
        line = Math.Max(24, (int)Math.Ceiling(CurrentStyle.GetFontSize() * CurrentStyle.GetLineHeight() * 1.5) + 4);
        target = Math.Max(48, line + 6);
        if (details is { } panel) panel.Toolbar.Height = target;
        double heading = Math.Max(TextMeasurer.MeasureText(labels.Before, this).Width,
            TextMeasurer.MeasureText(labels.After, this).Width) / Scaling;
        stacked = Width < Math.Max(560, 2 * (heading + line * 6 + 32));
        list.ItemSize = new Size(1, (stacked ? 6 : 4) * line + 2 * target + 28);
    }

    /// <inheritdoc/>
    protected override void OnResize(EventArgs e) { base.OnResize(e); UpdateMetrics(); }

    /// <inheritdoc/>
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); UpdateMetrics(); }

    /// <inheritdoc/>
    protected override void OnDpiChanged(EventArgs e) { base.OnDpiChanged(e); UpdateMetrics(); }

    /// <inheritdoc/>
    protected internal override void OnThemeChanged(EventArgs e) { base.OnThemeChanged(e); UpdateMetrics(); }

    internal enum FieldAction { Keep, Use, Details }

    internal sealed class ReviewList : CollectionView, IItemContainerFactory<Control>
    {
        private readonly RecordComparisonView review;

        internal ReviewList(RecordComparisonView review)
        {
            this.review = review;
            ItemTemplate = this;
        }

        Control IItemContainerFactory<Control>.CreateContainer() => new Field(review);
        void IItemContainerFactory<Control>.PrepareContainer(Control container, int index)
            => ((Field)container).Bind(Item(index));
        void IItemContainerFactory<Control>.ClearContainer(Control container, int previousIndex)
            => ((Field)container).Bind(null);
        void IItemContainerFactory<Control>.DiscardContainer(Control container) => container.Dispose();

        private RecordComparisonRow Item(int index) => (RecordComparisonRow)GetItem(index)!;
        internal string Describe(int index) => review.Describe(Item(index));
        internal bool Editable(int index) => Item(index).AllowChoice;
        internal string Caption(FieldAction action) => action switch
        {
            FieldAction.Details => review.labels.Details,
            FieldAction.Keep => review.labels.Keep,
            _ => review.labels.Use
        };

        internal bool Chosen(int index, FieldAction action) => action != FieldAction.Details &&
            review.Choice(Item(index)) == (action == FieldAction.Keep ? RecordChoice.Keep : RecordChoice.Use);

        internal Rectangle ActionBounds(int index, FieldAction action)
            => GetItemContainer(index) is Field field ? field.ActionBounds(action) : Rectangle.Empty;

        internal bool Apply(int index, FieldAction? action)
        {
            if (IsDisposed || !Visible || !Enabled || review.IsDisposed || review.Disposing ||
                (uint)index >= (uint)ItemCount) return false;
            var row = Item(index);
            if (!review.byKey.TryGetValue(row.Key, out var position) || !ReferenceEquals(review.rows[position.All], row))
                return false;
            if (action == FieldAction.Details) return review.OpenDetails(index, row);
            RecordChoice? choice = action switch
            {
                FieldAction.Keep => RecordChoice.Keep,
                FieldAction.Use => RecordChoice.Use,
                _ => null
            };
            return row.AllowChoice && (review.Choice(row) == choice || review.TryChoose(row.Key, choice));
        }

        protected override void OnItemKeyDown(KeyEventArgs e)
        {
            int index = GetFocusedItemIndex();
            // A recycled row can hand focus back to the list while its old selection
            // remains offscreen. Only a focused field accepts a decision shortcut.
            if (!e.Handled && !e.Control && !e.Alt && !e.Shift && index >= 0 &&
                e.KeyCode is Keys.K or Keys.U or Keys.Delete or Keys.Enter)
            {
                e.Handled = e.KeyCode switch
                {
                    Keys.Enter => Apply(index, FieldAction.Details),
                    Keys.K => Apply(index, FieldAction.Keep),
                    Keys.U => Apply(index, FieldAction.Use),
                    _ => Apply(index, null)
                };
                return;
            }
            base.OnItemKeyDown(e);
        }
    }

    private sealed class Field : Control
    {
        private readonly RecordComparisonView review;
        private RecordComparisonRow? row;
        private FieldAction? pressed;
        private int pointer;
        private long binding;

        internal Field(RecordComparisonView review)
        {
            this.review = review;
            Style.ParentStyle = review.Style;
            TabStop = false;
            Margin = Padding.Empty;
            AccessibilityView = AccessibilityView.Hidden;
        }

        internal void Bind(RecordComparisonRow? item)
        {
            binding++;
            pressed = null;
            row = item;
            if (Capture) Capture = false;
            Invalidate();
        }

        internal Rectangle ActionBounds(FieldAction choice)
        {
            var box = ClientRectangle;
            int gap = LogicalToDeviceUnits(8);
            int width = Math.Max(0, (box.Width - 3 * gap) / 2);
            int height = LogicalToDeviceUnits(review.target);
            if (choice == FieldAction.Details)
                return new(box.Left + gap, box.Bottom - 2 * (height + gap), Math.Max(0, box.Width - 2 * gap), height);
            return new(box.Left + gap + (choice == FieldAction.Keep ? 0 : width + gap),
                box.Bottom - gap - height, width, height);
        }

        private FieldAction? Hit(Point point)
            => ActionBounds(FieldAction.Details).Contains(point) ? FieldAction.Details :
                row?.AllowChoice != true ? null :
                ActionBounds(FieldAction.Keep).Contains(point) ? FieldAction.Keep :
                ActionBounds(FieldAction.Use).Contains(point) ? FieldAction.Use : null;

        protected override void OnMouseDown(MouseEventArgs e)
        {
            pressed = e.Button == MouseButtons.Left && row is not null ? Hit(e.Location) : null;
            pointer = e.PointerId;
            base.OnMouseDown(e);
        }

        internal override void CancelPointerInteraction(int? pointerId = null)
        {
            if (pointerId is null || pointerId == pointer) pressed = null;
            base.CancelPointerInteraction(pointerId);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (pointer == e.PointerId) pressed = null;
            base.OnMouseUp(e);
        }

        protected override void OnClick(MouseEventArgs e)
        {
            // Selection and ItemInvoked can replace or recycle this very control synchronously.
            long version = binding;
            var action = pressed;
            var lifetime = new AccessibilityControlLifetime(this);
            pressed = null;
            base.OnClick(e);
            if (action.HasValue && lifetime.IsCurrent && e.Button == MouseButtons.Left && pointer == e.PointerId &&
                version == binding && row is not null && !IsDisposed && Enabled && Visible &&
                Hit(e.Location) == action && Parent is ReviewList owner &&
                owner.TryGetCurrentItemIndex(this, out int index) && ReferenceEquals(owner.GetAccessibilityItem(index), row))
                owner.Apply(index, action.Value);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (row is not { } item) return;
            var box = ClientRectangle;
            int gap = LogicalToDeviceUnits(8);
            int width = Math.Max(0, box.Width - 2 * gap);
            if (width < 2) return;
            int half = Math.Max(1, (width - gap) / 2);
            var labels = review.labels;
            var decision = review.Choice(item);
            void TextAt(string text, int slot, int x, int size)
            {
                int y = gap + LogicalToDeviceUnits(review.line * slot);
                e.Canvas.DrawText(text, new(box.Left + gap + x, box.Top + y, size, LogicalToDeviceUnits(review.line)),
                    this, ContentAlignment.MiddleLeft, maxLines: 1, ellipsis: true);
            }
            TextAt(item.Label, 0, 0, width);
            TextAt(labels.Status(item.Kind), 1, 0, width);
            int side = review.stacked ? width : half;
            int offset = review.stacked ? 0 : half + gap;
            int after = review.stacked ? 4 : 2;
            TextAt(labels.Before, 2, 0, side);
            TextAt(labels.Display(item.Before), 3, 0, side);
            TextAt(labels.After, after, offset, side);
            TextAt(labels.Display(item.After), after + 1, offset, side);
            DrawChoice(FieldAction.Details);
            if (item.AllowChoice)
            {
                DrawChoice(FieldAction.Keep);
                DrawChoice(FieldAction.Use);
            }
            e.Canvas.FillRectangle(new Rectangle(box.Left, box.Bottom - 1, box.Width, 1), Theme.BorderLowColor);
            if (Focused) e.Canvas.DrawFocusRectangle(box, 1);

            void DrawChoice(FieldAction choice)
            {
                var bounds = ActionBounds(choice);
                if (bounds.Width <= 0) return;
                bool chosen = choice != FieldAction.Details &&
                    decision == (choice == FieldAction.Keep ? RecordChoice.Keep : RecordChoice.Use);
                e.Canvas.DrawRectangle(bounds, chosen ? CurrentStyle.GetForegroundColor() : Theme.BorderHighColor, chosen ? LogicalToDeviceUnits(2) : 1);
                e.Canvas.DrawText((chosen ? "✓ " : "") + review.list.Caption(choice), bounds, this,
                    ContentAlignment.MiddleCenter, maxLines: 1, ellipsis: true);
            }
        }
    }
}
