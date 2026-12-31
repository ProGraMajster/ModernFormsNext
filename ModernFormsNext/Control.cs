using ModernFormsNext.Accessibility;
using ModernFormsNext.DataBinding;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.Help;
using ModernFormsNext.Layout;
using SkiaSharp;
using System;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;

namespace ModernFormsNext
{
    /// <summary>
    /// Represents the base class for all Controls.
    /// </summary>
    public partial class Control : Component, ILayoutable, IArrangedElement, IBindableComponent, IDisposable
    {
        // Control instance members
        //
        // Note: Do not add anything to this list unless absolutely necessary.
        //       Every control on a form has the overhead of all of these
        //       variables!
        private Control? parent;
        // Parent notifications can synchronously reparent this control, even away and back.
        // The superseded call must not overwrite the newer canonical collection/Parent pair.
        private int parentAssignmentVersion;
        private States _state = States.Visible | States.Enabled | States.TabStop | States.CausesValidation | States.RenderContentDirty;
        private ExtendedStates _extendedState;
        private ControlBehaviors behaviors = ControlBehaviors.Selectable | ControlBehaviors.ReceivesMouseEvents;

        private int _x;
        private int _y;
        private int _width;
        private int _height;

        private int tab_index = -1;
        private string text = string.Empty;
        private byte layout_suspend_count;

        private SKBitmap? back_buffer;
        private Control? current_mouse_in;

        private bool is_captured;

        // Property store keys for properties.
        private static readonly int s_focusLossPointerPreservationProperty = PropertyStore.CreateKey ();
        private static readonly int s_controlsCollectionProperty = PropertyStore.CreateKey ();
        private static readonly int s_contextMenuProperty = PropertyStore.CreateKey ();
        private static readonly int s_cursorProperty = PropertyStore.CreateKey ();
        private static readonly int s_namePropertyProperty = PropertyStore.CreateKey ();
        private static readonly int s_tagProperty = PropertyStore.CreateKey ();

        /// <summary>
        /// Initializes a new instance of the Control class.
        /// </summary>
        public Control ()
        {
            // We baked the "default default" margin and min size into CommonProperties
            // so that in the common case the PropertyStore would be empty.  If, however,
            // someone overrides these Default* methods, we need to write the default
            // value into the PropertyStore in the ctor.

            if (DefaultMargin != CommonProperties.DefaultMargin)
                Margin = DefaultMargin;

            if (DefaultMinimumSize != CommonProperties.DefaultMinimumSize)
                MinimumSize = DefaultMinimumSize;

            if (DefaultMaximumSize != CommonProperties.DefaultMaximumSize)
                MaximumSize = DefaultMaximumSize;

            var default_size = DefaultSize;

            _width = default_size.Width;
            _height = default_size.Height;
        }

        /// <summary>
        ///  Assigns a new parent control. Sends out the appropriate property change
        ///  notifications for properties that are affected by the change of parent.
        /// </summary>
        internal virtual void AssignParent (Control? value)
        {
            // Adopt the parent's required scaling bits
            //if (value is not null) {
            //    RequiredScalingEnabled = value.RequiredScalingEnabled;
            //}

            // Store the old values for these properties
            var old_enabled = Enabled;
            var old_visible = Visible;
            bool wasCreated = Created;

            Control? previousParent = parent;
            int assignmentVersion = unchecked(++parentAssignmentVersion);
            IDisposable? textInputChange = null;
            bool retiringFocus = !ReferenceEquals(previousParent, value);
            Exception? textInputFailure = null;
            try {
                if (retiringFocus) {
                    try { BeginFocusRetirement(); }
                    catch (Exception failure) { textInputFailure = failure; }
                }
                try {
                    textInputChange = previousParent is not null && !ReferenceEquals(previousParent, value)
                        ? BeginTextInputTreeChange() : null;
                }
                catch (Exception failure) {
                    textInputFailure = textInputFailure is null ? failure :
                        new AggregateException("Focus and text input retirement failed.", textInputFailure, failure);
                }

                // Removal already changed the old parent's collection. A failed Finish must
                // still finish that removal; a newer reparenting callback, however, owns the tree.
                if (assignmentVersion != parentAssignmentVersion)
                    return;

                // Capture belongs to the current routed input tree. End the gesture while the old
                // parent is still attached so clearing Capture can propagate through every ancestor.
                if (previousParent is not null && value is null) {
                    try { CancelCapturedPointerInteractionsInSubtree(); }
                    catch (Exception failure) {
                        textInputFailure = textInputFailure is null ? failure :
                            new AggregateException("Text input and pointer retirement failed.", textInputFailure, failure);
                    }
                }

                if (assignmentVersion != parentAssignmentVersion)
                    return;

                // Update the parent
                parent = value;
                NotifyNativePresentationChanged();
                if (previousParent is not null && value is null)
                    CancelOwnedControlAnimationsForSubtree();
                RefreshInheritedLayoutTransitionForSubtree();
                RefreshInheritedRightToLeftForSubtree();
                if (assignmentVersion != parentAssignmentVersion || GetAnyDisposingInHierarchy())
                    return;
                RefreshResourceBindingsForSubtree ();
                RefreshRoutedCommandSourcesForSubtree();
                OnParentChanged (EventArgs.Empty);

                if (assignmentVersion != parentAssignmentVersion || GetAnyDisposingInHierarchy ())
                    return;

                // Compare property values with new parent to old values
                if (old_enabled != Enabled)
                    OnEnabledChanged (EventArgs.Empty);

                // When a control seems to be going from invisible -> visible,
                // yet its parent is being set to null and it's not top level, do not raise OnVisibleChanged.
                var new_visible = Visible;

                if (old_visible != new_visible && !(!old_visible && new_visible && parent is null))
                    OnVisibleChanged (EventArgs.Empty);

                // An already-created detached/hidden control can acquire an inherited context
                // here. Newly-created controls activate their own bindings in CreateControl;
                // do not push their values twice or manufacture a second binding manager.
                if (wasCreated && Created && !Properties.ContainsKey(s_bindingManagerProperty)) {
                    OnBindingContextChanged(EventArgs.Empty);
                    if (assignmentVersion != parentAssignmentVersion || GetAnyDisposingInHierarchy())
                        return;
                }

                if (Parent is not null)
                    Parent.LayoutEngine.InitLayout (this, BoundsSpecified.All);
            }
            catch (Exception failure) {
                textInputFailure = textInputFailure is null ? failure :
                    new AggregateException("Text input retirement and parent assignment failed.", textInputFailure, failure);
            }
            finally {
                if (retiringFocus) EndFocusRetirement();
                try { textInputChange?.Dispose(); }
                catch (Exception failure) {
                    textInputFailure = textInputFailure is null ? failure :
                        new AggregateException("Parent assignment and text input restoration failed.", textInputFailure, failure);
                }
                if (textInputFailure is not null)
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(textInputFailure).Throw();
            }
        }

        /// <summary>
        /// Raises the <see cref="BindingContextChanged"/> event and propagates the new context
        /// to child controls.
        /// </summary>
        /// <param name="e">The event data.</param>
        protected virtual void OnBindingContextChanged(EventArgs e)
        {
            if (Properties.ContainsKey(s_bindingsProperty))
            {
                if (!Binding.IsSupported)
                {
                    throw new NotSupportedException(SR.BindingNotSupported);
                }

                UpdateBindings();
            }

            if (Events[s_bindingContextEvent] is EventHandler eh)
            {
                eh(this, e);
            }

            if (Controls is { } children)
            {
                for (int i = 0; i < children.Count; i++)
                {
                    children[i].OnParentBindingContextChanged(e);
                }
            }
        }

        /// <summary>
        /// Gets the unscaled bottom location of the control.
        /// </summary>
        public int Bottom => _y + _height;

        /// <summary>
        /// Gets or sets the unscaled bounds of the control.
        /// </summary>
        public Rectangle Bounds {
            get => new Rectangle (_x, _y, _width, _height);
            set => SetBounds (value.Left, value.Top, value.Width, value.Height);
        }

        /// <summary>
        /// Gets or sets the normal background color of the control.
        /// </summary>
        /// <value>
        /// The effective background color resolved from <see cref="Style"/> and its parent
        /// styles.
        /// </value>
        /// <remarks>
        /// <para>
        /// <see cref="BackColor"/> is provided as a compatibility-oriented facade over
        /// <see cref="ControlStyle.BackgroundColor"/>. It is supported and can be used normally,
        /// especially when migrating code from classic desktop frameworks such as Windows Forms.
        /// </para>
        /// <para>
        /// For new ModernFormsNext code, direct use of the <see cref="ControlStyle"/> system is
        /// recommended because <see cref="Style"/> exposes the framework's styling model more
        /// naturally. Assigning this property updates <see cref="Style"/> only; it does not create
        /// a separate color store and it does not modify <see cref="StyleHover"/>.
        /// </para>
        /// <para>
        /// Changing this property invalidates rendering and does not affect layout.
        /// </para>
        /// </remarks>
        /// <example>
        /// <code>
        /// var label = new Label
        /// {
        ///     ForeColor = SKColors.White,
        ///     BackColor = SKColors.Black
        /// };
        ///
        /// // Recommended ModernFormsNext style-system equivalent:
        /// var styledLabel = new Label();
        /// styledLabel.Style.ForegroundColor = SKColors.White;
        /// styledLabel.Style.BackgroundColor = SKColors.Black;
        /// </code>
        /// </example>
        public virtual SKColor BackColor {
            get => Style.GetBackgroundColor ();
            set {
                if (Style.BackgroundColor == value)
                    return;

                Style.BackgroundColor = value;
                Invalidate ();
            }
        }

        private ModernFormsNext.Drawing.Brush? backgroundBrush;

        /// <summary>
        /// Gets or sets the brush used to paint the control background.
        /// </summary>
        /// <value>
        /// A solid, gradient, sweep, radial, or glass brush used to paint the background, or
        /// <see langword="null"/> to use the background color from <see cref="CurrentStyle"/>.
        /// </value>
        /// <remarks>
        /// This property is available to all controls that use the standard background painting
        /// pipeline. Changing it invalidates the control and does not affect layout.
        /// </remarks>
        /// <example>
        /// <code>
        /// var brush = new ModernFormsNext.Drawing.LinearGradientBrush
        /// {
        ///     Start = new System.Drawing.PointF(0, 0),
        ///     End = new System.Drawing.PointF(1, 1)
        /// };
        ///
        /// brush.GradientStops.Add(new ModernFormsNext.Drawing.GradientStop(System.Drawing.Color.White, 0));
        /// brush.GradientStops.Add(new ModernFormsNext.Drawing.GradientStop(System.Drawing.Color.CornflowerBlue, 1));
        ///
        /// label.BackgroundBrush = brush;
        /// </code>
        /// </example>
        public ModernFormsNext.Drawing.Brush? BackgroundBrush {
            get => backgroundBrush;
            set => SetBrushField(ref backgroundBrush, value);
        }

        /// <summary>
        /// Gets or sets the normal foreground color of the control.
        /// </summary>
        /// <value>
        /// The effective foreground color resolved from <see cref="Style"/> and its parent
        /// styles.
        /// </value>
        /// <remarks>
        /// <para>
        /// <see cref="ForeColor"/> is provided as a compatibility-oriented facade over
        /// <see cref="ControlStyle.ForegroundColor"/>. It is supported and can be used normally,
        /// especially when migrating code from classic desktop frameworks such as Windows Forms.
        /// </para>
        /// <para>
        /// For new ModernFormsNext code, direct use of the <see cref="ControlStyle"/> system is
        /// recommended because <see cref="Style"/> exposes the framework's styling model more
        /// naturally. Assigning this property updates <see cref="Style"/> only; it does not create
        /// a separate color store and it does not modify <see cref="StyleHover"/>.
        /// </para>
        /// <para>
        /// Changing this property invalidates rendering and does not affect layout.
        /// </para>
        /// </remarks>
        /// <example>
        /// <code>
        /// var label = new Label
        /// {
        ///     ForeColor = SKColors.White,
        ///     BackColor = SKColors.Black
        /// };
        ///
        /// // Recommended ModernFormsNext style-system equivalent:
        /// var styledLabel = new Label();
        /// styledLabel.Style.ForegroundColor = SKColors.White;
        /// styledLabel.Style.BackgroundColor = SKColors.Black;
        /// </code>
        /// </example>
        public virtual SKColor ForeColor {
            get => Style.GetForegroundColor ();
            set {
                if (Style.ForegroundColor == value)
                    return;

                Style.ForegroundColor = value;
                Invalidate ();
            }
        }

        private ModernFormsNext.Drawing.Brush? textBrush;

        /// <summary>
        /// Gets or sets the brush used to paint control text.
        /// </summary>
        /// <value>
        /// A solid, gradient, sweep, radial, or glass brush used to paint text, or
        /// <see langword="null"/> to use the foreground color from <see cref="CurrentStyle"/>.
        /// </value>
        /// <remarks>
        /// The brush is clipped to the rendered text shape. It is used by controls and renderers
        /// that draw text through the shared ModernFormsNext text pipeline, including
        /// <see cref="Label"/>, <see cref="Button"/>, <see cref="CheckBox"/>,
        /// <see cref="RadioButton"/>, <see cref="ComboBox"/>, <see cref="ListBox"/>, and
        /// <see cref="StatusBar"/>. Specialized owner-drawn item renderers may ignore this value
        /// until they are updated. Disabled controls render text with
        /// <see cref="Theme.ForegroundDisabledColor"/> and ignore this brush.
        /// Changing this property invalidates the control and does not affect layout.
        /// </remarks>
        /// <example>
        /// <code>
        /// var brush = new ModernFormsNext.Drawing.LinearGradientBrush
        /// {
        ///     Start = new System.Drawing.PointF(0, 0),
        ///     End = new System.Drawing.PointF(1, 0)
        /// };
        ///
        /// brush.GradientStops.Add(new ModernFormsNext.Drawing.GradientStop(System.Drawing.Color.RoyalBlue, 0));
        /// brush.GradientStops.Add(new ModernFormsNext.Drawing.GradientStop(System.Drawing.Color.MediumPurple, 1));
        ///
        /// label.TextBrush = brush;
        /// </code>
        /// </example>
        public ModernFormsNext.Drawing.Brush? TextBrush {
            get => textBrush;
            set => SetBrushField(ref textBrush, value);
        }

        /// <summary>
        /// Moves this control to the front zorder.
        /// </summary>
        /// <remarks>
        /// The control is moved to the last index in its parent's child collection. Painting,
        /// hit testing, and docking all honor that front-most position.
        /// </remarks>
        public void BringToFront ()
        {
            if (parent != null)
                parent.Controls.SetChildIndex (this, parent.Controls.Count);
        }

        /// <summary>
        /// Gets a value indicating the control can receive focus.
        /// Passive, fully clipped and transparent decorations and their descendants are excluded.
        /// </summary>
        public bool CanSelect {
            get {
                if (!behaviors.HasFlag (ControlBehaviors.Selectable))
                    return false;

                var parent = (Control?)this;

                while (parent != null) {
                    if (parent.BlocksDecorationInput || !parent.Visible || !parent.Enabled)
                        return false;

                    parent = parent.Parent;
                }

                return true;
            }
        }

        internal virtual bool CanAccessProperties => true;

        /// <summary>
        /// Gets or sets a value indicating the control is currently getting system mouse events.
        /// </summary>
        /// <remarks>Passive, fully clipped and transparent decoration subtrees cannot acquire capture.</remarks>
        public bool Capture {
            get => is_captured || Controls.GetAllControls (true).Any (c => c.Capture);
            set {
                if (value && InUnavailableDecoration) return;
                is_captured = value;

                if (Parent != null)
                    Parent.Capture = value;
            }
        }

        /// <summary>
        ///  Searches the parent/owner tree for bottom to find any instance
        ///  of toFind in the parent/owner tree.
        /// </summary>
        internal static void CheckParentingCycle (Control bottom, Control toFind)
        {
            ControlAdapter? lastOwner = null;
            Control? lastParent = null;

            for (var ctl = bottom; ctl is not null; ctl = ctl.Parent) {
                lastParent = ctl;

                if (ctl == toFind)
                    throw new ArgumentException (SR.CircularOwner);
            }

            if (lastParent is not null) {
                if (lastParent is ControlAdapter form) {
                    lastOwner = form;

                    if (form == toFind)
                        throw new ArgumentException (SR.CircularOwner);
                }
            }

            if (lastOwner?.Parent is not null)
                CheckParentingCycle (lastOwner.Parent, toFind);
        }

        /// <summary>
        /// Gets the scaled bounds of the control's canvas minus any borders.
        /// </summary>
        public virtual Rectangle ClientRectangle {
            get {
                var x = LogicalToDeviceUnits (CurrentStyle.Border.Left.GetWidth ());
                var y = LogicalToDeviceUnits (CurrentStyle.Border.Top.GetWidth ());
                var w = LogicalToDeviceUnits (CurrentStyle.Border.Right.GetWidth ()) + x;
                var h = LogicalToDeviceUnits (CurrentStyle.Border.Bottom.GetWidth ()) + y;

                var bounds = GetScaledBounds (Bounds, ScaleFactor, BoundsSpecified.All);

                return new Rectangle (x, y, Math.Max (0, bounds.Width - w), Math.Max (0, bounds.Height - h));
            }
        }

        /// <summary>
        /// Gets the client size in logical pixels, excluding borders.
        /// </summary>
        /// <remarks>Use this value for child layout. For device-space painting, use <see cref="ClientRectangle"/>.</remarks>
        public Size ClientSize => LogicalClientRectangle.Size;

        /// <summary>Gets the client bounds in logical pixels, excluding borders.</summary>
        /// <remarks>
        /// Use these bounds with child <see cref="Bounds"/>, <see cref="Padding"/> and layout APIs.
        /// Unlike <see cref="DisplayRectangle"/>, this rectangle is not expanded or scrolled to fit content.
        /// The existing <see cref="ClientRectangle"/> remains in device pixels for custom painting.
        /// </remarks>
        public virtual Rectangle LogicalClientRectangle {
            get {
                var border = CurrentStyle.Border;
                int left = border.Left.GetWidth (), top = border.Top.GetWidth ();
                return new Rectangle (left, top, Math.Max (0, Width - left - border.Right.GetWidth ()),
                    Math.Max (0, Height - top - border.Bottom.GetWidth ()));
            }
        }

        /// <summary>Gets logical client bounds after presentation padding and any reserved decoration insets.</summary>
        /// <remarks>Use for child layout on the UI thread. Padding transitions are reflected in the returned rectangle.</remarks>
        public virtual Rectangle LogicalPaddedClientRectangle {
            get {
                var client = LogicalClientRectangle;
                var padding = ContentPadding;
                return new Rectangle (client.Left + padding.Left, client.Top + padding.Top,
                    Math.Max (0, client.Width - padding.Horizontal), Math.Max (0, client.Height - padding.Vertical));
            }
        }

        /// <summary>
        /// Gets a value indicating if the specified control is parented to this control or any of its children.
        /// </summary>
        public bool Contains (Control control)
        {
            var start = (Control?)control;

            // Is control one of our children or grandchildren
            while (start != null) {
                start = start.Parent;

                if (start == this)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Gets or sets the context menu that will be shown for the control.
        /// </summary>
        public ContextMenu? ContextMenu {
            get => (ContextMenu?)Properties.GetObject (s_contextMenuProperty);
            set {
                if (value != ContextMenu) {
                    Properties.SetObject (s_contextMenuProperty, value);
                    OnContextMenuChanged (EventArgs.Empty);
                }
            }
        }

        /// <summary>
        /// Gets the collection of controls contained by the control.
        /// </summary>
        public ControlCollection Controls {
            get {
                var collection = (ControlCollection?)Properties.GetObject (s_controlsCollectionProperty);

                if (collection is null) {
                    collection = CreateControlsInstance ();
                    Properties.SetObject (s_controlsCollectionProperty, collection);
                }

                return collection;
            }
        }

        /// <summary>
        /// This doesn't do much because we don't have native window handles, but having
        /// the created state allows us to avoid some stuff like layouts if the controls
        /// aren't actually being used yet.
        /// </summary>
        internal void CreateControl ()
        {
            // Don't run this more than once
            if (Created || IsDisposed || Disposing)
                return;

            int creationParentVersion = parentAssignmentVersion;
            SetState (States.Created, true);

            // Binding deliberately waits for Created and an existing BindingContext. A context
            // assigned during construction cannot activate those bindings until this boundary.
            // Reuse the canonical association path without allocating an implicit context.
            if (Properties.ContainsKey(s_bindingsProperty))
                UpdateBindings();
            if (IsDisposed || Disposing || creationParentVersion != parentAssignmentVersion)
                return;

            // Create an array copy in case the collection changes
            foreach (var child in Controls.GetAllControls ().ToArray ()) {
                if (ReferenceEquals(child.Parent, this)) child.CreateControl ();
                if (IsDisposed || Disposing || creationParentVersion != parentAssignmentVersion)
                    return;
            }

            OnCreateControl ();
        }

        /// <summary>
        ///  Constructs the new instance of the Controls collection objects. Subclasses
        ///  should not call base.CreateControlsInstance.
        /// </summary>
        [EditorBrowsable (EditorBrowsableState.Advanced)]
        protected virtual ControlCollection CreateControlsInstance ()
        {
            return new ControlCollection (this);
        }

        /// <summary>
        ///  Indicates whether the control has been created. This property is read-only.
        /// </summary>
        [Browsable (false)]
        [EditorBrowsable (EditorBrowsableState.Advanced)]
        public bool Created => GetState (States.Created);

        /// <summary>
        /// Gets the current style of this control instance.
        /// </summary>
        public virtual ControlStyle CurrentStyle => ResolveCurrentStyle();

        /// <summary>
        /// Gets or sets the mouse cursor to be shown when the mouse is over the control.
        /// </summary>
        public Cursor Cursor {
            get {
                if (GetState (States.UseWaitCursor))
                    return Cursors.Wait;

                if (Properties.GetObject (s_cursorProperty) is Cursor cursor)
                    return cursor;

                return Parent?.Cursor ?? DefaultCursor;
            }
            set {
                var old_cursor = Properties.GetObject (s_cursorProperty) as Cursor;

                if (old_cursor != value) {
                    Properties.SetObject (s_cursorProperty, value);
                    OnCursorChanged (EventArgs.Empty);
                }
            }
        }

        /// <summary>
        /// Gets the collection of data bindings for this control.
        /// </summary>
        /// <remarks>
        /// This WinForms-compatible surface is only available when the ModernFormsNext data-binding
        /// feature is enabled. The collection is created lazily and is bound to this control.
        /// </remarks>
        public ControlBindingsCollection DataBindings
        {
            get
            {
                if (!Binding.IsSupported)
                {
                    throw new NotSupportedException(SR.BindingNotSupported);
                }

                if (!Properties.TryGetValue(s_bindingsProperty, out ControlBindingsCollection? bindings)
                    || bindings is null)
                {
                    bindings = Properties.AddValue(s_bindingsProperty, new ControlBindingsCollection(this));
                }

                return bindings;
            }
        }

        /// <summary>
        /// Gets or sets the font used to render text in this control.
        /// </summary>
        /// <remarks>
        /// This property stores the full ModernFormsNext font description, including
        /// <see cref="FontStyle.Bold"/>, <see cref="FontStyle.Italic"/>,
        /// <see cref="FontStyle.Underline"/>, and <see cref="FontStyle.Strikeout"/>. Changing
        /// the value invalidates the control and requests layout when <see cref="AutoSize"/> is
        /// enabled because text metrics may change.
        /// </remarks>
        /// <example>
        /// <code>
        /// var dialog = new FontDialog();
        /// if (await dialog.ShowDialog(form) == DialogResult.OK)
        /// {
        ///     label.Font = dialog.Font;
        /// }
        /// </code>
        /// </example>
        [SRCategory(nameof(SR.CatAppearance))]
        [SRDescription(nameof(SR.ControlFontDescr))]
        public virtual Font Font
        {
            get
            {
                return new Font(Style.GetFont().FamilyName, Style.GetFontSize(), Style.GetFontStyle());
            }
            set
            {
                ArgumentNullException.ThrowIfNull(value);

                if (Font.Equals(value))
                    return;

                Style.TextFont = value;
                Style.FontSize = Math.Max(1, (int)Math.Round(value.SizeInPoints));
                OnFontChanged(EventArgs.Empty);
            }
        }

        /// <summary>
        /// Gets the default cursor.
        /// </summary>
        protected virtual Cursor DefaultCursor => Cursor.Default;

        /// <summary>
        /// Gets the default margin of the control.
        /// </summary>
        protected virtual Padding DefaultMargin => CommonProperties.DefaultMargin;

        /// <summary>
        /// Gets the default maximum size of the control.
        /// </summary>
        protected virtual Size DefaultMaximumSize => CommonProperties.DefaultMaximumSize;

        /// <summary>
        /// Gets the default minimum size of the control.
        /// </summary>
        protected virtual Size DefaultMinimumSize => CommonProperties.DefaultMinimumSize;

        /// <summary>
        /// Gets the default padding of the control.
        /// </summary>
        protected virtual Padding DefaultPadding => Padding.Empty;

        /// <summary>
        /// Gets the default size of the control.
        /// </summary>
        protected virtual Size DefaultSize => Size.Empty;

        /// <summary>
        /// Gets the default style for all controls of this type.
        /// </summary>
        public static ControlStyle DefaultStyle = new ControlStyle (null,
            (style) => {
                style.ForegroundColor = Theme.ForegroundColor;
                style.BackgroundColor = Theme.BackgroundColor;
                style.Font = Theme.UIFont;
                style.FontSize = Theme.FontSize;
                style.Border.Radius = 0;
                style.Border.Color = Theme.BorderLowColor;
                style.Border.Width = 0;
            });

        /// <summary>
        /// Gets the default style for all controls of this type when the user is hovering over it.
        /// </summary>
        public static ControlStyle DefaultStyleHover = new ControlStyle (DefaultStyle);

        /// <summary>
        /// Removes focus from the control.
        /// </summary>
        internal void Deselect (bool preservePointerInteraction = false)
        {
            var scope = FindExistingFocusScope();
            if (ReferenceEquals(scope?.Owner, this))
                scope.Request(null, forced: true, preservePointerInteraction: preservePointerInteraction);
        }

        /// <summary>
        /// Gets the DPI of the current monitor.
        /// </summary>
        public int DeviceDpi => (int)((FindWindow ()?.Scaling ?? 1) * 96);

        /// <summary>
        /// Gets the unscaled bounds of the displayed control.
        /// </summary>
        public virtual Rectangle DisplayRectangle {
            get {
                // TODO
                var x = CurrentStyle.Border.Left.GetWidth ();
                var y = CurrentStyle.Border.Top.GetWidth ();
                var w = CurrentStyle.Border.Right.GetWidth () + x;
                var h = CurrentStyle.Border.Bottom.GetWidth () + y;

                return new Rectangle (x, y, _width - w, _height - h);
            }
        }

        /// <summary>
        ///  Indicates whether the control is in the process of being disposed. This
        ///  property is read-only.
        /// </summary>
        [Browsable (false)]
        [EditorBrowsable (EditorBrowsableState.Advanced)]
        public bool Disposing => GetState (States.Disposing);

        /// <summary>
        /// Gets whether this control has completed its disposal path.
        /// </summary>
        internal bool IsDisposed => disposedValue;

        /// <summary>
        /// Gets or sets whether the control can be interacted with.
        /// </summary>
        /// <remarks>
        /// The setter records local enabled intent. The getter combines it with the parent's
        /// effective enabled state and, for command sources, command availability. Command
        /// reevaluation never overwrites a locally assigned false value. Set this property on
        /// the UI thread; effective changes update input, focus, rendering and accessibility.
        /// </remarks>
        public bool Enabled {
            get {
                // If we aren't enabled, that's easy
                if (!GetState (States.Enabled) || GetState (States.CommandDisabled))
                    return false;

                // If we don't have a Parent, then we're enabled
                if (Parent is null)
                    return true;

                // If our Parent isn't enabled, neither are we
                return Parent.Enabled;
            }
            set {
                var old_value = Enabled;
                SetState (States.Enabled, value);

                // See if the computed Enabled actually changed
                if (old_value != Enabled) {
                    if (!Enabled)
                        RetireUnavailableFocus ();

                    OnEnabledChanged (EventArgs.Empty);
                }
            }
        }

        // Keep availability separate from the local States.Enabled bit. Use the same normal
        // notification path so focus, descendants, visual states and accessibility stay aligned.
        internal void SetCommandEnabled(bool value)
        {
            bool previous = Enabled;
            SetState(States.CommandDisabled, !value);
            if (previous != Enabled) {
                if (!Enabled)
                    RetireUnavailableFocus();
                OnEnabledChanged(EventArgs.Empty);
            }
        }

        /// <summary>
        /// Gets the ControlAdapter the control is parented to.
        /// </summary>
        private ControlAdapter? FindAdapter ()
        {
            if (this is ControlAdapter adapter)
                return adapter;

            return Parent?.FindAdapter ();
        }

        /// <summary>
        /// Gets the Form that the control is parented to.
        /// </summary>
        public virtual Form? FindForm ()
        {
            if (this is ControlAdapter adapter && adapter.ParentForm is Form f)
                return f;

            return Parent?.FindForm ();
        }

        /// <summary>
        /// Gets the Window that the control is parented to. (Different from FindForm because it may return a PopupWindow.)
        /// </summary>
        internal WindowBase? FindWindow ()
        {
            if (this is ControlAdapter adapter && adapter.ParentForm is WindowBase w)
                return w;

            return Parent?.FindWindow ();
        }

        /// <summary>
        /// Gets whether this control currently has keyboard focus.
        /// </summary>
        public bool Focused => Selected;

        /// <summary>
        /// Releases the back buffer.
        /// </summary>
        private void FreeBackBuffer ()
        {
            if (back_buffer != null) {
                back_buffer.Dispose ();
                back_buffer = null;
                CachedPixelRevision++;
                ReleasePerformanceBackBuffer ();
            }
        }

        internal bool GetAnyDisposingInHierarchy ()
        {
            var up = this;

            while (up is not null) {
                if (up.Disposing)
                    return true;

                up = up.parent;
            }

            return false;
        }

        /// <summary>
        /// Gets or creates a back buffer for rendering the control.
        /// </summary>
        internal SKBitmap GetBackBuffer ()
        {
            if (back_buffer is null || back_buffer.Width != ScaledSize.Width || back_buffer.Height != ScaledSize.Height) {
                FreeBackBuffer ();
                back_buffer = new SKBitmap (ScaledSize.Width, ScaledSize.Height, SKImageInfo.PlatformColorType, SKAlphaType.Premul);
                CapturePerformanceBackBuffer ();
                CachedPixelRevision++;
                SetState (States.RenderBackBufferDirty, true);
            }

            return back_buffer;
        }

        /// <summary>
        ///  Returns the closest ContainerControl in the control's chain of parent controls
        ///  and forms.
        /// </summary>
        public IContainerControl? GetContainerControl ()
        {
            var c = this;

            // Refer to IsContainerControl property for more details.
            if (c is not null && IsContainerControl)
                c = c.Parent;

            while (c is not null && !IsFocusManagingContainerControl (c))
                c = c.Parent;

            return (IContainerControl?)c;
        }

        /// <summary>
        /// Gets behavior flag value.
        /// </summary>
        protected internal bool GetControlBehavior (ControlBehaviors behavior) => behaviors.HasFlag (behavior);

        /// <summary>
        ///  Retrieves the current value of the specified bit in the control's state2.
        /// </summary>
        private protected bool GetExtendedState (ExtendedStates flag) => (_extendedState & flag) != 0;

        internal virtual Control? GetFirstChildControlInTabOrder (bool forward, bool includeImplicit)
        {
            Control? found = null;

            var controls = Controls.GetAllControls (includeImplicit).ToArray ();

            if (forward) {
                for (var c = 0; c < controls.Length; c++) {
                    if (found == null || found.TabIndex > controls[c].TabIndex)
                        found = controls[c];
                }
            } else {
                // Cycle through the controls in reverse z-order looking for the one with the highest
                // tab index.
                for (var c = controls.Length - 1; c >= 0; c--) {
                    if (found == null || found.TabIndex < controls[c].TabIndex)
                        found = controls[c];
                }
            }

            return found;
        }

        /// <summary>
        /// Gets the next control in tab order.
        /// </summary>
        /// <param name="start">The control to start from.</param>
        /// <param name="forward">True to get the next control, false to get the previous control.</param>
        public Control? GetNextControl (Control? start, bool forward = true)
            => GetNextControl (start, forward, false);

        // Ported from MS Winforms
        private Control? GetNextControl (Control? start, bool forward, bool includeImplicit)
        {
            if (start is null || !Contains (start))
                start = this;

            if (forward) {
                if (start.Controls.GetAllControls (includeImplicit).Any () && (start == this || !IsFocusManagingContainerControl (start))) {
                    var found = start.GetFirstChildControlInTabOrder (true, includeImplicit);

                    if (found != null)
                        return found;
                }

                while (start != this) {
                    var target_index = start.TabIndex;
                    var hit_control = false;
                    Control? found = null;

                    var p = start.Parent;

                    // Cycle through the controls in z-order looking for the one with the next highest
                    // tab index.  Because there can be dups, we have to start with the existing tab index and
                    // remember to exclude the current control.
                    var parent_controls = p?.Controls.GetAllControls (includeImplicit).ToArray ();
                    var parent_control_count = parent_controls?.Length ?? 0;

                    for (var c = 0; c < parent_control_count; c++) {
                        // The logic for this is a bit lengthy, so I have broken it into separate
                        // clauses:

                        // We are not interested in ourself.
                        if (parent_controls![c] != start) {

                            // We are interested in controls with >= tab indexes to ctl.  We must include those
                            // controls with equal indexes to account for duplicate indexes.
                            if (parent_controls![c].TabIndex >= target_index) {
                                // Check to see if this control replaces the "best match" we've already found.
                                if (found is null || found.TabIndex > parent_controls![c].TabIndex) {
                                    // Finally, check to make sure that if this tab index is the same as ctl,
                                    // that we've already encountered ctl in the z-order.  If it isn't the same,
                                    // than we're more than happy with it.
                                    if (parent_controls![c].TabIndex != target_index || hit_control)
                                        found = parent_controls![c];
                                }
                            }
                        } else {
                            // We track when we have encountered "ctl".  We never want to select ctl again, but
                            // we want to know when we've seen it in case we find another control with the same tab index.
                            hit_control = true;
                        }
                    }

                    if (found != null)
                        return found;

                    start = start.Parent!;
                }
            } else {

                if (start != this) {
                    var target_index = start.TabIndex;
                    var hit_control = false;
                    Control? found = null;

                    var p = start.Parent;

                    // Cycle through the controls in reverse z-order looking for the next lowest tab index.  We must
                    // start with the same tab index as ctl, because there can be dups.
                    var parent_controls = p?.Controls.GetAllControls (includeImplicit).ToArray ();
                    var parent_control_count = parent_controls?.Length ?? 0;

                    for (var c = parent_control_count - 1; c >= 0; c--) {
                        // The logic for this is a bit lengthy, so I have broken it into separate
                        // clauses:

                        // We are not interested in ourself.
                        if (parent_controls![c] != start) {
                            // We are interested in controls with <= tab indexes to ctl.  We must include those
                            // controls with equal indexes to account for duplicate indexes.
                            if (parent_controls![c].TabIndex <= target_index) {
                                // Check to see if this control replaces the "best match" we've already found.
                                if (found is null || found.TabIndex < parent_controls![c].TabIndex) {
                                    // Finally, check to make sure that if this tab index is the same as ctl,
                                    // that we've already encountered ctl in the z-order.  If it isn't the same,
                                    // than we're more than happy with it.
                                    if (parent_controls![c].TabIndex != target_index || hit_control)
                                        found = parent_controls![c];
                                }
                            }
                        } else {
                            // We track when we have encountered "ctl".  We never want to select ctl again, but
                            // we want to know when we've seen it in case we find another control with the same tab index.
                            hit_control = true;
                        }
                    }

                    // If we were unable to find a control we should return the control's parent.  
                    // However, if that parent is us, return NULL.
                    if (found != null)
                        start = found;
                    else
                        return p == this ? null : p;
                }

                // We found a control.  Walk into this control to find the proper sub control within it to select.
                var control_controls = start.Controls.GetAllControls (includeImplicit).ToArray ();

                while (control_controls.Length > 0 && (start == this || !IsFocusManagingContainerControl (start))) {
                    var found = start.GetFirstChildControlInTabOrder (false, includeImplicit);

                    if (found != null) {
                        start = found;
                        control_controls = start.Controls.GetAllControls (includeImplicit).ToArray ();
                    } else {
                        break;
                    }
                }

            }
            return start == this ? null : start;
        }

        /// <summary>
        /// Gets the position of the Control relative to the Form. (Differs from normal when
        /// the Control is parented to other controls.
        /// </summary>
        internal Point GetPositionInForm ()
        {
            var p = Location;
            var parent = Parent;

            while (parent is not null && parent is not ControlAdapter) {
                p.Offset (parent.Location.X, parent.Location.Y);
                parent = parent.Parent;
            }

            return p;
        }

        /// <summary>
        /// Scales bounds by a specified factor.
        /// </summary>
        protected virtual Rectangle GetScaledBounds (Rectangle bounds, SizeF factor, BoundsSpecified specified)
        {
            var dx = factor.Width;
            var dy = factor.Height;

            var left = (int)Math.Round (bounds.X * dx, MidpointRounding.ToZero);
            var top = (int)Math.Round (bounds.Y * dy, MidpointRounding.ToZero);

            var sx = bounds.X;
            var sy = bounds.Y;
            var sw = bounds.Width;
            var sh = bounds.Height;

            // Scale the control location (unless this is the top level adapter)
            // Bit tests preserve flag semantics without Enum.HasFlag boxing in Debug/native
            // presentation probes; geometry may be read repeatedly while ancestors change.
            if (FindAdapter () != this) {
                if ((specified & BoundsSpecified.X) != 0)
                    sx = left;
                if ((specified & BoundsSpecified.Y) != 0)
                    sy = top;
            }

            // Don't just scale the Width/Height as it might round incorrectly
            if ((specified & BoundsSpecified.Width) != 0) {
                var right = (int)Math.Round ((bounds.Right) * dx, MidpointRounding.ToZero);
                sw = right - left;
            }

            if ((specified & BoundsSpecified.Height) != 0) {
                var bottom = (int)Math.Round ((bounds.Bottom) * dy, MidpointRounding.ToZero);
                sh = bottom - top;
            }

            return new Rectangle (sx, sy, sw, sh);
        }

        /// <summary>
        ///  Retrieves the current value of the specified bit in the control's state.
        /// </summary>
        private protected bool GetState (States flag) => (_state & flag) != 0;

        /// <summary>
        /// Gets a value indicating if control contains any child controls.
        /// </summary>
        public bool HasChildren => ((Properties.GetObject (s_controlsCollectionProperty) as ControlCollection)?.Count ?? 0) > 0;

        /// <summary>
        /// Gets or sets the unscaled height of the control.
        /// </summary>
        public int Height {
            get => _height;
            set => SetBounds (_x, _y, _width, value, BoundsSpecified.Height);
        }


        /// <summary>
        /// Raises the <see cref="HelpRequested"/> event and bubbles the request to the parent
        /// control when it is not handled.
        /// </summary>
        /// <param name="hevent">The event data for the help request.</param>
        protected virtual void OnHelpRequested(HelpEventArgs hevent)
        {
            ArgumentNullException.ThrowIfNull(hevent);

            var parentInternal = Parent;
            HelpEventHandler? handler = (HelpEventHandler?)Events[s_helpRequestedEvent];

            if (handler is not null)
            {
                handler(this, hevent);

                // Mark the event as handled so that the event isn't raised for the
                // control's parent.
                hevent.Handled = true;
            }

            if (!hevent.Handled)
                parentInternal?.OnHelpRequested(hevent);
        }

        /// <summary>
        /// Hide this control from the user.
        /// </summary>
        public void Hide ()
        {
            Visible = false;
        }

        /// <summary>
        /// Marks the entire control as needing to be redrawn.
        /// </summary>
        /// <remarks>
        /// Theme commits can coalesce requests from many controls into one platform-window
        /// invalidation while each control remains marked dirty.
        /// </remarks>
        public void Invalidate () => Invalidate (new Rectangle (Point.Empty, ScaledSize));

        /// <summary>
        /// Marks the specified portion of the control as needing to be redrawn.
        /// </summary>
        /// <param name="rectangle">The damaged rectangle in control-local device pixels, as used by painting.</param>
        public void Invalidate (Rectangle rectangle) => InvalidateCore (rectangle, contentChanged: true);

        private void InvalidateCore (Rectangle rectangle, bool contentChanged, bool compositionChanged = false)
        {
            NotifyNativePresentationInvalidated();
            if (!Created)
                return;

            PerformanceRecorder.Count (PerformanceCounterKind.InvalidationRequests, control: this);
            if (contentChanged)
                MarkRenderContentDirty ();
            if (compositionChanged)
                MarkRenderCompositionDirty ();
            RecordPerformanceRegion (PerformanceRegionKind.InvalidationRequest);

            InvalidateWindowRegion (rectangle);

            OnInvalidated (new EventArgs<Rectangle> (rectangle));
        }

        /// <summary>
        /// Is the mouse currently over the control.
        /// </summary>
        public bool IsHovering {
            get => GetState (States.IsHovering);
            private set => SetState (States.IsHovering, value);
        }

        /// <summary>
        ///  Determines if <paramref name="charCode"/> is the mnemonic character in <paramref name="text"/>.
        ///  The mnemonic character is the character immediately following the first
        ///  instance of "&amp;" in text
        /// </summary>
        public static bool IsMnemonic (char charCode, string text)
        {
            // Special case handling:
            if (charCode == '&')
                return false;

            if (text is not null) {
                var pos = -1; // start with -1 to handle double &'s
                var c2 = char.ToUpper (charCode, CultureInfo.CurrentCulture);
                for (; ; )
                {
                    if (pos + 1 >= text.Length)
                        break;

                    pos = text.IndexOf ('&', pos + 1) + 1;

                    if (pos <= 0 || pos >= text.Length)
                        break;

                    var c1 = char.ToUpper (text[pos], CultureInfo.CurrentCulture);

                    if (c1 == c2 || char.ToLower (c1, CultureInfo.CurrentCulture) == char.ToLower (c2, CultureInfo.CurrentCulture))
                        return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Gets or sets the unscaled left boundary of the control.
        /// </summary>
        public int Left {
            get => _x;
            set => SetBounds (value, _y, _width, _height, BoundsSpecified.X);
        }

        /// <summary>
        /// Gets or sets the unscaled location of the control.
        /// </summary>
        public Point Location {
            get => new Point (_x, _y);
            set => SetBounds (value.X, value.Y, _width, _height, BoundsSpecified.Location);
        }

        /// <summary>
        /// Converts an unscaled value to a scaled value.
        /// </summary>
        public int LogicalToDeviceUnits (int value)
        {
            return DpiHelper.LogicalToDeviceUnits (value, DeviceDpi);
        }

        /// <summary>
        /// Converts an unscaled Padding to a scaled Padding.
        /// </summary>
        public Padding LogicalToDeviceUnits (Padding value)
        {
            return DpiHelper.LogicalToDeviceUnits (value, DeviceDpi);
        }

        /// <summary>
        /// Converts an unscaled Size to a scaled Size.
        /// </summary>
        public Size LogicalToDeviceUnits (Size value)
        {
            return DpiHelper.LogicalToDeviceUnits (value, DeviceDpi);
        }

        /// <summary>
        /// Internal control (like a scrollbar) that should not show up in Controls for a user.
        /// </summary>
        internal bool ImplicitControl {
            get => GetState (States.IsImplicitControl);
            set => SetState (States.IsImplicitControl, value);
        }

        /// <summary>
        /// Gets or sets a user specified name for the control.
        /// The name can be used as a key into the ControlCollection.
        /// </summary>
        [Browsable (false)]
        public string Name {
            get {
                var name = (string?)Properties.GetObject (s_namePropertyProperty);

                if (string.IsNullOrEmpty (name))
                    name = Site?.Name;

                return name ?? string.Empty;
            }
            set {
                var s = string.IsNullOrEmpty (value) ? null : value;
                Properties.SetObject (s_namePropertyProperty, s);
            }
        }

        /// <summary>
        /// Whether the control needs to be repainted.
        /// </summary>
        internal bool NeedsPaint => NeedsFullRender || HasPaintableDirtyChild ();

        /// <summary>
        /// The full control canvas.
        /// </summary>
        internal virtual Rectangle NonClientRectangle {
            get {
                var bounds = GetScaledBounds (Bounds, ScaleFactor, BoundsSpecified.All);
                return new Rectangle (0, 0, bounds.Width, bounds.Height);
            }
        }

        /// <summary>
        ///  Called when a child is about to resume its layout.  The default implementation
        ///  calls OnChildLayoutResuming on the parent.
        /// </summary>
        internal virtual void OnChildLayoutResuming (Control child, bool performLayout)
        {
            Parent?.OnChildLayoutResuming (child, performLayout);
        }

        /// <summary>
        /// Raises the Click event.
        /// </summary>
        protected virtual void OnClick (MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && ContextMenu != null) {
                ContextMenu.Show (this, PointToScreen (e.Location));
                return;
            }

            (Events[s_clickEvent] as EventHandler<MouseEventArgs>)?.Invoke (this, e);
        }

        /// <summary>
        ///  Raises the <see cref='ContextMenuChanged'/> event.
        /// </summary>
        protected virtual void OnContextMenuChanged (EventArgs e) => (Events[s_contextMenuChangedEvent] as EventHandler)?.Invoke (this, e);

        /// <summary>
        ///  Raises the <see cref='ControlAdded'/> event.
        /// </summary>
        protected virtual void OnControlAdded (EventArgs<Control> e)
        {
            (Events[s_controlAddedEvent] as EventHandler<EventArgs<Control>>)?.Invoke(this, e);
            NotifyAccessibilityClients(AccessibleEvents.Reorder);
        }

        /// <summary>
        ///  Raises the <see cref='ControlRemoved'/> event.
        /// </summary>
        /// <param name="e">The removed child.</param>
        /// <remarks>Call base to notify subscribers. For a decoration, all subscribers and the
        /// accessibility reorder route run before observer failures propagate.</remarks>
        protected virtual void OnControlRemoved (EventArgs<Control> e)
        {
            if (e is AdornerRemovedEventArgs)
            {
                NotifyAdornerRemoved(e);
                return;
            }
            (Events[s_controlRemovedEvent] as EventHandler<EventArgs<Control>>)?.Invoke(this, e);
            NotifyAccessibilityClients(AccessibleEvents.Reorder);
        }

        /// <summary>
        ///  Called when the control is first created.
        /// </summary>
        [EditorBrowsable (EditorBrowsableState.Advanced)]
        protected virtual void OnCreateControl ()
        {
        }

        /// <summary>
        /// Raises the CursorChanged event.
        /// </summary>
        protected virtual void OnCursorChanged (EventArgs e) => (Events[s_cursorChangedEvent] as EventHandler)?.Invoke (this, e);

        /// <summary>
        /// Called when the control is deselected.
        /// </summary>
        protected virtual void OnDeselected(EventArgs e)
        {
            OnLostFocus(e);
        }

        /// <summary>
        /// Raises the DoubleClick event.
        /// </summary>
        protected virtual void OnDoubleClick (MouseEventArgs e) => (Events[s_doubleClickEvent] as EventHandler<MouseEventArgs>)?.Invoke (this, e);

        /// <summary>
        /// Raises the EnabledChanged event.
        /// </summary>
        protected virtual void OnEnabledChanged (EventArgs e)
        {
            NotifyNativePresentationChanged();
            if (!Enabled) {
                pressedPointerIds?.Clear ();
                pointerPressed = false;
                keyboardPressed = false;
                NotifyInteractionEffectsDisabled ();
            }
            UpdateVisualState ();
            Invalidate ();

            (Events[s_enabledChangedEvent] as EventHandler)?.Invoke (this, e);
            NotifyAccessibilityClients(AccessibleEvents.StateChange);

            // PERFNOTE: This is more efficient than using Foreach.  Foreach
            // forces the creation of an array subset enum each time we enumerate
            if (Properties.GetObject (s_controlsCollectionProperty) is ControlCollection collection)
                for (var i = 0; i < collection.Count; i++)
                    collection[i].OnParentEnabledChanged (e);
        }

        /// <summary>
        /// Raises the <see cref="FontChanged"/> event.
        /// </summary>
        /// <param name="e">The event data.</param>
        protected virtual void OnFontChanged(EventArgs e)
        {
            LayoutTransaction.DoLayoutIf(AutoSize, Parent, this, PropertyNames.Font);
            Invalidate();

            (Events[s_fontChangedEvent] as EventHandler)?.Invoke(this, e);
        }

        /// <summary>
        /// Raises the GotFocus event after the canonical owner and text-input handoff commit.
        /// </summary>
        /// <remarks>Overrides should call base. A reentrant selection can supersede this notification.</remarks>
        protected virtual void OnGotFocus (EventArgs e)
        {
            long version = focusStateVersion;
            bool selected = Selected;
            SetVisualFocus(true);
            UpdateVisualState();
            if (!IsFocusStateCurrent(version, selected)) return;
            (Events[s_gotFocusEvent] as EventHandler)?.Invoke(this, e);
            if (!IsFocusStateCurrent(version, selected) || IsDisposed || Disposing ||
                FindWindow()?.InputBindingsClosed == true) return;
            NotifyAccessibilityClients(AccessibleEvents.Focus);
            if (IsFocusStateCurrent(version, selected))
                NotifyAccessibilityClients(AccessibleEvents.StateChange);
        }

        /// <summary>
        /// Raises the Invalidated event.
        /// </summary>
        protected virtual void OnInvalidated (EventArgs<Rectangle> e) => (Events[s_invalidatedEvent] as EventHandler<EventArgs<Rectangle>>)?.Invoke (this, e);

        /// <summary>
        /// Raises LostFocus after this control has lost canonical keyboard ownership.
        /// </summary>
        /// <remarks>Overrides should call base for interaction cleanup and public notification.</remarks>
        protected virtual void OnLostFocus(EventArgs e)
        {
            long version = focusStateVersion;
            List<Exception>? failures = null;
            void Cleanup(Action action)
            {
                try { action(); }
                catch (Exception failure) { (failures ??= []).Add(failure); }
            }
            keyboardPressed = false;
            // Cleanup and observers are independent obligations. A throwing interaction effect
            // must not prevent LostFocus, nor leave capture attached to the previous owner.
            if (Properties.GetInteger(s_focusLossPointerPreservationProperty) == 0) {
                if (Capture) Cleanup(() => CancelPointerInteraction());
                else {
                    Cleanup(() => ClearPointerVisualPressed());
                    Cleanup(() => NotifyInteractionPointerCanceled());
                }
            }
            if (!IsDisposed && !Disposing && FindWindow()?.InputBindingsClosed != true) {
                if (IsFocusStateCurrent(version, selected: false)) Cleanup(() => SetVisualFocus(false));
                Cleanup(UpdateVisualState);
                Cleanup(() => Invalidate());
            }
            if (IsFocusStateCurrent(version, selected: false))
                Cleanup(() => (Events[s_lostFocusEvent] as EventHandler)?.Invoke(this, e));
            if (IsFocusStateCurrent(version, selected: false) && !IsDisposed && !Disposing &&
                FindWindow()?.InputBindingsClosed != true)
                Cleanup(() => NotifyAccessibilityClients(AccessibleEvents.StateChange));
            if (failures?.Count == 1)
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failures[0]).Throw();
            if (failures?.Count > 1)
                throw new AggregateException("Focus loss cleanup and observers failed.", failures);
        }

        /// <summary>
        /// Raises the KeyDown event.
        /// </summary>
        /// <remarks>
        /// Framework routing invokes this standard input handler before observing the key for
        /// optional pressed visuals or interaction effects. Overrides should call the base
        /// implementation when the public event must be raised.
        /// </remarks>
        protected virtual void OnKeyDown (KeyEventArgs e)
            => (Events[s_keyDownEvent] as EventHandler<KeyEventArgs>)?.Invoke (this, e);

        /// <summary>
        /// Raises the KeyPress event.
        /// </summary>
        protected virtual void OnKeyPress (KeyPressEventArgs e) => (Events[s_keyPressEvent] as EventHandler<KeyPressEventArgs>)?.Invoke (this, e);

        // Controls that edit text can opt into receiving Tab as input. The root adapter
        // otherwise treats Tab as focus navigation before the selected control sees it.
        internal virtual bool WantsTabKey => false;

        /// <summary>
        /// Raises the KeyUp event.
        /// </summary>
        /// <remarks>
        /// Framework routing invokes this standard input handler before releasing optional
        /// keyboard-driven visuals or interaction effects. Overrides should call the base
        /// implementation when the public event must be raised.
        /// </remarks>
        protected virtual void OnKeyUp (KeyEventArgs e)
            => (Events[s_keyUpEvent] as EventHandler<KeyEventArgs>)?.Invoke (this, e);

        /// <summary>
        /// Raises the LocationChanged event.
        /// </summary>
        protected virtual void OnLocationChanged (EventArgs e)
        {
            (Events[s_locationChangedEvent] as EventHandler)?.Invoke(this, e);
            NotifyAccessibilityClients(AccessibleEvents.LocationChange);
        }

        /// <summary>
        /// Raises the MarginChanged event.
        /// </summary>
        protected virtual void OnMarginChanged (EventArgs e) => (Events[s_marginChangedEvent] as EventHandler)?.Invoke (this, e);

        /// <summary>
        /// Raises the MouseDown event.
        /// </summary>
        /// <remarks>
        /// Focus and capture are established before this handler runs. Framework routing waits for
        /// this handler to finish caret placement, selection, or other control-specific input, then
        /// applies any opted-in pressed visual and notifies attached interaction effects. Overrides
        /// should call the base implementation when the public event must be raised.
        /// </remarks>
        protected virtual void OnMouseDown (MouseEventArgs e)
            => (Events[s_mouseDownEvent] as EventHandler<MouseEventArgs>)?.Invoke (this, e);

        /// <summary>
        /// Raises the MouseEnter event.
        /// </summary>
        protected virtual void OnMouseEnter (MouseEventArgs e)
        {
            FindForm ()?.SetCursor (Cursor);

            if (behaviors.HasFlag (ControlBehaviors.Hoverable)) {
                IsHovering = true;
                UpdateVisualState ();
                Invalidate ();
            }

            (Events[s_mouseEnterEvent] as EventHandler<MouseEventArgs>)?.Invoke (this, e);
        }

        /// <summary>
        /// Raises the MouseLeave event.
        /// </summary>
        protected virtual void OnMouseLeave (EventArgs e)
        {
            if (behaviors.HasFlag (ControlBehaviors.Hoverable)) {
                IsHovering = false;
                UpdateVisualState ();
                Invalidate ();
            }

            (Events[s_mouseLeaveEvent] as EventHandler)?.Invoke (this, e);
        }

        /// <summary>
        /// Raises the MouseMove event.
        /// </summary>
        protected virtual void OnMouseMove (MouseEventArgs e) => (Events[s_mouseMoveEvent] as EventHandler<MouseEventArgs>)?.Invoke (this, e);

        /// <summary>
        /// Raises the MouseUp event.
        /// </summary>
        /// <remarks>
        /// Framework routing invokes this standard input handler before releasing optional
        /// pressed visuals and interaction effects. Overrides should call the base implementation
        /// when the public event must be raised.
        /// </remarks>
        protected virtual void OnMouseUp (MouseEventArgs e)
            => (Events[s_mouseUpEvent] as EventHandler<MouseEventArgs>)?.Invoke (this, e);

        /// <summary>
        /// Raises the MouseWheel event.
        /// </summary>
        /// <remarks>
        /// Handlers can set <see cref="MouseEventArgs.Handled"/> to prevent wheel routing from
        /// continuing through ancestor controls.
        /// </remarks>
        protected virtual void OnMouseWheel (MouseEventArgs e) => (Events[s_mouseWheelEvent] as EventHandler<MouseEventArgs>)?.Invoke (this, e);

        /// <summary>
        /// Raises the PaddingChanged event.
        /// </summary>
        protected virtual void OnPaddingChanged (EventArgs e) => (Events[s_paddingChangedEvent] as EventHandler)?.Invoke (this, e);

        /// <summary>
        /// Paints the control.
        /// </summary>
        /// <param name="e">A PaintEventArgs that contains the event data.</param>
        protected virtual void OnPaint (PaintEventArgs e)
        {
            PaintChildren (e);
        }

        // Keep the existing visible-child snapshot: paint callbacks may mutate the tree.
        // Counting in this predicate does not add another enumeration or visibility read.
        internal static bool IsVisibleForPainting (Control control)
        {
            PerformanceRecorder.Count (PerformanceCounterKind.ControlsVisited, control: control);
            bool visible = control.Visible;
            if (!visible)
                PerformanceRecorder.Count (PerformanceCounterKind.InvisibleControlsSkipped, control: control);
            return visible;
        }

        /// <summary>
        /// Paints the control's background.
        /// </summary>
        protected virtual void OnPaintBackground (PaintEventArgs e)
        {
            // The ControlAdapter itself should not have a background/border
            if (this is ControlAdapter)
                return;

            // Transparent controls should not draw a background or border
            if (behaviors.HasFlag (ControlBehaviors.Transparent)) {
                e.Canvas.Clear ();
                return;
            }

            e.Canvas.DrawBackground (ScaledBounds, CurrentStyle, EffectiveBackgroundBrush);
            // Style border widths are logical; the general drawing helper accepts the
            // current canvas units, so scale only this geometry, not the device-space painter.
            e.Canvas.Save ();
            try {
                e.Canvas.Scale ((float)Scaling);
                e.Canvas.DrawBorder (new Rectangle (Point.Empty, Size), CurrentStyle, EffectiveBorderBrush);
            }
            finally { e.Canvas.Restore (); }
        }

        /// <summary>
        /// Raises <see cref="ParentChanged"/> after the parent assignment commits.
        /// </summary>
        /// <param name="e">The event data.</param>
        /// <remarks>
        /// Called on the UI thread. Overrides must call base to notify subscribers and
        /// accessibility clients. Reparenting publishes the detach and attach separately.
        /// </remarks>
        protected virtual void OnParentChanged (EventArgs e)
        {
            (Events[s_parentEvent] as EventHandler)?.Invoke(this, e);
            NotifyAccessibilityClients(AccessibleEvents.ParentChange);
        }

        /// <summary>
        /// Called when the Parent's Enabled property is changed.
        /// </summary>
        [EditorBrowsable (EditorBrowsableState.Advanced)]
        protected virtual void OnParentEnabledChanged (EventArgs e)
        {
            if (GetState (States.Enabled) && !GetState (States.CommandDisabled))
                OnEnabledChanged (e);
        }

        /// <summary>
        /// Called when the Parent's Visible property is changed.
        /// </summary>
        protected virtual void OnParentVisibleChanged (EventArgs e)
        {
            // Use local visibility: effective Visible is already false when the parent hides.
            // Testing it here used to suppress hide notifications throughout the visible subtree.
            if (GetState(States.Visible))
                OnVisibleChanged (e);
        }

        /// <summary>
        /// Called when the parent's binding context changes.
        /// </summary>
        /// <param name="e">The event data.</param>
        /// <remarks>
        /// Controls that do not own an explicit binding manager inherit the parent context and
        /// raise <see cref="BindingContextChanged"/> from this method.
        /// </remarks>
        protected virtual void OnParentBindingContextChanged(EventArgs e)
        {
            if (!Properties.ContainsKey(s_bindingManagerProperty))
            {
                OnBindingContextChanged(e);
            }
        }

        /// <summary>
        ///  Retrieves our internal property storage object. If you have a property
        ///  whose value is not always set, you should store it in here to save
        ///  space.
        /// </summary>
        internal PropertyStore Properties { get; } = new PropertyStore ();

        /// <summary>
        ///  Raises the <see cref='Resize'/> event.
        /// </summary>
        [EditorBrowsable (EditorBrowsableState.Advanced)]
        protected virtual void OnResize (EventArgs e)
        {
            // TODO?
            //if ((_controlStyle & ControlStyles.ResizeRedraw) == ControlStyles.ResizeRedraw
            //    || GetState (States.ExceptionWhilePainting)) {
            //    Invalidate ();
            //}

            // A presentation size transform already scales this control's complete logical back
            // buffer. Dock/Anchor changes produced for descendants by this layout pass must remain
            // logical-only; animating those local rectangles too would apply the same resize twice.
            // Keep the scope around framework layout only so user Resize handlers may still start
            // independent child transitions.
            var suppressDescendantTransitions = HasDistinctPresentationSize;
            if (suppressDescendantTransitions)
                BeginAnimatedLayoutSizeCommit ();

            try {
                LayoutTransaction.DoLayout (this, this, PropertyNames.Bounds);
            } finally {
                if (suppressDescendantTransitions)
                    EndAnimatedLayoutSizeCommit ();
            }

            (Events[s_resizeEvent] as EventHandler)?.Invoke (this, e);
        }

        /// <summary>
        /// Raises the SizeChanged event.
        /// </summary>
        protected virtual void OnSizeChanged (EventArgs e)
        {
            ExistingAdorners?.Arrange();
            OnResize (EventArgs.Empty);

            (Events[s_sizeChangedEvent] as EventHandler)?.Invoke (this, e);
            NotifyAccessibilityClients(AccessibleEvents.LocationChange);
        }

        /// <summary>
        /// Raises the TabIndexChanged event.
        /// </summary>
        protected virtual void OnTabIndexChanged (EventArgs e) => (Events[s_tabIndexChangedEvent] as EventHandler)?.Invoke (this, e);

        /// <summary>
        /// Raises the TabStopChanged event.
        /// </summary>
        protected virtual void OnTabStopChanged (EventArgs e) => (Events[s_tabStopChangedEvent] as EventHandler)?.Invoke (this, e);

        /// <summary>
        /// Raises the TextChanged event.
        /// </summary>
        protected virtual void OnTextChanged (EventArgs e)
        {
            (Events[s_textChangedEvent] as EventHandler)?.Invoke(this, e);
            NotifyAccessibilityClients(AccessibleEvents.NameChange);
            NotifyAccessibilityClients(AccessibleEvents.ValueChange);
        }

        /// <summary>
        /// Called when the theme changes.
        /// </summary>
        /// <remarks>
        /// The base implementation refreshes visual state and repaints. A changed global line-height
        /// or letter-spacing default also retires content metrics and remeasures auto-sized controls;
        /// color-only changes do not request layout. The current input/selection state is preserved.
        /// Derived controls should call base and refresh their additional caches when needed.
        /// The framework invokes this method on the UI thread.
        /// </remarks>
        protected internal virtual void OnThemeChanged (EventArgs e)
        {
            RefreshTypographyAfterThemeChange();
            RefreshVisualStateAfterThemeChange ();
            // CurrentStyle is resolved lazily from the control's existing interaction state.
            // Repaint without changing hover, pressed, focus, enabled, or selection state.
            InvalidateThemeVisual ();
        }

        internal void NotifyThemeChangedForSubtree (EventArgs e)
        {
            OnThemeChanged (e);

            // Snapshot the collection because an override may update its visual children while
            // responding to the theme change. Both explicit and framework-owned implicit controls
            // must participate so nested content and window chrome refresh together.
            if (Properties.GetObject (s_controlsCollectionProperty) is ControlCollection children)
            {
                foreach (Control child in children.GetAllControls ().ToArray ())
                    child.NotifyThemeChangedForSubtree (e);
            }
        }

        internal void InvalidateThemeVisualForSubtree ()
        {
            InvalidateThemeVisual ();

            if (Properties.GetObject (s_controlsCollectionProperty) is ControlCollection children)
            {
                foreach (Control child in children.GetAllControls ().ToArray ())
                    child.InvalidateThemeVisualForSubtree ();
            }
        }

        private void InvalidateThemeVisual ()
        {
            if (Created)
                Invalidate ();
            else
                MarkRenderContentDirty ();
        }

        /// <summary>
        /// Raises the VisibleChanged event.
        /// </summary>
        protected virtual void OnVisibleChanged (EventArgs e)
        {
            if (IsAdorner && !Visible && Capture) CancelCapturedPointerInteractionsInSubtree();
            NotifyNativePresentationChanged();
            CreateControl ();
            // Hidden pages do not participate in NeedsPaint. Retaining their pixel caches
            // scales with the number of visited pages and the square of the display DPI.
            // Descendants receive OnParentVisibleChanged below; only renderer-owned
            // buffers are released. GetBackBuffer marks a recreated buffer dirty.
            if (!Visible)
                FreeBackBuffer ();
            // Erase the old pixels in the parent's composition.
            Parent?.Invalidate ();

            (Events[s_visibleChangedEvent] as EventHandler)?.Invoke (this, e);
            NotifyAccessibilityClients(Visible ? AccessibleEvents.Show : AccessibleEvents.Hide);
            NotifyAccessibilityClients(AccessibleEvents.StateChange);

            foreach (var c in Controls.GetAllControls ())
                c.OnParentVisibleChanged (e);

            if (Visible)
                PerformLayout (this, nameof (Visible));
        }

        /// <summary>
        /// The scaled control canvas minus borders, presentation padding and reserved decoration insets.
        /// </summary>
        public virtual Rectangle PaddedClientRectangle {
            get {
                var client_rect = ClientRectangle;
                var padding = LogicalToDeviceUnits (ContentPadding);

                var x = client_rect.Left + padding.Left;
                var y = client_rect.Top + padding.Top;
                var w = client_rect.Width - padding.Horizontal;
                var h = client_rect.Height - padding.Vertical;
                return new Rectangle (x, y, Math.Max (0, w), Math.Max (0, h));
            }
        }

        /// <summary>
        /// Gets or sets the control that contains this control.
        /// </summary>
        /// <remarks>
        /// Set on the UI thread. A null value removes this control from its current owner.
        /// Assigning the current parent does nothing. Reparenting first detaches, then attaches;
        /// each committed assignment raises <see cref="ParentChanged"/> through the owning
        /// collection, with <see cref="Parent"/> and collection membership already updated.
        /// A newer assignment made by a callback is preserved. Parent changes also update
        /// inherited resources, input ownership and layout through the normal collection path.
        /// Observer exceptions propagate without rolling back the committed parent.
        /// Set an attached decoration's parent to null to remove its registration before reparenting.
        /// </remarks>
        public Control? Parent {
            get => parent;
            set {
                if (value == parent)
                    return;

                if (value == this)
                    throw new ArgumentException ("Control cannot be its own Parent.");


                if (value == null) {
                    int version = parentAssignmentVersion;
                    parent?.Controls.Remove (this);
                    // Focus/IME retirement can reparent from a callback. Do not detach that
                    // newer root by overwriting Parent after the canonical assignment returned.
                    if (version == parentAssignmentVersion) AssignParent(null);
                    return;
                }

                // The collection publishes the canonical detach/attach assignments. Publishing
                // here again would duplicate the event, including after a callback redirected us.
                value.Controls.Add (this);
            }
        }

        /// <summary>
        /// Converts a point from control coordinates to monitor coordinates.
        /// </summary>
        public Point PointToScreen (Point point)
        {
            // If this is the top, add the point to our location
            if (this is ControlAdapter) {
                var window = FindWindow ();

                if (window is null)
                    return point;

                // Control input/painting coordinates are device pixels. WindowKit owns the
                // logical-client -> physical-screen boundary, including native nonclient chrome.
                // Use the same display origin as painting/hit testing: mobile safe-area
                // padding is part of that origin, not another native screen translation.
                var screen = window.window.PointToScreen (new WindowKit.Point (
                    (point.X + LogicalToDeviceUnits(window.DisplayRectangle.Left)) / window.Scaling,
                    (point.Y + LogicalToDeviceUnits(window.DisplayRectangle.Top)) / window.Scaling));
                return new Point (screen.X, screen.Y);
            }

            // If this isn't the top, we need to add our location to the point
            // and ask our parent to translate that
            point = ClientPointToParentPresentation (point);

            // If we aren't parented to a Form, this method is pretty meaningless
            return Parent?.PointToScreen (point) ?? point;
        }

        /// <summary>
        /// Finds the correct control and calls its OnClick method.
        /// </summary>
        internal void RaiseClick (MouseEventArgs e)
        {
            // If something has the mouse captured, they get all the events
            var captured = Controls.GetAllControls ().LastOrDefault (c => c.Capture);

            if (captured != null) {
                captured.RaiseClick (TranslateMouseEvents (e, captured));
                return;
            }

            var child = Controls.GetAllControls ().LastOrDefault (c => c.Visible && c.GetControlBehavior (ControlBehaviors.ReceivesMouseEvents) && c.PresentationContains (e.Location));

            if (child != null)
                child.RaiseClick (TranslateMouseEvents (e, child));
            else if (Enabled)
                OnClick (e);
        }

        /// <summary>
        /// Finds the correct control and calls its OnDoubleClick method.
        /// </summary>
        internal void RaiseDoubleClick (MouseEventArgs e)
        {
            // If something has the mouse captured, they get all the events
            var captured = Controls.GetAllControls ().LastOrDefault (c => c.Capture);

            if (captured != null) {
                captured.RaiseDoubleClick (TranslateMouseEvents (e, captured));
                return;
            }

            var child = Controls.GetAllControls ().LastOrDefault (c => c.Visible && c.GetControlBehavior (ControlBehaviors.ReceivesMouseEvents) && c.PresentationContains (e.Location));

            if (child != null)
                child.RaiseDoubleClick (TranslateMouseEvents (e, child));
            else if (Enabled)
                OnDoubleClick (e);
        }

        /// <summary>
        /// Finds the correct control and calls its OnKeyDown method.
        /// </summary>
        internal void RaiseKeyDown (KeyEventArgs e)
        {
            if (this is ControlAdapter adapter) {
                adapter.SelectedControl?.RaiseKeyDown (e);
                return;
            }

            if (Enabled && !IsDisposed && !Disposing) {
                Control? inputParent = Parent;
                WindowBase? inputWindow = FindWindow();
                bool hadFocus = Selected;
                int previousNotifiedDepth = interactionKeyDownNotifiedDepth;
                interactionKeyDownRouteDepth++;
                try {
                    OnKeyDown (e);
                    // Keyboard handling owns the standard input contract. Optional visuals and
                    // effects observe the completed handler and cannot suppress text/navigation.
                    // A callback may close/detach the target or move focus. Its old activation
                    // must not re-arm pressed visuals after normal lifetime/focus cleanup.
                    if (IsInputRouteCurrent(inputParent, inputWindow) && (!hadFocus || Selected))
                        NotifyInteractionKeyDown (e);
                }
                finally {
                    interactionKeyDownNotifiedDepth = previousNotifiedDepth;
                    interactionKeyDownRouteDepth--;
                }
            }
        }

        /// <summary>
        /// Finds the correct control and calls its OnKeyPress method.
        /// </summary>
        internal void RaiseKeyPress (KeyPressEventArgs e)
        {
            if (this is ControlAdapter adapter) {
                // Tab
                if (e.KeyChar == 9 && adapter.SelectedControl?.WantsTabKey != true) {
                    if (adapter.FindForm () is Form f)
                        f.ShowFocusCues = true;

                    SelectNextControl (adapter.SelectedControl, !e.Shift, true, true, true);
                    e.Handled = true;
                    return;
                }

                adapter.SelectedControl?.RaiseKeyPress (e);
                return;
            }

            if (Enabled)
                OnKeyPress (e);
        }

        /// <summary>
        /// Finds the correct control and calls its OnMouseDown method.
        /// </summary>
        internal bool RaiseMouseDown (MouseEventArgs e)
        {
            var child = Controls.GetAllControls ().LastOrDefault (c => c.Visible && c.GetControlBehavior (ControlBehaviors.ReceivesMouseEvents) && c.PresentationContains (e.Location));

            if (child != null)
                return child.RaiseMouseDown (TranslateMouseEvents (e, child));
            else {
                // If we're clicking on a Control that isn't the active menu, 
                // we need to close the active menu (if any)
                if ((this as MenuBase)?.GetTopLevelMenu () != Application.ActiveMenu || Application.ActiveMenu is null)
                    Application.ClosePopups (true, false);

                // If we're clicking on a Control that isn't a child of the active PopupWindow, 
                // we need to close the active popup (if any)
                if (FindWindow () != Application.ActivePopupWindow)
                    Application.ClosePopups (false, true);

                if (Enabled) {
                    Control? inputParent = Parent;
                    WindowBase? inputWindow = FindWindow();
                    Select ();
                    if (!IsInputRouteCurrent(inputParent, inputWindow) || (CanSelect && !Selected))
                        return false;
                    Capture = true;
                    OnMouseDown (e);
                    // Focus and mouse handlers may close the window or detach/dispose/reparent
                    // this control. Do not resume an obsolete gesture or repaint its old backend.
                    if (!IsInputRouteCurrent(inputParent, inputWindow))
                        return false;
                    // Focus, capture, caret placement, selection, and control-specific input have
                    // completed. Pressed visuals and attached effects are optional consequences.
                    if (e.Button == MouseButtons.Left)
                        SetPointerVisualPressed(true, e.PointerId);
                    NotifyInteractionPointerDown (e);
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Finds the correct control and calls its OnKeyUp method.
        /// </summary>
        internal void RaiseKeyUp (KeyEventArgs e)
        {
            if (this is ControlAdapter adapter) {
                adapter.SelectedControl?.RaiseKeyUp (e);
                return;
            }

            if (IsDisposed || Disposing)
                return;
            Control? inputParent = Parent;
            WindowBase? inputWindow = FindWindow();
            int previousNotifiedDepth = interactionKeyUpNotifiedDepth;
            interactionKeyUpRouteDepth++;
            try {
                OnKeyUp (e);
                if (IsInputRouteCurrent(inputParent, inputWindow))
                    NotifyInteractionKeyUp (e);
            }
            finally {
                interactionKeyUpNotifiedDepth = previousNotifiedDepth;
                interactionKeyUpRouteDepth--;
            }
        }

        /// <summary>
        /// Finds the correct control and calls its OnMouseEnter method.
        /// </summary>
        internal void RaiseMouseEnter (MouseEventArgs e)
        {
            var child = Controls.GetAllControls ().LastOrDefault (c => c.Visible && c.GetControlBehavior (ControlBehaviors.ReceivesMouseEvents) && c.PresentationContains (e.Location));

            if (child != null)
                child.RaiseMouseEnter (TranslateMouseEvents (e, child));
            else if (Enabled)
                OnMouseEnter (e);
        }

        /// <summary>
        /// Finds the correct control and calls its OnMouseLeave method.
        /// </summary>
        internal void RaiseMouseLeave (EventArgs e)
        {
            if (current_mouse_in != null)
                current_mouse_in.RaiseMouseLeave (e);

            current_mouse_in = null;

            if (Enabled)
                OnMouseLeave (e);
        }

        /// <summary>
        /// Finds the correct control and calls its OnMouseMove method.
        /// </summary>
        internal void RaiseMouseMove (MouseEventArgs e)
        {
            // If something has the mouse captured, they get all the events
            var captured = Controls.GetAllControls ().LastOrDefault (c => c.Capture);

            if (captured != null) {
                captured.RaiseMouseMove (TranslateMouseEvents (e, captured));
                return;
            }

            var child = Controls.GetAllControls ().LastOrDefault (c => c.Visible && c.GetControlBehavior (ControlBehaviors.ReceivesMouseEvents) && c.PresentationContains (e.Location));

            if (current_mouse_in != null && current_mouse_in != child) {
                current_mouse_in.RaiseMouseLeave (e);
                current_mouse_in = null;

                // If we are leaving a child and not entering another child,
                // we need to raise MouseEnter on this control
                if (child == null)
                    OnMouseEnter (e);
            }

            if (current_mouse_in == null && child != null)
                child.RaiseMouseEnter (TranslateMouseEvents (e, child));

            // MouseEnter may have synchronously retired a decoration.
            if (child != null && child.Parent != this) return;
            current_mouse_in = child;

            if (child != null)
                child.RaiseMouseMove (TranslateMouseEvents (e, child));
            else if (Enabled)
                OnMouseMove (e);
        }

        /// <summary>
        /// Finds the correct control and calls its OnMouseUp method.
        /// </summary>
        internal void RaiseMouseUp (MouseEventArgs e)
        {
            // If something has the mouse captured, they get all the events
            var captured = Controls.GetAllControls ().LastOrDefault (c => c.Capture);

            if (captured != null) {
                captured.RaiseMouseUp (TranslateMouseEvents (e, captured));
                return;
            }

            var child = Controls.GetAllControls ().LastOrDefault (c => c.Visible && c.GetControlBehavior (ControlBehaviors.ReceivesMouseEvents) && c.PresentationContains (e.Location));

            if (child != null)
                child.RaiseMouseUp (TranslateMouseEvents (e, child));
            else {
                if (Enabled && !IsDisposed && !Disposing) {
                    Control? inputParent = Parent;
                    WindowBase? inputWindow = FindWindow();
                    Capture = false;
                    OnMouseUp (e);
                    if (!IsInputRouteCurrent(inputParent, inputWindow)) {
                        // The callback may have destroyed or moved this route. Drop the
                        // released pointer flag without repainting an obsolete backend/tree.
                        if (e.Button == MouseButtons.Left) {
                            pressedPointerIds?.Remove(e.PointerId);
                            pointerPressed = pressedPointerIds is { Count: > 0 };
                        }
                        return;
                    }
                    if (e.Button == MouseButtons.Left)
                        SetPointerVisualPressed(false, e.PointerId);
                    NotifyInteractionPointerUp (e);
                }
            }
        }

        // Platform touch hosts can lose a pointer without receiving a normal mouse-up transition
        // (for example when Android starts scrolling, detaches a surface, or cancels a gesture).
        // Keep this internal so the existing public mouse API remains unchanged while built-in
        // controls still get one deterministic place to clear pressed/drag state.
        internal virtual void CancelPointerInteraction (int? pointerId = null)
        {
            Capture = false;
            ClearPointerVisualPressed(pointerId);
            NotifyInteractionPointerCanceled (pointerId);
            OnMouseLeave (EventArgs.Empty);
            Invalidate ();
        }

        internal void CancelCapturedPointerInteractionsInSubtree()
        {
            // Capture is stored on the leaf and propagated to its ancestors. Clear every actual
            // owner before detaching the subtree; assigning Parent first would strand the old
            // ancestor chain in a captured state until unrelated input happens to reset it.
            // GetAllControls includes implicit children but only one level. Walk to the actual
            // capture leaf before clearing propagated ancestor flags, otherwise a nested leaf
            // remains captured after its parent was canceled.
            foreach (var child in Controls.GetAllControls(true).ToArray()) {
                if (!child.IsDisposed && child.Capture)
                    child.CancelCapturedPointerInteractionsInSubtree();
            }

            if (!IsDisposed && is_captured)
                CancelPointerInteraction();
        }

        private bool IsInputRouteCurrent(Control? parent, WindowBase? window, bool requireAvailable = true)
            // Existing internal callers can route events within an unhosted control subtree,
            // whose effective Visible is false without a window. Preserve that case; a moved
            // or formerly hosted control still fails the parent/window identity checks below.
            => !IsDisposed && !Disposing &&
               (!requireAvailable || (Enabled && (Visible || window is null))) &&
               ReferenceEquals(Parent, parent) && ReferenceEquals(FindWindow(), window) &&
               window?.InputBindingsClosed != true;

        /// <summary>
        /// Finds the correct control and calls its OnMouseWheel method.
        /// </summary>
        internal void RaiseMouseWheel (MouseEventArgs e)
        {
            var child = Controls.GetAllControls ().LastOrDefault (c => c.Visible && c.GetControlBehavior (ControlBehaviors.ReceivesMouseEvents) && c.PresentationContains (e.Location));

            if (child != null) {
                var childEvent = TranslateMouseEvents (e, child);
                child.RaiseMouseWheel (childEvent);
                if (childEvent.Handled) {
                    e.Handled = true;
                    return;
                }
            }

            // Wheel input differs from pointer presses: if the child did not consume it, the
            // nearest enabled ancestor gets a chance to scroll. Recursion through immediate
            // children preserves the child-to-parent order for nested scrolling containers.
            if (Enabled)
                OnMouseWheel (e);
        }

        /// <summary>
        /// Calls the paint hooks and clears the render work observed at the start of this pass.
        /// </summary>
        internal void RaisePaint (PaintEventArgs e, bool includeBackground = false)
        {
            var content = RenderContentRevision;
            var composition = RenderCompositionRevision;
            var pixels = CachedPixelRevision;

            if (includeBackground)
                RaisePaintBackground (e);
            RenderInteractionEffects (Animations.InteractionEffectLayer.AboveBackgroundBelowContent, e);
            OnPaint (e);
            RenderInteractionEffects (Animations.InteractionEffectLayer.AboveContent, e);
            // Some painters (notably TextBox) draw over base.OnPaint. Compose decorations
            // once, after their content, using the same retained child pipeline.
            if (ExistingAdorners is { Count: > 0 } layer)
                PaintChildren(e, decorations: layer);
            RenderFocusOverlay (e);

            // A callback can request a new repaint, move another control, or replace this
            // buffer during painting. Leave newly requested work pending for the next pass.
            if (content == RenderContentRevision)
                SetState (States.RenderContentDirty, false);
            if (composition == RenderCompositionRevision)
                SetState (States.RenderCompositionDirty, false);
            if (pixels == CachedPixelRevision)
                SetState (States.RenderBackBufferDirty, false);
        }

        // Focus adorners are intentionally composed after every interaction-effect layer.
        // Controls with a specialized focus geometry override this hook.
        internal virtual void RenderFocusOverlay (PaintEventArgs e)
        {
        }

        /// <summary>
        /// Calls the OnPaintBackground method.
        /// </summary>
        internal void RaisePaintBackground (PaintEventArgs e) => OnPaintBackground (e);

        /// <summary>
        /// Gets the unscaled right boundary of the control.
        /// </summary>
        public int Right => _x + _width;

        /// <summary>
        /// Scales the control by the specified factor.
        /// </summary>
        public void Scale (SizeF factor) => ScaleCore (factor.Width, factor.Height);

        /// <summary>
        /// Scales the control by the specified factor.
        /// </summary>
        protected virtual void ScaleCore (float dx, float dy)
        {
            SuspendLayout ();

            try {
                var sx = (int)Math.Round (Left * dx);
                var sy = (int)Math.Round (Top * dy);

                var sw = (int)(Math.Round ((Left + Width) * dx)) - sx;
                var sh = (int)(Math.Round ((Top + Height) * dy)) - sy;

                SetBounds (sx, sy, sw, sh, BoundsSpecified.All);

                foreach (var c in Controls.GetAllControls ())
                    c.ScaleCore (dx, dy);

            } finally {
                ResumeLayout ();
            }
        }

        /// <summary>
        /// Gets the scaled bounds of the control.
        /// </summary>
        public Rectangle ScaledBounds => GetScaledBounds (Bounds, ScaleFactor, BoundsSpecified.All);

        /// <summary>
        /// Gets the scaled height of the control.
        /// </summary>
        // Use the same rounded edges as the back buffer, including fractional-DPI positions.
        public int ScaledHeight => ScaledBounds.Height;

        /// <summary>
        /// Gets the scaled left of the control.
        /// </summary>
        public int ScaledLeft => (int)(Left * ScaleFactor.Width);

        /// <summary>
        /// Gets the scaled size of the control.
        /// </summary>
        public Size ScaledSize => ScaledBounds.Size;

        /// <summary>
        /// Gets the scaled top of the control.
        /// </summary>
        public int ScaledTop => (int)(Top * ScaleFactor.Height);

        /// <summary>
        /// Gets the scaled width of the control.
        /// </summary>
        public int ScaledWidth => ScaledBounds.Width;

        /// <summary>
        /// Gets the current scale factor of the control.
        /// </summary>
        public SizeF ScaleFactor => new SizeF ((float)(DeviceDpi / DpiHelper.LogicalDpi), (float)(DeviceDpi / DpiHelper.LogicalDpi));

        /// <summary>
        /// Gets the current scale factor of the form.
        /// </summary>
        public double Scaling => FindWindow ()?.Scaling ?? 1;

        /// <summary>
        /// Requests keyboard focus through this control tree's single focus owner.
        /// </summary>
        /// <remarks>
        /// Call on the owning UI thread. Before LostFocus and GotFocus, the old selection is
        /// cleared, the new owner is committed and text input is handed off. A newer reentrant
        /// request supersedes older notifications. Callback failures propagate after required
        /// cleanup without rolling back an already committed owner or a newer request.
        /// Hidden, disabled, disposed or retiring destinations are ignored. Direct selection
        /// does not require TabStop. Detaching a tree clears its selection; attaching it does
        /// not implicitly select it in another root.
        /// </remarks>
        public void Select ()
        {
            // An unhosted/ineligible control historically ignores Select; do not create a
            // focus scope (or impose a UI host lifetime) for that no-op.
            if (!IsDisposed && !Disposing && CanSelect) GetFocusScope().Request(this);
        }

        /// <summary>
        /// Gets a value indicating the control has focus.
        /// </summary>
        public bool Selected {
            get => GetState (States.IsSelected);
            private set => SetState (States.IsSelected, value);
        }

        /// <summary>
        /// Moves focus to the next control.
        /// </summary>
        /// <param name="start">The control to start from.</param>
        /// <param name="forward">True to move focus to the next control, false for the previous control.</param>
        /// <param name="tabStopOnly">True to only move focus to controls with TabStop set to true, false for all selectable controls.</param>
        /// <param name="nested">True to recurse into the control's children, false for only this control's children.</param>
        /// <param name="wrap">True to wrap around if the end is found, false to not select a control if the end is hit.</param>
        /// <returns>A value indicating if a control was selected.</returns>
        public bool SelectNextControl (Control? start, bool forward, bool tabStopOnly, bool nested, bool wrap)
        {
            Control? c;

            if (start == null || !Contains (start) || (!nested && (start.Parent != this)))
                start = null;

            c = start;

            do {
                c = GetNextControl (c, forward, true);

                if (c is null) {
                    if (wrap) {
                        wrap = false;
                        continue;
                    }

                    break;
                }

                if (((c.Parent == this) || nested) && (c.TabStop || !tabStopOnly) && c.GetFocusScope().IsEligible(c)) {
                    c.Select ();
                    return c.Selected;
                }

            } while (c != start);

            return false;
        }

        /// <summary>
        /// Sends this control to the back of the zorder.
        /// </summary>
        /// <remarks>
        /// The control is moved to index 0 in its parent's child collection.
        /// </remarks>
        public void SendToBack ()
        {
            if (parent != null)
                parent.Controls.SetChildIndex (this, 0);
        }

        /// <summary>
        /// Sets behavior flags.
        /// </summary>
        protected internal void SetControlBehavior (ControlBehaviors behavior, bool value = true)
        {
            if (value)
                behaviors |= behavior;
            else
                behaviors &= ~behavior;
            if (!value && (behavior & ControlBehaviors.Selectable) != 0 && Selected)
                RetireUnavailableFocus();
        }

        /// <summary>
        /// Used to break a StackOverflow circular reference
        /// </summary>
        internal void SetParentInternal (Control? control)
        {
            if (ReferenceEquals(parent, control)) return;
            var was_visible = Visible;
            int version = unchecked(++parentAssignmentVersion);
            Exception? failure = null;
            try {
                try { BeginFocusRetirement(); }
                catch (Exception error) { failure = error; }
                if (version == parentAssignmentVersion) {
                    parent = control;
                    if (Visible != was_visible) OnVisibleChanged (EventArgs.Empty);
                    OnParentChanged (EventArgs.Empty);
                }
            }
            catch (Exception error) {
                failure = failure is null ? error : new AggregateException("Focus retirement and parent assignment failed.", failure, error);
            }
            finally { EndFocusRetirement(); }
            if (failure is not null)
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }

        /// <summary>
        /// Sets the bounds of the control from scaled dimensions.
        /// </summary>
        internal void SetScaledBounds (int x, int y, int width, int height, BoundsSpecified specified)
        {
            var rect = GetScaledBounds (new Rectangle (x, y, width, height), new SizeF (1 / ScaleFactor.Width, 1 / ScaleFactor.Height), BoundsSpecified.All);
            SetBoundsCore (rect.X, rect.Y, rect.Width, rect.Height, BoundsSpecified.None);
        }

        private protected void SetState (States flag, bool value)
        {
            _state = value ? _state | flag : _state & ~flag;
        }

        private protected void SetExtendedState (ExtendedStates flag, bool value)
        {
            _extendedState = value ? _extendedState | flag : _extendedState & ~flag;
        }

        /// <summary>
        /// Performs the logic needed to change a control's visibility.
        /// </summary>
        protected virtual void SetVisibleCore (bool value)
        {
            if (value != GetState (States.Visible)) {
                SetState (States.Visible, value);
                if (!value)
                    RetireUnavailableFocus ();

                // Hidden controls have no presentation surface to animate. Snap an active layout
                // transition to its logical target so the shared scheduler does not retain idle
                // work and showing the control later starts from current layout.
                if (!value)
                    ResetLayoutPresentationBounds (cancelScheduledAnimation: true);

                if (Parent is not null)
                    using (new LayoutTransaction (Parent, this, PropertyNames.Visible))
                        OnVisibleChanged (EventArgs.Empty);
                else
                    OnVisibleChanged (EventArgs.Empty);
            }
        }

        /// <summary>
        /// Shows this control to the user.
        /// </summary>
        public void Show ()
        {
            Visible = true;
        }

        /// <summary>
        /// Gets a value indicating a focus rectangle should be drawn on the selected control.
        /// </summary>
        public bool ShowFocusCues => FindForm ()?.ShowFocusCues == true;

        /// <summary>
        /// Gets or sets the unscaled size of the control.
        /// </summary>
        public Size Size {
            get => new Size (_width, _height);
            set => SetBounds (_x, _y, value.Width, value.Height, BoundsSpecified.Size);
        }

        /// <summary>
        /// Gets the ControlStyle properties for this instance of the Control.
        /// </summary>
        public virtual ControlStyle Style { get; } = new ControlStyle (DefaultStyle);

        /// <summary>
        /// Gets the ControlStyle properties for this instance of the Control when the user is hovering over it.
        /// </summary>
        public virtual ControlStyle StyleHover { get; } = new ControlStyle (DefaultStyleHover);

        /// <summary>
        ///  Suspends the layout logic for the control.
        /// </summary>
        public void SuspendLayout () => layout_suspend_count++;

        /// <summary>
        /// Gets or sets a value indicating the order the control is selected when pressing tab.
        /// </summary>
        public int TabIndex {
            get => tab_index != -1 ? tab_index : 0;
            set {
                if (tab_index != value) {
                    tab_index = value;
                    OnTabIndexChanged (EventArgs.Empty);
                }
            }
        }

        /// <summary>
        /// Gets or sets whether the control is selectable via pressing tab.
        /// </summary>
        public bool TabStop {
            get => GetState (States.TabStop);
            set {
                if (TabStop != value) {
                    SetState (States.TabStop, value);
                    OnTabStopChanged (EventArgs.Empty);
                }
            }
        }

        /// <summary>
        /// Gets or sets user defined data.
        /// </summary>
        public object? Tag {
            get => Properties.GetObject (s_tagProperty);
            set => Properties.SetObject (s_tagProperty, value);
        }

        /// <summary>
        /// Gets or sets the text of the control.
        /// </summary>
        public virtual string Text {
            get => text;
            set {
                if (text == value)
                    return;

                text = value;

                if (behaviors.HasFlag (ControlBehaviors.InvalidateOnTextChanged))
                    Invalidate ();

                OnTextChanged (EventArgs.Empty);
            }
        }

        /// <summary>
        /// Gets or sets the unscaled top boundary of the control.
        /// </summary>
        public int Top {
            get => _y;
            set => SetBounds (_x, value, _width, _height, BoundsSpecified.Y);
        }

        /// <summary>
        /// Changes mouse events to control coordinates.
        /// </summary>
        private static MouseEventArgs TranslateMouseEvents (MouseEventArgs e, Control control)
        {
            if (control == null)
                return e;

            Point local = control.ParentPresentationPointToClient (e.Location);

            return new MouseEventArgs (
                e.Button,
                e.Clicks,
                local.X,
                local.Y,
                e.Delta,
                e.Location.X,
                e.Location.Y,
                e.Modifiers,
                e.PointerId,
                e.PointerKind) {
                Handled = e.Handled
            };
        }


        internal BindingContext? BindingContextInternal
        {
            get
            {
                // See if we have locally overridden the binding manager.
                if (Properties.TryGetValue(s_bindingManagerProperty, out BindingContext? context))
                {
                    return context;
                }

                // Otherwise, see if the parent has one for us.
                if (parent is not null && parent.CanAccessProperties)
                {
                    return parent.BindingContext;
                }

                // Otherwise, we have no binding manager available.
                return null;
            }
            set
            {
                BindingContext? oldContext = Properties.AddOrRemoveValue(s_bindingManagerProperty, value);

                if (oldContext != value)
                {
                    // The property change will wire up the bindings.
                    OnBindingContextChanged(EventArgs.Empty);
                }
            }
        }

        /// <summary>
        ///  Updates the binding manager bindings when the binding property changes.
        ///  We have the code here, rather than in PropertyChanged, so we don't pull
        ///  in the data assembly if it's not used.
        /// </summary>
        private void UpdateBindings()
        {
            for (int i = 0; i < DataBindings.Count; i++)
            {
                BindingContext.UpdateBinding(BindingContext, DataBindings[i]);
            }
        }

        // Local visibility remains meaningful while an ancestor is hidden. Layout and
        // scrollbar geometry must not change just because effective visibility changes.
        internal bool DesiredVisibility => GetState (States.Visible);

        /// <summary>
        /// Gets or sets whether the control is displayed to the user.
        /// </summary>
        public virtual bool Visible {
            get {
                if (!GetState (States.Visible))
                    return false;

                return parent?.Visible ?? false;
            }
            set => SetVisibleCore (value);
        }

        /// <summary>
        /// Gets or sets the unscaled width of the control.
        /// </summary>
        public int Width {
            get => _width;
            set => SetBounds (_x, _y, value, _height, BoundsSpecified.Width);
        }


        #region IDisposable Support
        private bool disposedValue = false; // To detect redundant calls

        /// <summary>
        /// Releases the control's owned resources during explicit disposal on its UI thread.
        /// </summary>
        /// <param name="disposing"><see langword="true"/> for explicit disposal;
        /// <see langword="false"/> when called by the garbage collector.</param>
        /// <remarks>
        /// Explicit disposal releases attached decorations, child controls, bindings, effects, animations, subscriptions
        /// and rendering buffers. It must run on the owning UI thread and may invoke application
        /// callbacks. Overrides must call the base implementation and release managed objects only
        /// when <paramref name="disposing"/> is <see langword="true"/>. Finalization must not walk
        /// the control tree, access text input, dispatch UI work or invoke managed callbacks.
        /// Native buffers are owned by finalizable SkiaSharp wrappers, not raw handles in Control.
        /// </remarks>
        protected override void Dispose (bool disposing)
        {
            // Every derived Control inherits this finalizer. The objects in its tree may
            // already be finalized, and all managed cleanup below belongs to the UI thread.
            if (!disposing) { base.Dispose(false); return; }
            if (Disposing || disposedValue) return;
            List<Exception>? textInputFailures = null;
            if (!disposedValue) {
                SetState(States.Disposing, true);
                IDisposable? textInputChange = null;
                try {
                    try { RetireUnavailableFocus(); }
                    catch (Exception failure) { (textInputFailures ??= []).Add(failure); }
                    // Text-service finish can invoke application code. Its failure must not
                    // prevent the existing control/child/native-resource disposal path.
                    if (disposing) {
                        try { textInputChange = BeginTextInputTreeChange(); }
                        catch (Exception failure) { (textInputFailures ??= []).Add(failure); }
                    }
                    try { Registration?.Dispose(); }
                    catch (Exception failure) { (textInputFailures ??= []).Add(failure); }
                    try { ExistingAdorners?.Retire(); }
                    catch (Exception failure) { (textInputFailures ??= []).Add(failure); }
                    ReleaseInputBindings();
                    ReleaseCommandBindings();
                    DisposeInteractionEffects ();
                    CancelOwnedControlAnimations();
                    DisposeLayoutTransitionConfiguration ();
                    DisposeResourceReferences ();
                    DisposeBrushInvalidationSubscriptions ();
                    DisposeShadowRendering();
                    DisposeGeometryClip();
                    FreeBackBuffer ();

                    foreach (var c in Controls.GetAllControls (true))
                        // Use public Dispose so explicit parent cleanup also suppresses each
                        // child's finalizer, including overrides with their own owned resources.
                        c.Dispose ();

                    disposedValue = true;
                    Parent?.NotifyAccessibilityClients(AccessibleEvents.Reorder);
                }
                catch (Exception failure) when (textInputFailures is not null) {
                    textInputFailures.Add(failure);
                }
                finally {
                    try { textInputChange?.Dispose(); }
                    catch (Exception failure) { (textInputFailures ??= []).Add(failure); }
                    SetState(States.Disposing, false);
                }
            }
            try { base.Dispose (disposing); }
            catch (Exception failure) when (textInputFailures is not null) { textInputFailures.Add(failure); }
            if (textInputFailures?.Count == 1)
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(textInputFailures[0]).Throw();
            if (textInputFailures?.Count > 1)
                throw new AggregateException("Text input and control disposal callbacks failed.", textInputFailures);
        }

        /// <summary>
        /// Runs the finalization path without releasing managed UI resources.
        /// </summary>
        ~Control ()
        {
            Dispose (false);
        }
        #endregion
    }
}
