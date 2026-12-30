using System.Buffers;
using System.ComponentModel;
using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Layout;
using SkiaSharp;

namespace ModernFormsNext;

/// <summary>Chooses the initial decoration applied when <see cref="Card.Variant"/> changes.</summary>
public enum CardVariant
{
    /// <summary>Surface without an outline or shadow.</summary>
    Flat,
    /// <summary>One logical pixel outline and no shadow.</summary>
    Outlined,
    /// <summary>Surface with the shared outer shadow and no outline.</summary>
    Elevated
}

/// <summary>Groups ordinary child controls under an optional wrapping title, subtitle and leading image.</summary>
/// <remarks>
/// Use on the UI thread. <see cref="Control.Text"/> supplies the title. Add the body first and
/// dock a button or action panel to the bottom last. Children retain normal collection ownership,
/// tab order and input routing. No hidden header or action controls are required.
/// </remarks>
/// <example>
/// <code>
/// var card = new Card { Text = "Updates", Width = 320, Height = 180 };
/// card.Controls.Add(new Label { Text = "Ready", Dock = DockStyle.Fill });
/// card.Controls.Add(new Button { Text = "Install", Dock = DockStyle.Bottom });
/// </code>
/// </example>
public partial class Card : ScrollableControl
{
    private static readonly Drawing.Shadow Elevation = new(Color.FromArgb(70, Color.Black), 4, offsetY: 2);
    private CardVariant variant = CardVariant.Outlined;
    private string subtitle = string.Empty;
    private SKBitmap? image;
    private ControlStyle? hover;

    /// <summary>Creates a passive outlined card with twelve logical pixels of padding.</summary>
    public Card()
    {
        TabStop = false;
        SetControlBehavior(ControlBehaviors.Selectable, false);
        Style.Border.Width = 1;
        Style.Border.Radius = 10;
    }

    /// <inheritdoc/>
    protected override Padding DefaultPadding => new(12);

    /// <inheritdoc/>
    protected override Size DefaultSize => new(280, 160);

    /// <inheritdoc/>
    public override ControlStyle StyleHover => hover ??= new ControlStyle(Style);

    /// <summary>Gets or sets the surface preset. Defaults to <see cref="CardVariant.Outlined"/>.</summary>
    /// <remarks>Changing presets replaces the border width and shadow. Apply custom overrides afterwards.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is undefined.</exception>
    [DefaultValue(CardVariant.Outlined), Category("Appearance")]
    public CardVariant Variant
    {
        get => variant;
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            if (variant == value) return;
            variant = value;
            Style.Border.Width = value == CardVariant.Outlined ? 1 : 0;
            Shadow = value == CardVariant.Elevated ? Elevation : null;
            RefreshComposition(nameof(Variant));
        }
    }

    /// <summary>Gets or sets optional wrapping text below the title. Null is treated as empty.</summary>
    [DefaultValue(""), Category("Appearance")]
    public string Subtitle
    {
        get => subtitle;
        set
        {
            value ??= string.Empty;
            if (subtitle == value) return;
            subtitle = value;
            RefreshComposition(nameof(Subtitle));
            NotifyAccessibilityClients(AccessibleEvents.DescriptionChange);
        }
    }

    /// <summary>Gets or sets a borrowed leading icon or image. Null removes it.</summary>
    /// <remarks>Keep the bitmap alive while assigned. Replacing it or disposing the card never disposes it.</remarks>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public SKBitmap? LeadingImage
    {
        get => image;
        set
        {
            if (ReferenceEquals(value, image)) return;
            image = value;
            RefreshComposition(nameof(LeadingImage));
        }
    }

    /// <inheritdoc/>
    protected override void OnFontChanged(EventArgs e)
    {
        PerformLayout(this, PropertyNames.Font);
        base.OnFontChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnTextChanged(EventArgs e)
    {
        RefreshComposition(nameof(Text));
        base.OnTextChanged(e);
    }

    private void RefreshComposition(string property)
    {
        PerformLayout(this, property);
        LayoutTransaction.DoLayoutIf(AutoSize, Parent, this, property);
        Invalidate();
    }

    /// <summary>Gets or sets the minimum scrollable extent, including padding, in logical pixels.</summary>
    /// <value>Empty by default. A nonempty value only affects layout with <see cref="ScrollableControl.AutoScroll"/> enabled.</value>
    /// <exception cref="ArgumentOutOfRangeException">Either dimension is negative.</exception>
    [Category("Layout"), DefaultValue(typeof(Size), "0, 0")]
    public Size AutoScrollMinSize
    {
        get => ScrollMinimumSize;
        set
        {
            if (value.Width < 0 || value.Height < 0) throw new ArgumentOutOfRangeException(nameof(value));
            if (value == ScrollMinimumSize) return;
            ScrollMinimumSize = value;
            PerformLayout(this, nameof(AutoScrollMinSize));
            Invalidate();
        }
    }

    internal override int GetMinimumScrollHeight(int viewportWidth)
    {
        var padding = PresentationPadding;
        int width = Math.Max(viewportWidth, ScrollMinimumSize.Width) - padding.Horizontal;
        return MeasureHeader(width).Height + DockedHeight() + padding.Vertical;
    }

    // Scrollbar negotiation must not call application measurement recursively. Use the
    // requested Fill height rather than the size assigned by the last stretch operation.
    private int DockedHeight()
    {
        int rows = 0, fill = 0;
        foreach (var child in Controls)
        {
            if (child.IsDisposed || !child.DesiredVisibility) continue;
            if (child.Dock is DockStyle.Top or DockStyle.Bottom) rows += child.Height;
            if (child.Dock == DockStyle.Fill)
                fill = Math.Max(fill, Math.Max(child.MinimumSize.Height, CommonProperties.GetSpecifiedBounds(child).Height));
        }
        return rows + fill;
    }

    /// <inheritdoc/>
    protected override void OnScrollViewportChanged(EventArgs e)
    {
        base.OnScrollViewportChanged(e);
        // A header-only card has no displaced child to invalidate its old pixels.
        Invalidate();
    }

    /// <summary>Gets the padded, scrolled child layout area below the optional header, in logical units.</summary>
    public override Rectangle DisplayRectangle
    {
        get
        {
            var area = HeaderArea;
            int header = MeasureHeader(area.Width).Height;
            int body = Math.Max(0, area.Height - header);
            if (AutoScroll) body = Math.Max(body, DockedHeight());
            return new(area.X, area.Y + header, Math.Max(0, area.Width), body);
        }
    }

    /// <inheritdoc/>
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // Draw both layers in logical coordinates so the fill, header and outer shadow
        // have the same corner radius even at fractional scales.
        e.Canvas.Save();
        try
        {
            e.Canvas.Scale((float)Scaling);
            var bounds = new Rectangle(Point.Empty, Size);
            e.Canvas.DrawBackground(bounds, CurrentStyle, EffectiveBackgroundBrush);
            e.Canvas.DrawBorder(bounds, CurrentStyle, EffectiveBorderBrush);
        }
        finally { e.Canvas.Restore(); }
    }

    internal Rectangle HeaderArea
    {
        get
        {
            var area = base.DisplayRectangle;
            if (AutoScroll)
            {
                var padding = PresentationPadding;
                area.Width = Math.Max(area.Width, ScrollMinimumSize.Width - padding.Horizontal);
                area.Height = Math.Max(area.Height, ScrollMinimumSize.Height - padding.Vertical);
            }
            return area;
        }
    }

    internal readonly record struct Header(int Width, int Height, int Icon, int Indent, int TitleHeight, int SubtitleHeight);

    private readonly record struct HeaderKey(int Width, string Title, string Detail, bool Image,
        double Scale, SKTypeface Font, FontStyle Style, int Size, double LineHeight, double Spacing);
    private HeaderKey headerKey;
    private Header lastHeader;

    internal Header MeasureHeader(int width)
    {
        var heading = Text ?? string.Empty;
        if (image is null && heading.Length == 0 && subtitle.Length == 0) return default;
        width = Math.Max(1, width);
        var style = CurrentStyle;
        var key = new HeaderKey(width, heading, subtitle, image is not null, Scaling, style.GetFont(),
            style.GetFontStyle(), style.GetFontSize(), style.GetLineHeight(), style.GetLetterSpacing());
        if (key == headerKey) return lastHeader;
        bool hasText = heading.Length > 0 || subtitle.Length > 0;
        int icon = image is null ? 0 : Math.Min(40, hasText ? width / 3 : width);
        int indent = icon > 0 && hasText ? Math.Min(width - 1, icon + 8) : icon;
        int available = Math.Max(1, width - indent);
        // Keep the unbounded sentinel intact before subtracting an icon or scaling to pixels.
        int pixels = width == int.MaxValue ? int.MaxValue : Math.Max(1, LogicalToDeviceUnits(available));
        var limit = new Size(pixels, int.MaxValue);
        var title = TextMeasurer.MeasureText(heading, this, limit);
        var detail = TextMeasurer.MeasureText(subtitle, this, limit);
        int Logical(float extent) => (int)Math.Ceiling(extent / Scaling);
        int height = Math.Max(icon, Logical(title.Height) + Logical(detail.Height));
        headerKey = key;
        return lastHeader = new(indent + Logical(Math.Max(title.Width, detail.Width)), height + 8,
            icon, indent, Logical(title.Height), Logical(detail.Height));
    }

    /// <inheritdoc/>
    internal override Size GetPreferredSizeCore(Size proposedSize)
    {
        var padding = PresentationPadding;
        var border = CurrentStyle.Border;
        int horizontal = padding.Horizontal + border.Left.GetWidth() + border.Right.GetWidth();
        int vertical = padding.Vertical + border.Top.GetWidth() + border.Bottom.GetWidth();
        int width = proposedSize.Width == int.MaxValue ? int.MaxValue : Math.Max(1, proposedSize.Width - horizontal);
        int sides = 0, rows = 0, bodyWidth = 0, bodyHeight = 0;
        // Dock consumes space front to back. Use specified dimensions, never the previous
        // stretched Fill bounds, so AutoSize can shrink when a footer or body is removed.
        // GetPreferredSize is arbitrary application code. Keep the original order for this
        // pass without retaining children across calls. Reentrant additions join the next pass.
        bool Participates(Control child) => ReferenceEquals(child.Parent, this) &&
            !child.IsDisposed && !child.Disposing && child.DesiredVisibility;

        int count = Controls.Count;
        var children = ArrayPool<Control>.Shared.Rent(count);
        try
        {
            Controls.CopyTo(children, 0);
            for (int i = count - 1; i >= 0; i--)
            {
                var child = children[i];
                if (!Participates(child)) continue;
                var bounds = CommonProperties.GetSpecifiedBounds(child);
                var size = child.AutoSize
                    ? child.GetPreferredSize(new Size(width == int.MaxValue ? 0 : Math.Max(1, width - sides), 0))
                    : child.ApplySizeConstraints(bounds.Size);
                if (IsDisposed || Disposing) return Size.Empty;
                if (!Participates(child)) continue;
                if (child.Dock == DockStyle.None)
                {
                    size.Width += Math.Max(0, bounds.X - padding.Left - border.Left.GetWidth()) + child.Margin.Right;
                    size.Height += Math.Max(0, bounds.Y - padding.Top - border.Top.GetWidth()) + child.Margin.Bottom;
                }
                bodyWidth = Math.Max(bodyWidth, sides + size.Width);
                bodyHeight = Math.Max(bodyHeight, rows + size.Height);
                if (child.Dock is DockStyle.Top or DockStyle.Bottom) rows += size.Height;
                if (child.Dock is DockStyle.Left or DockStyle.Right) sides += size.Width;
            }
        }
        finally { ArrayPool<Control>.Shared.Return(children, clearArray: true); }
        var header = MeasureHeader(width);
        return new(horizontal + Math.Max(header.Width, bodyWidth), vertical + header.Height + bodyHeight);
    }
}
