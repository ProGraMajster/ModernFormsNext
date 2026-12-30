using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using ModernFormsNext.Renderers;

namespace ModernFormsNext;

public partial class ToolBar
{
    private readonly List<MenuItem> strip = [];
    private readonly List<MenuItem> overflow = [];
    private MenuItem? more;
    private string overflowText = "More";
    private bool authoredHeight;
    private bool sizingHeight;
    private MenuItem? keyboardItem;
    private bool arranging;
    private bool dirty = true;
    private Rectangle measuredBounds;
    private (SkiaSharp.SKTypeface Font, int Size, FontStyle Style, double Height, double Spacing, double Scale) typography;
    private readonly Dictionary<MenuItem, MenuSeparatorItem> popupSeparators = new();

    /// <summary>Gets or sets the localized overflow button label, tooltip and accessible name.</summary>
    /// <value>Defaults to <c>More</c>. Null, empty or whitespace restores that default.</value>
    /// <remarks>Set on the UI thread. Changing the label dismisses the menu and remeasures the button.</remarks>
    [DefaultValue("More")]
    [Localizable(true)]
    [Category("Appearance")]
    [System.Diagnostics.CodeAnalysis.AllowNull]
    public string OverflowText {
        get => overflowText;
        set {
            var caption = string.IsNullOrWhiteSpace(value) ? "More" : value;
            if (overflowText == caption) return;
            overflowText = caption;
            if (more != null) more.Text = more.ToolTipText = caption;
        }
    }

    /// <inheritdoc/>
    protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
    {
        if (!sizingHeight && height != Height && (specified & BoundsSpecified.Height) != 0)
            authoredHeight = true;
        base.SetBoundsCore(x, y, width, height, specified);
    }

    // Respect explicit heights and vertical stretching. A natural height is applied
    // outside paint so parent docking can settle without a render/layout cycle.
    private void RefreshHeight()
    {
        if (sizingHeight || authoredHeight || IsDisposed || Disposing ||
            Dock is DockStyle.Fill or DockStyle.Left or DockStyle.Right ||
            (Dock == DockStyle.None && (Anchor & (AnchorStyles.Top | AnchorStyles.Bottom)) == (AnchorStyles.Top | AnchorStyles.Bottom)))
            return;
        int height = DefaultSize.Height;
        if (more != null) {
            int pixels = ToolBarItemPresentation.Measure(this, more).Height;
            height = Math.Max(height, (int)Math.Ceiling(pixels / Scaling) +
                CurrentStyle.Border.Top.GetWidth() + CurrentStyle.Border.Bottom.GetWidth());
        }
        height = ApplySizeConstraints(Width, height).Height;
        if (height == Height) return;
        sizingHeight = true;
        try { SetBounds(Left, Top, Width, height, BoundsSpecified.Height); }
        finally { sizingHeight = false; }
    }

    internal override void OnPresentationContentMetricsChanged()
    {
        base.OnPresentationContentMetricsChanged();
        if (AllowOverflow) {
            ItemsChanged();
            RefreshHeight();
        }
    }

    internal bool IsMore(MenuItem item) => item == more;

    internal void EnsureLayout()
    {
        if (AllowOverflow) LayoutOverflow();
    }

    /// <summary>Gets or sets whether commands that do not fit move into a More menu.</summary>
    /// <value>False by default, retaining the original horizontal stack.</value>
    /// <remarks>
    /// Change on the UI thread. The available width is the client width in device pixels.
    /// Lower <see cref="MenuItem.OverflowPriority"/> values move first, from the end on ties.
    /// Each surface preserves declaration order and omits empty groups. When even the button
    /// does not fit it occupies the available width. The toolbar retains ownership of all items.
    /// Changing the layout dismisses open menus without invoking their commands.
    /// The natural toolbar height follows font metrics unless the application sets a height
    /// or stretches the bar vertically. Set <see cref="OverflowText"/> to localize More.
    /// Short popup work areas use pages navigable by pointer, wheel and keyboard.
    /// </remarks>
    /// <example><code>
    /// var bar = form.Controls.Add(new ToolBar { AllowOverflow = true });
    /// bar.Items.Add("Save").OverflowPriority = int.MaxValue;
    /// bar.Items.Add("Export");
    /// </code></example>
    [DefaultValue(false)]
    [Category("Layout")]
    public bool AllowOverflow {
        get => more != null;
        set {
            if (value == AllowOverflow) return;
            dirty = true;
            if (value) {
                if (IsActivated) Deactivate();
                more = new MenuItem(this, overflow) { Text = OverflowText, ToolTipText = OverflowText };
            } else {
                ReleaseOverflow();
            }
            RefreshHeight();
            LayoutItems();
            Invalidate();
            NotifyAccessibilityClients(Accessibility.AccessibleEvents.Reorder);
        }
    }

    internal override IEnumerable<MenuItem> DisplayItems => AllowOverflow ? strip : Items;
    internal MenuItem? KeyboardItem => keyboardItem;
    internal MenuItem? OverflowParent(MenuItem item) => overflow.Contains(item) ? more : null;

    internal void ItemsChanged()
    {
        if (!AllowOverflow || Disposing || IsDisposed) return;
        if (dirty && !IsActivated && !arranging) return;
        dirty = true;
        CancelMenuPress();
        DismissMenus();
        Invalidate();
    }

    private void DismissMenus()
    {
        SetHover(null);
        if (IsActivated) Deactivate();
        else {
            more?.HideDropDown();
            foreach (var item in Items)
                if (item.IsDropDownOpened) item.HideDropDown();
        }
    }

    // A backend can hide the popup independently of a menu click. Clear the
    // activation without recursively asking the closing window to hide again.
    internal void PopupDismissed(MenuItem owner)
    {
        if (!strip.Contains(owner)) return;
        EndActivation();
        if (keyboardItem != null && !strip.Contains(keyboardItem)) keyboardItem = owner;
        if (!Disposing && !IsDisposed && FindWindow() is { InputBindingsClosed: false }) Invalidate();
    }

    internal override void Deactivate()
    {
        if (keyboardItem != null && !strip.Contains(keyboardItem))
            keyboardItem = strip.FirstOrDefault(i => i == more || i.IsDropDownOpened);
        more?.HideDropDown();
        base.Deactivate();
    }

    private void ReleaseOverflow()
    {
        if (more is null) return;
        DismissMenus();
        more.ReleasePopup();
        foreach (var item in Items) item.ReleasePopup();
        overflow.Clear();
        popupSeparators.Clear();
        strip.Clear();
        var button = more;
        more = null;
        button.Parent = null;
        button.Dispose();
        keyboardItem = null;
    }

    /// <inheritdoc/>
    protected override void OnDpiChanged(EventArgs e)
    {
        ItemsChanged();
        base.OnDpiChanged(e);
        if (AllowOverflow) RefreshHeight();
    }

    /// <inheritdoc/>
    protected override void OnEnabledChanged(EventArgs e)
    {
        if (!Enabled) ItemsChanged();
        base.OnEnabledChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e)
    {
        if (!Visible) ItemsChanged();
        base.OnVisibleChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnResize(EventArgs e)
    {
        ItemsChanged();
        base.OnResize(e);
    }

    /// <inheritdoc/>
    protected override void OnFontChanged(EventArgs e)
    {
        ItemsChanged();
        base.OnFontChanged(e);
        if (AllowOverflow) RefreshHeight();
    }

    /// <inheritdoc/>
    protected internal override void OnThemeChanged(EventArgs e)
    {
        ItemsChanged();
        base.OnThemeChanged(e);
        if (AllowOverflow) RefreshHeight();
    }

    /// <inheritdoc/>
    protected override void OnRightToLeftChanged(EventArgs e)
    {
        ItemsChanged();
        base.OnRightToLeftChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnParentChanged(EventArgs e)
    {
        if (more != null) {
            ItemsChanged();
            more.ReleasePopup();
            foreach (var item in Items) item.ReleasePopup();
        }
        base.OnParentChanged(e);
        if (AllowOverflow) RefreshHeight();
    }

    /// <inheritdoc/>
    protected override void OnLostFocus(EventArgs e)
    {
        if (AllowOverflow) {
            keyboardItem = null;
            DismissMenus();
            Invalidate();
        }
        base.OnLostFocus(e);
    }

    // Keep one separator between surviving groups, independently on each surface.
    private List<MenuItem> Project(HashSet<MenuItem> moved, bool secondary)
    {
        List<MenuItem> result = [];
        MenuItem? separator = null;
        foreach (var item in Items) {
            if (item is MenuSeparatorItem) {
                if (result.Count > 0) separator ??= item;
            } else if (moved.Contains(item) == secondary) {
                if (separator != null) {
                    // Both surfaces can split at the same boundary. Only separators need
                    // independent geometry. Commands always retain their original identity.
                    if (secondary) {
                        if (!popupSeparators.TryGetValue(separator, out var row)) {
                            row = new MenuSeparatorItem { Parent = more };
                            popupSeparators.Add(separator, row);
                        }
                        result.Add(row);
                    } else result.Add(separator);
                }
                separator = null;
                result.Add(item);
            }
        }
        return result;
    }

    private void LayoutOverflow()
    {
        if (arranging || more is null) return;
        arranging = true;
        try {
            var bounds = ClientRectangle;
            var style = CurrentStyle;
            var metrics = (style.GetFont(), style.GetFontSize(), style.GetFontStyle(),
                style.GetLineHeight(), style.GetLetterSpacing(), Scaling);
            if (!dirty && measuredBounds == bounds && typography == metrics) return;
            if (!dirty) DismissMenus();
            typography = metrics;
            if (dirty) {
                foreach (var obsolete in popupSeparators.Keys.Where(i => !Items.Contains(i)).ToArray()) {
                    popupSeparators.Remove(obsolete);
                }
            }
            measuredBounds = bounds;
            dirty = false;
            var renderer = RenderManager.GetRenderer<ToolBarRenderer>(this);
            // Popup bounds and its renderer describe vertical rows. Measure against the
            // strip even while the popup is visible, so repaint cannot change membership.
            Dictionary<MenuItem, int> widths = new();
            foreach (var item in Items.Append(more)) {
                var size = renderer?.GetPreferredItemSize(this, item, Size.Empty) ?? item.GetPreferredSize(Size.Empty);
                widths[item] = Math.Max(1, size.Width);
            }
            long Width(MenuItem item) => (long)widths[item] + Math.Max(0, item.Margin.Horizontal);
            HashSet<MenuItem> moved = [];
            var primary = Project(moved, false);
            if (primary.Count != 0 && primary.Sum(Width) > bounds.Width) {
                var budget = bounds.Width - Width(more);
                // Removing commands never adds a separator. Find the shortest prefix
                // of the stable eviction order that fits without remeasuring text.
                var order = primary.AsEnumerable().Reverse().Where(i => i is not MenuSeparatorItem)
                    .OrderBy(i => i.OverflowPriority).ToArray();
                int low = 1, high = order.Length;
                while (low < high) {
                    int count = low + (high - low) / 2;
                    moved.Clear();
                    moved.UnionWith(order.Take(count));
                    if (Project(moved, false).Sum(Width) <= budget) high = count;
                    else low = count + 1;
                }
                moved.Clear();
                moved.UnionWith(order.Take(low));
                primary = Project(moved, false);
                primary.Add(more);
            }
            var secondary = Project(moved, true);
            bool changed = !strip.SequenceEqual(primary) || !overflow.SequenceEqual(secondary);
            if (changed) {
                var prior = keyboardItem;
                CancelMenuPress();
                DismissMenus();
                strip.Clear();
                strip.AddRange(primary);
                overflow.Clear();
                overflow.AddRange(secondary);
                if (prior != null && !strip.Contains(prior))
                    keyboardItem = overflow.Count > 0 ? more : strip.FirstOrDefault(IsAction);
                foreach (var item in Items.Append(more)) item.SetBounds(0, 0, 0, 0);
            }

            int x = 0;
            foreach (var item in strip) {
                var margin = item.Margin;
                int width = Math.Min(widths[item], Math.Max(0, bounds.Width - x));
                int left = RightToLeft == RightToLeft.Yes
                    ? bounds.Right - x - margin.Right - width
                    : bounds.Left + x + margin.Left;
                item.SetBounds(left, bounds.Top + margin.Top, width, Math.Max(0, bounds.Height - margin.Vertical));
                x += width + Math.Max(0, margin.Horizontal);
            }
            if (changed) NotifyAccessibilityClients(Accessibility.AccessibleEvents.Reorder);
        } catch {
            dirty = true;
            throw;
        } finally { arranging = false; }
    }

    private static bool IsAction(MenuItem item) => item is not MenuSeparatorItem && item.Enabled;

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        HandleMenuKey(e);
    }

    internal void PageChanged(MenuDropDown menu)
    {
        if (keyboardItem?.AccessibilityOwnerControl == menu && keyboardItem.Bounds.IsEmpty)
            keyboardItem = menu.Items.FirstOrDefault(i => !i.Bounds.IsEmpty && IsAction(i));
        NotifyAccessibilityClients(Accessibility.AccessibleEvents.LocationChange);
    }

    internal void HandleMenuKey(KeyEventArgs e)
    {
        if (!AllowOverflow || IsDisposed || Disposing || e.Handled || e.Modifiers != Keys.None || !Enabled) return;
        EnsureLayout();
        MenuBase surface = this;
        while (surface.DisplayItems.FirstOrDefault(i => i.OpenMenu != null)?.OpenMenu is { } popup)
            surface = popup;
        var actions = surface.DisplayItems.Where(IsAction).ToList();
        int index = actions.FindIndex(item => item == keyboardItem);
        var key = e.KeyCode;
        if (surface != this && RightToLeft == RightToLeft.Yes)
            key = key switch { Keys.Left => Keys.Right, Keys.Right => Keys.Left, _ => key };
        if (key == Keys.Escape) {
            DismissMenus();
        } else if (actions.Count == 0) return;
        else if (key is Keys.Home or Keys.End || (surface == this ? key is Keys.Left or Keys.Right : key is Keys.Up or Keys.Down)) {
            bool next = surface == this ? (key == Keys.Right) != (RightToLeft == RightToLeft.Yes) : key == Keys.Down;
            keyboardItem = key == Keys.Home ? actions[0] : key == Keys.End ? actions[^1] :
                actions[index < 0 ? (next ? 0 : actions.Count - 1) : (index + (next ? 1 : -1) + actions.Count) % actions.Count];
        } else if (key is Keys.Enter or Keys.Space || (surface == this ? key == Keys.Down : key == Keys.Right)) {
            var item = index < 0 ? actions[0] : actions[index];
            if (item.HasItems) {
                surface.SelectedItem = item;
                keyboardItem = item.Items.FirstOrDefault(IsAction);
            } else if (key is Keys.Enter or Keys.Space) {
                DismissMenus();
                if (strip.Contains(item)) keyboardItem = item;
                item.OnClick(new MouseEventArgs(MouseButtons.Left, 1, 0, 0, Point.Empty));
            } else return;
        } else if (surface != this && key == Keys.Left) {
            keyboardItem = surface.RootItem;
            keyboardItem.HideDropDown();
        } else return;
        e.Handled = true;
        if (!IsDisposed) {
            Invalidate();
            if (keyboardItem?.AccessibilityOwnerControl is MenuDropDown menu)
                menu.Reveal(keyboardItem);
            keyboardItem?.AccessibilityOwnerControl?.Invalidate();
            NotifyAccessibilityClients(Accessibility.AccessibleEvents.Selection);
        }
    }
}
