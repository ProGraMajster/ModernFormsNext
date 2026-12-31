using System.ComponentModel;
using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Rendering.Skia;
using SkiaSharp;
using Brush = ModernFormsNext.Drawing.Brush;

namespace ModernFormsNext;

/// <summary>Controls the visibility of one pager arrow when space permits.</summary>
public enum PipButtonPolicy
{
    /// <summary>Omit the arrow (default).</summary>
    Hidden,
    /// <summary>Show the arrow only when a move is possible.</summary>
    Auto,
    /// <summary>Keep the arrow visible but disabled at a boundary.</summary>
    Always
}

/// <summary>Geometry drawn inside a page target.</summary>
public enum PipShape
{
    /// <summary>A circular dot.</summary>
    Circle,
    /// <summary>An axis-aligned square.</summary>
    Square,
    /// <summary>A diamond touching the four edge midpoints.</summary>
    Diamond
}

/// <summary>Describes one indicator without handing out a live control or paint surface.</summary>
/// <param name="Shape">Geometry. Unknown values fall back to a circle.</param>
/// <param name="Size">Side in logical pixels, clamped to the target during painting.</param>
/// <param name="Brush">Borrowed fill, or null for the current theme. Invalidate after changing a callback-only brush.</param>
public readonly record struct PipAppearance(PipShape Shape, int Size, Brush? Brush);

/// <summary>Displays a bounded, keyboard-accessible window of page indicators.</summary>
/// <remarks>Use on the UI thread. Standalone pages start unselected. Binding borrows the carousel's
/// committed selection and count. No source enumeration, deferred navigation or page loading occurs.
/// Sizing and visibility settings change the internal targets without resizing the control.</remarks>
/// <example><code>
/// var pager = new PipsPager { PageCount = 10000, SelectedIndex = 4999 };
/// pager.SelectedIndexChanged += (_, _) =&gt; Console.WriteLine(pager.SelectedIndex);
/// </code></example>
[DefaultProperty(nameof(PageCount)), DefaultEvent(nameof(SelectedIndexChanged))]
public sealed partial class PipsPager : Control
{
    private CarouselView? carousel;
    private int count, index = -1;
    private int reportedIndex = -1;
    private int maximum = 7, spacing = 8, normalSize = 8, selectedSize = 14;
    private Orientation orientation;
    private bool wrap;
    private PipButtonPolicy previous, next;
    private PipShape shape, selectedShape;
    private Brush? normalBrush, selectedBrush;
    private Func<int, bool, PipAppearance>? presenter;
    private long revision, selectionRevision;
    private long SourceGeneration => carousel?.PageGeneration ?? 0;
    private readonly Dictionary<(PointerDeviceKind Kind, int Id), Press> presses = new();
    private readonly record struct Press(int Page, Window Layout, long Revision, long Generation);

    /// <summary>Creates an empty, horizontal, focusable pager with seven slots and hidden arrows.</summary>
    public PipsPager()
    {
        SetControlBehavior(ControlBehaviors.Selectable, true);
        TabStop = true;
    }

    /// <inheritdoc/>
    protected override Size DefaultSize => new(356, 44);

    /// <summary>Gets or sets the borrowed carousel. Null detaches and retains the last snapshot.</summary>
    /// <remarks>Binding replaces standalone values. Disposal of either party detaches subscriptions.
    /// Disposing the carousel clears the pager. Assign on their common UI thread. Every committed
    /// edit of the bound source retires the previous logical indicator peers. Reacquire them after
    /// a reorder notification, including a reset that preserves count and numeric index.</remarks>
    /// <exception cref="ObjectDisposedException">The target is disposed.</exception>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public CarouselView? Carousel
    {
        get => carousel;
        set
        {
            Verify();
            if (carousel == value) return;
            if (value is not null) _ = value.SelectedIndex;
            if (carousel is not null)
            {
                count = PageCount;
                index = SelectedIndex;
                Detach();
            }
            peers.Clear();
            carousel = value;
            if (value is not null)
            {
                value.SelectedIndexChanged += Synchronize;
                value.PagesChanged += Synchronize;
                value.Disposed += SourceDisposed;
            }
            Publish();
        }
    }

    /// <summary>Gets the logical count, or sets a standalone count from zero through Int32.MaxValue.</summary>
    /// <remarks>Shrinking clamps a selected page to the last page. Empty clears selection.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The count is negative.</exception>
    /// <exception cref="InvalidOperationException">The pager is bound.</exception>
    [DefaultValue(0)]
    public int PageCount
    {
        get => carousel?.ItemCount ?? count;
        set
        {
            Verify();
            if (carousel is not null) throw new InvalidOperationException("Change the carousel source while bound.");
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            if (value == count) return;
            count = value;
            index = Math.Min(index, count - 1);
            Publish();
        }
    }

    /// <summary>Gets or sets the zero-based page, or -1 for no selection. Equal assignments are inert.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside -1 through PageCount minus one.</exception>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get => carousel is { IsDisposed: false, Disposing: false } source ? source.SelectedIndex : index;
        set
        {
            Verify();
            if (value < -1 || value >= PageCount) throw new ArgumentOutOfRangeException(nameof(value));
            if (value == SelectedIndex) return;
            if (carousel is not null) carousel.SelectedIndex = value;
            else { index = value; Publish(); }
        }
    }

    /// <summary>Occurs synchronously after a distinct committed index is observed, including deselection.
    /// Reentrant navigation wins. A count-only change does not raise this event.</summary>
    public event EventHandler? SelectedIndexChanged;

    private void Verify()
    {
        ObjectDisposedException.ThrowIf(IsDisposed || Disposing, this);
        GetFocusScope().VerifyAccess();
    }

    private void Synchronize(object? sender, EventArgs e)
    {
        if (sender == carousel && !IsDisposed && !Disposing) Publish();
    }

    private void SourceDisposed(object? sender, EventArgs e)
    {
        if (sender != carousel) return;
        Detach();
        count = 0;
        index = -1;
        Publish();
    }

    private void Detach()
    {
        if (carousel is null) return;
        carousel.SelectedIndexChanged -= Synchronize;
        carousel.PagesChanged -= Synchronize;
        carousel.Disposed -= SourceDisposed;
        carousel = null;
    }

    private void Publish()
    {
        // The cached value deduplicates nested notifications only. Reads always use the source.
        int current = SelectedIndex;
        bool changed = reportedIndex != current;
        reportedIndex = current;
        // Drop peers as soon as their page leaves the window, even if no accessibility
        // client queries the intervening state before navigating back.
        RetirePeers(Measure());
        // Geometry-only callbacks must not swallow a real selection event. Only a newer
        // committed selection supersedes the old selection notification.
        revision++;
        long version = changed ? ++selectionRevision : selectionRevision;
        Invalidate();
        if (changed && !IsDisposed && version == selectionRevision) SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        if (IsDisposed || version != selectionRevision) return;
        NotifyAccessibilityClients(AccessibleEvents.Reorder);
        if (changed && !IsDisposed && version == selectionRevision) NotifyAccessibilityClients(AccessibleEvents.Selection);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing) { Detach(); peers.Clear(); presses.Clear(); presenter = null; }
        base.Dispose(disposing);
    }

    private void Change<T>(ref T field, T value)
    {
        Verify();
        if (typeof(T).IsEnum && !Enum.IsDefined(typeof(T), value!))
            throw new ArgumentOutOfRangeException(nameof(value));
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        revision++;
        RetirePeers(Measure());
        Invalidate();
        if (!IsDisposed) NotifyAccessibilityClients(AccessibleEvents.Reorder);
    }

    private static int Metric(int value, int min, int max) =>
        value >= min && value <= max ? value : throw new ArgumentOutOfRangeException(nameof(value));

    /// <summary>Gets or sets the window cap, 1–64, default 7. Narrow viewports show fewer pages.</summary>
    [DefaultValue(7)]
    public int MaxVisibleIndicators { get => maximum; set => Change(ref maximum, Metric(value, 1, 64)); }

    /// <summary>Gets or sets the axis. Horizontal (default) follows inherited RightToLeft. Vertical runs downward.</summary>
    [DefaultValue(Orientation.Horizontal)]
    public Orientation Orientation { get => orientation; set => Change(ref orientation, value); }

    /// <summary>Gets or sets whether pager steps wrap at either end. Defaults to false and leaves swipe behavior unchanged.</summary>
    [DefaultValue(false)]
    public bool Wrap { get => wrap; set => Change(ref wrap, value); }

    /// <summary>Gets or sets the previous arrow policy. Hidden by default.</summary>
    [DefaultValue(PipButtonPolicy.Hidden)]
    public PipButtonPolicy PreviousButton { get => previous; set => Change(ref previous, value); }

    /// <summary>Gets or sets the next arrow policy. Hidden by default.</summary>
    [DefaultValue(PipButtonPolicy.Hidden)]
    public PipButtonPolicy NextButton { get => next; set => Change(ref next, value); }

    /// <summary>Gets or sets the gap between 44 logical pixel targets, 0–64 logical pixels, default 8.</summary>
    [DefaultValue(8)]
    public int Spacing { get => spacing; set => Change(ref spacing, Metric(value, 0, 64)); }

    /// <summary>Gets or sets the normal side, 1–44 logical pixels, default 8.</summary>
    [DefaultValue(8)]
    public int IndicatorSize { get => normalSize; set => Change(ref normalSize, Metric(value, 1, 44)); }

    /// <summary>Gets or sets the selected side, 1–44 logical pixels, default 14.</summary>
    [DefaultValue(14)]
    public int SelectedIndicatorSize { get => selectedSize; set => Change(ref selectedSize, Metric(value, 1, 44)); }

    /// <summary>Gets or sets the normal geometry, initially a circle.</summary>
    [DefaultValue(PipShape.Circle)]
    public PipShape IndicatorShape { get => shape; set => Change(ref shape, value); }

    /// <summary>Gets or sets the selected geometry, initially a circle.</summary>
    [DefaultValue(PipShape.Circle)]
    public PipShape SelectedIndicatorShape { get => selectedShape; set => Change(ref selectedShape, value); }

    /// <summary>Gets or sets a borrowed normal fill. Null follows the theme. Brush changes repaint.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Brush? IndicatorBrush { get => normalBrush; set { Verify(); SetBrushField(ref normalBrush, value); } }

    /// <summary>Gets or sets a borrowed selected fill. Null follows the theme accent. Brush changes repaint.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Brush? SelectedIndicatorBrush { get => selectedBrush; set { Verify(); SetBrushField(ref selectedBrush, value); } }

    /// <summary>Gets or sets an optional runtime paint selector receiving the zero-based page and selection flag.</summary>
    /// <remarks>Called synchronously for visible pages only. Return a value description. Exceptions propagate.
    /// Null restores the built-in sizes, shapes and brushes. Hit geometry is independent of appearance.
    /// A callback that changes the page window aborts the pending indicators and requests a new paint.
    /// Do not mutate selection or geometry on every paint.</remarks>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<int, bool, PipAppearance>? IndicatorPresenter { get => presenter; set => Change(ref presenter, value); }

    /// <summary>Requests the next page, starting at zero from no selection.</summary>
    /// <returns>True if one request was issued, even if a callback redirected it.</returns>
    public bool MoveNext() => Step(true);

    /// <summary>Requests the preceding page. No selection has no preceding page.</summary>
    /// <returns>True if one request was issued, even if a callback redirected it.</returns>
    public bool MovePrevious() => Step(false);

    private bool CanStep(bool forward) => SelectedIndex < 0 ? forward && PageCount > 0 :
        PageCount > 1 && (wrap || (forward ? SelectedIndex < PageCount - 1 : SelectedIndex > 0));

    private bool Step(bool forward)
    {
        Verify();
        if (!CanStep(forward)) return false;
        if (forward && SelectedIndex == PageCount - 1) SelectedIndex = 0;
        else if (!forward && SelectedIndex == 0) SelectedIndex = PageCount - 1;
        else if (carousel is not null) return forward ? carousel.MoveNext() : carousel.MovePrevious();
        else SelectedIndex += forward ? 1 : -1;
        return true;
    }

    private const int Back = -2, Forward = -3;
    private bool Vertical => orientation == Orientation.Vertical;
    private bool Reversed => !Vertical && RightToLeft == RightToLeft.Yes;

    private readonly record struct Window(int First, int Length, bool Before, bool After, bool Vertical,
        bool Reversed, int Start, int Cross, int Side, int Thickness, int Pitch)
    {
        internal int Slots => Length + (Before ? 1 : 0) + (After ? 1 : 0);
        internal int Page(int slot) => Before && slot == 0 ? Back :
            After && slot == Slots - 1 ? Forward : First + (slot - (Before ? 1 : 0));

        internal Rectangle Bounds(int slot)
        {
            int position = Start + (Reversed ? Slots - 1 - slot : slot) * Pitch;
            return Vertical ? new(Cross, position, Thickness, Side) : new(position, Cross, Side, Thickness);
        }

        internal int Slot(int page)
        {
            if (page == Back && Before) return 0;
            if (page == Forward && After) return Slots - 1;
            return page >= First && page < First + Length ? page - First + (Before ? 1 : 0) : -1;
        }
    }

    private Window Measure()
    {
        var area = ClientRectangle;
        int length = Vertical ? area.Height : area.Width;
        int cross = Vertical ? area.Width : area.Height;
        if (length <= 0 || cross <= 0 || PageCount == 0) return default;
        int target = Math.Max(1, LogicalToDeviceUnits(44));
        int side = Math.Min(target, length), thickness = Math.Min(target, cross);
        int pitch = side + LogicalToDeviceUnits(spacing);
        int capacity = 1 + (length - side) / pitch;
        bool before = previous == PipButtonPolicy.Always || previous == PipButtonPolicy.Auto && CanStep(false);
        bool after = next == PipButtonPolicy.Always || next == PipButtonPolicy.Auto && CanStep(true);
        int arrows = (before ? 1 : 0) + (after ? 1 : 0);
        if (capacity <= arrows) { before = after = false; arrows = 0; }
        int visible = Math.Min(PageCount, Math.Min(maximum, capacity - arrows));
        int first = Math.Clamp(SelectedIndex - visible / 2, 0, PageCount - visible);
        int start = (length - side - (visible + arrows - 1) * pitch) / 2;
        return new(first, visible, before, after, Vertical, Reversed,
            start + (Vertical ? area.Y : area.X), (cross - thickness) / 2 + (Vertical ? area.X : area.Y),
            side, thickness, pitch);
    }

    private bool Activate(int page)
    {
        if (!Enabled || !Visible || IsDisposed || Disposing || Measure().Slot(page) < 0) return false;
        if (page < 0) return Step(page == Forward);
        SelectedIndex = page;
        return true;
    }

    private void GeometryChanged()
    {
        revision++;
        if (peers is null || IsDisposed || Disposing) return;
        RetirePeers(Measure());
        if (IsAccessibilityObjectCreated) NotifyAccessibilityClients(AccessibleEvents.Reorder);
    }

    /// <inheritdoc/>
    protected override void OnSizeChanged(EventArgs e)
    {
        GeometryChanged();
        if (!IsDisposed) base.OnSizeChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnDpiChanged(EventArgs e)
    {
        GeometryChanged();
        if (!IsDisposed) base.OnDpiChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnRightToLeftChanged(EventArgs e)
    {
        GeometryChanged();
        if (!IsDisposed) base.OnRightToLeftChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnLocationChanged(EventArgs e)
    {
        revision++;
        base.OnLocationChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            var key = (e.PointerKind, e.PointerId);
            presses.Remove(key);
            var window = Measure();
            for (int i = 0; i < window.Slots; i++)
            {
                if (!window.Bounds(i).Contains(e.Location)) continue;
                presses[key] = new(window.Page(i), window, revision, SourceGeneration);
                break;
            }
        }
        base.OnMouseDown(e);
    }

    /// <inheritdoc/>
    protected override void OnClick(MouseEventArgs e)
    {
        // Mounted mouse and touch deliver Click before MouseUp. Never reinterpret a release
        // against a replacement page, even when its rectangle happens to be identical.
        if (e.Button != MouseButtons.Left) { base.OnClick(e); return; }
        if (!presses.Remove((e.PointerKind, e.PointerId), out var press)) return;
        bool Current() => !IsDisposed && !Disposing && Enabled && Visible && press.Revision == revision &&
            press.Generation == SourceGeneration && press.Layout == Measure() &&
            press.Layout.Bounds(press.Layout.Slot(press.Page)).Contains(e.Location);
        if (!Current()) return;
        base.OnClick(e);
        if (Current()) Activate(press.Page);
    }

    /// <inheritdoc/>
    protected override void OnMouseUp(MouseEventArgs e)
    {
        presses.Remove((e.PointerKind, e.PointerId));
        base.OnMouseUp(e);
    }

    internal override void CancelPointerInteraction(int? pointerId = null)
    {
        if (pointerId is null) presses.Clear();
        else foreach (var key in presses.Keys)
            if (key.Id == pointerId) presses.Remove(key);
        base.CancelPointerInteraction(pointerId);
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (IsDisposed || !Focused || !Enabled || e.Handled || e.Control || e.Alt || PageCount == 0) return;
        if (e.KeyCode is Keys.Home or Keys.End)
        {
            e.Handled = true;
            SelectedIndex = e.KeyCode == Keys.Home ? 0 : PageCount - 1;
        }
        else if (e.KeyCode == (Vertical ? Keys.Up : Reversed ? Keys.Right : Keys.Left)) e.Handled = MovePrevious();
        else if (e.KeyCode == (Vertical ? Keys.Down : Reversed ? Keys.Left : Keys.Right)) e.Handled = MoveNext();
    }

    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (IsDisposed) return;
        var window = Measure();
        if (window.Length == 0) return;
        if (presenter is not { } select)
        {
            DrawWindow(e, window, null);
            return;
        }

        // Resolve the complete bounded frame before drawing its first pixel. A selector may
        // redirect selection, move the pager, replace the source, or dispose this control.
        long version = revision, generation = SourceGeneration;
        var descriptions = System.Buffers.ArrayPool<PipAppearance>.Shared.Rent(window.Length);
        try
        {
            for (int i = 0; i < window.Length; i++)
            {
                int page = window.First + i;
                descriptions[i] = select(page, page == SelectedIndex);
                if (IsDisposed || Disposing) return;
                if (version != revision || generation != SourceGeneration || window != Measure())
                {
                    Invalidate();
                    return;
                }
            }
            DrawWindow(e, window, descriptions);
        }
        finally { System.Buffers.ArrayPool<PipAppearance>.Shared.Return(descriptions, clearArray: true); }
    }

    private void DrawWindow(PaintEventArgs e, Window window, PipAppearance[]? descriptions)
    {
        using var paint = new SKPaint { IsAntialias = true, StrokeWidth = Math.Max(1, LogicalToDeviceUnits(2)) };
        using var path = new SKPathBuilder();
        for (int slot = 0; slot < window.Slots; slot++)
        {
            int page = window.Page(slot);
            var cell = window.Bounds(slot);
            float x = cell.X + cell.Width / 2f, y = cell.Y + cell.Height / 2f;
            int limit = Math.Min(cell.Width, cell.Height);
            if (page < 0)
            {
                float d = limit / 7f;
                float sign = (page == Forward) != Reversed ? d : -d;
                paint.Color = Enabled && CanStep(page == Forward) ? Theme.ForegroundColor : Theme.ForegroundDisabledColor;
                paint.Style = SKPaintStyle.Stroke;
                if (Vertical) { path.MoveTo(x - d, y - sign / 2); path.LineTo(x, y + sign / 2); path.LineTo(x + d, y - sign / 2); }
                else { path.MoveTo(x - sign / 2, y - d); path.LineTo(x + sign / 2, y); path.LineTo(x - sign / 2, y + d); }
                using var arrow = path.Detach();
                e.Canvas.DrawPath(arrow, paint);
                continue;
            }
            bool selected = page == SelectedIndex;
            var appearance = descriptions?[page - window.First] ?? (selected
                ? new PipAppearance(selectedShape, selectedSize, selectedBrush)
                : new PipAppearance(shape, normalSize, normalBrush));
            float r = Math.Clamp(LogicalToDeviceUnits(Math.Clamp(appearance.Size, 1, 44)), 1, limit) / 2f;
            var bounds = new SKRect(x - r, y - r, x + r, y + r);
            switch (appearance.Shape)
            {
                case PipShape.Square: path.AddRect(bounds); break;
                case PipShape.Diamond:
                    path.MoveTo(x, y - r); path.LineTo(x + r, y); path.LineTo(x, y + r); path.LineTo(x - r, y); path.Close();
                    break;
                default: path.AddOval(bounds); break;
            }
            using var outline = path.Detach();
            if (appearance.Brush is not null && Enabled)
                SkiaShapeRenderer.Render(e.Canvas, outline, bounds, appearance.Brush, null, 0, default, default, 1);
            else
            {
                paint.Style = SKPaintStyle.Fill;
                paint.Color = !Enabled ? Theme.ForegroundDisabledColor : selected ? Theme.AccentColor : Theme.ForegroundColor;
                e.Canvas.DrawPath(outline, paint);
            }
            if (Focused && (selected || SelectedIndex < 0 && page == 0) && limit > 6)
            {
                paint.Style = SKPaintStyle.Stroke;
                paint.Color = Theme.ForegroundColor;
                e.Canvas.DrawRect(new SKRect(cell.Left + 2, cell.Top + 2, cell.Right - 2, cell.Bottom - 2), paint);
            }
        }
    }
}
