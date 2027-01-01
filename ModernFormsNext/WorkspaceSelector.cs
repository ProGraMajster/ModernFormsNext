using System.ComponentModel;
using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.WindowKit.Input;
using SkiaSharp;

namespace ModernFormsNext;

/// <summary>Presents retained pages above a resizable stack of shortcuts and a compact footer.</summary>
/// <remarks>
/// Mount in a <see cref="PageHost"/> on the UI thread. The page instance is the stable key;
/// changing its title, moving it or filtering its shortcut never recreates its content.
/// The inherited Pages collection owns admitted pages until removal. A ContentPage can host
/// a scrollable body and a NavigationPane with its own independent item selection.
/// </remarks>
/// <example><code>
/// var selector = new WorkspaceSelector { VisibleShortcutCount = 2 };
/// selector.Pages.Add(new ContentPage { Title = "Inbox", Content = new Panel { AutoScroll = true } });
/// form.Controls.Add(new PageHost { Page = selector, Dock = DockStyle.Fill });
/// </code></example>
public sealed partial class WorkspaceSelector : TabbedPage
{
    private readonly Dictionary<Page, Shortcut> shortcuts = new(ReferenceEqualityComparer.Instance);
    private readonly Panel strip;
    private readonly Grip boundary;
    private readonly Button more;
    private readonly FlowLayoutPanel menu;
    private readonly List<Shortcut> entries = [];
    private int count = 4, height = 44, depth;
    private bool open, retiring, arranging, dirty;
    private long generation, menuVersion;
    private WeakReference<Shortcut>? pendingShortcut;
    private WeakReference<Control>? returnFocus;

    /// <summary>Creates an empty selector with four requested 44 logical pixel shortcuts.</summary>
    public WorkspaceSelector()
    {
        strip = Controls.AddImplicitControl(new Panel { AccessibleName = "Workspace shortcuts" });
        boundary = strip.Controls.Add(new Grip(this));
        more = strip.Controls.Add(new Button { Text = "…", AccessibleName = "More workspaces", AccessibleAutomationId = "WorkspaceMore" });
        more.Click += (_, _) => ShowOverflow();
        menu = Controls.AddImplicitControl(new FlowLayoutPanel
        {
            AccessibleName = "Workspace menu", Visible = false, AutoScroll = true,
            FlowDirection = FlowDirection.TopDown, WrapContents = false
        });
        Bind(Keys.Down, KeyModifiers.Alt, ShowOverflow);
        MenuKey(Keys.Down, KeyModifiers.None, true);
        MenuKey(Keys.Up, KeyModifiers.None, false);
        MenuKey(Keys.Tab, KeyModifiers.None, true);
        MenuKey(Keys.Tab, KeyModifiers.Shift, false);
        Bind(Keys.Escape, KeyModifiers.None, CloseOverflow);
        Bind(Keys.Up, KeyModifiers.Control | KeyModifiers.Shift, () => Adjust(1));
        Bind(Keys.Down, KeyModifiers.Control | KeyModifiers.Shift, () => Adjust(-1));
        PagesChanged += (_, _) => { if (open) CloseOverflow(); RequestLayout(); };
        SelectedPageChanged += (_, _) =>
        {
            if (open) CloseOverflow();
            if (SelectedPage is { } page && shortcuts.TryGetValue(page, out var button) && button.Visible)
                button.NotifyAccessibilityClients(AccessibleEvents.Selection);
        };
    }

    /// <summary>Gets or sets the requested number of large shortcuts. Defaults to four.</summary>
    /// <value>Any nonnegative count. The effective count also depends on available height and filtering.</value>
    /// <exception cref="ArgumentOutOfRangeException">The count is negative.</exception>
    [DefaultValue(4)]
    public int VisibleShortcutCount
    {
        get => count;
        set
        {
            VerifyPageAccess();
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            if (count == value) return;
            if (depth >= 32) throw new InvalidOperationException("Shortcut changes did not settle.");
            depth++;
            try
            {
                count = value;
                RequestLayout();
                VisibleShortcutCountChanged?.Invoke(this, EventArgs.Empty);
            }
            finally { depth--; }
        }
    }

    /// <summary>Gets or sets the large shortcut height in logical pixels. Defaults to 44.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside 24 through 256.</exception>
    [DefaultValue(44)]
    public int ShortcutHeight
    {
        get => height;
        set
        {
            VerifyPageAccess();
            if (value is < 24 or > 256) throw new ArgumentOutOfRangeException(nameof(value));
            if (height == value) return;
            boundary.Stop();
            height = value;
            RequestLayout();
        }
    }

    /// <summary>Gets the number of large shortcuts that currently fit after layout.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int DisplayedShortcutCount { get; private set; }

    /// <summary>Gets whether the in-tree scrollable workspace flyout is open.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsOverflowOpen => open;

    /// <summary>Occurs after a requested count change and layout request, including a reset or drag step.</summary>
    public event EventHandler? VisibleShortcutCountChanged;

    /// <summary>Occurs after successful shortcut activation, including repeated activation of the current page.</summary>
    /// <remarks>Selection changes first. Direct selection through SelectedPage or fallback does not activate.</remarks>
    public event EventHandler? WorkspaceActivated;

    /// <summary>Restores four requested large shortcuts, preserving all page state.</summary>
    public void ResetVisibleShortcutCount() => VisibleShortcutCount = 4;

    /// <summary>Restores the 44 logical pixel shortcut height.</summary>
    public void ResetShortcutHeight() => ShortcutHeight = 44;

    /// <summary>Customizes one retained shortcut without changing page identity or ownership.</summary>
    /// <param name="page">A retained page.</param>
    /// <param name="icon">Optional borrowed bitmap. Keep alive until replaced or removed.</param>
    /// <param name="header">Optional custom label. Null tracks the page title.</param>
    /// <param name="separator">Draw a divider above this shortcut.</param>
    /// <param name="filtered">Hide this shortcut from the stack, strip and menu without deselecting its page.</param>
    /// <param name="paintHeader">Optional UI-thread painter for the shortcut interior. Receives the page,
    /// paint context and compact flag. Keep the supplied accessible label meaningful. The canvas is borrowed.</param>
    /// <exception cref="ArgumentException">The page is not retained.</exception>
    public void ConfigureShortcut(Page page, SKBitmap? icon = null, string? header = null, bool separator = false, bool filtered = false,
        Action<Page, PaintEventArgs, bool>? paintHeader = null)
    {
        VerifyPageAccess();
        if (!shortcuts.TryGetValue(page, out var shortcut)) throw new ArgumentException("Unknown workspace.", nameof(page));
        shortcut.Options = new(icon, header, separator, filtered, paintHeader);
        if (open) CloseOverflow();
        RequestLayout();
    }

    /// <summary>Invokes a retained, enabled page through the shortcut selection transaction.</summary>
    /// <param name="page">The stable page key. A filtered page can still be activated by code.</param>
    /// <returns>True if activation remained current through validation and callbacks.</returns>
    public bool ActivateWorkspace(Page page)
    {
        VerifyPageAccess();
        if (retiring || !Enabled || !Pages.Contains(page) || !page.Enabled) return false;
        if (depth >= 32) throw new InvalidOperationException("Workspace activation did not settle.");
        depth++;
        try
        {
            long intent = ++generation;
            if (!TrySelectPage(page) || !Current()) return false;
            if (open) CloseOverflow();
            if (!Current()) return false;
            WorkspaceActivated?.Invoke(this, EventArgs.Empty);
            return Current();
            bool Current() => !retiring && intent == generation && ReferenceEquals(page, SelectedPage) && page.Enabled;
        }
        finally { depth--; }
    }

    private void Bind(Keys key, KeyModifiers modifiers, Action action) =>
        InputBindings.Add(new KeyBinding(new DelegateCommand(action, () => !retiring && Enabled &&
            (key != Keys.Escape || open || boundary.Dragging)), new KeyGesture(key, modifiers)));

    private void MenuKey(Keys key, KeyModifiers modifiers, bool forward)
    {
        menu.InputBindings.Add(new KeyBinding(new DelegateCommand(() =>
        {
            if (!open) return;
            menu.SelectNextControl(GetFocusScope().Owner, forward, true, false, true);
            if (open && GetFocusScope().Owner is { } focused && menu.Contains(focused))
                ControlAccessibleObject.RevealControlIntoView(focused);
        }), new KeyGesture(key, modifiers)));
    }

    private void Adjust(int step) => VisibleShortcutCount = Math.Clamp(DisplayedShortcutCount + step, 0, Pages.Count);

    internal void MetadataChanged(Page page)
    {
        if (retiring) return;
        bool enabledChanged = shortcuts.TryGetValue(page, out var item) && item.Enabled != page.Enabled;
        RefreshShortcuts();
        if (!enabledChanged || !Enabled || !Pages.Contains(page)) return;
        if (!page.Enabled && ReferenceEquals(page, SelectedPage)) TrySelectPage(FindReplacement(page, Pages.IndexOf(page)));
        else if (SelectedPage is null && page.Enabled) TrySelectPage(page);
    }

    internal void RefreshShortcuts()
    {
        if (retiring || strip is null) return;
        List<Exception> errors = [];
        if (open && entries.Any(entry => !Pages.Contains(entry.Area)))
        {
            try { CloseOverflow(); }
            catch (Exception error) { errors.Add(error); }
        }
        foreach (var (page, button) in shortcuts.ToArray())
        {
            if (Pages.Contains(page)) continue;
            shortcuts.Remove(page);
            Retire(strip, [button], errors);
        }
        foreach (var page in Pages.ToArray())
        {
            if (retiring || !Pages.Contains(page) || shortcuts.ContainsKey(page)) continue;
            var button = new Shortcut(this, page, false);
            shortcuts.Add(page, button);
            try { strip.Controls.Add(button); }
            catch (Exception error) { errors.Add(error); }
        }
        try { RequestLayout(); }
        catch (Exception error) { errors.Add(error); }
        ThrowErrors(errors);
    }

    /// <summary>Opens a scrollable in-tree flyout listing every unfiltered page and non-drag sizing actions.</summary>
    /// <remarks>Has no effect when hidden, disabled, already open or without positive layout space.</remarks>
    /// <exception cref="AggregateException">Both opening and cleanup failed. The opening failure is first.</exception>
    public void ShowOverflow()
    {
        VerifyPageAccess();
        if (retiring || open || !Enabled || !Visible || LogicalPaddedClientRectangle is { Width: <= 0 } or { Height: <= 0 }) return;
        boundary.Stop();
        long version = ++menuVersion;
        if (GetFocusScope().Owner is { } owner && Contains(owner)) returnFocus = new(owner);
        open = true;
        try
        {
            AddAction("Close", CloseOverflow);
            foreach (var page in Pages.ToArray())
            {
                if (!open || version != menuVersion || !shortcuts.TryGetValue(page, out var source) || source.Options.Filtered) continue;
                var item = new Shortcut(this, page, true) { Options = source.Options };
                entries.Add(item);
                menu.Controls.Add(item);
            }
            AddAction("Show more shortcuts", () => Adjust(1));
            AddAction("Show fewer shortcuts", () => Adjust(-1));
            RequestLayout();
            if (!open || version != menuVersion) return;
            var target = entries.FirstOrDefault(x => x.Enabled && ReferenceEquals(x.Area, SelectedPage)) ??
                entries.FirstOrDefault(x => x.Enabled) ?? (Control)menu.Controls[0];
            target.Select();
            if (!open || version != menuVersion) return;
            // Selection may have been vetoed by the active editor or redirected by a focus observer.
            if (!target.Selected) CloseOverflow();
            else ControlAccessibleObject.RevealControlIntoView(target);
        }
        catch (Exception opening)
        {
            try { if (open && version == menuVersion) CloseOverflow(); }
            catch (Exception cleanup) { throw new AggregateException(opening, cleanup); }
            throw;
        }

        void AddAction(string text, Action action)
        {
            if (!open || version != menuVersion) return;
            var button = menu.Controls.Add(new Button { Text = text, AccessibleName = text });
            button.Click += (_, _) => { if (open && version == menuVersion && button.Parent == menu) action(); };
        }
    }

    /// <summary>Dismisses overflow or ends an active drag. Retains committed shortcut counts.</summary>
    /// <remarks>A newer menu or explicit focus decision made by an observer takes precedence.</remarks>
    /// <exception cref="AggregateException">Multiple observers failed. The initiating failure is first.</exception>
    public void CloseOverflow()
    {
        VerifyPageAccess();
        boundary.Stop();
        if (!open) return;
        open = false;
        long closed = ++menuVersion;
        bool restore = GetFocusScope().Owner is not { } focused || menu.Contains(focused);
        var previous = returnFocus;
        returnFocus = null;
        entries.Clear();
        var retired = menu.Controls.ToArray();
        List<Exception> errors = [];
        Attempt(() => menu.Visible = false);
        Attempt(RequestLayout);
        // Detach only the old generation. Hide, focus and removal callbacks can all
        // open a fresh menu or transfer one of the controls to another parent.
        Retire(menu, retired, errors);
        if (!retiring && !open && menuVersion == closed && restore && GetFocusScope().Owner is null)
        {
            if (previous?.TryGetTarget(out var target) == true && Contains(target) && target.CanSelect) Attempt(target.Select);
            else if (more.CanSelect) Attempt(more.Select);
        }
        ThrowErrors(errors);

        void Attempt(Action action)
        {
            try { action(); }
            catch (Exception error) { errors.Add(error); }
        }
    }

    private static void Retire(Control parent, Control[] children, List<Exception> errors)
    {
        foreach (var child in children)
        {
            // Drop the old presentation's borrowed resources even if a previous removal
            // callback transferred this row. Never dispose an image or its new parent.
            if (child is Shortcut row)
            {
                var borrowed = row.Options.Icon;
                row.Options = default;
                try { if (borrowed is not null && ReferenceEquals(row.Image, borrowed)) row.Image = null; }
                catch (Exception ex) { errors.Add(ex); }
            }
            // Dispose alone does not remove a control from the layout or input collection.
            try { if (child.Parent == parent) parent.Controls.Remove(child); }
            catch (Exception ex) { errors.Add(ex); }
            try { if (child.Parent is null && !child.IsDisposed) child.Dispose(); }
            catch (Exception ex) { errors.Add(ex); }
        }
    }

    private static void ThrowErrors(List<Exception> errors)
    {
        if (errors.Count == 1) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(errors[0]).Throw();
        if (errors.Count > 1) throw new AggregateException(errors);
    }

    internal IEnumerable<AccessibleObject> AccessibleChildren()
    {
        if (retiring || menu is null) yield break;
        if (open) yield return menu.AccessibilityObject;
        else
        {
            yield return PresentationHost.AccessibilityObject;
            yield return strip.AccessibilityObject;
        }
    }

    private void RequestLayout()
    {
        // PerformLayout can coalesce a nested request before OnLayout is called. Mark
        // this pass obsolete here so a callback cannot leave a stale prefix on screen.
        if (arranging) dirty = true;
        else if (!retiring) PerformLayout();
    }

    internal void LayoutWorkspace()
    {
        if (retiring || menu is null) return;
        if (arranging) { dirty = true; return; }
        arranging = true;
        try
        {
            for (int pass = 0; pass < 32; pass++)
            {
                dirty = false;
                Arrange();
                if (!dirty || retiring) return;
            }
            throw new InvalidOperationException("Workspace layout did not settle.");
        }
        finally { arranging = false; }
    }

    private void Arrange()
    {
        var area = LogicalPaddedClientRectangle;
        int w = Math.Max(0, area.Width), h = Math.Max(0, area.Height);
        int footer = Math.Min(44, h), grip = Math.Min(20, h - footer);
        int capacity = Math.Max(0, h - footer - grip - 44) / height;
        int eligible = 0;
        foreach (var item in shortcuts.Values) if (!item.Options.Filtered) eligible++;
        DisplayedShortcutCount = w == 0 ? 0 : Math.Min(Math.Min(capacity, count), eligible);
        int stack = DisplayedShortcutCount * height, total = stack + grip + footer;
        bool rtl = FlowDirection == FlowDirection.RightToLeft;
        PresentationHost.Bounds = new(area.X, area.Y, w, h - total);
        if (retiring || dirty) return;
        PresentationHost.RefreshPagePresentation();
        if (retiring || dirty) return;
        strip.Bounds = new(area.X, area.Y + h - total, w, total);
        strip.Visible = !open;
        boundary.Bounds = new(0, 0, w, grip);
        boundary.Visible = grip > 0 && w > 0;
        int slot = Math.Min(44, w);
        more.Bounds = new(rtl ? 0 : w - slot, grip + stack, slot, footer);
        more.Visible = footer > 0 && w > 0;
        var focused = GetFocusScope().Owner as Shortcut;
        int index = 0;
        foreach (var page in Pages.ToArray())
        {
            if (retiring || dirty) return;
            if (!shortcuts.TryGetValue(page, out var item) || !item.Retained) continue;
            if (item.Options.Filtered) { item.Visible = false; continue; }
            int compact = index - DisplayedShortcutCount;
            item.Visible = w > 0 && (compact < 0 || compact < w / 44 - 1);
            if (dirty || !item.Retained) return;
            item.Bounds = compact < 0 ? new(0, grip + index * height, w, height)
                : item.Visible ? new(rtl ? w - (compact + 1) * 44 : compact * 44, grip + stack, 44, footer) : Rectangle.Empty;
            if (dirty || !item.Retained) return;
            item.UpdateLabel(compact >= 0, index++, rtl);
        }
        if (!open)
        {
            // A compact slot may disappear before its area does. Restore only if no user
            // or application focus decision has superseded the temporary footer stop.
            if (focused is not null && focused.Parent == strip && !focused.Visible && GetFocusScope().Owner is null)
            {
                pendingShortcut = new(focused);
                if (more.CanSelect) more.Select();
            }
            else if (pendingShortcut is not null)
            {
                if (!more.Selected || !pendingShortcut.TryGetTarget(out var pending) || pending.Parent != strip)
                    pendingShortcut = null;
                else if (pending.CanSelect) { pendingShortcut = null; pending.Select(); }
            }
            return;
        }
        menu.Bounds = new(area.X, area.Y, w, h);
        menu.Visible = true;
        int order = 0;
        foreach (var child in menu.Controls.ToArray())
        {
            if (!open || dirty || retiring) return;
            if (child.IsDisposed || child.Parent != menu || child is Shortcut { Retained: false }) continue;
            child.Margin = Padding.Empty;
            child.Size = new(Math.Max(1, w - 20), Math.Max(44, height));
            if (child is Shortcut entry) entry.UpdateLabel(false, order++, rtl);
        }
    }

    /// <inheritdoc/>
    protected override void OnResize(EventArgs e)
    {
        boundary?.Stop();
        base.OnResize(e);
        if (open && (Height <= 0 || Width <= 0)) CloseOverflow();
    }

    /// <inheritdoc/>
    protected override void OnDpiChanged(EventArgs e) { boundary?.Stop(); base.OnDpiChanged(e); }

    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e)
    {
        if (!retiring && !Visible && boundary is not null) CloseOverflow();
        base.OnVisibleChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnEnabledChanged(EventArgs e)
    {
        if (!retiring && !Enabled && boundary is not null) CloseOverflow();
        base.OnEnabledChanged(e);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !retiring)
        {
            retiring = true;
            open = false;
            boundary.Stop();
            shortcuts.Clear();
            entries.Clear();
            returnFocus = null;
        }
        base.Dispose(disposing);
    }
}
