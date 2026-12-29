using System;
using System.Drawing;
using System.Globalization;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Renderers;

namespace ModernFormsNext
{
    /// <summary>
    /// Represents a control that displays a numeric value and allows the user
    /// to increment, decrement, or manually edit the value.
    /// </summary>
    /// <remarks>
    /// On the UI thread, type over a selection to replace it. The current culture's single-character
    /// negative sign is allowed at the beginning when <see cref="Minimum"/> is negative. A positive
    /// <see cref="DecimalPlaces"/> permits one decimal separator. Retyping either selected symbol
    /// consumes the selection. A rejected key leaves the text and selection intact.
    /// <para/>
    /// The embedded editor follows this control's effective font, line height and letter spacing,
    /// including active-state typography. Change Font or live metrics on the UI thread to refresh
    /// text, layout, native caret and accessibility geometry without replacing the editor or its
    /// selection/composition. Direct style edits require PerformLayout and Invalidate. The default
    /// height grows with text; a changed explicit Height is retained unless AutoSize is enabled.
    /// Size constraints and vertical dock/anchor layout retain ownership of the bounds. Borrowed
    /// typefaces are not disposed by this control. Normal typography remains a minimum height
    /// preference when an active style uses smaller text, keeping spinner targets stable.
    /// </remarks>
    /// <example><code>
    /// var quantity = new NumericUpDown { Width = 240, Minimum = -100, DecimalPlaces = 2, Value = 12m };
    /// quantity.Font = new Font(quantity.Font.FamilyName, 24);
    /// </code></example>
    public partial class NumericUpDown : Control
    {
        private decimal currentValue;
        private decimal minimum;
        private decimal maximum = 100m;
        private decimal increment = 1m;

        private int decimalPlaces;
        private bool allowDecimalValues;
        private bool allowManualEdit = true;
        private bool autoIncrement = true;
        private bool thousandsSeparator;
        private bool readOnly;
        private bool updatingEditorText;

        private bool upButtonHovered;
        private bool downButtonHovered;
        private bool upButtonPressed;
        private bool downButtonPressed;

        private readonly NumericUpDownTextBox editor;

        /// <summary>
        /// Gets the default style for all <see cref="NumericUpDown"/> controls.
        /// </summary>
        public new static ControlStyle DefaultStyle = new ControlStyle (Control.DefaultStyle, style => {
            style.BackgroundColor = Theme.ControlMidColor;
            style.ForegroundColor = Theme.ForegroundColor;
            style.Font = Theme.UIFont;
            style.FontSize = Theme.FontSize;
            style.Border.Color = Theme.BorderLowColor;
            style.Border.Width = 1;
            style.Border.Radius = 2;
        });

        /// <summary>
        /// Gets the default hover style for all <see cref="NumericUpDown"/> controls.
        /// </summary>
        public new static ControlStyle DefaultStyleHover = new ControlStyle (DefaultStyle, style => {
            style.Border.Color = Theme.BorderHighColor;
        });

        /// <summary>
        /// Initializes a new instance of the <see cref="NumericUpDown"/> class.
        /// </summary>
        /// <remarks>Creates and owns the editable child with an initial range of 0 through 100 and value 0.</remarks>
        public NumericUpDown ()
        {
            SetControlBehavior (ControlBehaviors.Selectable, true);
            SetControlBehavior (ControlBehaviors.Hoverable, true);
            SetControlBehavior (ControlBehaviors.ReceivesMouseEvents, true);

            Size = DefaultSize;

            editor = Controls.AddImplicitControl (new NumericUpDownTextBox (this));
            editor.MultiLine = false;
            editor.TextChanged += Editor_TextChanged;
            editor.KeyDown += Editor_KeyDown;
            editor.KeyPress += Editor_KeyPress;
            editor.MouseWheel += Editor_MouseWheel;

            ApplyEditorReadOnly ();
            UpdateEditorBounds ();
            UpdateIncrementFromSettings ();
            UpdateEditText ();
            RefreshEditorTypography();
        }

        /// <summary>
        /// Occurs when the <see cref="Value"/> property changes.
        /// </summary>
        /// <remarks>A parseable edit can raise this event before commit. Rounding and range
        /// limits apply first. Replacing a symbol with itself does not change the value.</remarks>
        public event EventHandler? ValueChanged;

        /// <summary>
        /// Occurs when the user explicitly commits the value, such as by pressing Enter
        /// or when the editor loses selection.
        /// </summary>
        /// <remarks>Successful validation formats the value and raises this event even if
        /// <see cref="Value"/> was already current. Invalid text restores the current value
        /// without raising this event.</remarks>
        public event EventHandler? ValueCommitted;

        /// <summary>
        /// Gets the style for this control instance.
        /// </summary>
        public override ControlStyle Style { get; } = new ControlStyle (DefaultStyle);

        /// <summary>
        /// Gets the hover style for this control instance.
        /// </summary>
        public override ControlStyle StyleHover { get; } = new ControlStyle (DefaultStyleHover);

        /// <summary>
        /// Gets the default size of the control.
        /// </summary>
        protected override Size DefaultSize => new Size (120, 28);

        /// <summary>
        /// Gets or sets the current numeric value.
        /// </summary>
        /// <value>Initially zero. Edits round midpoint ties away from zero, then clamp
        /// to the inclusive range from <see cref="Minimum"/> to <see cref="Maximum"/>.</value>
        /// <remarks>The stored value remains <see cref="decimal"/>. Accessibility range
        /// metadata uses finite doubles (Android may project floats), so native clients cannot
        /// distinguish every decimal. Semantic numeric writes use the same precision rounding
        /// and inclusive limits as this property; advertised endpoints remain writable.</remarks>
        public decimal Value {
            get => currentValue;
            set => SetValue (value, true);
        }

        /// <summary>
        /// Gets or sets the minimum allowed value.
        /// </summary>
        /// <value>Zero by default. Set below zero to allow a leading negative sign.</value>
        /// <remarks>Raises the maximum and current value if needed to maintain the range.</remarks>
        public decimal Minimum {
            get => minimum;
            set {
                ChangeRange(() => {
                    minimum = value;

                    if (maximum < minimum)
                        maximum = minimum;

                    if (currentValue < minimum)
                        SetValue (minimum, true);
                    else
                        UpdateEditText ();

                    Invalidate ();
                });
            }
        }

        /// <summary>
        /// Gets or sets the maximum allowed value.
        /// </summary>
        /// <value>100 by default. Lowering this bound also lowers the minimum and value if needed.</value>
        public decimal Maximum {
            get => maximum;
            set {
                ChangeRange(() => {
                    maximum = value;

                    if (minimum > maximum)
                        minimum = maximum;

                    if (currentValue > maximum)
                        SetValue (maximum, true);
                    else
                        UpdateEditText ();

                    Invalidate ();
                });
            }
        }

        /// <summary>
        /// Gets or sets the amount by which the value is incremented or decremented.
        /// Setting this property disables automatic increment calculation.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when the assigned value is less than or equal to zero.
        /// </exception>
        public decimal Increment {
            get => increment;
            set {
                ChangeRange(() => {
                    if (value <= 0m)
                        throw new ArgumentOutOfRangeException (nameof (Increment), "Increment must be greater than zero.");

                    autoIncrement = false;
                    increment = value;
                });
            }
        }

        /// <summary>
        /// Gets or sets the number of decimal places displayed by the control.
        /// A value greater than zero automatically enables decimal values.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when the assigned value is less than 0 or greater than 28.
        /// </exception>
        /// <value>Zero by default. Values from 1 through 28 permit keyboard entry
        /// of the current culture's single-character decimal separator.</value>
        public int DecimalPlaces {
            get => decimalPlaces;
            set {
                ChangeRange(() => {
                    if (value < 0 || value > 28)
                        throw new ArgumentOutOfRangeException (nameof (DecimalPlaces), "DecimalPlaces must be between 0 and 28.");

                    decimalPlaces = value;

                    if (decimalPlaces > 0)
                        allowDecimalValues = true;

                    if (!allowDecimalValues)
                        decimalPlaces = 0;

                    UpdateIncrementFromSettings ();

                    currentValue = Clamp(RoundToConfiguredPrecision (currentValue), minimum, maximum);
                    valueVersion++;
                    UpdateEditText ();
                    Invalidate ();
                });
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether decimal values are allowed.
        /// When set to <see langword="false"/>, <see cref="DecimalPlaces"/> is forced to zero.
        /// </summary>
        /// <value>Initially false. Enabling this alone leaves <see cref="DecimalPlaces"/> unchanged.</value>
        public bool AllowDecimalValues {
            get => allowDecimalValues;
            set {
                ChangeRange(() => {
                    if (allowDecimalValues == value)
                        return;

                    allowDecimalValues = value;

                    if (!allowDecimalValues)
                        decimalPlaces = 0;

                    UpdateIncrementFromSettings ();
                    currentValue = Clamp(RoundToConfiguredPrecision (currentValue), minimum, maximum);
                    valueVersion++;
                    UpdateEditText ();
                    Invalidate ();
                });
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the increment value is automatically
        /// derived from <see cref="DecimalPlaces"/>.
        /// </summary>
        public bool AutoIncrement {
            get => autoIncrement;
            set {
                ChangeRange(() => {
                    if (autoIncrement == value)
                        return;

                    autoIncrement = value;

                    if (autoIncrement)
                        UpdateIncrementFromSettings ();
                });
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether group separators are shown.
        /// </summary>
        public bool ThousandsSeparator {
            get => thousandsSeparator;
            set {
                if (thousandsSeparator == value)
                    return;

                thousandsSeparator = value;
                UpdateEditText ();
                Invalidate ();
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the text editor can be manually modified.
        /// Spinner buttons remain functional even when this property is <see langword="false"/>.
        /// </summary>
        /// <value>True by default. Typing also requires <see cref="ReadOnly"/> to be false.</value>
        public bool AllowManualEdit {
            get => allowManualEdit;
            set {
                if (allowManualEdit == value)
                    return;

                allowManualEdit = value;
                ApplyEditorReadOnly ();
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the embedded editor is read-only.
        /// Spinner buttons remain functional even when this property is <see langword="true"/>.
        /// </summary>
        /// <value>False by default. Setting this to true preserves selection and blocks typing.</value>
        public bool ReadOnly {
            get => readOnly;
            set {
                if (readOnly == value)
                    return;

                readOnly = value;
                ApplyEditorReadOnly ();
            }
        }

        /// <summary>
        /// Gets or sets the textual representation of the current value.
        /// Assigning text attempts to parse and apply the value.
        /// </summary>
        /// <value>The editor text, which may include an incomplete edit such as a lone minus sign.</value>
        /// <remarks>Assignments use <see cref="CultureInfo.CurrentCulture"/> and <see cref="NumberStyles.Number"/>.
        /// Invalid assignments, including null normalized to empty text, restore the formatted value.
        /// Assigning text does not raise <see cref="ValueCommitted"/>.</remarks>
        public override string Text {
            get => editor.Text;
            set {
                if (editor.Text == value)
                    return;

                editor.Text = value;

                if (!updatingEditorText)
                    ValidateEditText (false);
            }
        }

        /// <summary>
        /// Gets the bounds of the text area.
        /// </summary>
        internal Rectangle TextBounds => GetTextBounds ();

        /// <summary>
        /// Gets the bounds of the up button.
        /// </summary>
        internal Rectangle UpButtonBounds => GetUpButtonBounds ();

        /// <summary>
        /// Gets the bounds of the down button.
        /// </summary>
        internal Rectangle DownButtonBounds => GetDownButtonBounds ();

        /// <summary>
        /// Gets a value indicating whether the up button is hovered.
        /// </summary>
        internal bool UpButtonHovered => upButtonHovered;

        /// <summary>
        /// Gets a value indicating whether the down button is hovered.
        /// </summary>
        internal bool DownButtonHovered => downButtonHovered;

        /// <summary>
        /// Gets a value indicating whether the up button is pressed.
        /// </summary>
        internal bool UpButtonPressed => upButtonPressed;

        /// <summary>
        /// Gets a value indicating whether the down button is pressed.
        /// </summary>
        internal bool DownButtonPressed => downButtonPressed;

        /// <summary>
        /// Paints the control using the registered renderer.
        /// </summary>
        /// <param name="e">The paint event data.</param>
        protected override void OnPaint (PaintEventArgs e)
        {
            base.OnPaint (e);
            RenderManager.Render (this, e);
        }

        /// <summary>
        /// Updates the embedded editor bounds when the control is resized.
        /// </summary>
        /// <param name="e">The event data.</param>
        protected override void OnSizeChanged (EventArgs e)
        {
            base.OnSizeChanged (e);
            UpdateEditorBounds ();
        }

        /// <summary>
        /// Validates the current text when the control is deselected.
        /// </summary>
        /// <param name="e">The event data.</param>
        protected override void OnDeselected (EventArgs e)
        {
            base.OnDeselected (e);
            ValidateEditText (true);
        }

        /// <summary>
        /// Clears hover and pressed states when the mouse leaves the control.
        /// </summary>
        /// <param name="e">The event data.</param>
        protected override void OnMouseLeave (EventArgs e)
        {
            base.OnMouseLeave (e);

            upButtonHovered = false;
            downButtonHovered = false;
            upButtonPressed = false;
            downButtonPressed = false;

            Invalidate ();
        }

        /// <summary>
        /// Updates spinner hover state.
        /// </summary>
        /// <param name="e">The mouse event data.</param>
        protected override void OnMouseMove (MouseEventArgs e)
        {
            base.OnMouseMove (e);

            var upHovered = UpButtonBounds.Contains (e.Location);
            var downHovered = DownButtonBounds.Contains (e.Location);

            if (upHovered != upButtonHovered || downHovered != downButtonHovered) {
                upButtonHovered = upHovered;
                downButtonHovered = downHovered;
                Invalidate ();
            }
        }

        /// <summary>
        /// Handles spinner button press state.
        /// </summary>
        /// <param name="e">The mouse event data.</param>
        protected override void OnMouseDown (MouseEventArgs e)
        {
            var lifetime = new AccessibilityControlLifetime(this);
            base.OnMouseDown (e);
            if (!IsCurrentNumericInput(lifetime) || e.Handled) return;

            if (!Enabled || e.Button != MouseButtons.Left)
                return;

            Select ();
            if (!IsCurrentNumericInput(lifetime)) return;

            if (UpButtonBounds.Contains (e.Location)) {
                upButtonPressed = true;
                downButtonPressed = false;
                NotifyAccessibilityClients (AccessibleEvents.StateChange);
                Invalidate ();
            } else if (DownButtonBounds.Contains (e.Location)) {
                downButtonPressed = true;
                upButtonPressed = false;
                NotifyAccessibilityClients (AccessibleEvents.StateChange);
                Invalidate ();
            }
        }

        /// <summary>
        /// Applies increment or decrement on mouse release.
        /// </summary>
        /// <param name="e">The mouse event data.</param>
        protected override void OnMouseUp (MouseEventArgs e)
        {
            var lifetime = new AccessibilityControlLifetime(this);
            bool wasUp = upButtonPressed, wasDown = downButtonPressed;
            upButtonPressed = downButtonPressed = false;
            base.OnMouseUp (e);

            if (!IsCurrentNumericInput(lifetime) || e.Handled || e.Button != MouseButtons.Left)
                return;

            var doUp = wasUp && UpButtonBounds.Contains (e.Location);
            var doDown = wasDown && DownButtonBounds.Contains (e.Location);

            upButtonPressed = false;
            downButtonPressed = false;

            if (doUp || doDown)
                NotifyAccessibilityClients (AccessibleEvents.StateChange);

            Invalidate ();

            if (!IsCurrentNumericInput(lifetime)) return;
            if (doUp)
                UpButton ();
            else if (doDown)
                DownButton ();
        }

        /// <summary>
        /// Handles mouse wheel input to increment or decrement the value.
        /// </summary>
        /// <param name="e">The mouse event data.</param>
        protected override void OnMouseWheel (MouseEventArgs e)
        {
            var lifetime = new AccessibilityControlLifetime(this);
            base.OnMouseWheel (e);
            if (!IsCurrentNumericInput(lifetime) || e.Handled) return;

            if (e.Handled || !Enabled)
                return;

            var previousValue = Value;
            if (e.Delta.Y > 0)
                UpButton ();
            else if (e.Delta.Y < 0)
                DownButton ();

            e.Handled = Value != previousValue;
        }

        /// <summary>
        /// Handles keyboard commands such as Up and Down at the control level.
        /// </summary>
        /// <param name="e">The key event data.</param>
        protected override void OnKeyDown (KeyEventArgs e)
        {
            var lifetime = new AccessibilityControlLifetime(this);
            base.OnKeyDown (e);
            if (!IsCurrentNumericInput(lifetime) || e.Handled) return;

            if (!Enabled)
                return;

            switch (e.KeyCode) {
                case Keys.Up:
                    UpButton ();
                    e.Handled = true;
                    break;

                case Keys.Down:
                    DownButton ();
                    e.Handled = true;
                    break;
            }
        }

        /// <summary>
        /// Increases the current value.
        /// </summary>
        public void UpButton ()
        {
            StepValue(true);
        }

        /// <summary>
        /// Decreases the current value.
        /// </summary>
        public void DownButton ()
        {
            StepValue(false);
        }

        /// <summary>
        /// Raises the <see cref="ValueChanged"/> event.
        /// </summary>
        /// <param name="e">The event data.</param>
        /// <remarks>Call the base implementation to notify subscribers and accessibility clients.</remarks>
        protected virtual void OnValueChanged (EventArgs e)
        {
            RunWithAccessibilityNotification(() => ValueChanged?.Invoke(this, e), AccessibleEvents.ValueChange);
        }

        /// <summary>
        /// Raises the <see cref="ValueCommitted"/> event.
        /// </summary>
        /// <param name="e">The event data.</param>
        /// <remarks>Call the base implementation to notify subscribers after successful validation.</remarks>
        protected virtual void OnValueCommitted (EventArgs e)
        {
            ValueCommitted?.Invoke (this, e);
        }

        private void Editor_TextChanged (object? sender, EventArgs e)
        {
            if (updatingEditorText || !allowManualEdit || readOnly)
                return;

            if (TryParseEditText (editor.Text, out var parsed)) {
                parsed = Clamp (RoundToConfiguredPrecision (parsed), minimum, maximum);

                if (parsed != currentValue) {
                    currentValue = parsed;
                    valueVersion++;
                    OnValueChanged (EventArgs.Empty);
                }
            }
        }

        private void Editor_KeyDown (object? sender, KeyEventArgs e)
        {
            switch (e.KeyCode) {
                case Keys.Enter:
                    ValidateEditText (true);
                    e.Handled = true;
                    break;

                case Keys.Escape:
                    UpdateEditText ();
                    e.Handled = true;
                    break;

                case Keys.Up:
                    UpButton ();
                    e.Handled = true;
                    break;

                case Keys.Down:
                    DownButton ();
                    e.Handled = true;
                    break;
            }
        }

        private void Editor_KeyPress (object? sender, KeyPressEventArgs e)
        {
            if (!allowManualEdit || readOnly) {
                e.Handled = true;
                return;
            }

            if (e.Text.Length == 1 && char.IsControl (e.KeyChar))
                return;

            if (!IsAcceptedInput (e.Text))
                e.Handled = true;
        }

        private void Editor_MouseWheel (object? sender, MouseEventArgs e)
        {
            if (!Enabled)
                return;

            if (e.Delta.Y > 0)
                UpButton ();
            else if (e.Delta.Y < 0)
                DownButton ();
        }

        private void ApplyEditorReadOnly ()
        {
            editor.ReadOnly = readOnly || !allowManualEdit;
        }

        private void SetValue (decimal value, bool raiseEvent)
        {
            var rounded = RoundToConfiguredPrecision (value);
            var clamped = Clamp (rounded, minimum, maximum);

            if (currentValue == clamped) {
                UpdateEditText ();
                return;
            }

            currentValue = clamped;
            long version = ++valueVersion;
            var lifetime = new AccessibilityControlLifetime(this);
            Exception? failure = null;
            try { UpdateEditText(); }
            catch (Exception exception) { failure = exception; }
            try
            {
                if (raiseEvent && version == valueVersion && lifetime.IsCurrent && !Disposing)
                    OnValueChanged(EventArgs.Empty);
            }
            catch (Exception exception) { failure = CombineFailure(failure, exception); }
            try { if (lifetime.IsCurrent && !Disposing) Invalidate(); }
            catch (Exception exception) { failure = CombineFailure(failure, exception); }
            ThrowFailure(failure);
        }

        private void ValidateEditText (bool raiseCommittedEvent)
        {
            if (IsDisposed || Disposing || editor.IsDisposed) return;
            var lifetime = new AccessibilityControlLifetime(this);
            if (TryParseEditText (editor.Text, out var parsed)) {
                SetValue (parsed, true);

                if (raiseCommittedEvent && lifetime.IsCurrent && !Disposing)
                    OnValueCommitted (EventArgs.Empty);
            } else {
                UpdateEditText ();
            }
        }

        private bool TryParseEditText (string text, out decimal value)
        {
            text = (text ?? string.Empty).Trim ();

            if (string.IsNullOrWhiteSpace (text)) {
                value = currentValue;
                return false;
            }

            if (!allowDecimalValues && text.Contains (CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator)) {
                value = currentValue;
                return false;
            }

            return decimal.TryParse (
                text,
                NumberStyles.Number,
                CultureInfo.CurrentCulture,
                out value);
        }

        private void UpdateEditText ()
        {
            if (IsDisposed || Disposing || editor.IsDisposed) return;
            bool previous = updatingEditorText;
            updatingEditorText = true;
            try { editor.Text = FormatValue(currentValue); }
            finally { updatingEditorText = previous; }
        }

        private string FormatValue (decimal value)
        {
            var places = allowDecimalValues ? decimalPlaces : 0;
            var format = thousandsSeparator
                ? "N" + places.ToString (CultureInfo.InvariantCulture)
                : "F" + places.ToString (CultureInfo.InvariantCulture);

            return value.ToString (format, CultureInfo.CurrentCulture);
        }

        private bool IsAcceptedInput (string input)
        {
            // KeyPress runs before TextBox deletes the selection. Mirror its range without
            // mutating the caret or allocating a candidate string for every keystroke.
            var document = editor.document;
            var text = document.Text;
            int start = document.CursorIndex;
            int end = start;
            if (document.IsTextSelected) {
                start = TextBoxDocument.NormalizeUtf16Boundary (text, Math.Min (document.SelectionStart, document.SelectionEnd), forward: false);
                end = TextBoxDocument.NormalizeUtf16Boundary (text, Math.Max (document.SelectionStart, document.SelectionEnd), forward: true);
            }

            var suffix = text.AsSpan (end);
            var format = CultureInfo.CurrentCulture.NumberFormat;
            var sign = format.NegativeSign;
            var separator = format.NumberDecimalSeparator;
            if (start == 0 && sign.Length > 0 && suffix.StartsWith (sign, StringComparison.Ordinal))
                return false;

            // Text services can deliver several characters in one KeyPress. Allow incomplete
            // edits such as a lone sign and leave parsing, rounding and clamping to TextChanged.
            bool insertedSeparator = false;
            for (int i = 0; i < input.Length; i++) {
                char ch = input[i];
                if (char.IsDigit (ch))
                    continue;

                if (minimum < 0m && start == 0 && i == 0 && sign.Length == 1 && ch == sign[0] && !suffix.Contains (ch))
                    continue;

                if (allowDecimalValues && decimalPlaces > 0 && separator.Length == 1 && ch == separator[0] &&
                    !insertedSeparator && !text.AsSpan (0, start).Contains (ch) && !suffix.Contains (ch)) {
                    insertedSeparator = true;
                    continue;
                }

                return false;
            }

            return true;
        }

        private void UpdateIncrementFromSettings ()
        {
            if (!autoIncrement)
                return;

            increment = GetAutoIncrement ();
        }

        private decimal GetAutoIncrement ()
        {
            if (!allowDecimalValues || decimalPlaces <= 0)
                return 1m;

            decimal step = 1m;

            for (var i = 0; i < decimalPlaces; i++)
                step /= 10m;

            return step;
        }

        private decimal RoundToConfiguredPrecision (decimal value)
        {
            var places = allowDecimalValues ? decimalPlaces : 0;
            return decimal.Round (value, places, MidpointRounding.AwayFromZero);
        }

        private void UpdateEditorBounds ()
        {
            if (editor is null || editor.IsDisposed) return;
            editor.Bounds = GetLogicalTextBounds();
        }

        // Children store integer logical Bounds. Align the device client edges inward to that
        // grid once, then derive both the real editor and rendered buttons from the same source.
        // Converting each device rectangle back separately loses a 1px border at fractional DPI.
        private Rectangle GetLogicalContentBounds()
        {
            var client = ClientRectangle;
            var scale = ScaleFactor;
            int left = (int)Math.Ceiling(client.Left / (double)scale.Width);
            int top = (int)Math.Ceiling(client.Top / (double)scale.Height);
            int right = Math.Max(left, (int)Math.Floor(client.Right / (double)scale.Width));
            int bottom = Math.Max(top, (int)Math.Floor(client.Bottom / (double)scale.Height));
            return Rectangle.FromLTRB(left, top, right, bottom);
        }

        private Rectangle GetLogicalTextBounds()
        {
            var content = GetLogicalContentBounds();
            content.Width = Math.Max(0, content.Width - 18);
            return content;
        }

        private Rectangle GetTextBounds ()
            => GetScaledBounds(GetLogicalTextBounds(), ScaleFactor, BoundsSpecified.All);

        private Rectangle GetUpButtonBounds ()
        {
            var content = GetLogicalContentBounds();
            int buttonWidth = Math.Min(18, content.Width);
            return GetScaledBounds(new Rectangle(content.Right - buttonWidth, content.Top,
                buttonWidth, content.Height / 2), ScaleFactor, BoundsSpecified.All);
        }

        private Rectangle GetDownButtonBounds ()
        {
            var content = GetLogicalContentBounds();
            int buttonWidth = Math.Min(18, content.Width);
            int topHeight = content.Height / 2;
            return GetScaledBounds(new Rectangle(content.Right - buttonWidth, content.Top + topHeight,
                buttonWidth, content.Height - topHeight), ScaleFactor, BoundsSpecified.All);
        }

        private static decimal Clamp (decimal value, decimal min, decimal max)
        {
            if (value < min)
                return min;

            if (value > max)
                return max;

            return value;
        }

        /// <summary>
        /// Represents the embedded text editor used by <see cref="NumericUpDown"/>.
        /// </summary>
        private sealed class NumericUpDownTextBox : TextBox
        {
            private readonly NumericUpDown owner;

            /// <summary>
            /// Initializes a new instance of the <see cref="NumericUpDownTextBox"/> class.
            /// </summary>
            /// <param name="owner">The owning numeric up-down control.</param>
            public NumericUpDownTextBox (NumericUpDown owner)
            {
                this.owner = owner;
            }

            // Reuse the canonical TextBox cache/accessibility invalidation without replacing
            // text or resetting its document. The native caret shares the updated geometry.
            internal void NotifyOwnerTypographyChanged()
            {
                OnFontChanged(EventArgs.Empty);
                if (!IsDisposed && !Disposing) NotifyTextInputStateChanged();
            }

            protected override AccessibleObject CreateAccessibilityInstance()
                => new NumericEditorAccessibleObject(this);

            private sealed class NumericEditorAccessibleObject(NumericUpDownTextBox editor) : ControlAccessibleObject(editor)
            {
                public override AccessibleObject? Navigate(AccessibleNavigation direction)
                    => direction == AccessibleNavigation.Next && Parent is { } parent ? parent.GetChild(1)
                        : direction == AccessibleNavigation.Previous ? null : base.Navigate(direction);

                public override string? Name
                {
                    get => Owner is NumericUpDownTextBox live && !live.IsDisposed
                        ? live.AccessibleName ?? live.owner.AccessibilityObject.Name : null;
                    set => base.Name = value;
                }
            }

            /// <summary>
            /// Validates the current text when the editor loses selection.
            /// </summary>
            /// <param name="e">The event data.</param>
            protected override void OnDeselected (EventArgs e)
            {
                base.OnDeselected (e);
                owner.ValidateEditText (true);
            }
        }
    }
}
