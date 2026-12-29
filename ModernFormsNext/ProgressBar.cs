using System;
using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Renderers;

namespace ModernFormsNext
{
    /// <summary>
    /// Displays progress within an inclusive, nonnegative integer range.
    /// </summary>
    public class ProgressBar : Control
    {
        private int maximum = 100;
        private int minimum = 0;
        private int current_value;

        /// <summary>
        /// Initializes a progress bar at zero with a range of 0 through 100 and a step of 10.
        /// </summary>
        public ProgressBar ()
        {
        }

        /// <inheritdoc/>
        protected override Padding DefaultPadding => new Padding (1);

        /// <inheritdoc/>
        protected override Size DefaultSize => new Size (100, 23);

        /// <inheritdoc/>
        public new static ControlStyle DefaultStyle = new ControlStyle (Control.DefaultStyle,
            (style) => style.Border.Width = 1);

        /// <summary>
        /// Adds a signed amount to <see cref="Value"/> and clamps the result to the inclusive range.
        /// </summary>
        /// <param name="value">The amount to add. Omit it or pass <see langword="null"/> to use <see cref="Step"/>.</param>
        /// <remarks>
        /// Call on the UI thread. Negative amounts move backward. The result is limited to
        /// <see cref="Minimum"/> or <see cref="Maximum"/> even when the sum exceeds <see cref="int.MaxValue"/>.
        /// An unchanged result causes no repaint request or accessibility notification.
        /// </remarks>
        /// <example>
        /// <code>
        /// using var bar = new ProgressBar { Maximum = int.MaxValue, Value = int.MaxValue - 1 };
        /// bar.Increment (10); // Value reaches int.MaxValue.
        /// </code>
        /// </example>
        public void Increment (int? value = null)
        {
            // Widen before adding so overflow cannot send progress to the opposite bound.
            var sum = (long)Value + value.GetValueOrDefault (Step);
            Value = (int)Math.Clamp (sum, minimum, maximum);
        }

        /// <summary>
        /// Gets or sets the inclusive upper bound.
        /// </summary>
        /// <value>A nonnegative integer. The default is 100.</value>
        /// <exception cref="ArgumentOutOfRangeException">The assigned bound is negative.</exception>
        /// <remarks>Lowering this bound also lowers <see cref="Minimum"/> and <see cref="Value"/> if needed.</remarks>
        public int Maximum {
            get => maximum;
            set {
                if (value < 0)
                    throw new ArgumentOutOfRangeException (nameof (Maximum), $"Value '{value}' must be greater than or equal to 0.");

                if (maximum != value) {
                    maximum = value;
                    minimum = Math.Min (minimum, maximum);
                    current_value = Math.Min (current_value, maximum);
                    Invalidate ();
                }
            }
        }

        /// <summary>
        /// Gets or sets the inclusive lower bound.
        /// </summary>
        /// <value>A nonnegative integer. The default is zero.</value>
        /// <exception cref="ArgumentOutOfRangeException">The assigned bound is negative.</exception>
        /// <remarks>Raising this bound also raises <see cref="Maximum"/> and <see cref="Value"/> if needed.</remarks>
        public int Minimum {
            get => minimum;
            set {
                if (value < 0)
                    throw new ArgumentOutOfRangeException (nameof (Minimum), $"Value '{value}' must be greater than or equal to 0.");

                if (minimum != value) {
                    minimum = value;
                    maximum = Math.Max (minimum, maximum);
                    current_value = Math.Max (current_value, minimum);
                    Invalidate ();
                }
            }
        }

        /// <inheritdoc/>
        protected override void OnPaint (PaintEventArgs e)
        {
            base.OnPaint (e);

            RenderManager.Render (this, e);
        }

        /// <summary>
        /// Gets or sets the amount used by <see cref="Increment"/> when no amount is supplied.
        /// </summary>
        /// <value>Any signed integer, including zero. The default is 10.</value>
        public int Step { get; set; } = 10;

        /// <inheritdoc/>
        public override ControlStyle Style { get; } = new ControlStyle (DefaultStyle);

        /// <summary>
        /// Gets or sets the current value of the ProgressBar.
        /// </summary>
        /// <value>An integer from <see cref="Minimum"/> through <see cref="Maximum"/>. The default is zero.</value>
        /// <exception cref="ArgumentOutOfRangeException">The assigned value is outside the inclusive range.</exception>
        /// <remarks>
        /// On the UI thread, a changed assignment stores the value, invalidates painting without
        /// requesting layout, then sends <see cref="AccessibleEvents.ValueChange"/>. Assigning the
        /// current value has no effect. Use <see cref="Increment"/> for a clamped relative change.
        /// </remarks>
        public int Value {
            get => current_value;
            set {
                if (value < Minimum || value > Maximum)
                    throw new ArgumentOutOfRangeException (nameof (Value), $"'{value}' is not a valid value for 'Value'. 'Value' should be between 'Minimum' and 'Maximum'");

                if (current_value != value) {
                    current_value = value;
                    Invalidate ();
                    NotifyAccessibilityClients (AccessibleEvents.ValueChange);
                }
            }
        }
    }
}
