using System.Drawing;
using ModernFormsNext.Accessibility;

namespace ModernFormsNext;

public partial class StatusBar
{
    private StatusBarItem? hovered, focusedItem;
    private sealed record Press(int Id, PointerDeviceKind Kind, object Attachment, LayoutResult Layout);
    private Press? press;
    private long inputVersion;

    private void CancelPress()
    {
        press = null;
        inputVersion++;
    }

    internal override void CancelPointerInteraction(int? pointerId = null)
    {
        if (pointerId != null && press != null && press.Id != pointerId) return;
        CancelPress();
        base.CancelPointerInteraction(pointerId);
    }

    /// <inheritdoc/>
    protected override void OnLostFocus(EventArgs e)
    {
        CancelPress();
        base.OnLostFocus(e);
    }

    /// <inheritdoc/>
    protected override void OnLocationChanged(EventArgs e)
    {
        CancelPress();
        base.OnLocationChanged(e);
    }

    private ToolTip? tip;
    private Timer? timer;
    private ContextMenu? overflow;
    private Dictionary<StatusBarItem, MenuItem>? proxies;
    private MenuItem? highlighted;
    internal ContextMenu? OverflowMenu => overflow;
    internal bool IsHovered(StatusBarItem item) => item == hovered && item.Actionable && item.EffectiveEnabled;

    private StatusBarItem? Hit(Point location)
        => HasItems ? Arrange().Slots.FirstOrDefault(s => s.Bounds.Contains(location)).Item : null;

    private static bool CanFocusItem(StatusBarItem item) => item.Actionable && item.EffectiveEnabled;

    internal StatusBarItem? CurrentItem
    {
        get {
            if (!HasItems) return null;
            var slots = Arrange().Slots;
            if (focusedItem != null && CanFocusItem(focusedItem) && slots.Any(s => s.Item == focusedItem))
                return focusedItem;
            return slots.FirstOrDefault(s => CanFocusItem(s.Item)).Item;
        }
    }

    internal bool FocusItem(StatusBarItem item)
    {
        if (!CanFocusItem(item) || !CanSelect) return false;
        var token = item.Attachment;
        var lifetime = new AccessibilityControlLifetime(this);
        Select();
        if (!lifetime.IsCurrent || !Focused || token != item.Attachment || !CanFocusItem(item)
            || !Arrange().Slots.Any(s => s.Item == item)) return false;
        focusedItem = item;
        Invalidate();
        NotifyAccessibilityClients(AccessibleEvents.Focus);
        return lifetime.IsCurrent && token == item.Attachment && Focused && CurrentItem == item;
    }

    internal bool InvokeItem(StatusBarItem item, bool collapsed = false, Func<bool>? permitted = null)
    {
        var token = item.Attachment;
        var lifetime = new AccessibilityControlLifetime(this);
        bool Current() => !Retired && lifetime.IsCurrent && item.Owner == this && item.Attachment == token
            && item.Visible && Enabled && Visible && (permitted?.Invoke() ?? true)
            && Arrange().Slots.Any(s => s.Item == item) != collapsed;
        return item.Activate(Current);
    }

    /// <inheritdoc/>
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (!HasItems || e.Button != MouseButtons.Left) { base.OnMouseDown(e); return; }
        CancelPress();
        long version = inputVersion;
        var layout = Arrange();
        var hit = Hit(e.Location);
        var token = hit?.Attachment;
        bool eligible = hit != null && CanFocusItem(hit);
        base.OnMouseDown(e);
        if (eligible && !e.Handled && inputVersion == version && !Retired && hit!.Attachment == token
            && CanFocusItem(hit) && ReferenceEquals(layout, Arrange()))
            press = new(e.PointerId, e.PointerKind, token!, layout);
    }

    /// <inheritdoc/>
    protected override void OnClick(MouseEventArgs e)
    {
        // The shared pointer route delivers Click before MouseUp. Consume this specific
        // contact before calling application code so nested presses keep their own state.
        if (press is not { } down || e.Button != MouseButtons.Left || down.Id != e.PointerId || down.Kind != e.PointerKind) {
            base.OnClick(e);
            return;
        }
        CancelPress();
        long version = inputVersion;
        var lifetime = new AccessibilityControlLifetime(this);
        var item = Hit(e.Location);
        bool Current() => version == inputVersion && lifetime.IsCurrent && !Retired && item != null
            && item.Attachment == down.Attachment && CanFocusItem(item) && ReferenceEquals(Arrange(), down.Layout);
        base.OnClick(e);
        if (e.Handled || !Current()) return;
        focusedItem = item;
        Invalidate();
        if (Current()) InvokeItem(item!);
    }

    /// <inheritdoc/>
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (press is { } down && e.Button == MouseButtons.Left && e.PointerKind == down.Kind && e.PointerId == down.Id)
            CancelPress();
        base.OnMouseUp(e);
    }

    /// <inheritdoc/>
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (Retired || !HasItems) return;
        var item = Hit(e.Location);
        if (item == hovered) return;
        ClearHover();
        if (Retired || hovered != null || item != Hit(e.Location)) return;
        hovered = item;
        if (!string.IsNullOrWhiteSpace(item?.ToolTipText)) {
            if (timer == null) {
                timer = new Timer { Interval = ToolTip.DefaultDelay };
                timer.Tick += ShowTip;
            }
            timer.Start();
        }
        if (item != null && IsHovered(item)) Invalidate();
    }

    private void ShowTip(object? sender, EventArgs e)
    {
        timer?.Stop();
        if (hovered == null || FindForm() == null || Retired) return;
        var slot = Arrange().Slots.FirstOrDefault(s => s.Item == hovered);
        if (slot.Bounds.IsEmpty) return;
        if (!CanExposeStatus() || hovered != slot.Item || tip != null) return;
        var lease = tipPresentation = new Presentation(this);
        var presenter = tip = new ToolTip { ContentAvailable = lease.Available };
        lease.Observe();
        if (tip == presenter && hovered == slot.Item && lease.Available())
            presenter.Show(hovered.ToolTipText, this, new Point(slot.Bounds.Left, slot.Bounds.Bottom), presenter.AutoPopDelay);
    }

    private void ClearHover()
    {
        if (hovered == null) return;
        hovered = null;
        timer?.Stop();
        var old = tip;
        tip = null;
        var lease = tipPresentation;
        tipPresentation = null;
        StatusBarFailures failures = default;
        if (lease != null) failures.Run(lease.Dispose);
        if (old != null) failures.Run(old.Dispose);
        if (!Retired) failures.Run(Invalidate);
        failures.ThrowIfAny();
    }

    /// <inheritdoc/>
    protected override void OnMouseLeave(EventArgs e)
    {
        ClearHover();
        base.OnMouseLeave(e);
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (!HasItems) { base.OnKeyDown(e); return; }
        var lifetime = new AccessibilityControlLifetime(this);
        var current = CurrentItem;
        var token = current?.Attachment;
        base.OnKeyDown(e);
        if (!lifetime.IsCurrent || !Focused || e.Handled || e.Modifiers != Keys.None
            || current == null || current.Attachment != token || CurrentItem != current) return;
        if (overflow is { Visible: true }) { MenuKeyDown(this, e); return; }
        if (e.KeyCode is Keys.Space or Keys.Enter) {
            e.Handled = InvokeItem(current);
            return;
        }
        if (e.KeyCode is not (Keys.Left or Keys.Right or Keys.Home or Keys.End)) return;
        var layout = Arrange();
        var actions = layout.Slots.Select(s => s.Item).Where(CanFocusItem).ToArray();
        int delta = (e.KeyCode == Keys.Right) != layout.Rtl ? 1 : -1;
        int index = e.KeyCode switch {
            Keys.Home => 0,
            Keys.End => actions.Length - 1,
            _ => (Array.IndexOf(actions, current) + actions.Length + delta) % actions.Length
        };
        e.Handled = FocusItem(actions[index]);
    }

    private void MenuKeyDown(object? sender, KeyEventArgs e)
    {
        if (overflow is not { Visible: true } menu || e.Handled || e.Modifiers != Keys.None) return;
        if (e.KeyCode == Keys.Escape) {
            e.Handled = true;
            CloseOverflow();
            return;
        }
        var actions = menu.Items.Where(i => i.Enabled && i is not MenuSeparatorItem).ToArray();
        if (actions.Length == 0) return;
        if (e.KeyCode is Keys.Enter or Keys.Space) {
            var choice = highlighted ?? actions[0];
            e.Handled = true;
            menu.Deactivate();
            if (menu == overflow) choice.OnClick(new MouseEventArgs(MouseButtons.Left, 1, 0, 0, Point.Empty));
        } else if (e.KeyCode is Keys.Up or Keys.Down) {
            int index = highlighted == null ? (e.KeyCode == Keys.Down ? -1 : 0) : Array.IndexOf(actions, highlighted);
            if (highlighted != null) highlighted.Hovered = false;
            highlighted = actions[(index + (e.KeyCode == Keys.Down ? 1 : -1) + actions.Length) % actions.Length];
            highlighted.Hovered = true;
            menu.Invalidate();
            e.Handled = true;
        }
    }

    private void OpenOverflow(int start = 0, StatusBarItem[]? pageSource = null)
    {
        CloseOverflow();
        if (Retired || FindForm() == null || Application.ActiveMenu != null || !HasItems || !Enabled || !Visible) return;
        var layout = Arrange();
        if (layout.Slots.Length == 0 || !IsMore(layout.Slots[^1].Item)) return;
        if (!CanExposeStatus()) return;
        var anchor = layout.Slots[^1].Bounds;
        const int pageSize = 8;
        pageSource ??= ranked!.Skip(layout.Included).OrderBy(x => x.Order).Select(x => x.Item).ToArray();
        proxies = new();
        var lease = menuPresentation = new Presentation(this);
        var menu = overflow = new ContextMenu();
        menu.KeyDown += MenuKeyDown;
        try {
            lease.Observe();
            // Bound popup measurements and subscriptions to one page. The full sequence
            // is materialized only on demand and reused across page navigation.
            void AddPage(string text, int offset)
            {
                var link = new OverflowEntry(lease) { Text = text };
                menu.Items.Add(link);
                link.Activate = () => {
                    if (overflow == menu && cached == layout) OpenOverflow(offset, pageSource);
                };
            }
            if (start > 0) AddPage(PreviousPageText, start - pageSize);
            foreach (var item in pageSource.Skip(start).Take(pageSize)) {
                if (item.Separator) { menu.Items.Add(new MenuSeparatorItem()); continue; }
                var proxy = new OverflowEntry(lease);
                menu.Items.Add(proxy);
                proxies.Add(item, proxy);
                UpdateOverflow(item);
                // The proxy owns no command subscription. The original source always routes
                // from this bar, including after MenuDropDown hides before raising Click.
                proxy.Activate = () => {
                    if (overflow != menu || cached != layout || item.Owner != this) return;
                    if (Application.ActiveMenu == menu) menu.Deactivate();
                    InvokeItem(item, collapsed: true, permitted: () => overflow == menu && cached == layout
                        && lease.Available());
                };
            }
            if (start + pageSize < pageSource.Length) AddPage(NextPageText, start + pageSize);
            if (overflow != menu || !lease.Available()) { if (overflow == menu) CloseOverflow(); return; }
            menu.Show(this, PointToScreen(new Point(anchor.Left, anchor.Bottom)));
        } catch (Exception initial) {
            if (overflow == menu) {
                try { CloseOverflow(); }
                catch (Exception cleanup) { throw new AggregateException(initial, cleanup); }
            }
            throw;
        }
    }

    private void UpdateOverflow(StatusBarItem item)
    {
        if (proxies == null || !proxies.TryGetValue(item, out var proxy)) return;
        proxy.Text = item.Progress is int p ? $"{item.Text} {p}%" : item.Text;
        proxy.Enabled = item.Actionable && item.EffectiveEnabled;
        if (!proxy.Enabled && highlighted == proxy) {
            proxy.Hovered = false;
            highlighted = null;
        }
        proxy.Image = item.Image;
        proxy.ToolTipText = item.ToolTipText;
        overflow?.Invalidate();
    }

    private void CloseOverflow()
    {
        if (overflow is not { } menu) return;
        overflow = null;
        var lease = menuPresentation;
        menuPresentation = null;
        StatusBarFailures failures = default;
        if (lease != null) failures.Run(lease.Dispose);
        highlighted = null;
        proxies = null;
        foreach (var entry in menu.Items.OfType<OverflowEntry>()) entry.Activate = null;
        menu.KeyDown -= MenuKeyDown;
        // Only the private context menu and its own popup are ours. Never close another
        // menu opened by a callback or dispose the form's borrowed context menu.
        var popup = menu.FindWindow() as PopupWindow;
        if (Application.ActiveMenu == menu) failures.Run(menu.Deactivate);
        else if (menu.Visible) failures.Run(menu.Hide);
        failures.Run(menu.Dispose);
        if (popup != null) failures.Run(popup.Dispose);
        failures.ThrowIfAny();
    }

    internal override void RefreshRoutedCommandSource()
    {
        if (!HasItems) return;
        if (path != null && !path.IsCurrent) {
            path = null;
            pathIdentity = null;
            CancelPress();
            CloseOverflow();
            ClearHover();
        }
        ObservePreferences();
        foreach (var item in Items.ToArray())
            if (item.Owner == this) item.Refresh();
    }

    /// <inheritdoc/>
    protected override void OnParentChanged(EventArgs e)
    {
        CancelPress();
        CloseOverflow();
        ClearHover();
        base.OnParentChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnPaddingChanged(EventArgs e)
    {
        CancelPress();
        CloseOverflow();
        ClearHover();
        base.OnPaddingChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnSizeChanged(EventArgs e)
    {
        CancelPress();
        CloseOverflow();
        ClearHover();
        base.OnSizeChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e)
    {
        if (!Visible) { CancelPress(); CloseOverflow(); ClearHover(); }
        base.OnVisibleChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnEnabledChanged(EventArgs e)
    {
        if (!Enabled) { CancelPress(); CloseOverflow(); ClearHover(); }
        base.OnEnabledChanged(e);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (!disposing) { base.Dispose(false); return; }
        if (Retired) return;
        Retired = true;
        StatusBarFailures failures = default;
        CancelPress();
        failures.Run(ObservePreferences);
        failures.Run(CloseOverflow);
        failures.Run(ClearHover);
        if (timer != null) {
            timer.Tick -= ShowTip;
            failures.Run(timer.Dispose);
        }
        path = null;
        pathIdentity = null;
        more?.Attach(null);
        if (more != null) failures.Run(more.Dispose);
        focusedItem = hovered = null;
        if (items != null) failures.Run(items.Clear);
        failures.Run(() => base.Dispose(true));
        failures.ThrowIfAny();
    }
}
