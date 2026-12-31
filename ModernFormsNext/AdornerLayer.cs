using System.Drawing;

namespace ModernFormsNext;

/// <summary>Places named controls above one owner's content, clipped to its surface.</summary>
/// <remarks>
/// Use <see cref="Control.Adorners"/> on the UI thread. Decorations are implicit children,
/// absent from the authored Controls collection. They follow the owner's presentation,
/// inherited theme, visibility and lifetime. Removing a decoration returns its content to
/// the caller. Disposing the owner or recycling its item disposes still-attached content.
/// </remarks>
/// <example><code>
/// var field = new TextBox { Width = 240 };
/// using var label = new Label { Text = "?", Size = new(20, 20) };
/// var hint = field.Adorners.Attach("hint", label);
/// hint.Dispose();
/// </code></example>
public sealed class AdornerLayer
{
    private readonly WeakReference<Control> target;
    private readonly List<AdornerHandle> entries = [];
    private bool clearing;
    private Padding reservation;

    internal AdornerLayer(Control owner) => target = new(owner);

    /// <summary>Gets the number of registrations, including hidden content.</summary>
    public int Count => entries.Count;

    /// <summary>Registers an unparented visual and places it relative to the owner's bounds.</summary>
    /// <param name="name">Nonblank ordinal key, unique within this layer.</param>
    /// <param name="content">Live managed control with a positive logical size. The layer controls its location.</param>
    /// <param name="alignment">Anchor within the owner. Left and right mirror in right-to-left layouts.</param>
    /// <param name="offset">Logical displacement after alignment. Positive X moves toward the reading end, positive Y down.</param>
    /// <param name="zIndex">Higher values paint later and receive hits first. Later registrations win ties.</param>
    /// <param name="interactive">False excludes the subtree from pointer, keyboard and accessible child traversal.
    /// True uses the control's own input, tab and accessibility behavior. Supply a named, selectable target.</param>
    /// <param name="reserve">Nonnegative logical insets for padded content. Physical edge maxima apply even when hidden.</param>
    /// <returns>A stable registration. A callback that removes it during attachment leaves it detached.</returns>
    /// <exception cref="ArgumentException">Invalid or duplicate name, size, alignment, insets or parenting cycle.</exception>
    /// <exception cref="ArgumentNullException">Content or name is null.</exception>
    /// <exception cref="InvalidOperationException">Content is owned or captured, the layer is clearing, or a native surface is involved.</exception>
    /// <exception cref="ObjectDisposedException">Owner or content has been disposed.</exception>
    /// <remarks>Runs synchronously on the UI thread. Registration precedes parent and control-added
    /// notifications. A failed attachment rolls back its own registration only. Use the content's
    /// Visible and Size properties to hide or expand it. Fully clipped or transparent registrations
    /// release capture and focus and suppress accessible actions until presented again. Native views
    /// cannot be inserted into attached content. No owner text is copied into the decoration.</remarks>
    public AdornerHandle Attach(string name, Control content, ContentAlignment alignment = ContentAlignment.MiddleRight,
        Point offset = default, int zIndex = 0, bool interactive = false, Padding reserve = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(content);
        if (!target.TryGetTarget(out var owner) || owner.IsDisposed || owner.Disposing)
            throw new ObjectDisposedException(nameof(Control));
        ObjectDisposedException.ThrowIf(content.IsDisposed || content.Disposing, content);
        if (clearing || owner.GetAnyDisposingInHierarchy() || content.Parent is not null || content.IsAdorner || content.Capture ||
            owner is NativeViewHost || HasNativeHost(content))
            throw new InvalidOperationException("Decorations require available managed controls.");
        Control.CheckParentingCycle(owner, content);
        if (entries.Exists(e => e.Name == name))
            throw new ArgumentException("Decoration name already registered.", nameof(name));
        if (!Enum.IsDefined(alignment)) throw new ArgumentOutOfRangeException(nameof(alignment));
        if (content.Width <= 0 || content.Height <= 0) throw new ArgumentException("Specify a positive size.", nameof(content));
        if (reserve.Left < 0 || reserve.Top < 0 || reserve.Right < 0 || reserve.Bottom < 0 ||
            (long)reserve.Left + reserve.Right > int.MaxValue / 2 || (long)reserve.Top + reserve.Bottom > int.MaxValue / 2)
            throw new ArgumentOutOfRangeException(nameof(reserve));

        var entry = new AdornerHandle(this, name, content, alignment, offset, zIndex, interactive, reserve);
        int next = entries.FindIndex(e => e.ZIndex > zIndex);
        entries.Insert(next < 0 ? entries.Count : next, entry);
        content.SetAdorner(entry);
        content.SizeChanged += entry.Arrange;
        try
        {
            if (interactive) entry.ObservePresentation();
            owner.Controls.InsertAdorner(content, next < 0 ? null : entries[next + 1].Content);
            entry.Arrange(null, EventArgs.Empty);
            if (entry.IsAttached) Refresh(owner);
            return entry;
        }
        catch (Exception failure)
        {
            try { Remove(entry); }
            catch (Exception cleanup) { throw new AggregateException(failure, cleanup); }
            throw;
        }
    }

    internal static bool HasNativeHost(Control control)
        => control is NativeViewHost || control.Controls.GetAllControls().Any(HasNativeHost);

    /// <summary>Removes a registration by its case-sensitive name on the UI thread.</summary>
    /// <param name="name">Nonblank ordinal key.</param>
    /// <returns>True if the key was registered.</returns>
    /// <exception cref="ArgumentException">The key is blank or null.</exception>
    public bool Remove(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return entries.Find(e => e.Name == name) is { } entry && Remove(entry);
    }

    /// <summary>Detaches only the exact registration, leaving its content undisposed.</summary>
    /// <param name="handle">Registration returned by <see cref="Attach"/>.</param>
    /// <returns>False for a stale handle or a different layer.</returns>
    /// <exception cref="ArgumentNullException">The handle is null.</exception>
    /// <remarks>On the UI thread, retires the key before parent-change callbacks. If focus was
    /// inside the removed content and remains unclaimed, the selectable owner receives focus.</remarks>
    public bool Remove(AdornerHandle handle)
    {
        ArgumentNullException.ThrowIfNull(handle);
        int index = entries.LastIndexOf(handle);
        if (index < 0) return false;
        entries.RemoveAt(index);
        var content = handle.Content!;
        content.SizeChanged -= handle.Arrange;
        handle.Release();
        if (!target.TryGetTarget(out var owner)) return true;
        var focus = owner.FindExistingFocusScope()?.Owner;
        bool restore = focus != null && (focus == content || content.Contains(focus));
        // Retire the registration before callbacks. A replacement using the same name must
        // survive this operation, and a stale handle must never reach that replacement.
        content.SetAdorner(null);
        owner.ForgetAdornerHover(content);
        try
        {
            if (content.Parent == owner) owner.Controls.DetachAdorner(content);
        }
        finally
        {
            if (content.Parent is null) content.ImplicitControl = false;
            if (!clearing && !owner.Disposing && !owner.IsDisposed)
            {
                Refresh(owner);
                if (restore && owner.FindExistingFocusScope()?.Owner is null) owner.Select();
            }
        }
        return true;
    }

    internal void Retire()
    {
        if (clearing || entries.Count == 0) return;
        clearing = true;
        List<Exception>? failures = null;
        try
        {
            // Retire from the front of the visual stack so removing the last entry
            // needs no shifts. Reentrant removals may have reduced the list again.
            while (entries.Count != 0)
            {
                var entry = entries[^1];
                var content = entry.Content!;
                try { Remove(entry); }
                catch (Exception error) { (failures ??= []).Add(error); }
                if (content.Parent is null && !content.IsAdorner)
                    try { content.Dispose(); }
                    catch (Exception error) { (failures ??= []).Add(error); }
            }
        }
        finally { clearing = false; }
        if (target.TryGetTarget(out var owner) && !owner.Disposing && !owner.IsDisposed)
            try { Refresh(owner); }
            catch (Exception error) { (failures ??= []).Add(error); }
        if (failures != null) throw new AggregateException("Decoration retirement failed.", failures);
    }

    private void Refresh(Control owner)
    {
        var insets = new Padding();
        foreach (var entry in entries)
        {
            var p = entry.Reserve;
            insets = new Padding(Math.Max(insets.Left, p.Left), Math.Max(insets.Top, p.Top),
                Math.Max(insets.Right, p.Right), Math.Max(insets.Bottom, p.Bottom));
        }
        // Publish before invalidation. An observer can detach or replace an entry, and
        // its newer reservation must survive the outer callback.
        bool changed = insets != reservation;
        reservation = insets;
        if (!changed) { owner.Invalidate(); return; }
        // TextBox commits the document width before it raises Invalidated. Even if that
        // notification fails, finish layout for this revision without reviving old insets.
        try { owner.OnPresentationContentMetricsChanged(); }
        finally
        {
            if (!owner.IsDisposed && !owner.Disposing && reservation == insets)
            {
                if (owner is TextBox { Focused: true } field) field.ScrollToCaret();
                if (reservation == insets) owner.PerformLayout();
                owner.Invalidate();
            }
        }
    }

    internal Padding IncludeReservation(Padding p) => new(p.Left + reservation.Left, p.Top + reservation.Top,
        p.Right + reservation.Right, p.Bottom + reservation.Bottom);

    internal void Arrange()
    {
        foreach (var entry in entries.ToArray()) entry.Arrange(null, EventArgs.Empty);
    }

    internal IEnumerable<Control> Visuals
    {
        get
        {
            foreach (var entry in entries)
                if (entry.Content is { Parent: not null } content) yield return content;
        }
    }
}

/// <summary>Identifies one registration independently of later reuse of its name.</summary>
/// <remarks>Keep the handle to remove only this decoration. Detachment drops references to the layer and visual.</remarks>
public sealed class AdornerHandle : IDisposable
{
    private AdornerLayer? layer;
    private readonly ContentAlignment alignment;
    private readonly Point offset;

    internal AdornerHandle(AdornerLayer layer, string name, Control content, ContentAlignment alignment,
        Point offset, int zIndex, bool interactive, Padding reserve)
    {
        this.layer = layer;
        Name = name;
        Content = content;
        this.alignment = alignment;
        this.offset = offset;
        ZIndex = zIndex;
        Interactive = interactive;
        Reserve = reserve;
    }

    /// <summary>Gets the original case-sensitive key, retained after removal.</summary>
    public string Name { get; }

    /// <summary>Gets whether this registration still belongs to its layer.</summary>
    public bool IsAttached => layer != null;

    /// <summary>Removes this registration on the UI thread. Repeated calls do nothing. Content is not disposed.</summary>
    public void Dispose() => layer?.Remove(this);

    internal Control? Content { get; private set; }
    internal int ZIndex { get; }
    internal bool Interactive { get; }
    internal Padding Reserve { get; }
    private List<Control>? observed;

    internal void Release()
    {
        layer = null;
        Content = null;
        if (observed == null) return;
        foreach (var control in observed) control.NativePresentationChanged -= PresentationChanged;
        observed = null;
    }

    private void PresentationChanged(object? sender, EventArgs e) => ObservePresentation();

    internal void ObservePresentation()
    {
        if (Content is not { } content) return;
        // A move between windows can change only an ancestor. Keep the common prefix
        // and release the old host before focus/capture callbacks can reenter.
        observed ??= [];
        int index = 0;
        Control? current = content;
        while (current != null && index < observed.Count && observed[index] == current)
        {
            current = current.Parent;
            index++;
        }
        for (int i = observed.Count - 1; i >= index; i--)
        {
            observed[i].NativePresentationChanged -= PresentationChanged;
            observed.RemoveAt(i);
        }
        for (; current != null; current = current.Parent)
        {
            observed.Add(current);
            current.NativePresentationChanged += PresentationChanged;
        }
        content.UpdateAdornerAvailability(this);
    }

    internal void Arrange(object? sender, EventArgs args)
    {
        if (Content is not { Parent: { } owner } content) return;
        int dx = owner.Width - content.Width, dy = owner.Height - content.Height;
        int x = alignment switch
        {
            ContentAlignment.TopLeft or ContentAlignment.MiddleLeft or ContentAlignment.BottomLeft => 0,
            ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight => dx,
            _ => dx / 2
        };
        int y = alignment switch
        {
            ContentAlignment.TopLeft or ContentAlignment.TopCenter or ContentAlignment.TopRight => 0,
            ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight => dy,
            _ => dy / 2
        };
        x += offset.X;
        if (owner.RightToLeft == RightToLeft.Yes) x = dx - x;
        content.Location = new Point(x, y + offset.Y);
    }
}
