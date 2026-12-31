using System.Drawing;
using ModernFormsNext.Accessibility;

namespace ModernFormsNext;

public sealed partial class PieMenu
{
    private int Hit(RingLayout layout, Point point, int previous = None)
        => layout.Hit(point, Sectors, Normalize(StartAngle), Current.Count, previous);

    private bool Owns(MouseEventArgs e) => press is { } p && p.Id == e.PointerId && p.Kind == e.PointerKind;

    /// <inheritdoc/>
    protected override void OnMouseDown(MouseEventArgs e)
    {
        long token = revision;
        base.OnMouseDown(e);
        if (press != null) return;
        if (e.Button != MouseButtons.Left || token != revision || !Active || invoking || !Capture)
        {
            Capture = false;
            return;
        }
        // Freeze both painting and picking. A resize cannot turn a stationary release
        // into a different command, even if the anchor would now be clamped differently.
        var layout = Measure();
        int action = Hit(layout, e.Location);
        // Disabled footer buttons remain identifiable to accessibility hit tests,
        // but must not claim a gesture or erase the keyboard selection.
        if (action < None && !layout.CanUseFooter(action, Current.Count))
        {
            Capture = false;
            return;
        }
        press = new(e.PointerId, e.PointerKind, layout, DeviceDpi, action);
        Preview(action);
    }

    /// <inheritdoc/>
    protected override void OnMouseMove(MouseEventArgs e)
    {
        long token = revision;
        base.OnMouseMove(e);
        if (token != revision || !Active || (press != null && !Owns(e))) return;
        if (press != null && !Capture) { CancelPress(); return; }
        var view = Display;
        int action = Hit(view, e.Location, preview);
        if (action < None && !view.CanUseFooter(action, Current.Count))
        {
            if (press != null) Preview(None);
            return;
        }
        Preview(action);
    }

    /// <inheritdoc/>
    protected override void OnMouseLeave(EventArgs e)
    {
        if (press == null) Preview(None);
        base.OnMouseLeave(e);
    }

    // The shared dispatch normally drops capture before MouseUp. A secondary contact
    // must not release the primary one, and a lost capture must not be treated as Up.
    internal override void ReleasePointerCapture(MouseEventArgs e)
    {
        if (press != null && (!Owns(e) || e.Button != MouseButtons.Left)) return;
        if (press != null && !Capture) CancelPress();
        base.ReleasePointerCapture(e);
    }

    /// <inheritdoc/>
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (!Owns(e) || e.Button != MouseButtons.Left) { base.OnMouseUp(e); return; }
        var gesture = press!;
        var held = Display;
        press = null;
        long token = revision;
        int raw = Hit(held, e.Location);
        int target = Hit(held, e.Location, preview);
        // Hysteresis cannot make a disabled neighbor a shortcut for an enabled item.
        if (raw >= 0 && !Current[raw].Enabled) target = None;
        Preview(None);
        Invalidate();
        base.OnMouseUp(e);
        if (token != revision || press != null || !Active || !new Rectangle(Point.Empty, ScaledSize).Contains(e.Location)) return;
        // Footer actions require a click on the same button, never a drag out of a ring.
        if ((target < None || gesture.Action < None) && target != gesture.Action) return;
        Accept(target, e);
    }

    internal override void CancelPointerInteraction(int? pointerId = null)
    {
        if (pointerId != null && press != null && press.Id != pointerId) return;
        revision++;
        CancelPress();
        base.CancelPointerInteraction(pointerId);
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        long token = revision;
        base.OnKeyDown(e);
        if (token != revision || e.Handled || !Active || invoking || e.Alt || e.Control) return;
        if (press != null)
        {
            if (e.KeyCode == Keys.Escape) { CancelPointerInteraction(); e.Handled = true; }
            return;
        }
        int count = Current.Count;
        int index = preview;
        bool rtl = RightToLeft == RightToLeft.Yes;
        switch (e.KeyCode)
        {
            case Keys.F2: Accept(Toggle); break;
            case Keys.Back:
            case Keys.Escape: Back(); break;
            case Keys.Enter:
            case Keys.Space: Accept(preview); break;
            case Keys.Home: Move(0); break;
            case Keys.End: Move(count - 1); break;
            case Keys.Down:
            case Keys.Up:
            case Keys.Left:
            case Keys.Right:
                bool advance = e.KeyCode == Keys.Down || e.KeyCode == (rtl ? Keys.Left : Keys.Right);
                if (count > 0) Move(index < 0 ? (advance ? 0 : count - 1) : (index + (advance ? 1 : count - 1)) % count);
                break;
            default: return;
        }
        e.Handled = true;
    }

    private void Move(int index)
    {
        if ((uint)index >= Current.Count) return;
        if (!Measure().List && Sectors[index].Span <= 0) ListMode = true;
        Preview(index);
    }

    private void Back()
    {
        if (level.Parent is not { } parent) { Close(); return; }
        var child = level;
        level = parent;
        ItemsChanged();
        Move(Current.IndexOf(child));
        NotifyAccessibilityClients(AccessibleEvents.Reorder);
    }

    private bool Accept(int index, MouseEventArgs? e = null)
    {
        if (!Active || invoking || press != null || !Attached(level)) return false;
        if (index < None && !Display.CanUseFooter(index, Current.Count)) return false;
        switch (index)
        {
            case Toggle: ListMode = !ListMode; return true;
            case Return: Back(); return true;
            case Previous:
            case Next:
                var layout = Measure();
                if (!layout.List || Current.Count == 0) return false;
                int page = Math.Clamp(layout.Top + (index == Next ? layout.Rows : -layout.Rows),
                    0, Math.Max(0, Current.Count - layout.Rows));
                Preview(page, page);
                return true;
        }
        if ((uint)index >= Current.Count || Current[index] is MenuSeparatorItem || !Current[index].Enabled)
            return false;
        var item = Current[index];
        long token = revision;
        bool CurrentSelection() => token == revision && Active && item.Parent == level &&
            item.Enabled && Attached(level);
        invoking = true;
        try
        {
            if (Selecting != null)
            {
                var request = new PieMenuSelectingEventArgs(item);
                Selecting.Invoke(this, request);
                if (request.Cancel || !CurrentSelection()) return false;
            }
            if (item.HasItems)
            {
                level = item;
                ItemsChanged();
                NotifyAccessibilityClients(AccessibleEvents.Reorder);
                return true;
            }
            item.InvokeSector(e ?? new MouseEventArgs(MouseButtons.Left, 1, 0, 0, Point.Empty), CurrentSelection);
            if (CurrentSelection()) Close();
            return true;
        }
        finally { invoking = false; }
    }
}
