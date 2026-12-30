using System.ComponentModel;
using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Animations;
using SkiaSharp;

namespace ModernFormsNext;

public sealed partial class Chip
{
    private readonly ControlStyle hoverDefaults, focusDefaults, errorDefaults;

    // Intermediate defaults keep user colors local and theme-dependent fallbacks live.
    // Instance styles must never subscribe to the static theme event.
    private void ApplyStateDefaults()
    {
        StylePressed.SetSelectorColors(Theme.ControlHighColor, null);
        StyleDisabled.SetSelectorColors(null, Theme.ForegroundDisabledColor);
        StyleChecked.SetSelectorColors(Theme.AccentColor, Theme.ForegroundColorOnAccent);
        hoverDefaults.Border.Color = focusDefaults.Border.Color = Theme.AccentColor;
        errorDefaults.Border.Color = Theme.WarningHighlightColor;
    }

    /// <inheritdoc/>
    protected internal override void OnThemeChanged(EventArgs e)
    {
        ApplyStateDefaults();
        base.OnThemeChanged(e);
        Parent?.PerformLayout();
    }

    /// <inheritdoc/>
    public override ControlStyle StyleHover { get; }

    /// <inheritdoc/>
    public override ControlStyle StyleFocused { get; }

    /// <summary>Gets the per-instance checked style, inheriting the normal style.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ControlStyle StyleChecked { get; }

    /// <summary>Gets the per-instance validation style, inheriting the normal style.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ControlStyle StyleError { get; }

    /// <summary>Gets or sets whether to show the error style. Defaults to false.</summary>
    [DefaultValue(false)]
    public bool HasError { get => error; set { error = value; Invalidate(); } }

    /// <inheritdoc/>
    public override ControlStyle CurrentStyle => VisualState == VisualState.Normal
        ? (HasError ? StyleError : Checked ? StyleChecked : Style) : base.CurrentStyle;

    /// <inheritdoc/>
    protected override Size DefaultSize => new(120, 40);

    private bool Rtl => RightToLeft == RightToLeft.Yes;
    private int CloseWidth => Removable ? Math.Min(40, Width / 2 + (Kind == ChipKind.Passive ? Width % 2 : 0)) : 0;

    /// <summary>Gets the close hit area in logical client coordinates, empty when removal is off.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Rectangle CloseBounds => HasClose ? new(Rtl ? 0 : Width - CloseWidth, 0, CloseWidth, Height) : Rectangle.Empty;

    private void UpdateCloseName() => close.AccessibleName = $"{RemoveText} {Text}".TrimEnd();

    private void MeasureChanged()
    {
        PerformLayout();
        Parent?.PerformLayout();
        Invalidate();
    }

    /// <inheritdoc/>
    protected override void OnTextChanged(EventArgs e)
    {
        RetireInput();
        base.OnTextChanged(e);
        if (close is null) return;
        UpdateCloseName();
        MeasureChanged();
    }

    /// <inheritdoc/>
    protected override void OnRightToLeftChanged(EventArgs e)
    {
        base.OnRightToLeftChanged(e);
        RetireInput();
        PerformLayout();
    }

    /// <inheritdoc/>
    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (close is null || retiring) return;
        RetireInput();
        UpdateTargets();
    }

    /// <inheritdoc/>
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (close is not null && !close.IsDisposed) close.Bounds = CloseBounds;
    }

    /// <inheritdoc/>
    public override Size GetPreferredSize(Size proposedSize)
    {
        var measured = TextMeasurer.MeasureText(Text, this);
        int reserved = 20 + (Icon is null ? 0 : 24) + (SelectableKind && ShowCheck ? 20 : 0) + (Removable ? 40 : 0);
        int width = reserved + (int)Math.Ceiling(measured.Width / Scaling);
        return new(Math.Max(Removable ? 80 : 40, proposedSize.Width > 0 ? Math.Min(width, proposedSize.Width) : width),
            Math.Max(40, 12 + (int)Math.Ceiling(measured.Height / Scaling)));
    }

    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        int offset = 8;
        Rectangle Slot(int width, int height)
        {
            int x = Rtl ? Width - offset - width : offset;
            int y = (Height - height) / 2;
            return Rectangle.FromLTRB(LogicalToDeviceUnits(x), LogicalToDeviceUnits(y),
                LogicalToDeviceUnits(x + width), LogicalToDeviceUnits(y + height));
        }
        int space = Width - CloseWidth - 16;
        if (ShowCheck && SelectableKind && space >= 20)
        {
            if (Checked) e.Canvas.DrawText("✓", Slot(20, Height), this, ContentAlignment.MiddleCenter, maxLines: 1);
            offset += 20;
            space -= 20;
        }
        if (Icon is { } image && space >= 24)
        {
            e.Canvas.DrawBitmap(image, Slot(20, 20), !Enabled);
            offset += 24;
            space -= 24;
        }
        if (space <= 0) return;
        var bounds = Slot(space, Height);
        if (Content is not { } renderer)
        {
            e.Canvas.DrawText(Text, bounds, this, Rtl ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft,
                maxLines: 1, ellipsis: true);
            return;
        }
        using var save = new SKAutoCanvasRestore(e.Canvas);
        e.Canvas.ClipRect(new SKRect(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom));
        renderer.Draw(this, e.Canvas, bounds);
    }

    /// <inheritdoc/>
    protected override void OnMouseDown(MouseEventArgs e)
    {
        pointer = e.Button == MouseButtons.Left && !(Removable && close.PresentationContains(e.Location)) ? e.PointerId : null;
        base.OnMouseDown(e);
    }

    /// <inheritdoc/>
    protected override void OnClick(MouseEventArgs e)
    {
        bool accept = pointer == e.PointerId && e.Button == MouseButtons.Left;
        pointer = null;
        if (accept && new Rectangle(Point.Empty, ScaledSize).Contains(e.Location) && !(Removable && close.PresentationContains(e.Location))) Activate(e);
    }

    /// <inheritdoc/>
    protected override void OnMouseUp(MouseEventArgs e)
    {
        pointer = null;
        base.OnMouseUp(e);
    }

    private void HandleKey(KeyEventArgs e, ref Keys armed)
    {
        if (!Available || e.Handled || e.Alt || e.Control || e.Shift) return;
        if (e.KeyCode is Keys.Space or Keys.Enter)
        {
            armed = e.KeyCode;
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.Delete && Removable)
        {
            e.Handled = true;
            RequestRemoval();
        }
        else if (Parent is ChipGroup group) e.Handled = group.Navigate(this, e.KeyCode);
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Focused) HandleKey(e, ref armedKey);
    }

    /// <inheritdoc/>
    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (armedKey == Keys.None || armedKey != e.KeyCode) return;
        armedKey = Keys.None;
        if (!e.Handled && Focused) { e.Handled = true; Activate(); }
    }

    /// <inheritdoc/>
    protected override void OnLostFocus(EventArgs e)
    {
        armedKey = Keys.None;
        base.OnLostFocus(e);
    }

    /// <inheritdoc/>
    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        if (Focused && Parent is ChipGroup group) group.Entered(this);
    }

    private sealed class CloseTarget : Control
    {
        private readonly Chip chip;
        private int? pointer;
        private Keys armed;

        internal CloseTarget(Chip chip)
        {
            this.chip = chip;
            SetControlBehavior(ControlBehaviors.Hoverable);
            Style.BackgroundColor = SKColors.Transparent;
            StyleHover.BackgroundColor = Theme.ControlHighlightMidColor;
        }

        internal void ResetInput() { pointer = null; armed = Keys.None; }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Canvas.DrawText("×", new Rectangle(Point.Empty, ScaledSize), this, ContentAlignment.MiddleCenter, maxLines: 1);
            if (Focused) e.Canvas.DrawFocusRectangle(new Rectangle(Point.Empty, ScaledSize), LogicalToDeviceUnits(3));
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            if (Focused && chip.Parent is ChipGroup group) group.Entered(chip);
        }

        protected override void OnLostFocus(EventArgs e) { ResetInput(); base.OnLostFocus(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (Focused) chip.HandleKey(e, ref armed);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (armed == Keys.None || armed != e.KeyCode) return;
            armed = Keys.None;
            if (!e.Handled && Focused) { e.Handled = true; chip.RequestRemoval(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            pointer = e.Button == MouseButtons.Left ? e.PointerId : null;
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e) { pointer = null; base.OnMouseUp(e); }

        protected override void OnClick(MouseEventArgs e)
        {
            bool accept = pointer == e.PointerId && e.Button == MouseButtons.Left;
            pointer = null;
            if (accept && new Rectangle(Point.Empty, ScaledSize).Contains(e.Location)) chip.RequestRemoval();
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new ClosePeer(this);
    }

    /// <inheritdoc/>
    protected override AccessibleObject CreateAccessibilityInstance() => new BodyPeer(this);

    private sealed class ClosePeer(CloseTarget owner) : ControlAccessibleObject(owner)
    {
        public override string? DefaultAction => (Owner?.Parent as Chip)?.RemoveText;
        public override void DoDefaultAction() => PerformAction(AccessibleActions.Invoke);
        public override AccessibleControlType ControlType => AccessibleControlType.Button;
        public override AccessibleRole Role => AccessibleRole.PushButton;
        public override AccessibleActions SupportedActions => Owner is { Visible: true, Enabled: true, IsDisposed: false,
            Parent: Chip { Available: true, HasClose: true, AccessibilityView: not AccessibilityView.Hidden } }
            ? AccessibleActions.Invoke | AccessibleActions.Focus : AccessibleActions.None;

        public override bool PerformAction(AccessibleActions action, object? parameter = null) =>
            parameter is null && SupportedActions != AccessibleActions.None && (action == AccessibleActions.Invoke
                ? Owner?.Parent is Chip chip && chip.RequestRemoval()
                : action == AccessibleActions.Focus && base.PerformAction(action));
    }

    private sealed class BodyPeer(Chip owner) : ControlAccessibleObject(owner)
    {
        private Chip? Target => Owner as Chip;
        public override string? DefaultAction => Target?.AccessibleDefaultActionDescription ?? Primary switch
        {
            AccessibleActions.Invoke => "Press",
            AccessibleActions.Select => "Select",
            AccessibleActions.Toggle => Target?.Checked == true ? "Uncheck" : "Check",
            _ => null
        };
        public override void DoDefaultAction() => PerformAction(Primary);
        public override AccessibleControlType ControlType => Target?.Kind switch
        {
            ChipKind.Action => AccessibleControlType.Button,
            ChipKind.Choice => AccessibleControlType.RadioButton,
            ChipKind.Filter => AccessibleControlType.CheckBox,
            _ => AccessibleControlType.Text
        };
        public override AccessibleRole Role => Target?.Kind switch
        {
            ChipKind.Action => AccessibleRole.PushButton,
            ChipKind.Choice => AccessibleRole.RadioButton,
            ChipKind.Filter => AccessibleRole.CheckButton,
            _ => AccessibleRole.StaticText
        };
        public override AccessibleStates State => base.State | (Target is { Checked: true } chip
            ? chip.Kind == ChipKind.Choice ? AccessibleStates.Selected | AccessibleStates.Checked : AccessibleStates.Checked : 0);
        private AccessibleActions Primary => Target?.Kind switch
        {
            ChipKind.Action => AccessibleActions.Invoke,
            ChipKind.Filter => AccessibleActions.Toggle,
            ChipKind.Choice => AccessibleActions.Select,
            _ => AccessibleActions.None
        };
        public override AccessibleActions SupportedActions =>
            Target is { Available: true, HasBody: true, Visible: true, AccessibilityView: not AccessibilityView.Hidden }
                ? Primary | AccessibleActions.Focus : AccessibleActions.None;
        public override bool PerformAction(AccessibleActions action, object? parameter = null) =>
            parameter is null && action != 0 && SupportedActions != 0 &&
            (action == Primary ? Target!.Activate() : action == AccessibleActions.Focus && base.PerformAction(action));

        protected override IEnumerable<AccessibleObject> GetAccessibilityChildren()
        {
            if (Target is { HasClose: true, Visible: true, IsDisposed: false } chip && chip.PathVisible)
                yield return chip.close.AccessibilityObject;
        }
    }
}
