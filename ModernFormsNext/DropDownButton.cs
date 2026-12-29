using System.ComponentModel;
using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Layout;
using SkiaSharp;

namespace ModernFormsNext;

/// <summary>Identifies what ended a <see cref="DropDownButton"/> menu session.</summary>
public enum DropDownCloseReason
{
    /// <summary>The application or an accessibility client collapsed the menu.</summary>
    Programmatic,
    /// <summary>The user pressed Escape.</summary>
    Escape,
    /// <summary>A menu item was chosen. Its Click and command follow dismissal.</summary>
    ItemClicked,
    /// <summary>The popup was dismissed externally, including outside input or deactivation.</summary>
    Dismissed,
    /// <summary>The menu was replaced or disposed.</summary>
    MenuChanged,
    /// <summary>The anchor became unavailable or changed parents.</summary>
    AnchorUnavailable
}

/// <summary>Describes a completed menu dismissal.</summary>
/// <param name="reason">The cause of dismissal.</param>
public sealed class DropDownClosedEventArgs(DropDownCloseReason reason) : EventArgs
{
    /// <summary>Gets the cause of dismissal.</summary>
    public DropDownCloseReason Reason { get; } = reason;
}

/// <summary>Opens a single menu from the entire button, including the chevron.</summary>
/// <remarks>
/// Use on the UI thread. Assign commands to menu items. The button borrows its menu and bitmap.
/// Click, tap, Enter, Space and Alt+Down request the same menu. Arrow keys highlight choices,
/// Enter or Space accepts one and Escape dismisses it. A popup needs a visible form.
/// </remarks>
/// <example><code>
/// var channels = new ContextMenu();
/// channels.Items.Add("Email", onClick: (_, _) =&gt; Console.WriteLine("Email"));
/// var send = new DropDownButton { Text = "Send", DropDownMenu = channels };
/// </code></example>
[DefaultProperty(nameof(Text)), DefaultEvent(nameof(DropDownOpening))]
public sealed class DropDownButton : Control
{
    private ContextMenu? menu;
    private Form? owner;
    private readonly List<Control> ancestors = [];
    private bool opening, closing, retiring;
    private DropDownCloseReason? requestedClose;
    private Keys pressed;
    private SKBitmap? image;
    private ContentAlignment contentAlignment = ContentAlignment.MiddleCenter;
    private bool showChevron = true, chevronAtStart;

    /// <summary>Creates a 120 by 32 logical pixel button without a menu.</summary>
    public DropDownButton()
    {
        SetControlBehavior(ControlBehaviors.Hoverable);
        SetControlBehavior(ControlBehaviors.InvalidateOnTextChanged);
        Padding = new Padding(6, 2, 6, 2);
        StyleOpen.Border.Width = 2;
    }

    /// <inheritdoc/>
    protected override Size DefaultSize => new(120, 32);

    /// <summary>Gets or sets the borrowed menu. Null (default) or no items prevents opening.</summary>
    /// <remarks>Replacement closes the current popup. Configure the menu in application code.</remarks>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ContextMenu? DropDownMenu
    {
        get => menu;
        set
        {
            if (menu == value || retiring) return;
            var previous = menu;
            menu = value;
            if (previous is not null) Close(previous, DropDownCloseReason.MenuChanged);
        }
    }

    /// <summary>Gets or sets an optional borrowed bitmap, drawn in a 16 logical pixel square. Changes repaint the content.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public SKBitmap? Image
    {
        get => image;
        set { if (image != value) { image = value; Invalidate(); } }
    }

    /// <summary>Gets or sets alignment of the image and text together. Defaults to centered. Changes repaint.</summary>
    /// <exception cref="InvalidEnumArgumentException">The alignment is undefined.</exception>
    [DefaultValue(ContentAlignment.MiddleCenter)]
    public ContentAlignment ContentAlignment
    {
        get => contentAlignment;
        set
        {
            SourceGenerated.EnumValidator.Validate(value);
            if (contentAlignment != value) { contentAlignment = value; Invalidate(); }
        }
    }

    /// <summary>Gets or sets whether to reserve and paint a chevron. Defaults to true.</summary>
    [DefaultValue(true)]
    public bool ShowChevron
    {
        get => showChevron;
        set { if (showChevron != value) { showChevron = value; Invalidate(); } }
    }

    /// <summary>Gets or sets whether the chevron precedes content. Defaults to false. Reading direction mirrors its side.</summary>
    [DefaultValue(false)]
    public bool ChevronAtStart
    {
        get => chevronAtStart;
        set { if (chevronAtStart != value) { chevronAtStart = value; Invalidate(); } }
    }

    /// <summary>Gets or sets whether the next popup prefers above the button. Defaults to false (below). The opposite side is used if it fits better.</summary>
    [DefaultValue(false)]
    public bool OpenAbove { get; set; }

    /// <summary>Gets or sets an offset for the next popup in logical pixels, positive right and down. Defaults to zero. Screen constraints apply last.</summary>
    public Point DropDownOffset { get; set; }

    /// <summary>Gets or sets whether the button sets a minimum width for the next popup. Defaults to true. False uses content width.</summary>
    [DefaultValue(true)]
    public bool MatchButtonWidth { get; set; } = true;

    /// <summary>Gets whether this button has opened a menu and has not yet received its dismissal.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsDropDownOpen { get; private set; }

    /// <summary>Occurs before presentation. Set <see cref="CancelEventArgs.Cancel"/> to veto this attempt.</summary>
    /// <remarks>Normal pointer-down focus handling may already have selected the button.</remarks>
    public event EventHandler<CancelEventArgs>? DropDownOpening;

    /// <summary>Occurs after a successful show with <see cref="IsDropDownOpen"/> true.</summary>
    public event EventHandler? DropDownOpened;

    /// <summary>Occurs once after dismissal and focus reconciliation, before a chosen item's Click.</summary>
    public event EventHandler<DropDownClosedEventArgs>? DropDownClosed;

    private bool Available(Form? form) => !retiring && !IsDisposed && !Disposing && CanSelect &&
        form is { Visible: true, InputBindingsClosed: false } && FindForm() == form;

    internal bool CanExpand => !opening && !closing && !IsDropDownOpen && Available(FindForm()) &&
        menu is { CanPresent: true, Enabled: true, Items.Count: > 0 };

    internal bool CanFinishOpening(MenuDropDown source, Form form) =>
        opening && owner == form && Available(form) && menu == source && source.Enabled && source.Items.Count > 0;

    /// <summary>Requests the current menu synchronously on the UI thread.</summary>
    /// <returns>True if still open on return. Unavailable, empty, canceled and nested requests return false.</returns>
    public bool ShowDropDown()
    {
        if (!CanExpand || menu is not { } source || FindForm() is not { } form) return false;
        opening = true;
        owner = form;
        // Observe the complete path, since moving a container does not change our direct parent.
        for (Control? current = this; current is not null; current = current.Parent)
        {
            ancestors.Add(current);
            current.ParentChanged += AnchorChanged;
        }
        form.VisibleChanged += AnchorChanged;
        try
        {
            var args = new CancelEventArgs();
            DropDownOpening?.Invoke(this, args);
            if (args.Cancel || !CanFinishOpening(source, form)) return false;
            Application.ClosePopups();
            if (!CanFinishOpening(source, form)) return false;
            Select();
            if (!Selected || !CanFinishOpening(source, form)) return false;
            source.Present(this, Point.Empty, this);
            if (source.AnchorButton != this || !source.Visible) return false;
            if (!CanFinishOpening(source, form))
            {
                source.Deactivate();
                return false;
            }
            IsDropDownOpen = true;
            UpdateState();
            if (IsDropDownOpen) DropDownOpened?.Invoke(this, EventArgs.Empty);
            return IsDropDownOpen;
        }
        finally
        {
            opening = false;
            if (!IsDropDownOpen) Detach();
        }
    }

    /// <summary>Closes this button's popup on the UI thread. Repeated calls are harmless.</summary>
    public void HideDropDown()
    {
        if (menu is not null) Close(menu, DropDownCloseReason.Programmatic);
    }

    private void AnchorChanged(object? sender, EventArgs e)
    {
        if (menu is not null) Close(menu, DropDownCloseReason.AnchorUnavailable);
    }

    private void Close(ContextMenu source, DropDownCloseReason reason)
    {
        // A hide or lifetime change during DropDownOpening also revokes the pending attempt.
        if (opening && !IsDropDownOpen) Detach();
        if (source.AnchorButton != this || !source.Visible || closing) return;
        requestedClose = reason;
        try { source.Deactivate(); }
        finally { requestedClose = null; }
    }

    internal void MenuHidden(MenuDropDown source, bool disposed)
    {
        var form = owner;
        Detach();
        if (!IsDropDownOpen) return;
        IsDropDownOpen = false;
        closing = true;
        try
        {
            var reason = requestedClose ?? (disposed ? DropDownCloseReason.MenuChanged :
                !Available(form) ? DropDownCloseReason.AnchorUnavailable :
                source.IsChoosing ? DropDownCloseReason.ItemClicked : DropDownCloseReason.Dismissed);
            bool restore = reason is DropDownCloseReason.Escape or DropDownCloseReason.Programmatic or DropDownCloseReason.ItemClicked;
            if (restore && Available(form)) Select();
            UpdateState();
            DropDownClosed?.Invoke(this, new(reason));
        }
        finally { closing = false; }
    }

    private void Detach()
    {
        if (owner is not null) owner.VisibleChanged -= AnchorChanged;
        owner = null;
        foreach (var control in ancestors) control.ParentChanged -= AnchorChanged;
        ancestors.Clear();
    }

    private void UpdateState()
    {
        // The backend may destroy owned popups after retiring the form's input surface
        // but before reporting the form's final Closed notification.
        if (retiring || IsDisposed || FindWindow()?.InputBindingsClosed != false) return;
        Invalidate();
        NotifyAccessibilityClients(AccessibleEvents.StateChange);
    }

    internal Point GetPopupLocation(Form form, Size logicalSize)
    {
        var origin = PointToScreen(Point.Empty);
        var screen = form.Screens.ScreenFromPoint(new(origin.X, origin.Y));
        var size = LogicalToDeviceUnits(logicalSize);
        // Compare both sides of the actual anchor before the backend constrains the popup.
        // Keep the addition wide so extreme application offsets cannot wrap across screens.
        long Scale(int value) => (long)Math.Round(value * Scaling, MidpointRounding.AwayFromZero);
        long x = origin.X + Scale(DropDownOffset.X);
        if (RightToLeft == RightToLeft.Yes) x += ScaledWidth - size.Width;
        long top = origin.Y + Scale(DropDownOffset.Y);
        long above = top - size.Height, below = top + ScaledHeight;
        long y = OpenAbove ? above : below;
        if (screen?.WorkingArea is { Width: > 0, Height: > 0 } area)
        {
            if (y < area.Y || y + size.Height > area.Bottom)
                y = top - area.Y > area.Bottom - below ? above : below;
            x = Math.Clamp(x, area.X, Math.Max(area.X, area.Right - size.Width));
            y = Math.Clamp(y, area.Y, Math.Max(area.Y, area.Bottom - size.Height));
        }
        return new((int)Math.Clamp(x, int.MinValue, int.MaxValue), (int)Math.Clamp(y, int.MinValue, int.MaxValue));
    }

    /// <inheritdoc/>
    protected override void OnClick(MouseEventArgs e)
    {
        var form = FindForm();
        base.OnClick(e);
        if (e.Button == MouseButtons.Left && Available(form)) ShowDropDown();
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || !Selected || !Available(FindForm())) return;
        if (e.KeyData == (Keys.Alt | Keys.Down))
        {
            e.Handled = true;
            ShowDropDown();
        }
        else if (e.KeyData is Keys.Space or Keys.Enter)
        {
            pressed = e.KeyData;
            e.Handled = true;
        }
        else if (IsDropDownOpen && menu is not null)
        {
            if (e.KeyData == Keys.Escape)
            {
                e.Handled = true;
                Close(menu, DropDownCloseReason.Escape);
            }
            else if (e.KeyData is Keys.Down or Keys.Up)
            {
                e.Handled = true;
                menu.MoveHighlight(e.KeyData == Keys.Down ? 1 : -1);
            }
        }
    }

    /// <inheritdoc/>
    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (pressed == Keys.None || pressed != e.KeyCode) return;
        pressed = Keys.None;
        if (e.Handled || !Selected || e.Modifiers != Keys.None) return;
        e.Handled = true;
        if (!IsDropDownOpen) ShowDropDown();
        else if (menu?.Items.FirstOrDefault(item => item.Hovered) is { } item)
            menu.ActivateItem(item, new(MouseButtons.Left, 1, 0, 0, Point.Empty));
    }

    /// <inheritdoc/>
    protected override void OnLostFocus(EventArgs e)
    {
        pressed = Keys.None;
        // Forced retirement clears focus before parent/visibility notifications. Let those
        // notifications identify anchor loss. A real destination (for example Tab) dismisses.
        try
        {
            if (IsDropDownOpen && menu is not null && GetFocusScope().Owner is not null)
                Close(menu, DropDownCloseReason.Dismissed);
        }
        finally { base.OnLostFocus(e); }
    }

    /// <inheritdoc/>
    protected override void OnEnabledChanged(EventArgs e)
    {
        if (!Enabled) AnchorChanged(this, e);
        base.OnEnabledChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e)
    {
        if (!Visible) AnchorChanged(this, e);
        base.OnVisibleChanged(e);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (!disposing) { base.Dispose(false); return; }
        if (retiring) return;
        retiring = true;
        try { AnchorChanged(this, EventArgs.Empty); }
        finally
        {
            Detach();
            menu = null;
            image = null;
            base.Dispose(true);
        }
    }

    /// <inheritdoc/>
    public override ControlStyle Style { get; } = new(Button.DefaultStyle);

    /// <inheritdoc/>
    public override ControlStyle StyleHover { get; } = new(Button.DefaultStyleHover);

    /// <summary>Gets the style used while expanded. Configure before opening or invalidate after editing it.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ControlStyle StyleOpen { get; } = new(Button.DefaultStyleHover);

    /// <inheritdoc/>
    public override ControlStyle CurrentStyle => IsDropDownOpen ? StyleOpen : base.CurrentStyle;

    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var bounds = PaddedClientRectangle;
        bool rtl = RightToLeft == RightToLeft.Yes;
        if (ShowChevron)
        {
            int width = Math.Min(bounds.Width, LogicalToDeviceUnits(18));
            bool left = ChevronAtStart != rtl;
            var glyph = new Rectangle(left ? bounds.Left : bounds.Right - width, bounds.Top, width, bounds.Height);
            if (width >= LogicalToDeviceUnits(8))
                ControlPaint.DrawArrowGlyph(e, glyph, Enabled ? CurrentStyle.GetForegroundColor() : Theme.ForegroundDisabledColor,
                    IsDropDownOpen ? ArrowDirection.Up : ArrowDirection.Down);
            bounds.Width -= width;
            if (left) bounds.X += width;
        }
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        int icon = Image is null ? 0 : Math.Min(LogicalToDeviceUnits(16), Math.Min(bounds.Width, bounds.Height));
        int gap = icon > 0 && !string.IsNullOrEmpty(Text) ? LogicalToDeviceUnits(4) : 0;
        var text = string.IsNullOrEmpty(Text) ? SKSize.Empty : TextMeasurer.MeasureText(Text, this);
        var content = LayoutUtils.Align(new Size(Math.Min(bounds.Width, icon + gap + (int)Math.Ceiling(text.Width)),
            Math.Min(bounds.Height, Math.Max(icon, (int)Math.Ceiling(text.Height)))), bounds, ContentAlignment);
        if (Image is not null && icon > 0)
        {
            e.Canvas.DrawBitmap(Image, new Rectangle(rtl ? content.Right - icon : content.Left,
                content.Top + (content.Height - icon) / 2, icon, icon), !Enabled);
            if (!rtl) content.X += icon + gap;
            content.Width -= icon + gap;
        }
        if (!string.IsNullOrEmpty(Text) && content.Width > 0)
            e.Canvas.DrawText(Text, content, this, rtl ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft, maxLines: 1, ellipsis: true);
    }

    /// <inheritdoc/>
    internal override void RenderFocusOverlay(PaintEventArgs e)
    {
        if (Selected && ShowFocusCues) e.Canvas.DrawFocusRectangle(ClientRectangle, LogicalToDeviceUnits(2));
    }
}
