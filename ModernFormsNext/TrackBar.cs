using System;
using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Renderers;

namespace ModernFormsNext
{
    /// <summary>
    /// Represents a slider control that allows the user to select a value
    /// from a bounded numeric range by dragging a thumb along a track.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="TrackBar"/> supports both horizontal and vertical layouts,
    /// keyboard and mouse interaction, tick mark rendering, and optional
    /// snapping to tick positions.
    /// </para>
    /// <para>
    /// The control uses <see cref="TrackBarRenderer"/> for layout calculations
    /// and painting. Use the control on its UI thread. The full signed
    /// <see cref="int"/> range is supported. Values increase to the right
    /// or upward. Multiple values can share a thumb pixel.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// var trackBar = new TrackBar
    /// {
    ///     Minimum = 0,
    ///     Maximum = 100,
    ///     Value = 25,
    ///     TickFrequency = 10,
    ///     TickStyle = TickStyle.BottomRight,
    ///     SnapToTicks = false,
    ///     Dock = DockStyle.Top
    /// };
    ///
    /// trackBar.ValueChanged += (sender, e) =>
    /// {
    ///     Console.WriteLine(trackBar.Value);
    /// };
    /// </code>
    /// </example>
    public class TrackBar : Control
    {
        private const int DEFAULT_MINIMUM = 0;
        private const int DEFAULT_MAXIMUM = 10;
        private const int DEFAULT_VALUE = 0;
        private const int DEFAULT_SMALL_CHANGE = 1;
        private const int DEFAULT_LARGE_CHANGE = 5;
        private const int DEFAULT_TICK_FREQUENCY = 1;
        private const int DEFAULT_PREFERRED_THICKNESS = 32;
        private const int DEFAULT_PREFERRED_LENGTH = 104;

        private bool thumb_pressed;
        private bool thumb_hovered;
        private int drag_offset_from_thumb_origin;

        private int minimum = DEFAULT_MINIMUM;
        private int maximum = DEFAULT_MAXIMUM;
        private int current_value = DEFAULT_VALUE;
        private int small_change = DEFAULT_SMALL_CHANGE;
        private int large_change = DEFAULT_LARGE_CHANGE;
        private int tick_frequency = DEFAULT_TICK_FREQUENCY;
        private Orientation orientation = Orientation.Horizontal;
        private TickStyle tick_style = TickStyle.BottomRight;
        private bool snap_to_ticks;

        /// <summary>
        /// Initializes a new instance of the <see cref="TrackBar"/> class.
        /// </summary>
        public TrackBar()
        {
            AutoSize = true;
            TabStop = true;

            SetAutoSizeMode(AutoSizeMode.GrowOnly);
            SetControlBehavior(ControlBehaviors.Hoverable | ControlBehaviors.Selectable);
        }

        /// <summary>
        /// Gets the default <see cref="ControlStyle"/> for all <see cref="TrackBar"/> instances.
        /// </summary>
        public new static ControlStyle DefaultStyle = new ControlStyle(Control.DefaultStyle,
            (style) => {
                style.BackgroundColor = Theme.BackgroundColor;
            });

        /// <inheritdoc/>
        public override ControlStyle Style { get; } = new ControlStyle(DefaultStyle);

        /// <inheritdoc/>
        protected override Size DefaultSize
            => Orientation == Orientation.Horizontal
                ? new Size(DEFAULT_PREFERRED_LENGTH, DEFAULT_PREFERRED_THICKNESS)
                : new Size(DEFAULT_PREFERRED_THICKNESS, DEFAULT_PREFERRED_LENGTH);

        /// <summary>
        /// Gets or sets a value indicating whether the control automatically keeps
        /// its thickness appropriate for the current <see cref="Orientation"/>.
        /// </summary>
        public override bool AutoSize
        {
            get => base.AutoSize;
            set
            {
                if (base.AutoSize != value)
                {
                    base.AutoSize = value;
                    AdjustAutoSizeDimension();
                }
            }
        }

        /// <summary>
        /// Gets or sets the amount by which the value changes when Page Up or Page Down is used.
        /// </summary>
        /// <value>Nonnegative value units, initially 5. Zero disables page steps.</value>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when the value is less than zero.
        /// </exception>
        public int LargeChange
        {
            get => large_change;
            set
            {
                if (value < 0)
                    throw new ArgumentOutOfRangeException(nameof(LargeChange), $"Value '{value}' must be greater than or equal to 0.");

                if (large_change != value)
                {
                    large_change = value;
                    Invalidate();
                }
            }
        }

        /// <summary>
        /// Gets or sets the maximum value of the control range.
        /// </summary>
        /// <value>Inclusive upper bound, initially 10. Lowering it past the value moves the value to this bound.</value>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when the assigned value is less than <see cref="Minimum"/>.
        /// </exception>
        public int Maximum
        {
            get => maximum;
            set
            {
                if (maximum == value)
                    return;

                if (value < minimum)
                    throw new ArgumentOutOfRangeException(nameof(Maximum), $"Value '{value}' must be greater than or equal to Minimum.");

                maximum = value;

                if (current_value > maximum)
                    SetValueCore(maximum, raiseScroll: false);

                Invalidate();
            }
        }

        /// <summary>
        /// Gets or sets the minimum value of the control range.
        /// </summary>
        /// <value>Inclusive lower bound, initially 0. Raising it past the value moves the value to this bound.</value>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when the assigned value is greater than <see cref="Maximum"/>.
        /// </exception>
        public int Minimum
        {
            get => minimum;
            set
            {
                if (minimum == value)
                    return;

                if (value > maximum)
                    throw new ArgumentOutOfRangeException(nameof(Minimum), $"Value '{value}' must be less than or equal to Maximum.");

                minimum = value;

                if (current_value < minimum)
                    SetValueCore(minimum, raiseScroll: false);

                Invalidate();
            }
        }

        /// <summary>
        /// Gets or sets the orientation of the control.
        /// </summary>
        /// <value>Initially horizontal. Changing orientation adjusts the thickness when automatic sizing is enabled.</value>
        public Orientation Orientation
        {
            get => orientation;
            set
            {
                if (orientation != value)
                {
                    orientation = value;
                    AdjustAutoSizeDimension();
                    Invalidate();
                }
            }
        }

        /// <summary>
        /// Gets or sets the amount by which the value changes when arrow keys are used
        /// or when the mouse wheel is rotated.
        /// </summary>
        /// <value>Nonnegative value units, initially 1. Zero disables arrow and wheel steps.</value>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when the value is less than zero.
        /// </exception>
        public int SmallChange
        {
            get => small_change;
            set
            {
                if (value < 0)
                    throw new ArgumentOutOfRangeException(nameof(SmallChange), $"Value '{value}' must be greater than or equal to 0.");

                if (small_change != value)
                {
                    small_change = value;
                    Invalidate();
                }
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the current value should be rounded
        /// to the nearest tick position whenever it changes.
        /// </summary>
        /// <value><see langword="true"/> to snap, otherwise <see langword="false"/> (the default).</value>
        /// <remarks>
        /// Enabling snapping re-evaluates the current value. Interior positions round to
        /// multiples of <see cref="TickFrequency"/> from <see cref="Minimum"/> with
        /// ties to the even tick index. Both bounds remain selectable. Nonzero arrow,
        /// page and wheel steps move one tick, including across a short final interval.
        /// </remarks>
        public bool SnapToTicks
        {
            get => snap_to_ticks;
            set
            {
                if (snap_to_ticks != value)
                {
                    snap_to_ticks = value;

                    if (snap_to_ticks)
                        SetValueCore(current_value, raiseScroll: false);

                    Invalidate();
                }
            }
        }

        /// <summary>
        /// Gets or sets the spacing between tick marks, expressed in value units.
        /// </summary>
        /// <value>Positive value units, initially 1. The last interval may be shorter.</value>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when the value is less than or equal to zero.
        /// </exception>
        /// <remarks>Changing the frequency re-evaluates the value when snapping is enabled.
        /// Ticks sharing a pixel are drawn once per side.</remarks>
        public int TickFrequency
        {
            get => tick_frequency;
            set
            {
                if (value <= 0)
                    throw new ArgumentOutOfRangeException(nameof(TickFrequency), $"Value '{value}' must be greater than 0.");

                if (tick_frequency != value)
                {
                    tick_frequency = value;

                    if (SnapToTicks)
                        SetValueCore(current_value, raiseScroll: false);

                    Invalidate();
                }
            }
        }

        /// <summary>
        /// Gets or sets where tick marks are drawn relative to the track.
        /// </summary>
        /// <value>Initially <see cref="TickStyle.BottomRight"/>. Hiding ticks leaves snapping active.</value>
        public TickStyle TickStyle
        {
            get => tick_style;
            set
            {
                if (tick_style != value)
                {
                    tick_style = value;
                    Invalidate();
                }
            }
        }

        /// <summary>
        /// Gets or sets the current value of the control.
        /// </summary>
        /// <value>An integer between the inclusive bounds, initially 0.</value>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when the value is outside the <see cref="Minimum"/> and <see cref="Maximum"/> range.
        /// </exception>
        /// <remarks>Input stops at the bounds. A changed assignment or input raises
        /// <see cref="Scroll"/> followed by <see cref="ValueChanged"/> and invalidates
        /// the control. An unchanged effective value raises neither event.</remarks>
        public int Value
        {
            get => current_value;
            set
            {
                if (value < minimum || value > maximum)
                    throw new ArgumentOutOfRangeException(nameof(Value), $"'{value}' is not a valid value for 'Value'. 'Value' should be between 'Minimum' and 'Maximum'.");

                SetValueCore(value, raiseScroll: true);
            }
        }

        /// <summary>
        /// Occurs after input or a direct assignment changes <see cref="Value"/>,
        /// before <see cref="ValueChanged"/>. Read the new value from the control.
        /// </summary>
        public event EventHandler? Scroll;

        /// <summary>
        /// Occurs after the effective <see cref="Value"/> changes. Range corrections and
        /// configuration changes that re-snap the value raise this event without <see cref="Scroll"/>.
        /// </summary>
        public event EventHandler? ValueChanged;

        /// <summary>
        /// Gets a value indicating whether the thumb is currently under the mouse pointer.
        /// </summary>
        internal bool ThumbHovered => thumb_hovered;

        /// <summary>
        /// Gets a value indicating whether the thumb is currently pressed.
        /// </summary>
        internal bool ThumbPressed => thumb_pressed;

        private TrackBarRenderer GetRenderer()
        {
            return RenderManager.GetRenderer<TrackBarRenderer>()
                ?? throw new InvalidOperationException("No TrackBarRenderer has been registered.");
        }

        private void AdjustAutoSizeDimension()
        {
            if (!AutoSize)
                return;

            if (Orientation == Orientation.Horizontal)
                Height = DEFAULT_PREFERRED_THICKNESS;
            else
                Width = DEFAULT_PREFERRED_THICKNESS;
        }

        private int Clamp(long value) => (int)Math.Clamp(value, minimum, maximum);

        private void ChangeValueBy(int delta)
        {
            if (delta == 0)
                return;

            if (SnapToTicks && tick_frequency > 0)
            {
                var direction = Math.Sign(delta);
                var nextTickValue = GetNextTickValue(current_value, direction);
                SetValueCore(nextTickValue, raiseScroll: true);
                return;
            }

            var newValue = Clamp((long)current_value + delta);
            SetValueCore(newValue, raiseScroll: true);
        }

        private Rectangle GetThumbBounds()
            => GetRenderer().GetThumbBounds(this);

        private int GetNextTickValue(int value, int direction)
        {
            // The final interval may be shorter. Moving back from Maximum must
            // land on the last regular tick anchored at Minimum.
            long remainder = ((long)value - minimum) % tick_frequency;
            if (direction > 0)
                return Clamp(value + (tick_frequency - remainder));

            return Clamp(value - (remainder == 0 ? tick_frequency : remainder));
        }

        private int PositionToValue(Point location)
            => GetRenderer().PositionToValue(this, location);

        private int SnapValueToTick(int value)
        {
            if (!SnapToTicks || tick_frequency <= 0 || maximum <= minimum)
                return Clamp(value);

            if (value <= minimum)
                return minimum;

            if (value >= maximum)
                return maximum;

            long relative = (long)value - minimum;
            var snapped_relative = (long)Math.Round(relative / (double)tick_frequency) * tick_frequency;
            var snapped = minimum + snapped_relative;

            return Clamp(snapped);
        }

        /// <inheritdoc/>
        public override Size GetPreferredSize(Size proposedSize)
        {
            var current = Size;

            if (Orientation == Orientation.Horizontal)
            {
                var width = Math.Max(current.Width, DEFAULT_PREFERRED_LENGTH);
                return new Size(width, DEFAULT_PREFERRED_THICKNESS);
            }

            var height = Math.Max(current.Height, DEFAULT_PREFERRED_LENGTH);
            return new Size(DEFAULT_PREFERRED_THICKNESS, height);
        }

        /// <inheritdoc/>
        protected override void OnKeyDown(KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Left:
                    if (Orientation == Orientation.Horizontal)
                    {
                        ChangeValueBy(-SmallChange);
                        e.Handled = true;
                        return;
                    }

                    break;

                case Keys.Right:
                    if (Orientation == Orientation.Horizontal)
                    {
                        ChangeValueBy(SmallChange);
                        e.Handled = true;
                        return;
                    }

                    break;

                case Keys.Up:
                    if (Orientation == Orientation.Vertical)
                    {
                        ChangeValueBy(SmallChange);
                        e.Handled = true;
                        return;
                    }

                    break;

                case Keys.Down:
                    if (Orientation == Orientation.Vertical)
                    {
                        ChangeValueBy(-SmallChange);
                        e.Handled = true;
                        return;
                    }

                    break;

                case Keys.PageUp:
                    ChangeValueBy(LargeChange);
                    e.Handled = true;
                    return;

                case Keys.PageDown:
                    ChangeValueBy(-LargeChange);
                    e.Handled = true;
                    return;

                case Keys.Home:
                    SetValueCore(Minimum, raiseScroll: true);
                    e.Handled = true;
                    return;

                case Keys.End:
                    SetValueCore(Maximum, raiseScroll: true);
                    e.Handled = true;
                    return;
            }

            base.OnKeyDown(e);
        }

        /// <inheritdoc/>
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);

            if (!Enabled || !e.Button.HasFlag(MouseButtons.Left))
                return;

            Select();

            var thumb_bounds = GetThumbBounds();

            if (thumb_bounds.Contains(e.Location))
            {
                thumb_pressed = true;
                NotifyAccessibilityClients(AccessibleEvents.StateChange);

                drag_offset_from_thumb_origin = Orientation == Orientation.Horizontal
                    ? Math.Max(0, Math.Min(thumb_bounds.Width, e.X - thumb_bounds.X))
                    : Math.Max(0, Math.Min(thumb_bounds.Height, e.Y - thumb_bounds.Y));

                Invalidate();
                return;
            }

            SetValueCore(PositionToValue(e.Location), raiseScroll: true);
        }

        /// <inheritdoc/>
        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);

            if (thumb_hovered)
            {
                thumb_hovered = false;
                Invalidate();
            }
        }

        /// <inheritdoc/>
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            var renderer = GetRenderer();
            var thumb_bounds = renderer.GetThumbBounds(this);

            var new_hover_state = thumb_bounds.Contains(e.Location);

            if (thumb_hovered != new_hover_state)
            {
                thumb_hovered = new_hover_state;
                Invalidate();
            }

            if (!thumb_pressed)
                return;

            var new_value = renderer.PositionToValueFromThumb(this, e.Location, drag_offset_from_thumb_origin);
            SetValueCore(new_value, raiseScroll: true);
        }

        /// <inheritdoc/>
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);

            if (thumb_pressed)
            {
                thumb_pressed = false;
                NotifyAccessibilityClients(AccessibleEvents.StateChange);
                Invalidate();
            }
        }

        /// <inheritdoc/>
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);

            if (e.Handled || !Enabled)
                return;

            var previousValue = Value;
            if (e.Delta.Y > 0)
                ChangeValueBy(SmallChange);
            else if (e.Delta.Y < 0)
                ChangeValueBy(-SmallChange);

            e.Handled = Value != previousValue;
        }

        /// <inheritdoc/>
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            RenderManager.Render(this, e);
        }

        /// <inheritdoc/>
        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            Invalidate();
        }

        /// <inheritdoc/>
        protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
        {
            if (AutoSize)
            {
                if (Orientation == Orientation.Horizontal)
                    height = DEFAULT_PREFERRED_THICKNESS;
                else
                    width = DEFAULT_PREFERRED_THICKNESS;
            }

            base.SetBoundsCore(x, y, width, height, specified);
        }

        /// <summary>
        /// Raises the <see cref="Scroll"/> event.
        /// </summary>
        /// <param name="e">The event data.</param>
        /// <remarks>Call the base implementation to notify subscribers before the value change event.</remarks>
        protected virtual void OnScroll(EventArgs e) => Scroll?.Invoke(this, e);

        /// <summary>
        /// Raises the <see cref="ValueChanged"/> event.
        /// </summary>
        /// <param name="e">The event data.</param>
        /// <remarks>Call the base implementation to notify subscribers and then accessibility clients.</remarks>
        protected virtual void OnValueChanged(EventArgs e)
        {
            ValueChanged?.Invoke(this, e);
            NotifyAccessibilityClients(AccessibleEvents.ValueChange);
        }

        private void SetValueCore(int value, bool raiseScroll)
        {
            value = Clamp(value);
            value = SnapValueToTick(value);

            if (current_value == value)
                return;

            current_value = value;

            if (raiseScroll)
                OnScroll(EventArgs.Empty);

            OnValueChanged(EventArgs.Empty);
            Invalidate();
        }
    }
}
