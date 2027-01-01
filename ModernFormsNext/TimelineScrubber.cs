using System.ComponentModel;
using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Renderers;

namespace ModernFormsNext;

/// <summary>An immutable point of interest in a timeline snapshot.</summary>
/// <param name="Id">Nonblank, ordinally unique identifier.</param>
/// <param name="Time">Absolute offset. Points outside the current domain are retained but ignored.</param>
/// <param name="Label">Optional display and accessibility text.</param>
/// <param name="Color">Optional marker ink. High contrast takes precedence.</param>
public sealed record TimelineMarker(string Id, TimeSpan Time, string? Label = null, SkiaSharp.SKColor? Color = null);

/// <summary>Identifies the value manipulated by a timeline interaction.</summary>
public enum TimelinePart
{
    /// <summary>The playback offset.</summary>
    Position,
    /// <summary>The inclusive lower trim bound.</summary>
    Start,
    /// <summary>The inclusive upper trim bound.</summary>
    End
}

/// <summary>Immutable snapshot of one user interaction.</summary>
/// <param name="part">The edited value.</param>
/// <param name="time">Preview or committed offset, in ticks relative to the application origin.</param>
/// <param name="canceled">True for an abandoned drag.</param>
public sealed class TimelineEventArgs(TimelinePart part, TimeSpan time, bool canceled = false) : EventArgs
{
    /// <summary>Gets the target of the gesture.</summary>
    public TimelinePart Part { get; } = part;
    /// <summary>Gets the proposed or committed offset.</summary>
    public TimeSpan Time { get; } = time;
    /// <summary>Gets whether this drag ended without a commit.</summary>
    public bool Canceled { get; } = canceled;
}

/// <summary>Edits an exact time offset with markers, a viewport and optional trim handles.</summary>
/// <remarks>Access on the UI thread. Signed offsets are supported. The host owns playback and
/// assigns Position to synchronize it. Assigning state during a preview supersedes that gesture.
/// A zero-length domain is stationary. Individual bound setters move the opposite bound if needed.</remarks>
/// <example><code>
/// var ruler = new TimelineScrubber { Maximum = TimeSpan.FromHours(2) };
/// ruler.SeekRequested += (_, e) => Console.WriteLine(e.Time);
/// </code></example>
public sealed partial class TimelineScrubber : Control
{
    private long minimum, maximum = TimeSpan.TicksPerMinute, position, left, right = TimeSpan.TicksPerMinute;
    private long start, end = TimeSpan.TicksPerMinute, interval, revision;
    private bool selection, snap;
    private int marker = -1;
    private IReadOnlyList<TimelineMarker> markers = Array.Empty<TimelineMarker>();
    private Func<TimeSpan, string>? formatter;
    private TimelinePart active;

    /// <summary>Creates a focusable one-minute ruler with no playback scheduler.</summary>
    public TimelineScrubber()
    {
        TabStop = true;
        SetControlBehavior(ControlBehaviors.Selectable | ControlBehaviors.Hoverable);
    }

    /// <summary>Gets the theme defaults for timeline instances.</summary>
    public new static ControlStyle DefaultStyle { get; } = new(Control.DefaultStyle, s => s.BackgroundColor = Theme.BackgroundColor);

    /// <inheritdoc/>
    public override ControlStyle Style { get; } = new(DefaultStyle);

    /// <inheritdoc/>
    protected override Size DefaultSize => new(400, 104);

    /// <inheritdoc/>
    public override Size GetPreferredSize(Size proposedSize)
        => new(400, Math.Max(104, Style.GetFontSize() * 7));

    /// <summary>Gets or sets the first offset, initially zero. Changing the domain restores the full view.</summary>
    public TimeSpan Minimum { get => At(minimum); set => SetDomain(value, At(Math.Max(value.Ticks, maximum))); }

    /// <summary>Gets or sets the last offset, initially one minute.</summary>
    public TimeSpan Maximum { get => At(maximum); set => SetDomain(At(Math.Min(minimum, value.Ticks)), value); }

    /// <summary>Gets or sets the committed offset clamped to the domain. Assignments never request a seek.</summary>
    public TimeSpan Position
    {
        get => At(position);
        set
        {
            long next = Clamp(value.Ticks, minimum, maximum);
            if (next == position && drag == null && marker < 0) return;
            bool changed = position != next;
            bool announce = marker >= 0 || next == minimum || next == maximum ||
                position / TimeSpan.TicksPerSecond != next / TimeSpan.TicksPerSecond;
            position = next;
            marker = -1;
            Changed(changed, announce: announce);
        }
    }

    /// <summary>Gets the first visible offset. Use <see cref="SetViewport"/> to pan.</summary>
    public TimeSpan VisibleStart => At(left);
    /// <summary>Gets the last visible offset.</summary>
    public TimeSpan VisibleEnd => At(right);
    /// <summary>Gets the lower trim offset, initially zero.</summary>
    public TimeSpan SelectionStart => At(start);
    /// <summary>Gets the upper trim offset, initially one minute.</summary>
    public TimeSpan SelectionEnd => At(end);
    /// <summary>Gets or sets whether trim handles are editable. Defaults to false.</summary>
    public bool SelectionEnabled
    {
        get => selection;
        set
        {
            if (selection == value) return;
            selection = value;
            peerVersion++;
            active = TimelinePart.Position;
            Changed();
        }
    }

    /// <summary>Gets or sets the user snap grid relative to Minimum. Zero disables the grid.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The interval is negative.</exception>
    public TimeSpan SnapInterval
    {
        get => At(interval);
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value.Ticks);
            if (interval == value.Ticks) return;
            interval = value.Ticks;
            Changed();
        }
    }

    /// <summary>Gets or sets whether nearby markers attract pointer edits. Defaults to false.</summary>
    public bool SnapToMarkers
    {
        get => snap;
        set { if (snap != value) { snap = value; Changed(); } }
    }

    /// <summary>Gets or replaces a copied snapshot ordered by time then ordinal ID. Initially empty.</summary>
    /// <exception cref="ArgumentNullException">The snapshot is null.</exception>
    /// <exception cref="ArgumentException">A marker is null or its ID is blank or duplicated.</exception>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public IReadOnlyList<TimelineMarker> Markers
    {
        get => markers;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            long stamp = revision;
            var copy = value.ToArray();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in copy)
                if (item == null || string.IsNullOrWhiteSpace(item.Id) || !ids.Add(item.Id))
                    throw new ArgumentException("Every marker must have a unique nonblank ID.", nameof(value));
            Array.Sort(copy, (a, b) => a.Time != b.Time ? a.Time.CompareTo(b.Time) : string.CompareOrdinal(a.Id, b.Id));
            if (!Current(stamp)) return;
            markers = Array.AsReadOnly(copy);
            peerVersion++;
            marker = -1;
            Changed();
        }
    }

    /// <summary>Gets the explicitly selected marker or null after an ordinary seek or snapshot replacement.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public TimelineMarker? SelectedMarker => marker < 0 ? null : markers[marker];

    /// <summary>Gets or sets an optional UI-thread tick formatter. Null uses localized durations.</summary>
    /// <remarks>The callback should be side-effect free. Rendering stops if the model is replaced.</remarks>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<TimeSpan, string>? TickFormatter
    {
        get => formatter;
        set { if (formatter != value) { formatter = value; Changed(); } }
    }

    /// <summary>Raised once before the first pointer preview.</summary>
    public event EventHandler<TimelineEventArgs>? DragStarted;
    /// <summary>Raised for a proposed playhead edit before commit. Position is still unchanged.</summary>
    public event EventHandler<TimelineEventArgs>? PositionChanging;
    /// <summary>Raised when a committed position changes, including programmatic updates.</summary>
    public event EventHandler? PositionChanged;
    /// <summary>Raised after a user playhead commit, even when the time was unchanged.</summary>
    public event EventHandler<TimelineEventArgs>? SeekRequested;
    /// <summary>Raised after a trim boundary changes, including domain clamping.</summary>
    public event EventHandler? SelectionChanged;
    /// <summary>Raised after a pointer commit or cancellation while still attached, live and not superseded by another gesture. Inspect <see cref="TimelineEventArgs.Canceled"/>.</summary>
    public event EventHandler<TimelineEventArgs>? DragEnded;

    /// <summary>Sets both limits, clamps position and trim, and shows the full domain.</summary>
    /// <param name="first">Inclusive lower bound.</param>
    /// <param name="last">Inclusive upper bound.</param>
    /// <exception cref="ArgumentException">The bounds are inverted.</exception>
    public void SetDomain(TimeSpan first, TimeSpan last)
    {
        if (first > last) throw new ArgumentException("Inverted timeline.", nameof(last));
        var previous = (position, start, end);
        bool full = start == minimum && end == maximum;
        peerVersion++;
        minimum = left = first.Ticks;
        maximum = right = last.Ticks;
        position = Clamp(position, minimum, maximum);
        start = full ? minimum : Clamp(start, minimum, maximum);
        end = full ? maximum : Clamp(end, minimum, maximum);
        marker = -1;
        Changed(previous.position != position, (previous.start, previous.end) != (start, end));
    }

    /// <summary>Sets the visible interval without moving the playhead.</summary>
    /// <param name="first">First visible offset.</param>
    /// <param name="last">Last visible offset.</param>
    /// <exception cref="ArgumentOutOfRangeException">Outside the domain, reversed, or empty in a nonempty domain.</exception>
    public void SetViewport(TimeSpan first, TimeSpan last)
    {
        if (first < Minimum || last > Maximum || first > last || (first == last && minimum != maximum))
            throw new ArgumentOutOfRangeException(nameof(first));
        left = first.Ticks;
        right = last.Ticks;
        Changed();
    }

    /// <summary>Clamps an ordered trim interval to the domain without seeking.</summary>
    /// <param name="first">Lower trim offset.</param>
    /// <param name="last">Upper trim offset, possibly equal to the lower.</param>
    /// <exception cref="ArgumentException">The bounds are inverted.</exception>
    public void SetSelection(TimeSpan first, TimeSpan last)
    {
        if (first > last) throw new ArgumentException("Inverted selection.", nameof(last));
        var old = (start, end);
        start = Clamp(first.Ticks, minimum, maximum);
        end = Clamp(last.Ticks, minimum, maximum);
        Changed(false, old != (start, end));
    }

    private static TimeSpan At(long ticks) => TimeSpan.FromTicks(ticks);
    private static long Clamp(Int128 ticks, long low, long high) => checked((long)Int128.Clamp(ticks, low, high));
    internal bool Current(long stamp) => revision == stamp && !IsDisposed && !Disposing;
    internal long Revision => revision;
    private bool formatting;
    internal string FormatTick(TimeSpan time)
    {
        if (formatter == null || formatting || IsPreview()) return time.ToString("g", System.Globalization.CultureInfo.CurrentCulture);
        formatting = true;
        try { return formatter(time) ?? string.Empty; }
        finally { formatting = false; }
    }
    // The Designer can own the site on a composite root while its children are unsited.
    private bool IsPreview()
    {
        int depth = 0;
        for (Control? current = this; current != null; current = current.Parent)
            if (++depth > 512 || current.Site?.DesignMode == true) return true;
        return false;
    }

    private bool Ready => !IsDisposed && !Disposing && Visible && Enabled && FindWindow()?.InputBindingsClosed != true;

    private void Changed(bool moved = false, bool trimmed = false, bool announce = true)
    {
        long stamp = ++revision;
        CancelDrag();
        if (!Current(stamp)) return;
        Invalidate();
        if (moved && Current(stamp)) PositionChanged?.Invoke(this, EventArgs.Empty);
        if (trimmed && Current(stamp)) SelectionChanged?.Invoke(this, EventArgs.Empty);
        if (announce && Current(stamp)) NotifyAccessibilityClients(AccessibleEvents.RangeValueChanged);
    }

    internal int Bound(long time, bool after = false)
    {
        int lo = 0, hi = markers.Count;
        while (lo < hi)
        {
            int mid = lo + (hi - lo) / 2;
            long t = markers[mid].Time.Ticks;
            if (t < time || (after && t == time)) lo = mid + 1;
            else hi = mid;
        }
        return lo;
    }

    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (!IsDisposed && !Disposing) RenderManager.Render(this, e);
    }
}
