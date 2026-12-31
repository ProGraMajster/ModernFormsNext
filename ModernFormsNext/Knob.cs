using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Renderers;

namespace ModernFormsNext;

/// <summary>Specifies how a <see cref="Knob"/> displays its position.</summary>
public enum KnobStyle
{
    /// <summary>Fill the swept portion of the track.</summary>
    Arc,
    /// <summary>Draw a circular face with a radial indicator.</summary>
    Dial
}

/// <summary>Selects a bounded decimal value by rotating a pointer or using the keyboard.</summary>
/// <remarks>
/// Use on the UI thread. Pressing establishes an angular origin without changing the value.
/// Dragging follows the shortest signed angular change between samples. Crossing the center
/// resets the origin. Cancellation retains the last value and suppresses the commit event.
/// Horizontal keys mirror in right-to-left layouts. Explicit angular direction is physical.
/// </remarks>
/// <example><code>
/// var gain = new Knob { Minimum = -60m, Maximum = 6m, SmallChange = 0.5m, SnapToSteps = true };
/// gain.ValueCommitted += (_, _) => Console.WriteLine(gain.Value);
/// </code></example>
[DefaultProperty(nameof(Value)), DefaultEvent(nameof(ValueChanged)), DefaultBindingProperty(nameof(Value))]
public class Knob : Control
{
    private decimal minimum, maximum = 100, current, small = 1, large = 10, frequency = 10;
    private double start = 135, sweep = 270;
    private bool clockwise = true, snap, readOnly, showValue = true, showTicks, showPointer = true;
    private KnobStyle knobStyle;
    private float[]? ticks;
    private string? label;
    private NumberFormatInfo? format;
    private int? pointer;
    private double? lastAngle;
    private double dragPosition;
    private decimal initial;
    private long version;
    private AccessibilityControlLifetime? lifetime;

    /// <summary>Creates a selectable 104 by 104 logical pixel knob with a 0–100 range.</summary>
    public Knob()
    {
        TabStop = true;
        SetControlBehavior(ControlBehaviors.Hoverable | ControlBehaviors.Selectable);
    }

    /// <summary>Gets the shared theme defaults inherited by new knobs.</summary>
    public new static readonly ControlStyle DefaultStyle = new(Control.DefaultStyle,
        style => style.BackgroundColor = Theme.BackgroundColor);

    /// <inheritdoc/>
    public override ControlStyle Style { get; } = new(DefaultStyle);

    /// <inheritdoc/>
    protected override Size DefaultSize => new(104, 104);

    /// <summary>Gets or sets the inclusive lower bound, initially zero. Raises the upper bound if necessary.</summary>
    [Browsable(true)]
    public decimal Minimum
    {
        get => minimum;
        set => SetRange(value, Math.Max(value, maximum));
    }

    /// <summary>Gets or sets the inclusive upper bound, initially 100. Lowers the lower bound if necessary.</summary>
    [Browsable(true)]
    public decimal Maximum
    {
        get => maximum;
        set => SetRange(Math.Min(value, minimum), value);
    }

    /// <summary>Gets or sets the value, initially zero. Assignments clamp to the range, then optionally snap.</summary>
    /// <remarks>Programmatic changes are permitted when read-only and never raise <see cref="ValueCommitted"/>.</remarks>
    [Bindable(true)]
    [Browsable(true)]
    public decimal Value
    {
        get => current;
        set
        {
            decimal next = Normalize(value);
            if (current == next) return;
            if (Interrupt()) Apply(next);
        }
    }

    /// <summary>Gets or sets the arrow, wheel and snapping interval, initially one.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The interval is not positive.</exception>
    [Browsable(true)]
    public decimal SmallChange
    {
        get => small;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            if (small == value || !Interrupt()) return;
            small = value;
            RefreshRange();
        }
    }

    /// <summary>Gets or sets the page interval, initially ten.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The interval is not positive.</exception>
    [Browsable(true)]
    public decimal LargeChange
    {
        get => large;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            if (large == value || !Interrupt()) return;
            large = value;
            RefreshRange();
        }
    }

    /// <summary>Gets or sets whether all updates snap to the closest small step from the minimum.
    /// The maximum is always a stop. Ties favor the greater value. Initially false.</summary>
    public bool SnapToSteps
    {
        get => snap;
        set
        {
            if (snap == value || !Interrupt()) return;
            snap = value;
            RefreshRange();
        }
    }

    /// <summary>Gets or sets the minimum angle in degrees clockwise from the right, normalized to [0, 360). Defaults to 135.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The angle is not finite.</exception>
    public double StartAngle
    {
        get => start;
        set
        {
            if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
            value %= 360;
            if (value < 0) value += 360;
            SetVisual(ref start, value == 360 ? 0 : value);
        }
    }

    /// <summary>Gets or sets the travel in degrees, initially 270. At 360 the endpoints coincide visually.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The travel is outside (0, 360] or nonfinite.</exception>
    public double SweepAngle
    {
        get => sweep;
        set
        {
            if (!(value > 0 && value <= 360)) throw new ArgumentOutOfRangeException(nameof(value));
            SetVisual(ref sweep, value);
        }
    }

    /// <summary>Gets or sets whether clockwise motion increases the value. Defaults to true.</summary>
    public bool Clockwise { get => clockwise; set => SetVisual(ref clockwise, value); }

    /// <summary>Gets or sets whether user and accessibility edits are blocked. Defaults to false.</summary>
    public bool ReadOnly
    {
        get => readOnly;
        set
        {
            if (readOnly == value) return;
            if (SetVisual(ref readOnly, value))
                NotifyAccessibilityClients(AccessibleEvents.RangeValueChanged);
        }
    }

    /// <summary>Gets or sets the presentation, initially <see cref="KnobStyle.Arc"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The style is undefined.</exception>
    public KnobStyle KnobStyle
    {
        get => knobStyle;
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            SetVisual(ref knobStyle, value);
        }
    }

    /// <summary>Gets or sets whether to show a localized center label when space permits. Defaults to true.</summary>
    public bool ShowValue { get => showValue; set => SetVisual(ref showValue, value); }

    /// <summary>Gets or sets whether to draw up to 128 tick marks. Defaults to false.</summary>
    public bool ShowTicks { get => showTicks; set => SetVisual(ref showTicks, value); }

    /// <summary>Gets or sets whether to show the moving thumb or needle. Defaults to true.</summary>
    public bool ShowPointer { get => showPointer; set => SetVisual(ref showPointer, value); }

    /// <summary>Gets or sets the visual tick interval in value units, initially ten. Dense ticks are sampled.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The interval is not positive.</exception>
    [Browsable(true)]
    public decimal TickFrequency
    {
        get => frequency;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            if (frequency == value) return;
            if (!Interrupt()) return;
            ticks = null;
            frequency = value;
            Invalidate();
        }
    }

    /// <summary>Occurs after an effective value change, including binding, range and drag updates.</summary>
    /// <remarks>Runs before the accessibility value notification and repaint request.
    /// A replacement or interruption suppresses the superseded edit’s commit.</remarks>
    public event EventHandler? ValueChanged;

    /// <summary>Occurs once after the last <see cref="ValueChanged"/> for a completed user edit
    /// whose final value differs from the initial value, including accessibility actions.</summary>
    public event EventHandler? ValueCommitted;

    private KnobRange Range => new(minimum, maximum);
    private decimal Step => snap ? small : 0;
    internal double Position { get; private set; }
    internal ReadOnlySpan<float> TickPositions => ticks ??= Range.Ticks(frequency);
    internal bool Dragging => pointer.HasValue;
    internal bool CanRotate => !readOnly && Enabled && Visible && !IsDisposed && !Disposing
        && minimum != maximum && FindWindow()?.InputBindingsClosed != true;

    internal string DisplayValue
    {
        get
        {
            var numbers = CultureInfo.CurrentCulture.NumberFormat;
            if (label is null || !ReferenceEquals(format, numbers) || !numbers.IsReadOnly)
            {
                label = current.ToString("0.############################", numbers);
                format = numbers;
            }
            return label;
        }
    }

    private bool SetVisual<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value) || !Interrupt()) return false;
        long generation = version;
        field = value;
        Invalidate();
        return generation == version;
    }

    private void SetRange(decimal low, decimal high)
    {
        if ((minimum == low && maximum == high) || !Interrupt()) return;
        minimum = low;
        maximum = high;
        ticks = null;
        RefreshRange();
    }

    private decimal Normalize(decimal value) => snap
        ? Range.Change(value, 0, small) : Math.Clamp(value, minimum, maximum);

    private void RefreshRange()
    {
        long generation = version;
        decimal next = Normalize(current);
        if (next != current) Apply(next);
        else
        {
            Position = Range.Position(current);
            Invalidate();
        }
        if (generation == version && !IsDisposed && !Disposing)
            NotifyAccessibilityClients(AccessibleEvents.RangeValueChanged);
    }

    private void Apply(decimal next)
    {
        if (current == next) return;
        current = next;
        Position = Range.Position(current);
        label = null;
        // Invalidation is synchronous. Publish to bindings before a repaint observer
        // can replace this value, detach the control or start another interaction.
        long generation = version;
        try
        {
            ValueChanged?.Invoke(this, EventArgs.Empty);
            if (version == generation && !IsDisposed && !Disposing)
                NotifyAccessibilityClients(AccessibleEvents.ValueChange);
        }
        catch
        {
            // The change already happened. Request a repaint, but keep the
            // initiating observer exception if repaint observers also fail.
            try { if (!IsDisposed && !Disposing) Invalidate(); }
            catch (Exception) { }
            throw;
        }
        if (!IsDisposed && !Disposing) Invalidate();
    }

    private bool Interrupt()
    {
        long generation = ++version;
        lifetime = null;
        if (!Dragging) return true;
        pointer = null;
        Capture = false;
        ClearPointerVisualPressed();
        return generation == version;
    }

    private bool Active(long generation) => generation == version && CanRotate && lifetime?.IsCurrent == true;

    internal bool Edit(decimal next)
    {
        if (!CanRotate || !Interrupt()) return false;
        next = Normalize(next);
        if (next == current) return true;
        long generation = version;
        lifetime = new(this);
        try
        {
            Apply(next);
            if (Active(generation)) ValueCommitted?.Invoke(this, EventArgs.Empty);
            return true;
        }
        finally { if (generation == version) Interrupt(); }
    }

    internal bool Nudge(decimal delta) => Edit(Range.Change(current, delta, Step));

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        long before = version;
        base.OnKeyDown(e);
        if (before != version || !CanRotate || e.Handled || e.Alt || e.Control) return;
        bool rtl = RightToLeft == RightToLeft.Yes;
        e.Handled = e.KeyCode switch
        {
            Keys.Home => Edit(minimum),
            Keys.End => Edit(maximum),
            Keys.PageUp => Nudge(large),
            Keys.PageDown => Nudge(-large),
            Keys.Right => Nudge(rtl ? -small : small),
            Keys.Left => Nudge(rtl ? small : -small),
            Keys.Up or Keys.Add or Keys.Oemplus => Nudge(small),
            Keys.Down or Keys.Subtract or Keys.OemMinus => Nudge(-small),
            _ => false
        };
    }

    /// <inheritdoc/>
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        long before = version;
        base.OnMouseWheel(e);
        if (before != version || !CanRotate || e.Handled || e.Delta.Y == 0 || e.Control || e.Alt) return;
        decimal old = current;
        Nudge(e.Delta.Y > 0 ? small : -small);
        e.Handled = current != old;
    }

    internal override bool HitTestClient(PointF point)
        => base.HitTestClient(point) && KnobRenderer.InCircle(ClientRectangle, point);

    /// <inheritdoc/>
    protected override void OnMouseDown(MouseEventArgs e)
    {
        bool secondary = pointer.HasValue && pointer != e.PointerId;
        if (!Interrupt()) return;
        long generation = version;
        try
        {
            base.OnMouseDown(e);
            if (generation != version)
            {
                if (!Dragging) Capture = false;
                return;
            }
            if (secondary || !CanRotate || e.Button != MouseButtons.Left || !HitTestClient(e.Location))
            {
                Capture = false;
                return;
            }
            lifetime = new(this);
            initial = current;
            pointer = e.PointerId;
            dragPosition = Position;
            lastAngle = KnobRenderer.Angle(ClientRectangle, e.Location);
            Capture = true;
            Invalidate();
        }
        catch
        {
            if (generation == version && Interrupt()) Capture = false;
            throw;
        }
    }

    /// <inheritdoc/>
    protected override void OnMouseMove(MouseEventArgs e)
    {
        long generation = version;
        try
        {
            base.OnMouseMove(e);
            if (generation != version || pointer != e.PointerId) return;
            if (!Active(generation) || !Capture) { Interrupt(); return; }
            var previous = lastAngle;
            lastAngle = KnobRenderer.Angle(ClientRectangle, e.Location);
            if (previous is null || lastAngle is null) return;
            double delta = Math.IEEERemainder(lastAngle.Value - previous.Value, 360);
            if (delta == 0) return;
            dragPosition = Math.Clamp(dragPosition + (clockwise ? delta : -delta) / sweep, 0, 1);
            Apply(Range.At(dragPosition, Step));
        }
        catch
        {
            if (generation == version) Interrupt();
            throw;
        }
    }

    /// <inheritdoc/>
    protected override void OnMouseUp(MouseEventArgs e)
    {
        long generation = version;
        // RaiseMouseUp drops capture before dispatch, even for a different button.
        if (Dragging && (pointer != e.PointerId || e.Button != MouseButtons.Left))
        {
            Capture = true;
            base.OnMouseUp(e);
            return;
        }
        try
        {
            base.OnMouseUp(e);
            if (generation != version || !Dragging) return;
            bool commit = Active(generation) && current != initial;
            if (!Interrupt()) return;
            Invalidate();
            if (commit && version == generation + 1 && CanRotate) ValueCommitted?.Invoke(this, EventArgs.Empty);
        }
        finally { if (generation == version) Interrupt(); }
    }

    internal override void CancelPointerInteraction(int? pointerId = null)
    {
        if (pointerId.HasValue && Dragging && pointer != pointerId) return;
        if (Interrupt()) base.CancelPointerInteraction(pointerId);
    }

    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        RenderManager.Render(this, e);
    }

    /// <inheritdoc/>
    protected override void OnEnabledChanged(EventArgs e) { Interrupt(); base.OnEnabledChanged(e); }
    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e) { Interrupt(); base.OnVisibleChanged(e); }
    /// <inheritdoc/>
    protected override void OnParentChanged(EventArgs e) { Interrupt(); base.OnParentChanged(e); }
    /// <inheritdoc/>
    protected override void OnLocationChanged(EventArgs e) { Interrupt(); base.OnLocationChanged(e); }
    /// <inheritdoc/>
    protected override void OnSizeChanged(EventArgs e) { Interrupt(); base.OnSizeChanged(e); }
    /// <inheritdoc/>
    protected override void OnDpiChanged(EventArgs e) { Interrupt(); base.OnDpiChanged(e); }
    /// <inheritdoc/>
    protected override void OnRightToLeftChanged(EventArgs e) { Interrupt(); base.OnRightToLeftChanged(e); }
    /// <inheritdoc/>
    protected override void OnLostFocus(EventArgs e) { Interrupt(); base.OnLostFocus(e); }
    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing) Interrupt();
        base.Dispose(disposing);
    }
}
