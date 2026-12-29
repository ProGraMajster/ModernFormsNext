using System.ComponentModel;
using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Layout;

namespace ModernFormsNext;

/// <summary>Specifies which side of an expander's header contains its body.</summary>
public enum ExpandDirection
{
    /// <summary>Place the body below the header.</summary>
    Down,
    /// <summary>Place the body above the header.</summary>
    Up
}

/// <summary>Shows a retained control above or below a separately interactive header.</summary>
/// <remarks>
/// Use on the UI thread. Assign detached controls through <see cref="Header"/> and
/// <see cref="Content"/>. Replacement detaches without disposal. Disposal owns attached
/// children. The expander manages their bounds and body visibility. Only the dedicated
/// button toggles the section. Set Text for an accessible caption even with a custom header.
/// Use AutoSize for a shrinking section and LayoutTransition for optional motion.
/// </remarks>
/// <example><code>
/// var section = new Expander { Text = "Account", AutoSize = true };
/// section.ContentFactory = () => new TextBox { Width = 240 };
/// section.IsExpanded = true;
/// </code></example>
public sealed class Expander : Control
{
    private readonly Label caption = new() { AutoEllipsis = true, UseMnemonic = false, TabStop = false };
    private Control? header, content;
    private bool expanding, replacing, creating, expanded;

    /// <summary>Creates a collapsed section with a left toggle and an empty text header.</summary>
    public Expander()
    {
        TabStop = false;
        SetControlBehavior(ControlBehaviors.Selectable, false);
        SetAutoSizeMode(AutoSizeMode.GrowAndShrink);
        ToggleButton = new Button { TabIndex = 0, TextAlign = ContentAlignment.MiddleCenter, AccessibleName = "Expand or collapse" };
        ToggleButton.Click += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && Enabled && Visible) IsExpanded = !expanded;
        };
        ToggleButton.FontChanged += OnMetricsChanged;
        caption.FontChanged += OnMetricsChanged;
        UpdateGlyph();
        Controls.AddRange(ToggleButton, caption);
    }

    /// <inheritdoc/>
    protected override Size DefaultSize => new(280, 140);

    /// <summary>Gets the owned activation button for runtime styling and keyboard focus.</summary>
    /// <remarks>Leave its parent, visibility, command and text under expander control.</remarks>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Button ToggleButton { get; }

    /// <summary>Gets or sets the custom header, or null to display Text.</summary>
    /// <exception cref="ArgumentException">The control is attached, disposed or an ancestor.</exception>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Control? Header
    {
        get => header;
        set => Replace(ref header, value, false);
    }

    /// <summary>Gets or sets the retained body, initially null. An assigned body takes precedence over the factory.</summary>
    /// <exception cref="ArgumentException">The control is attached, disposed or an ancestor.</exception>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Control? Content
    {
        get => content;
        set => Replace(ref content, value, true);
    }

    /// <summary>Gets or sets an optional UI-thread factory for expansion with no existing body.</summary>
    /// <remarks>Return a live detached control. Exceptions propagate and allow retry. Measurement
    /// and Designer serialization never call the factory. Clear Content to allow another creation.</remarks>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<Control>? ContentFactory { get; set; }

    /// <summary>Gets or sets whether the body participates in layout, rendering and input. Initially false.</summary>
    /// <remarks>Reentrant requests are ignored through completion. Cancellation and failed focus
    /// transfer leave the state unchanged. Code may set this property while disabled.</remarks>
    /// <exception cref="InvalidOperationException">The factory returned null or its body became unavailable during attachment.</exception>
    /// <exception cref="ArgumentException">The factory returned an attached, disposed or cyclic control.</exception>
    [DefaultValue(false), Bindable(true)]
    public bool IsExpanded
    {
        get => expanded;
        set
        {
            if (expanded == value || expanding || replacing) return;
            GetFocusScope().VerifyAccess();
            ObjectDisposedException.ThrowIf(IsDisposed || Disposing, this);
            expanding = true;
            try
            {
                var args = new CancelEventArgs();
                IsExpandedChanging?.Invoke(this, args);
                if (args.Cancel || IsDisposed || Disposing) return;

                if (!value && content is not null && FindExistingFocusScope()?.Owner is { } focused &&
                    (focused == content || content.Contains(focused)))
                {
                    // Select uses the same validation transaction as Tab. A veto or a newer
                    // focus request must win before hiding any editor.
                    ToggleButton.Select();
                    if (!ToggleButton.Focused || IsDisposed || Disposing) return;
                }
                if (value && content is null && ContentFactory is { } factory)
                {
                    Control created;
                    creating = true;
                    try { created = factory() ?? throw new InvalidOperationException("The content factory returned null."); }
                    finally { creating = false; }
                    AttachCreatedBody(created);
                }
                if (IsDisposed || Disposing) return;
                expanded = value;
                if (content is not null) content.Visible = value;
                UpdateGlyph();
                PerformLayout();
                NotifyAccessibilityClients(AccessibleEvents.StateChange);
                IsExpandedChanged?.Invoke(this, EventArgs.Empty);
            }
            finally { expanding = false; }
        }
    }

    /// <summary>Occurs before focus transfer or factory execution. Cancel to retain the current state.</summary>
    public event EventHandler<CancelEventArgs>? IsExpandedChanging;

    /// <summary>Occurs once after a successful change and layout request, including changes through binding.</summary>
    public event EventHandler? IsExpandedChanged;

    /// <summary>Gets or sets the body direction. Changing it repositions the header and updates the arrow.</summary>
    [DefaultValue(ExpandDirection.Down)]
    public ExpandDirection Direction
    {
        get;
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            if (field == value) return;
            field = value;
            UpdateGlyph();
            PerformLayout();
        }
    }

    /// <summary>Gets or sets whether the button appears on the right instead of the left.</summary>
    [DefaultValue(false)]
    public bool ToggleOnRight
    {
        get;
        set { if (field != value) { field = value; PerformLayout(); } }
    }

    /// <summary>Gets or sets the minimum square button extent in positive logical pixels. Large text can increase it.</summary>
    [DefaultValue(40)]
    public int ToggleSize
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            if (field != value) { field = value; PerformLayout(); }
        }
    } = 40;

    /// <summary>Gets or sets the nonnegative gap in logical pixels between slots, initially six.</summary>
    [DefaultValue(6)]
    public int Spacing
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            if (field != value) { field = value; PerformLayout(); }
        }
    } = 6;

    /// <summary>Gets or sets the horizontal and vertical alignment of the header beside the toggle.</summary>
    [DefaultValue(ContentAlignment.MiddleLeft)]
    public ContentAlignment HeaderAlignment
    {
        get;
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            if (field != value) { field = value; PerformLayout(); }
        }
    } = ContentAlignment.MiddleLeft;

    /// <summary>Gets or sets the horizontal and vertical alignment of the body within the remaining padded area.</summary>
    [DefaultValue(ContentAlignment.TopLeft)]
    public ContentAlignment ContentAlignment
    {
        get;
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            if (field != value) { field = value; PerformLayout(); }
        }
    } = ContentAlignment.TopLeft;

    private void AttachCreatedBody(Control created)
    {
        ValidateSlot(created);
        // Ownership transfers only after validating the result. ControlAdded and layout can
        // synchronously remove, dispose or move the body before Controls.Add returns.
        try
        {
            if (content is not null || IsDisposed || Disposing)
                throw new InvalidOperationException("The factory changed its destination.");
            Content = created;
            if (content != created || created.Parent != this || created.IsDisposed || created.Disposing || IsDisposed || Disposing)
                throw new InvalidOperationException("The new body became unavailable during attachment.");
        }
        catch
        {
            try
            {
                if (created.Parent == this && !IsDisposed && !Disposing) Controls.Remove(created);
            }
            finally
            {
                // A reentrant transfer to a different owner takes precedence.
                if (created.Parent is null && !created.IsDisposed && !created.Disposing) created.Dispose();
            }
            throw;
        }
    }

    private void ValidateSlot(Control next)
    {
        if (next == this || next.Contains(this) || next.Parent is not null || next.IsDisposed || next.Disposing)
            throw new ArgumentException("Expected a live detached control outside the ancestor chain.", nameof(next));
    }

    private void Replace(ref Control? slot, Control? next, bool body)
    {
        GetFocusScope().VerifyAccess();
        ObjectDisposedException.ThrowIf(IsDisposed || Disposing, this);
        if (replacing || creating) throw new InvalidOperationException("A slot change is already in progress.");
        if (slot == next) return;
        if (next is not null) ValidateSlot(next);

        replacing = true;
        SuspendLayout();
        try
        {
            if (slot is { } previous) Controls.Remove(previous);
            if (next is not null && !IsDisposed && !Disposing)
            {
                if (body) next.Visible = expanded;
                if (next.Parent is not null || next.IsDisposed || next.Disposing)
                    throw new InvalidOperationException("The replacement is no longer available.");
                slot = next;
                Controls.Add(next);
            }
        }
        finally
        {
            if (slot?.Parent != this) slot = null;
            caption.Visible = header is null;
            replacing = false;
            ResumeLayout(true);
        }
    }

    /// <inheritdoc/>
    protected override void OnControlRemoved(EventArgs<Control> e)
    {
        if (e.Value == header) { header = null; caption.Visible = true; }
        if (e.Value == content) content = null;
        base.OnControlRemoved(e);
    }

    private void UpdateGlyph() => ToggleButton.Text = (Direction == ExpandDirection.Up) ^ expanded ? "▲" : "▼";

    /// <inheritdoc/>
    protected override void OnTextChanged(EventArgs e)
    {
        caption.Text = Text;
        ToggleButton.AccessibleName = string.IsNullOrEmpty(Text) ? "Expand or collapse" : Text;
        PerformLayout();
        base.OnTextChanged(e);
    }

    private void OnMetricsChanged(object? sender, EventArgs e) => PerformLayout();

    /// <inheritdoc/>
    protected internal override void OnThemeChanged(EventArgs e)
    {
        base.OnThemeChanged(e);
        PerformLayout();
    }

    /// <inheritdoc/>
    public override LayoutEngine LayoutEngine => SectionLayout.Instance;

    private sealed class SectionLayout : LayoutEngine
    {
        internal static readonly SectionLayout Instance = new();

        private protected override bool LayoutCore(IArrangedElement container, LayoutEventArgs args)
        {
            var section = (Expander)container;
            section.Arrange();
            return section.AutoSize;
        }
    }

    private static Size Measure(Control child, int width) => child.AutoSize
        ? child.GetPreferredSize(new Size(Math.Max(1, width), 0))
        : CommonProperties.GetSpecifiedBounds(child).Size;

    private (int Toggle, Size Header, Size Body) MeasureSlots(int width)
    {
        int toggle = Math.Max(ToggleSize, (int)Math.Ceiling(ToggleButton.CurrentStyle.GetFontSize() *
            ToggleButton.CurrentStyle.GetLineHeight()) + 12);
        Size title;
        if (header is null)
        {
            var text = TextMeasurer.MeasureText(caption.Text, caption);
            title = new Size((int)Math.Ceiling(text.Width / caption.Scaling) + 4, (int)Math.Ceiling(text.Height / caption.Scaling) + 8);
        }
        else title = Measure(header, Math.Max(0, width - toggle) - Spacing);
        return (toggle, title, expanded && content is not null ? Measure(content, width) : Size.Empty);
    }

    internal override Size GetPreferredSizeCore(Size proposedSize)
    {
        var (toggle, title, body) = MeasureSlots(Math.Max(0, proposedSize.Width - Padding.Horizontal));
        long width = Math.Max((long)toggle + Spacing + title.Width, body.Width) + Padding.Horizontal;
        long height = Math.Max(toggle, title.Height) + (body.IsEmpty ? 0 : (long)Spacing + body.Height) + Padding.Vertical;
        return new Size((int)Math.Min(int.MaxValue, width), (int)Math.Min(int.MaxValue, height));
    }

    private void Arrange()
    {
        var area = LogicalPaddedClientRectangle;
        var (toggle, title, body) = MeasureSlots(area.Width);
        int height = Math.Min(area.Height, Math.Max(toggle, title.Height));
        int top = Direction == ExpandDirection.Up ? area.Bottom - height : area.Top;
        int buttonWidth = Math.Min(area.Width, toggle);
        var row = new Rectangle(area.Left, top, area.Width, height);
        Place(ToggleButton, new Size(buttonWidth, toggle), row,
            ToggleOnRight ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft);
        int offset = buttonWidth + Math.Min(area.Width - buttonWidth, Spacing);
        if (!ToggleOnRight) row.X += offset;
        row.Width -= offset;
        Place(header ?? caption, title, row, HeaderAlignment);
        if (expanded && content is not null)
        {
            int reserved = height + Math.Min(area.Height - height, Spacing);
            if (Direction == ExpandDirection.Down) area.Y += reserved;
            area.Height -= reserved;
            Place(content, body, area, ContentAlignment);
        }
    }

    private static void Place(Control child, Size size, Rectangle area, ContentAlignment alignment)
    {
        var bounds = LayoutUtils.Align(new Size(Math.Min(size.Width, area.Width), Math.Min(size.Height, area.Height)), area, alignment);
        // Keep the author's requested size intact when a narrow host temporarily clips a slot.
        if (child.Bounds != bounds) ((IArrangedElement)child).SetBounds(bounds, BoundsSpecified.None);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing) ContentFactory = null;
        base.Dispose(disposing);
    }

    /// <inheritdoc/>
    protected override AccessibleObject CreateAccessibilityInstance() => new SectionAccessibleObject(this);

    private sealed class SectionAccessibleObject(Expander section) : ControlAccessibleObject(section)
    {
        public override AccessibleControlType ControlType => AccessibleControlType.Group;
        public override AccessibleStates State => base.State | (section.IsExpanded ? AccessibleStates.Expanded : AccessibleStates.Collapsed);
        public override AccessibleActions SupportedActions =>
            section.IsDisposed || !section.Enabled || !section.Visible || View == AccessibilityView.Hidden
                ? AccessibleActions.None : section.IsExpanded ? AccessibleActions.Collapse : AccessibleActions.Expand;

        public override bool PerformAction(AccessibleActions action, object? parameter = null)
        {
            if (parameter is not null || action == AccessibleActions.None || action != SupportedActions) return false;
            bool target = action == AccessibleActions.Expand;
            section.IsExpanded = target;
            return section.IsExpanded == target;
        }
    }
}
