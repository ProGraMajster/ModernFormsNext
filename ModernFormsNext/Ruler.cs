using System.ComponentModel;
using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Renderers;

namespace ModernFormsNext;

/// <summary>Specifies how the ruler reading is marked.</summary>
public enum RulerMarker
{
    /// <summary>Hide the reading.</summary>
    None,
    /// <summary>Draw a line across the scale.</summary>
    Line,
    /// <summary>Point at the scale with a triangle.</summary>
    Triangle
}

/// <summary>A visible tick in logical client coordinates.</summary>
/// <param name="Value">The measurement in caller-defined units.</param>
/// <param name="Position">The logical x or y coordinate.</param>
/// <param name="IsMajor">Whether this tick is eligible for a label.</param>
public readonly record struct RulerTick(double Value, double Position, bool IsMajor);

/// <summary>Describes an uncommitted ruler reading. Set <see cref="CancelEventArgs.Cancel"/> to veto it.</summary>
/// <param name="oldValue">The previous reading.</param>
/// <param name="newValue">The proposed bounded reading.</param>
public sealed class RulerValueChangingEventArgs(double oldValue, double newValue) : CancelEventArgs
{
    /// <summary>Gets the reading before the request.</summary>
    public double OldValue { get; } = oldValue;
    /// <summary>Gets the proposed reading.</summary>
    public double NewValue { get; } = newValue;
}

/// <summary>Displays a calibrated coordinate scale with an optional interactive reading.</summary>
/// <remarks>
/// Use on the UI thread. All numeric inputs must be finite. Zoom and intervals must be positive.
/// Changes invalidate the scale. The caller supplies calibration in logical pixels per unit.
/// The first contact owns a drag. Reconfiguring the scale or changing its client geometry
/// ends the gesture. A singular range is read-only and skipped during keyboard navigation.
/// </remarks>
/// <example><code>var ruler = new Ruler { Minimum = -50, Origin = -50, Zoom = 2, Editable = true };</code></example>
[DefaultEvent(nameof(ValueChanged)), DefaultProperty(nameof(Value))]
public class Ruler : Control
{
    private double minimum, maximum = 100, reading, origin, offset, zoom = 1, major = 10, minor = 1;
    private bool editable, mirrored, fixedCursor, snap;
    private Orientation orientation;
    private RulerMarker marker = RulerMarker.Line;
    private Func<double, string>? formatter;
    private int? pointer;
    private double dragStart, initialValue;
    private (Rectangle Bounds, Rectangle Content, int Dpi) dragGeometry;
    private long revision;

    /// <summary>Creates a passive horizontal scale from zero through 100.</summary>
    public Ruler()
    {
        TabStop = false;
        SetControlBehavior(ControlBehaviors.Selectable, false);
    }

    /// <inheritdoc/>
    protected override Size DefaultSize => new(240, 36);

    /// <summary>Gets or sets the inclusive lower bound. A canceled clamp preserves both bounds.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The bound is nonfinite or above Maximum.</exception>
    [DefaultValue(0d)]
    public double Minimum { get => minimum; set => SetRange(value, maximum); }

    /// <summary>Gets or sets the inclusive upper bound. A canceled clamp preserves both bounds.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The bound is nonfinite or below Minimum.</exception>
    [DefaultValue(100d)]
    public double Maximum { get => maximum; set => SetRange(minimum, value); }

    /// <summary>Gets or sets the reading. Assignments clamp without snapping, even in passive mode.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The reading is nonfinite.</exception>
    [Bindable(true), DefaultValue(0d)]
    public double Value { get => reading; set => Change(minimum, maximum, Finite(value), false); }

    /// <summary>Raised before a different reading commits. A newer mutation supersedes the pending request.</summary>
    [Browsable(true)]
    public event EventHandler<RulerValueChangingEventArgs>? ValueChanging;
    /// <summary>Raised once per committed reading after invalidation and before accessibility notifications.</summary>
    [Browsable(true)]
    public event EventHandler? ValueChanged;

    /// <summary>Sets both inclusive bounds atomically, proposing a clamped reading when needed.</summary>
    /// <param name="lower">Finite lower bound.</param>
    /// <param name="upper">Finite upper bound, possibly equal to the lower bound.</param>
    /// <exception cref="ArgumentOutOfRangeException">Bounds are inverted or nonfinite.</exception>
    public void SetRange(double lower, double upper)
    {
        if (Finite(lower) > Finite(upper)) throw new ArgumentOutOfRangeException(nameof(upper));
        Change(lower, upper, reading, false);
    }

    /// <summary>Gets or sets the value at the displaced start of the scale. Defaults to zero.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is nonfinite.</exception>
    [DefaultValue(0d)]
    public double Origin { get => origin; set => Update(ref origin, Finite(value)); }

    /// <summary>Gets or sets displacement in logical pixels along the increasing axis. Defaults to zero.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is nonfinite.</exception>
    [DefaultValue(0d)]
    public double Offset { get => offset; set => Update(ref offset, Finite(value)); }

    /// <summary>Gets or sets positive logical pixels per unit, initially one.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is nonfinite or nonpositive.</exception>
    [DefaultValue(1d)]
    public double Zoom { get => zoom; set => Update(ref zoom, Positive(value)); }

    /// <summary>Gets or sets positive label and page spacing in scale units, initially ten.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is nonfinite or nonpositive.</exception>
    [DefaultValue(10d)]
    public double MajorInterval { get => major; set => Update(ref major, Positive(value), true); }

    /// <summary>Gets or sets positive minor tick, arrow and snap spacing in units, initially one.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is nonfinite or nonpositive.</exception>
    [DefaultValue(1d)]
    public double MinorInterval { get => minor; set => Update(ref minor, Positive(value), true); }

    /// <summary>Gets or sets the axis, increasing rightward or downward by default.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The enum value is undefined.</exception>
    [DefaultValue(Orientation.Horizontal)]
    public Orientation Orientation
    {
        get => orientation;
        set => Update(ref orientation, Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(value)));
    }

    /// <summary>Gets or sets the cursor shape. Defaults to a line.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The enum value is undefined.</exception>
    [DefaultValue(RulerMarker.Line)]
    public RulerMarker Marker
    {
        get => marker;
        set => Update(ref marker, Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(value)));
    }

    /// <summary>Gets or sets whether the increasing axis starts at the opposite edge.</summary>
    [DefaultValue(false)]
    public bool Mirrored { get => mirrored; set => Update(ref mirrored, value); }

    /// <summary>Gets or sets whether Value replaces Origin at the center plus Offset. Dragging moves the scale.</summary>
    [DefaultValue(false)]
    public bool FixedCursor { get => fixedCursor; set => Update(ref fixedCursor, value); }

    /// <summary>Gets or sets whether user input rounds to zero-based minor multiples, preserving endpoints.</summary>
    [DefaultValue(false)]
    public bool SnapToTicks { get => snap; set => Update(ref snap, value); }

    /// <summary>Gets or sets whether input can change the reading. Selectability and TabStop require a non-singular range.</summary>
    [DefaultValue(false)]
    public bool Editable
    {
        get => editable;
        set
        {
            if (editable == value) return;
            editable = value;
            revision++;
            StopDrag();
            UpdateSelectability();
            RefreshRange();
        }
    }

    /// <summary>Gets or sets the UI-thread label and accessible text formatter. Null uses current culture.</summary>
    /// <remarks>Return an empty string to omit a label. Keep this callback pure and inexpensive.</remarks>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<double, string>? UnitFormatter
    {
        get => formatter;
        set
        {
            if (formatter == value) return;
            Update(ref formatter, value);
            if (!IsDisposed && !Disposing) NotifyAccessibilityClients(AccessibleEvents.ValueChange);
        }
    }

    internal string Format(double value) => formatter?.Invoke(value) ?? value.ToString("G12");
    private bool HasEditableRange => editable && minimum < maximum;
    internal bool CanEdit => HasEditableRange && Enabled && Visible && !IsDisposed && !Disposing;
    internal bool OwnsDrag(int pointerId) => pointer == pointerId && Capture;

    private void UpdateSelectability()
    {
        SetControlBehavior(ControlBehaviors.Selectable, HasEditableRange);
        if (IsDisposed || Disposing) return;
        TabStop = HasEditableRange;
        if (!IsDisposed && !Disposing) NotifyAccessibilityClients(AccessibleEvents.StateChange);
    }

    private bool Horizontal => orientation == Orientation.Horizontal;
    private int Direction => mirrored ? -1 : 1;

    private static double Finite(double value) => double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value));
    private static double Positive(double value) => Finite(value) > 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    private static double Saturate(double value) => Math.Clamp(value, double.MinValue, double.MaxValue);

    private void Update<T>(ref T field, T value, bool range = false)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        StopDrag();
        field = value;
        revision++;
        if (range) RefreshRange();
        else Invalidate();
    }

    private void RefreshRange()
    {
        if (IsDisposed || Disposing) return;
        Invalidate();
        NotifyAccessibilityClients(AccessibleEvents.RangeValueChanged);
    }

    private bool Change(double lower, double upper, double next, bool input)
    {
        if (IsDisposed || Disposing || (input && !CanEdit)) return false;
        next = Math.Clamp(next, lower, upper);
        bool changed = next != reading;
        if (!changed && lower == minimum && upper == maximum) return true;
        if (changed && ValueChanging is { } handler)
        {
            long before = revision;
            var proposal = new RulerValueChangingEventArgs(reading, next);
            handler(this, proposal);
            if (proposal.Cancel || before != revision || IsDisposed || Disposing || (input && !CanEdit)) return false;
        }
        bool rangeChanged = minimum != lower || maximum != upper;
        bool wasSelectable = HasEditableRange;
        (minimum, maximum, reading) = (lower, upper, next);
        long committed = ++revision;
        if (rangeChanged || !input) StopDrag();
        if (wasSelectable != HasEditableRange) UpdateSelectability();
        if (IsDisposed || Disposing || revision != committed) return true;
        Invalidate();
        if (changed) ValueChanged?.Invoke(this, EventArgs.Empty);
        if (!IsDisposed && !Disposing && committed == revision)
        {
            if (changed) NotifyAccessibilityClients(AccessibleEvents.ValueChange);
            if (rangeChanged && !IsDisposed && !Disposing) NotifyAccessibilityClients(AccessibleEvents.RangeValueChanged);
        }
        return true;
    }

    private Axis Geometry()
    {
        Rectangle r = LogicalPaddedClientRectangle;
        double start = Horizontal ? r.Left : r.Top;
        double length = Horizontal ? r.Width : r.Height;
        double anchor = start + (fixedCursor ? length / 2 : mirrored ? length : 0);
        return new(start, start + length, anchor + Direction * offset, fixedCursor ? reading : origin, Direction * zoom);
    }

    private readonly record struct Axis(double Start, double End, double Anchor, double Origin, double Scale)
    {
        public double Project(double value)
        {
            double delta = value - Origin;
            // Subtraction can overflow even when a small zoom makes the result representable.
            return Saturate(double.IsFinite(delta) ? Math.FusedMultiplyAdd(delta, Scale, Anchor)
                : Math.FusedMultiplyAdd(value, Scale, Anchor - Origin * Scale));
        }

        public double Invert(double position)
        {
            double delta = position - Anchor;
            double units = delta / Scale;
            if (double.IsFinite(units)) return Saturate(Origin + units);
            // Divide a half-span first when opposite finite endpoints exceed MaxValue.
            double half = double.IsFinite(delta) ? delta / 2 : position / 2 - Anchor / 2;
            return Saturate((Origin / 2 + half / Scale) * 2);
        }
    }

    /// <summary>Projects a measurement without clipping to the range.</summary>
    /// <param name="value">Finite measurement.</param>
    /// <returns>Logical client x or y, saturated at the finite double limits.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The measurement is nonfinite.</exception>
    public double ValueToPosition(double value) => Geometry().Project(Finite(value));

    /// <summary>Converts a logical client coordinate to a bounded reading without snapping.</summary>
    /// <param name="position">Finite x or y along the selected axis.</param>
    /// <returns>The nearest in-range reading, including the sole value of a singular range.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The coordinate is nonfinite.</exception>
    public double PositionToValue(double position) => Math.Clamp(Geometry().Invert(Finite(position)), minimum, maximum);

    /// <summary>Enumerates visible zero-based ticks in increasing value order, minor series then major series.</summary>
    /// <returns>At most 512 ticks per series. Dense grids are thinned by powers of two. Major ticks may overlay minor ticks.</returns>
    public IEnumerable<RulerTick> GetVisibleTicks()
    {
        Axis axis = Geometry();
        if (axis.End <= axis.Start) yield break;
        double first = axis.Invert(axis.Start), last = axis.Invert(axis.End);
        double low = Math.Max(minimum, Math.Min(first, last)), high = Math.Min(maximum, Math.Max(first, last));
        if (high < low) yield break;
        for (int series = 0; series < 2; series++)
        {
            double step = series == 0 ? minor : major;
            double target = Math.Max(2, (axis.End - axis.Start) / 510) / Math.Abs(axis.Scale);
            // Jump directly to a drawable stride, even for subnormal intervals.
            if (step < target)
            {
                int shift = Math.ILogB(Math.Min(target, double.MaxValue)) - Math.ILogB(step);
                step = Math.ScaleB(step, shift);
                if (step < target) step *= 2;
            }
            if (!double.IsFinite(step))
            {
                double zero = axis.Project(0);
                if (low <= 0 && high >= 0 && zero >= axis.Start && zero <= axis.End)
                    yield return new(0, zero, series == 1);
                continue;
            }
            double remainder = low % step;
            double start = remainder > 0 ? low + (step - remainder) : low - remainder;
            double previous = double.NegativeInfinity;
            for (int i = 0; i < 512; i++)
            {
                double tick = Math.FusedMultiplyAdd(i, step, start);
                if (tick > high || tick <= previous || !double.IsFinite(tick)) break;
                previous = tick;
                double position = axis.Project(tick);
                if (tick >= low && position >= axis.Start && position <= axis.End)
                    yield return new(tick, position, series == 1);
            }
        }
    }

    internal bool Pick(double value)
    {
        if (snap && value > minimum && value < maximum)
        {
            double remainder = value % minor;
            value -= remainder;
            if (Math.Abs(remainder) >= minor - Math.Abs(remainder)) value += Math.CopySign(minor, remainder);
        }
        return Change(minimum, maximum, value, true);
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!CanEdit || e.Handled || e.Modifiers != Keys.None) return;
        double? next = e.KeyCode switch
        {
            Keys.Home => minimum, Keys.End => maximum,
            Keys.PageUp => reading + major, Keys.PageDown => reading - major,
            Keys.Left when Horizontal => reading - Direction * minor,
            Keys.Right when Horizontal => reading + Direction * minor,
            Keys.Up when !Horizontal => reading - Direction * minor,
            Keys.Down when !Horizontal => reading + Direction * minor,
            _ => null
        };
        if (next.HasValue)
        {
            e.Handled = true;
            Pick(next.Value);
        }
    }

    private double Coordinate(MouseEventArgs e) => (Horizontal ? e.X : e.Y) / (double)ScaleFactor.Width;

    /// <inheritdoc/>
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (!CanEdit || e.Button != MouseButtons.Left || !Capture || pointer.HasValue) return;
        var content = PaddedClientRectangle;
        if (!content.Contains(e.Location)) return;
        pointer = e.PointerId;
        dragGeometry = (Bounds, LogicalPaddedClientRectangle, DeviceDpi);
        dragStart = Coordinate(e);
        initialValue = reading;
        if (!fixedCursor) Pick(PositionToValue(dragStart));
    }

    /// <inheritdoc/>
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!Capture) pointer = null;
        if (pointer != e.PointerId || !CanEdit) return;
        // Borders and presentation padding can change without a ruler property setter.
        if (dragGeometry != (Bounds, LogicalPaddedClientRectangle, DeviceDpi))
        {
            StopDrag();
            return;
        }
        double position = Coordinate(e);
        Pick(fixedCursor ? initialValue - Direction * (position - dragStart) / zoom : PositionToValue(position));
    }

    /// <inheritdoc/>
    protected override void OnLostFocus(EventArgs e)
    {
        StopDrag();
        base.OnLostFocus(e);
    }

    private void StopDrag()
    {
        if (!pointer.HasValue) return;
        pointer = null;
        Capture = false;
    }

    /// <inheritdoc/>
    protected override void OnMouseUp(MouseEventArgs e)
    {
        // The shared mouse route clears capture before dispatching MouseUp.
        if (pointer.HasValue && pointer != e.PointerId) Capture = true;
        else StopDrag();
        base.OnMouseUp(e);
    }

    internal override void CancelPointerInteraction(int? pointerId = null)
    {
        if (pointerId.HasValue && pointer.HasValue && pointerId != pointer) return;
        pointer = null;
        base.CancelPointerInteraction(pointerId);
    }

    /// <inheritdoc/>
    protected override void OnEnabledChanged(EventArgs e)
    {
        revision++;
        if (!Enabled) StopDrag();
        base.OnEnabledChanged(e);
        if (HasEditableRange && !IsDisposed && !Disposing)
            NotifyAccessibilityClients(AccessibleEvents.RangeValueChanged);
    }

    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e)
    {
        revision++;
        if (!Visible) StopDrag();
        base.OnVisibleChanged(e);
        if (HasEditableRange && !IsDisposed && !Disposing)
            NotifyAccessibilityClients(AccessibleEvents.RangeValueChanged);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed) StopDrag();
        base.Dispose(disposing);
    }

    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        RenderManager.Render(this, e);
    }
}
