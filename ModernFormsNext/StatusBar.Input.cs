using System.Drawing;
using ModernFormsNext.Accessibility;

namespace ModernFormsNext;

public partial class StatusBar
{
    private StatusBarItem? hovered, focusedItem;
    private object? press;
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
        if (e.Button == MouseButtons.Left)
            press = Hit(e.Location) is { } hit && CanFocusItem(hit) ? hit.Attachment : null;
        base.OnMouseDown(e);
        if (e.Handled) press = null;
    }

    /// <inheritdoc/>
    protected override void OnClick(MouseEventArgs e)
    {
        var token = press;
        press = null;
        var item = token != null && e.Button == MouseButtons.Left ? Hit(e.Location) : null;
        var lifetime = item == null ? null : new AccessibilityControlLifetime(this);
        base.OnClick(e);
        if (!e.Handled && item != null && lifetime!.IsCurrent && token == item.Attachment && Hit(e.Location) == item && CanFocusItem(item)) {
            focusedItem = item;
            Invalidate();
            if (token == item.Attachment && lifetime.IsCurrent) InvokeItem(item);
        }
    }

    /// <inheritdoc/>
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (Retired || !HasItems) return;
        var item = Hit(e.Location);
        if (item == hovered) return;
        ClearHover();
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
        tip ??= new ToolTip();
        tip.Show(hovered.ToolTipText, this, new Point(slot.Bounds.Left, slot.Bounds.Bottom), tip.AutoPopDelay);
    }

    private void ClearHover()
    {
        if (hovered == null) return;
        hovered = null;
        timer?.Stop();
        tip?.Hide(this);
        if (!Retired) Invalidate();
    }

    /// <inheritdoc/>
    protected override void OnMouseLeave(EventArgs e)
    {
        press = null;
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
        if (TextBoxAccessibleTextProvider.HasSensitiveAncestor(AccessibilityObject)) return;
        var anchor = layout.Slots[^1].Bounds;
        const int pageSize = 8;
        pageSource ??= ranked!.Skip(layout.Included).OrderBy(x => x.Order).Select(x => x.Item).ToArray();
        proxies = new();
        var menu = overflow = new ContextMenu();
        menu.KeyDown += MenuKeyDown;
        try {
            // Bound popup measurements and subscriptions to one page. The full sequence
            // is materialized only on demand and reused across page navigation.
            void AddPage(string text, int offset)
            {
                var link = new MenuItem(text);
                menu.Items.Add(link);
                link.Click += (_, _) => {
                    if (overflow == menu && cached == layout) OpenOverflow(offset, pageSource);
                };
            }
            if (start > 0) AddPage("Previous", start - pageSize);
            foreach (var item in pageSource.Skip(start).Take(pageSize)) {
                if (item.Separator) { menu.Items.Add(new MenuSeparatorItem()); continue; }
                var proxy = new MenuItem();
                menu.Items.Add(proxy);
                proxies.Add(item, proxy);
                UpdateOverflow(item);
                // The proxy owns no command subscription. The original source always routes
                // from this bar, including after MenuDropDown hides before raising Click.
                proxy.Click += (_, _) => {
                    if (overflow != menu || cached != layout || item.Owner != this) return;
                    if (Application.ActiveMenu == menu) menu.Deactivate();
                    InvokeItem(item, collapsed: true, permitted: () => overflow == menu && cached == layout
                        && !TextBoxAccessibleTextProvider.HasSensitiveAncestor(AccessibilityObject));
                };
            }
            if (start + pageSize < pageSource.Length) AddPage("Next", start + pageSize);
            menu.Show(this, PointToScreen(new Point(anchor.Left, anchor.Bottom)));
        } catch {
            if (overflow == menu) CloseOverflow();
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
        highlighted = null;
        proxies = null;
        menu.KeyDown -= MenuKeyDown;
        // Only the private context menu and its own popup are ours. Never close another
        // menu opened by a callback or dispose the form's borrowed context menu.
        var popup = menu.FindWindow() as PopupWindow;
        try {
            if (Application.ActiveMenu == menu) menu.Deactivate();
            else if (menu.Visible) menu.Hide();
        } finally {
            try { menu.Dispose(); }
            finally { popup?.Dispose(); }
        }
    }

    internal override void RefreshRoutedCommandSource()
    {
        if (!HasItems) return;
        ObservePreferences();
        foreach (var item in Items.ToArray())
            if (item.Owner == this) item.Refresh();
    }

    /// <inheritdoc/>
    protected override void OnParentChanged(EventArgs e)
    {
        press = null;
        CloseOverflow();
        ClearHover();
        base.OnParentChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnPaddingChanged(EventArgs e)
    {
        CloseOverflow();
        ClearHover();
        base.OnPaddingChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnSizeChanged(EventArgs e)
    {
        CloseOverflow();
        ClearHover();
        base.OnSizeChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e)
    {
        if (!Visible) { CloseOverflow(); ClearHover(); }
        base.OnVisibleChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnEnabledChanged(EventArgs e)
    {
        if (!Enabled) { CloseOverflow(); ClearHover(); }
        base.OnEnabledChanged(e);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        try {
            if (disposing && !Retired) {
                Retired = true;
                ObservePreferences();
                CloseOverflow();
                timer?.Dispose();
                tip?.Dispose();
                more?.Attach(null);
                more?.Dispose();
                focusedItem = hovered = null;
                items?.Clear();
            }
        } finally { base.Dispose(disposing); }
    }
}
