using System.ComponentModel;
using System.Drawing;
using ModernFormsNext.Accessibility;

namespace ModernFormsNext;

/// <summary>Displays a radial command palette or a paged equivalent in the control's own bounds.</summary>
/// <remarks>
/// Use on the UI thread. Add ordinary menu items or weighted <see cref="PieMenuItem"/> instances.
/// The initially visible palette stays mounted. <see cref="Open"/> starts a focused session.
/// A primary release accepts a sector, enters a child level or cancels in empty space.
/// Holding only previews. F2 changes view when a ring fits, arrows navigate, Enter accepts and Escape goes back.
/// </remarks>
/// <example><code>
/// var tools = form.Controls.Add(new PieMenu());
/// tools.Items.Add(new PieMenuItem { Text = "Brush", Weight = 2 });
/// tools.Items.Add("Erase", onClick: (_, _) => form.Text = "Erase");
/// tools.Open(new System.Drawing.Point(120, 120));
/// </code></example>
public sealed partial class PieMenu : Control
{
    private const int MaxSectors = 64;
    private const int None = -1, Toggle = -2, Previous = -3, Next = -4, Return = -5;
    private readonly MenuRootItem root;
    private MenuItem level;
    private Sector[]? sectors;
    private Point? anchor;
    private Control? origin;
    private int inner = 28, outer = 120;
    private double start = -90, sweep = 360, gap = 2;
    private bool listMode, invoking, retiring;
    private long revision, session;
    private int changingItems;
    private int preview = None, first;
    private Press? press;

    private sealed record Press(int Id, PointerDeviceKind Kind, RingLayout View, int Dpi, int Action);
    private MenuItemCollection Current => level.Items;
    private Sector[] Sectors => sectors ??= Divide(Current, SweepAngle, GapAngle);
    private bool Active => changingItems == 0 && !retiring && !IsDisposed && !Disposing && Enabled && Visible;

    /// <summary>Creates a visible 280 by 320 logical pixel palette with an empty root ring.</summary>
    public PieMenu() => level = root = new MenuRootItem(this);

    /// <inheritdoc/>
    protected override Size DefaultSize => new(280, 320);

    /// <summary>Occurs before entering an enabled branch or activating a leaf from any input path.</summary>
    /// <remarks>Set <see cref="CancelEventArgs.Cancel"/> to stay open without raising the item's
    /// Click event or executing its command. Modifying the menu also invalidates this selection.</remarks>
    public event EventHandler<PieMenuSelectingEventArgs>? Selecting;

    /// <summary>Gets the root commands. Each child's items form its next ring.</summary>
    /// <value>A non-null runtime collection. Insert only detached, acyclic trees of distinct live items.</value>
    /// <remarks>Disposing the palette disposes attached items. Removed items, images and commands belong to the caller.</remarks>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public MenuItemCollection Items => root.Items;

    /// <summary>Gets the previewed command, including a disabled command.</summary>
    /// <value>The current level's highlighted item, or null outside an item.</value>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public MenuItem? PreviewItem => (uint)preview < Current.Count ? Current[preview] : null;

    /// <summary>Gets or sets the excluded center radius in logical pixels. Changes cancel input and repaint.</summary>
    /// <value>0 to 4096, default 28. A radius at least as large as the fitted outer radius forces the list.</value>
    /// <exception cref="ArgumentOutOfRangeException">The radius is outside its range.</exception>
    [DefaultValue(28)]
    public int InnerRadius { get => inner; set => Set(ref inner, value, 0, 4096); }

    /// <summary>Gets or sets the maximum outer radius in logical pixels. Changes cancel input and repaint.</summary>
    /// <value>1 to 4096, default 120. The outer boundary is excluded.</value>
    /// <exception cref="ArgumentOutOfRangeException">The radius is outside its range.</exception>
    [DefaultValue(120)]
    public int OuterRadius { get => outer; set => Set(ref outer, value, 1, 4096); }

    /// <summary>Gets or sets the leading edge in clockwise degrees from the right before RTL reflection.</summary>
    /// <value>Any finite angle, default -90. Changes cancel input and repaint.</value>
    /// <exception cref="ArgumentOutOfRangeException">The angle is nonfinite.</exception>
    [DefaultValue(-90d)]
    public double StartAngle { get => start; set => Set(ref start, value, double.MinValue, double.MaxValue); }

    /// <summary>Gets or sets the total arc in degrees, including gaps. Changes cancel input and repaint.</summary>
    /// <value>Greater than zero through 360, default 360.</value>
    /// <exception cref="ArgumentOutOfRangeException">The angle is nonfinite or outside its range.</exception>
    [DefaultValue(360d)]
    public double SweepAngle { get => sweep; set => Set(ref sweep, value, double.Epsilon, 360d); }

    /// <summary>Gets or sets the angular gap in degrees. Changes cancel input and repaint.</summary>
    /// <value>0 through 360, default 2. Exhausting the arc forces the list.</value>
    /// <exception cref="ArgumentOutOfRangeException">The angle is nonfinite or outside its range.</exception>
    [DefaultValue(2d)]
    public double GapAngle { get => gap; set => Set(ref gap, value, 0d, 360d); }

    /// <summary>Gets or sets whether to request the paged linear view instead of the ring.</summary>
    /// <value>False by default. More than 64 siblings or insufficient radial space always use a list.</value>
    /// <remarks>Changing the preference drops the current preview and gesture without invoking anything.
    /// A forced list disables F2 and the view button while retaining the requested preference.</remarks>
    [DefaultValue(false)]
    public bool ListMode
    {
        get => listMode;
        set
        {
            if (listMode == value) return;
            listMode = value;
            ItemsChanged();
        }
    }

    private void Set<T>(ref T field, T value, T min, T max) where T : System.Numerics.INumber<T>
    {
        if (!T.IsFinite(value) || value < min || value > max) throw new ArgumentOutOfRangeException(nameof(value));
        if (value == field) return;
        field = value;
        ItemsChanged();
    }

    /// <summary>Shows and focuses the root ring, clamping its center inside the area above the footer.</summary>
    /// <param name="location">Requested center in control-local logical pixels. The control itself stays in place.</param>
    /// <remarks>Remembers the prior focus owner for close. A newer Open or Close during notification takes precedence. Never activates an item or adopts an existing pointer.</remarks>
    /// <exception cref="ObjectDisposedException">The palette is disposed.</exception>
    public void Open(Point location)
    {
        ObjectDisposedException.ThrowIf(retiring || IsDisposed || Disposing, this);
        long opening = ++session;
        if (GetFocusScope().Owner is { } owner && owner != this) origin = owner;
        anchor = location;
        level = root;
        ItemsChanged();
        if (session != opening || IsDisposed || Disposing) return;
        Visible = true;
        if (session == opening && CanSelect && !IsDisposed && !Disposing) Select();
    }

    /// <summary>Cancels the session, hides the palette and returns focus to a still eligible origin.</summary>
    /// <remarks>Idempotent. The configured items, geometry and view preference are retained.</remarks>
    public void Close()
    {
        if (retiring || IsDisposed || Disposing) return;
        long closing = ++session;
        var previous = origin;
        bool restore = Focused;
        level = root;
        ItemsChanged();
        if (session != closing || IsDisposed || Disposing) return;
        Visible = false;
        if (session != closing || IsDisposed || Disposing) return;
        origin = null;
        if (restore && !Visible && previous is { IsDisposed: false, CanSelect: true } &&
            previous.GetFocusScope() == GetFocusScope() && GetFocusScope().Owner is null)
            previous.Select();
    }

    // Updating Parent can call application CanExecute code while collection indices
    // already refer to new items. Retire the old gesture before any such callback and
    // rebuild the level only after the final parent (or a failed query) has settled.
    internal readonly struct ItemChange : IDisposable
    {
        private readonly PieMenu? menu;

        internal ItemChange(PieMenu? menu)
        {
            this.menu = menu;
            if (menu == null) return;
            menu.changingItems++;
            menu.revision++;
            menu.preview = None;
            menu.sectors = null;
            menu.CancelPress();
        }

        public void Dispose()
        {
            if (menu == null) return;
            // Invalidate is synchronous. Keep dispatch barred through the last observer,
            // including observers that request a new session or throw.
            try { if (menu.changingItems == 1) menu.ItemsChanged(); }
            finally { menu.changingItems--; }
        }
    }

    internal void ItemsChanged()
    {
        if (retiring || IsDisposed || Disposing || root is null) return;
        revision++;
        if (!Attached(level)) level = root;
        sectors = null;
        first = 0;
        preview = None;
        CancelPress();
        changingItems++;
        try { Invalidate(); }
        finally { changingItems--; }
    }

    private bool Attached(MenuItem? item)
    {
        for (; item != null; item = item.Parent)
        {
            if (item == root) return true;
            if (!item.Enabled) break;
        }
        return false;
    }

    private void CancelPress()
    {
        if (press != null)
        {
            press = null;
            Capture = false;
        }
        Preview(None);
    }

    private void Preview(int index, int? page = null)
    {
        if (preview == index && page == null) return;
        var old = Display;
        if (page != null) first = page.Value;
        preview = index;
        var current = Display;
        first = current.Top;
        bool reorder = current.List && old.Top != current.Top;
        if (reorder) revision++;
        long token = revision;
        Invalidate();
        if (reorder && revision == token) NotifyAccessibilityClients(AccessibleEvents.Reorder);
        if (index >= 0 && revision == token && preview == index) NotifyAccessibilityClients(AccessibleEvents.Selection);
    }

    internal override void RefreshRoutedCommandSource() => root?.RefreshCommandContext();

    /// <inheritdoc/>
    protected override void OnEnabledChanged(EventArgs e)
    {
        ItemsChanged();
        base.OnEnabledChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e)
    {
        if (!Visible) ItemsChanged();
        base.OnVisibleChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnParentChanged(EventArgs e)
    {
        ItemsChanged();
        base.OnParentChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnRightToLeftChanged(EventArgs e)
    {
        ItemsChanged();
        base.OnRightToLeftChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnLostFocus(EventArgs e)
    {
        ItemsChanged();
        base.OnLostFocus(e);
    }

    /// <summary>Releases attached menu items and their subscriptions when disposing on the UI thread.</summary>
    /// <param name="disposing">True for explicit disposal. Borrowed images and commands remain caller-owned.</param>
    protected override void Dispose(bool disposing)
    {
        if (!disposing) { base.Dispose(false); return; }
        if (retiring) return;
        retiring = true;
        session++;
        revision++;
        press = null;
        origin = null;
        try { root?.Dispose(); }
        finally { base.Dispose(true); }
    }
}
