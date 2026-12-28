using System;
using System.Collections.Specialized;
using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Layout;
using ModernFormsNext.Renderers;
using SkiaSharp;

namespace ModernFormsNext
{
    /// <summary>
    /// Represents an independent option with an optional indeterminate state.
    /// </summary>
    /// <remarks>Update the control on the UI thread. Use <see cref="CheckStateChanged"/> to track mixed values.</remarks>
    /// <example>
    /// <code>
    /// using var option = new CheckBox { ThreeState = true, Checked = true };
    /// option.CheckStateChanged += (_, _) => Console.WriteLine(option.CheckState);
    /// option.CheckState = CheckState.Indeterminate; // Checked remains true.
    /// </code>
    /// </example>
    public class CheckBox : Control, IHaveGlyph, IHaveTextAndImageAlign
    {
        private CheckState _state;

        private static readonly BitVector32.Section s_stateAutoEllipsis = BitVector32.CreateSection (1);

        private static readonly int s_propCheckAlign = PropertyStore.CreateKey ();
        private static readonly int s_propImage = PropertyStore.CreateKey ();
        private static readonly int s_propImageAlign = PropertyStore.CreateKey ();
        private static readonly int s_propImageList = PropertyStore.CreateKey ();
        private static readonly int s_propImageIndex = PropertyStore.CreateKey ();
        private static readonly int s_propImageKey = PropertyStore.CreateKey ();
        private static readonly int s_propTextAlign = PropertyStore.CreateKey ();
        private static readonly int s_propTextImageRelation = PropertyStore.CreateKey ();

        private BitVector32 _checkboxState;

        /// <summary>
        /// Initializes an unchecked, two-state option with automatic toggling enabled.
        /// </summary>
        public CheckBox ()
        {
            SetControlBehavior (ControlBehaviors.InvalidateOnTextChanged);
        }

        /// <summary>
        /// Gets or sets whether activation updates the state before <see cref="Control.Click"/>.
        /// </summary>
        /// <value>Defaults to <see langword="true"/>. Disabling automatic changes still allows direct assignment.</value>
        public bool AutoCheck { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating if text will be truncated with an ellipsis if it cannot fully fit in the <see cref='CheckBox'/>.
        /// </summary>
        public bool AutoEllipsis {
            get => _checkboxState[s_stateAutoEllipsis] != 0;
            set {
                if (AutoEllipsis != value) {

                    _checkboxState[s_stateAutoEllipsis] = value ? 1 : 0;

                    if (Parent is not null)
                        LayoutTransaction.DoLayoutIf (AutoSize, Parent, this, PropertyNames.AutoEllipsis);

                    Invalidate ();
                }
            }
        }

        /// <summary>
        ///  Allows the control to optionally shrink when <see cref="Control.AutoSize"/> is <see langword="true"/>.
        /// </summary>
        public AutoSizeMode AutoSizeMode {
            get => GetAutoSizeMode ();
            set {
                SourceGenerated.EnumValidator.Validate (value);

                if (GetAutoSizeMode () != value) {
                    SetAutoSizeMode (value);
                    if (Parent is not null) {
                        // DefaultLayout does not keep anchor information until it needs to. When
                        // AutoSize became a common property, we could no longer blindly call into
                        // DefaultLayout, so now we do a special InitLayout just for DefaultLayout.
                        if (Parent.LayoutEngine == DefaultLayout.Instance)
                            Parent.LayoutEngine.InitLayout (this, BoundsSpecified.Size);

                        LayoutTransaction.DoLayout (Parent, this, PropertyNames.AutoSize);
                    }
                }
            }
        }

        /// <summary>
        /// Gets or sets the alignment of the checkbox glyph on the <see cref='CheckBox'/>.
        /// </summary>
        public ContentAlignment GlyphAlign {
            get => Properties.GetEnum (s_propCheckAlign, ContentAlignment.MiddleLeft);
            set {
                SourceGenerated.EnumValidator.Validate (value);

                if (value != GlyphAlign) {
                    Properties.SetEnum (s_propCheckAlign, value);
                    LayoutTransaction.DoLayoutIf (AutoSize, Parent, this, PropertyNames.GlyphAlign);
                    Invalidate ();
                }
            }
        }

        /// <summary>
        /// Gets or sets the Boolean value of the option.
        /// </summary>
        /// <value>Initially <see langword="false"/>. Both <see cref="CheckState.Checked"/> and
        /// <see cref="CheckState.Indeterminate"/> read as <see langword="true"/>.</value>
        /// <remarks>Setting this property selects Checked or Unchecked, clearing any mixed state.</remarks>
        public bool Checked {
            get => _state != CheckState.Unchecked;
            set => CheckState = value ? CheckState.Checked : CheckState.Unchecked;
        }

        /// <summary>
        /// Occurs only when <see cref="Checked"/> changes, before <see cref="CheckStateChanged"/>.
        /// </summary>
        public event EventHandler? CheckedChanged;

        /// <summary>
        /// Gets or sets the exact state independently of <see cref="ThreeState"/>.
        /// </summary>
        /// <value>Defaults to <see cref="CheckState.Unchecked"/>.</value>
        /// <remarks>A change requests repaint without layout. Assigning the current state raises no events.</remarks>
        public CheckState CheckState {
            get => _state;
            set {
                if (_state != value) {
                    bool wasChecked = Checked;
                    _state = value;
                    bool checkedChanged = wasChecked != Checked;
                    Invalidate ();

                    // Checked and Indeterminate share a Boolean value but have distinct accessible states.
                    if (checkedChanged)
                        OnCheckedChanged (EventArgs.Empty);

                    OnCheckStateChanged (EventArgs.Empty);
                }
            }
        }

        /// <summary>
        /// Occurs once for each change of <see cref="CheckState"/>, including transitions
        /// between Checked and Indeterminate, before accessibility notifications.
        /// </summary>
        public event EventHandler? CheckStateChanged;

        /// <inheritdoc/>
        protected override Cursor DefaultCursor => Cursors.Hand;

        /// <inheritdoc/>
        protected override Size DefaultSize => new Size (104, 24);

        /// <summary>
        /// The default ControlStyle for all instances of CheckBox.
        /// </summary>
        public new static ControlStyle DefaultStyle = new ControlStyle (Control.DefaultStyle);

        /// <summary>
        /// Gets or sets the image displayed on the <see cref='CheckBox'/>.
        /// </summary>
        public SKBitmap? Image {
            get => Properties.GetObject<SKBitmap> (s_propImage);
            set {
                if (Image != value) {
                    Properties.SetObject (s_propImage, value);
                    Invalidate ();
                }
            }
        }

        /// <summary>
        /// Gets or sets the alignment of the image on the <see cref='CheckBox'/>.
        /// </summary>
        public ContentAlignment ImageAlign {
            get => Properties.GetEnum (s_propImageAlign, ContentAlignment.MiddleLeft);
            set {
                SourceGenerated.EnumValidator.Validate (value);

                if (value != ImageAlign) {
                    Properties.SetEnum (s_propImageAlign, value);
                    LayoutTransaction.DoLayoutIf (AutoSize, Parent, this, PropertyNames.ImageAlign);
                    Invalidate ();
                }
            }
        }

        /// <summary>
        /// Gets or sets the index of the image in the <see cref='ImageList'/> to display on the <see cref='CheckBox'/>.
        /// </summary>
        public int ImageIndex {
            get => Properties.GetInteger (s_propImageIndex, -1);
            set {
                if (ImageIndex != value) {
                    Properties.SetInteger (s_propImageIndex, value);

                    // Setting this clears any existing ImageKey and Image
                    if (value >= 0) {
                        Properties.RemoveObject (s_propImage);
                        Properties.RemoveObject (s_propImageKey);
                    }

                    Invalidate ();
                }
            }
        }

        /// <summary>
        /// Gets or sets the key of the image in the <see cref='ImageList'/> to display on the <see cref='CheckBox'/>.
        /// </summary>
        public string ImageKey {
            get => Properties.GetObject<string> (s_propImageKey) ?? string.Empty;
            set {
                if (ImageKey != value) {
                    Properties.SetObject (s_propImageKey, value);

                    // Setting this clears any existing ImageIndex and Image
                    if (value is not null) {
                        Properties.RemoveObject (s_propImage);
                        Properties.RemoveInteger (s_propImageIndex);
                    }

                    Invalidate ();
                }
            }
        }

        /// <summary>
        /// Gets or sets the <see cref='ImageList'/> that contains the image to display on the <see cref='CheckBox'/>.
        /// </summary>
        public ImageList? ImageList {
            get => Properties.GetObject<ImageList> (s_propImageList);
            set {
                if (ImageList != value) {
                    Properties.SetObject (s_propImageList, value);

                    // If an image list is set, clear any existing image
                    if (value is not null)
                        Properties.RemoveObject (s_propImage);

                    Invalidate ();
                }
            }
        }

        /// <summary>
        /// Raises <see cref="CheckedChanged"/> for a Boolean change.
        /// </summary>
        /// <param name="e">The event data.</param>
        protected virtual void OnCheckedChanged (EventArgs e) => CheckedChanged?.Invoke (this, e);

        /// <summary>
        /// Raises <see cref="CheckStateChanged"/> and then reports state and value changes to accessibility clients.
        /// </summary>
        /// <param name="e">The event data.</param>
        /// <remarks>Call the base implementation to preserve both notifications and event delivery.</remarks>
        protected virtual void OnCheckStateChanged (EventArgs e)
        {
            CheckStateChanged?.Invoke (this, e);
            NotifyAccessibilityClients (AccessibleEvents.StateChange);
            NotifyAccessibilityClients (AccessibleEvents.ValueChange);
        }

        /// <inheritdoc/>
        protected override void OnClick (MouseEventArgs e)
        {
            if (AutoCheck) {
                if (ThreeState) {
                    // Order: Unchecked -> Checked -> Indeterminate
                    var new_state = ((int)_state + 1);

                    if (new_state == 3)
                        new_state = 0;

                    CheckState = (CheckState)new_state;
                } else {
                    Checked = !Checked;
                }
            }

            base.OnClick (e);
        }

        /// <inheritdoc/>
        protected override void OnKeyUp (KeyEventArgs e)
        {
            if (e.KeyCode.In (Keys.Space, Keys.Enter)) {
                OnClick (new MouseEventArgs (MouseButtons.Left, 1, 0, 0, Point.Empty));
                e.Handled = true;
                return;
            }

            base.OnKeyUp (e);
        }

        /// <inheritdoc/>
        protected override void OnPaint (PaintEventArgs e)
        {
            base.OnPaint (e);

            RenderManager.Render (this, e);
        }

        /// <inheritdoc/>
        public override ControlStyle Style { get; } = new ControlStyle (DefaultStyle);

        /// <summary>
        /// Gets or sets the alignment of the text on the <see cref='CheckBox'/>.
        /// </summary>
        public ContentAlignment TextAlign {
            get => Properties.GetEnum (s_propTextAlign, ContentAlignment.MiddleLeft);
            set {
                SourceGenerated.EnumValidator.Validate (value);

                if (value != TextAlign) {
                    Properties.SetEnum (s_propTextAlign, value);
                    LayoutTransaction.DoLayoutIf (AutoSize, Parent, this, PropertyNames.TextAlign);
                    Invalidate ();
                }
            }
        }

        /// <summary>
        /// Gets or sets the alignment of the text relative to the image on the <see cref='CheckBox'/>.
        /// </summary>
        public TextImageRelation TextImageRelation {
            get => Properties.GetEnum (s_propTextImageRelation, TextImageRelation.ImageBeforeText);
            set {
                SourceGenerated.EnumValidator.Validate (value);

                if (value != TextImageRelation) {
                    Properties.SetEnum (s_propTextImageRelation, value);
                    LayoutTransaction.DoLayoutIf (AutoSize, Parent, this, PropertyNames.TextImageRelation);
                    Invalidate ();
                }
            }
        }

        /// <summary>
        /// Gets or sets whether automatic activation cycles through Unchecked, Checked and Indeterminate.
        /// </summary>
        /// <value>Defaults to <see langword="false"/> for two-state toggling.</value>
        public bool ThreeState { get; set; }

        bool IHaveTextAndImageAlign.Multiline => false;

        /// <inheritdoc/>
        public override string ToString () => $"{base.ToString ()}, CheckState: {(int)CheckState}";
    }
}
