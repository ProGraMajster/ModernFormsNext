using System;
using System.Collections.Specialized;
using System.Drawing;
using System.Linq;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Layout;
using ModernFormsNext.Renderers;
using SkiaSharp;

namespace ModernFormsNext
{
    /// <summary>
    /// Selects one option among radio buttons with the same immediate parent.
    /// </summary>
    /// <remarks>
    /// Create and change controls on the UI thread. A checked radio button joining a group
    /// replaces its selection. Use separate containers for independent choices.
    /// </remarks>
    /// <example>
    /// <code>
    /// using var group = new Panel ();
    /// var compact = group.Controls.Add (new RadioButton { Text = "Compact", Checked = true });
    /// var full = group.Controls.Add (new RadioButton { Text = "Full", Top = 32, Checked = true });
    /// // Only full is checked.
    /// </code>
    /// </example>
    public class RadioButton : Control, IHaveGlyph, IHaveTextAndImageAlign
    {
        private static readonly BitVector32.Section s_stateAutoEllipsis = BitVector32.CreateSection (1);
        private static readonly BitVector32.Section s_stateChecked = BitVector32.CreateSection (1, s_stateAutoEllipsis);

        private static readonly int s_propGlyphAlign = PropertyStore.CreateKey ();
        private static readonly int s_propImage = PropertyStore.CreateKey ();
        private static readonly int s_propImageAlign = PropertyStore.CreateKey ();
        private static readonly int s_propImageList = PropertyStore.CreateKey ();
        private static readonly int s_propImageIndex = PropertyStore.CreateKey ();
        private static readonly int s_propImageKey = PropertyStore.CreateKey ();
        private static readonly int s_propTextAlign = PropertyStore.CreateKey ();
        private static readonly int s_propTextImageRelation = PropertyStore.CreateKey ();

        private BitVector32 _radiobuttonState;

        /// <summary>
        /// Creates an unchecked radio button with automatic selection enabled.
        /// </summary>
        public RadioButton ()
        {
            SetControlBehavior (ControlBehaviors.InvalidateOnTextChanged);
        }

        /// <summary>
        /// Gets or sets whether activation selects this option.
        /// </summary>
        /// <value><see langword="true"/> by default. Disabling automatic selection leaves
        /// explicit <see cref="Checked"/> assignments and group membership unchanged.</value>
        public bool AutoCheck { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating if text will be truncated with an ellipsis if it cannot fully fit in the <see cref='RadioButton'/>.
        /// </summary>
        public bool AutoEllipsis {
            get => _radiobuttonState[s_stateAutoEllipsis] != 0;
            set {
                if (AutoEllipsis != value) {

                    _radiobuttonState[s_stateAutoEllipsis] = value ? 1 : 0;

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
        /// Gets or sets the alignment of the radio button glyph on the <see cref='RadioButton'/>.
        /// </summary>
        public ContentAlignment GlyphAlign {
            get => Properties.GetEnum (s_propGlyphAlign, ContentAlignment.MiddleLeft);
            set {
                SourceGenerated.EnumValidator.Validate (value);

                if (value != GlyphAlign) {
                    Properties.SetEnum (s_propGlyphAlign, value);
                    LayoutTransaction.DoLayoutIf (AutoSize, Parent, this, PropertyNames.GlyphAlign);
                    Invalidate ();
                }
            }
        }

        /// <summary>
        /// Gets or sets whether this option is selected.
        /// </summary>
        /// <value><see langword="true"/> for a selected option. The default is <see langword="false"/>.</value>
        /// <remarks>
        /// Selecting this option clears checked siblings, including disabled ones. A checked
        /// option keeps its value on detachment and takes precedence when attached. Clearing
        /// a selection leaves the group without a replacement. Changes invalidate the glyph
        /// without requesting layout. Repeating the current value has no effect.
        /// </remarks>
        public bool Checked {
            get => _radiobuttonState[s_stateChecked] != 0;
            set {
                if (Checked != value) {
                    _radiobuttonState[s_stateChecked] = value ? 1 : 0;
                    Invalidate ();

                    if (value)
                        UpdateSiblings ();

                    OnCheckedChanged (EventArgs.Empty);
                }
            }
        }

        /// <summary>
        /// Occurs once per change to <see cref="Checked"/>, including deselection by a sibling.
        /// </summary>
        /// <remarks>
        /// The previous option reports deselection before the newly selected option reports
        /// selection. An already checked arrival raises no additional event for itself.
        /// Handlers run synchronously and may change the selection again.
        /// </remarks>
        public event EventHandler? CheckedChanged;

        /// <inheritdoc/>
        protected override Cursor DefaultCursor => Cursors.Hand;

        /// <inheritdoc/>
        protected override Size DefaultSize => new Size (104, 24);

        /// <inheritdoc/>
        public new static ControlStyle DefaultStyle = new ControlStyle (Control.DefaultStyle);

        /// <summary>
        /// Gets or sets the image displayed on the <see cref='RadioButton'/>.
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
        /// Gets or sets the alignment of the image on the <see cref='RadioButton'/>.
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
        /// Gets or sets the index of the image in the <see cref='ImageList'/> associated with the <see cref='RadioButton'/>.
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
        /// Gets or sets the key of the image in the <see cref='ImageList'/> associated with the <see cref='RadioButton'/>.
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
        /// Gets or sets the <see cref='ImageList'/> associated with the <see cref='RadioButton'/>.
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
        /// Raises <see cref="CheckedChanged"/> and then reports accessibility state and value changes.
        /// </summary>
        /// <param name="e">The event data.</param>
        /// <remarks>Overrides must call the base implementation to deliver these notifications.</remarks>
        protected virtual void OnCheckedChanged (EventArgs e)
        {
            CheckedChanged?.Invoke (this, e);
            NotifyAccessibilityClients (AccessibleEvents.StateChange);
            NotifyAccessibilityClients (AccessibleEvents.ValueChange);
        }

        /// <inheritdoc/>
        /// <remarks>With <see cref="AutoCheck"/> enabled, selection precedes the click event.</remarks>
        protected override void OnClick (MouseEventArgs e)
        {
            if (AutoCheck && !Checked)
                Checked = true;

            base.OnClick (e);
        }

        /// <inheritdoc/>
        /// <remarks>Releasing Space or Enter invokes the click path and handles the key.</remarks>
        protected override void OnKeyUp (KeyEventArgs e)
        {
            if (e.KeyCode.In (Keys.Space, Keys.Enter)) {
                OnClick (new MouseEventArgs (MouseButtons.Left, 1, 0, 0, Point.Empty));
                e.Handled = true;
                return;
            }

            base.OnKeyUp (e);
        }

        /// <summary>
        /// Reconciles a checked arrival before raising <see cref="Control.ParentChanged"/>.
        /// </summary>
        /// <param name="e">The event data.</param>
        /// <remarks>
        /// Overrides must call the base implementation. A detached or unchecked button
        /// does not change any other selection.
        /// </remarks>
        protected override void OnParentChanged (EventArgs e)
        {
            if (Checked)
                UpdateSiblings ();

            base.OnParentChanged (e);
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
        /// Gets or sets the alignment of the text on the <see cref='RadioButton'/>.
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
        /// Gets or sets the alignment of the text relative to the image on the <see cref='RadioButton'/>.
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

        /// <inheritdoc/>
        public override string ToString () => $"{base.ToString ()}, Checked: {Checked}";

        bool IHaveTextAndImageAlign.Multiline => false;

        private void UpdateSiblings ()
        {
            if (Parent is not { } group)
                return;

            // Finish enumeration before notifying a sibling. Its handler can change the
            // collection, move this button or select another option that must take precedence.
            while (Checked && Parent == group) {
                var selected = group.Controls.GetAllControls ().OfType<RadioButton> ()
                    .FirstOrDefault (radio => radio != this && radio.Checked);
                if (selected is null)
                    break;

                selected.Checked = false;
            }
        }
    }
}
