using System.ComponentModel;
using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Layout;
using ModernFormsNext.Rendering.Skia;
using SkiaSharp;
using Brush = ModernFormsNext.Drawing.Brush;

namespace ModernFormsNext;

/// <summary>Positions a divider caption along the logical reading axis.</summary>
public enum DividerAlignment
{
    /// <summary>At the start, or the top for vertical rules.</summary>
    Near,
    /// <summary>Halfway along the available span.</summary>
    Center,
    /// <summary>At the end, or the bottom for vertical rules.</summary>
    Far
}

/// <summary>Specifies the repeating pattern on each side of a divider caption.</summary>
public enum DividerDashStyle
{
    /// <summary>A continuous rule.</summary>
    Solid,
    /// <summary>Three thicknesses of ink followed by two blank thicknesses.</summary>
    Dash,
    /// <summary>One square followed by one blank square of the same size.</summary>
    Dot
}

/// <summary>Draws a horizontal or vertical section rule with an optional inline caption or control.</summary>
/// <remarks>
/// Configure on the UI thread. A bare rule passes pointer input through and has no accessibility
/// peer in the active tree. Set Text or AccessibleName for a readable section caption. This
/// does not set a native heading level or guarantee screen-reader heading navigation. A visible child
/// takes precedence over the caption and participates in normal keyboard navigation.
/// Dimensions are logical pixels unless specified otherwise. AutoSize uses the preferred length
/// as a minimum and reserves space for content, gaps, inset and padding.
/// </remarks>
/// <example><code>
/// var section = new Divider { Text = "Network", AutoSize = true, DesiredLength = 280 };
/// </code></example>
[Category("Controls"), Description("Separates sections with a rule and optional inline content.")]
public sealed class Divider : Control
{
    private Orientation orientation;
    private DividerAlignment alignment = DividerAlignment.Center;
    private DividerDashStyle dashStyle;
    private int inset, gap = 6, desiredLength = 120;
    private double thickness, offset = -1;
    private bool wrap;
    private bool hadVisibleContent;
    internal bool SlotCollapsed { get; private set; }
    private Brush? brush;
    private SKBitmap? image;
    private SKPaint? solidPaint;

    /// <summary>Initializes a transparent, non-selectable horizontal hairline.</summary>
    public Divider()
    {
        SetControlBehavior(ControlBehaviors.Transparent);
        SetControlBehavior(ControlBehaviors.Selectable | ControlBehaviors.ReceivesMouseEvents, false);
        TabStop = false;
        SetAutoSizeMode(AutoSizeMode.GrowAndShrink);
    }

    /// <summary>Gets the initial size of 120 by 24 logical pixels.</summary>
    protected override Size DefaultSize => new(120, 24);

    /// <summary>Gets or sets the rule axis. The default is horizontal. Captions remain upright.</summary>
    /// <exception cref="InvalidEnumArgumentException">The orientation is undefined.</exception>
    [Category("Layout"), DefaultValue(Orientation.Horizontal)]
    public Orientation Orientation
    {
        get => orientation;
        set => SetEnum(ref orientation, value, nameof(Orientation));
    }

    /// <summary>Gets or sets logical caption placement. Center is the default. Horizontal placement mirrors under RTL.</summary>
    /// <exception cref="InvalidEnumArgumentException">The alignment is undefined.</exception>
    [Category("Layout"), DefaultValue(DividerAlignment.Center)]
    public DividerAlignment Alignment
    {
        get => alignment;
        set => SetEnum(ref alignment, value, nameof(Alignment));
    }

    /// <summary>Gets or sets the pattern. Solid is the default.</summary>
    /// <exception cref="InvalidEnumArgumentException">The pattern is undefined.</exception>
    [Category("Appearance"), DefaultValue(DividerDashStyle.Solid)]
    public DividerDashStyle DashStyle
    {
        get => dashStyle;
        set => SetEnum(ref dashStyle, value, nameof(DashStyle));
    }

    /// <summary>Gets or sets the fraction of spare length before the caption, overriding Alignment.</summary>
    /// <value>Zero through one, or the default −1 to use Alignment.</value>
    /// <exception cref="ArgumentOutOfRangeException">The value is nonfinite or outside these choices.</exception>
    [Category("Layout"), DefaultValue(-1d)]
    public double Offset
    {
        get => offset;
        set
        {
            if (!double.IsFinite(value) || (value != -1 && value is < 0 or > 1))
                throw new ArgumentOutOfRangeException(nameof(value));
            if (offset == value) return;
            offset = value;
            RefreshLayout(nameof(Offset));
        }
    }

    /// <summary>Gets or sets the rule width in logical pixels. Zero (default) means exactly one device pixel.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is nonfinite or outside 0–65535.</exception>
    [Category("Appearance"), DefaultValue(0d)]
    public double Thickness
    {
        get => thickness;
        set
        {
            if (!double.IsFinite(value) || value is < 0 or > 65535)
                throw new ArgumentOutOfRangeException(nameof(value));
            if (thickness == value) return;
            thickness = value;
            RefreshLayout(nameof(Thickness));
        }
    }

    /// <summary>Gets or sets the borrowed rule brush. Null (default) uses the current foreground.</summary>
    /// <remarks>Brush changes invalidate painting. Replacing or disposing the divider releases subscriptions only.</remarks>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Brush? RuleBrush
    {
        get => brush;
        set => SetBrushField(ref brush, value);
    }

    /// <summary>Gets or sets the space at both ends in logical pixels. Default is zero.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside 0–65535.</exception>
    [Category("Layout"), DefaultValue(0)]
    public int Inset
    {
        get => inset;
        set => SetLength(ref inset, value, nameof(Inset));
    }

    /// <summary>Gets or sets clear space on each side of content in logical pixels. Default is six.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside 0–65535.</exception>
    [Category("Layout"), DefaultValue(6)]
    public int Gap
    {
        get => gap;
        set => SetLength(ref gap, value, nameof(Gap));
    }

    /// <summary>Gets or sets the preferred inner length in logical pixels. Default is 120. Fixed bounds use all available space.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside 0–65535.</exception>
    [Category("Layout"), DefaultValue(120)]
    public int DesiredLength
    {
        get => desiredLength;
        set => SetLength(ref desiredLength, value, nameof(DesiredLength));
    }

    /// <summary>Gets or sets whether a constrained caption wraps. False (default) trims with an ellipsis.</summary>
    [Category("Appearance"), DefaultValue(false)]
    public bool Wrap
    {
        get => wrap;
        set
        {
            if (wrap == value) return;
            wrap = value;
            RefreshLayout(nameof(Wrap));
        }
    }

    /// <summary>Gets or sets a borrowed bitmap before the text. Null (default) removes the icon.</summary>
    /// <remarks>Each source pixel occupies one logical pixel. Invalidate after in-place edits and detach before disposing.</remarks>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public SKBitmap? Image
    {
        get => image;
        set
        {
            if (ReferenceEquals(value, image)) return;
            image = value;
            RefreshLayout(nameof(Image));
        }
    }

    /// <summary>Gets or sets the sole hosted control. Null (default) or hidden content shows the caption instead.</summary>
    /// <remarks>
    /// Replacement removes the previous child without disposing it, then adds the new child through
    /// Controls. A slot with zero width or height temporarily hides its child and retires focus.
    /// Expanding the slot preserves authored visibility and does not reclaim focus.
    /// Normal parent and focus events run synchronously. Observer exceptions propagate
    /// without rollback. The collection always determines the current value. Disposal owns the attached child.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">The divider or new child is disposed.</exception>
    /// <exception cref="ArgumentException">The assignment would create a parenting cycle.</exception>
    /// <exception cref="InvalidOperationException">A child collection mutation is already in progress.</exception>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Control? Content
    {
        get => HasChildren ? Controls[0] : null;
        set
        {
            ObjectDisposedException.ThrowIf(IsDisposed || Disposing, this);
            if (ReferenceEquals(value, Content)) return;
            if (value != null) ValidateChild(value);
            if (Content is { } previous) Controls.Remove(previous);
            if (value != null) Controls.Add(value);
        }
    }

    private void ValidateChild(Control child)
    {
        ObjectDisposedException.ThrowIf(IsDisposed || Disposing, this);
        ObjectDisposedException.ThrowIf(child.IsDisposed || child.Disposing, child);
        CheckParentingCycle(this, child);
    }

    /// <inheritdoc/>
    protected override ControlCollection CreateControlsInstance() => new Slot(this);

    private sealed class Slot(Divider owner) : ControlCollection(owner)
    {
        private bool changing;

        private void ChildDisposed(object? sender, EventArgs e)
        {
            if (!changing && !owner.Disposing && !owner.IsDisposed && sender is Control child && child.Parent == owner)
                Remove(child);
        }

        public override void Insert(int index, Control value)
        {
            owner.ValidateChild(value);
            if (changing || Count != 0)
                throw new InvalidOperationException("Replace the single child through Divider.Content outside collection callbacks.");
            changing = true;
            try { base.Insert(index, value); }
            finally
            {
                // AssignParent or ControlAdded callbacks can throw after the collection committed.
                // Follow the actual slot even when ordinary completion events did not run.
                if (owner.Content == value) value.Disposed += ChildDisposed;
                Finish();
            }
        }

        public override bool Remove(Control value)
        {
            if (changing) throw new InvalidOperationException("Nested divider content mutation.");
            changing = true;
            try { return base.Remove(value); }
            finally
            {
                if (value != null && owner.Content != value) value.Disposed -= ChildDisposed;
                Finish();
            }
        }

        private void Finish()
        {
            try
            {
                if (!owner.Disposing && !owner.IsDisposed)
                {
                    owner.RefreshLayout(nameof(Content));
                    owner.Parent?.NotifyAccessibilityClients(AccessibleEvents.Reorder);
                }
            }
            finally
            {
                changing = false;
                if (!owner.Disposing && !owner.IsDisposed && owner.Content is { IsDisposed: true } retired)
                    Remove(retired);
            }
        }
    }

    private void SetEnum<T>(ref T field, T value, string property) where T : struct, Enum
    {
        if (!Enum.IsDefined(value))
            throw new InvalidEnumArgumentException(nameof(value), Convert.ToInt32(value), typeof(T));
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        RefreshLayout(property);
    }

    private void SetLength(ref int field, int value, string property)
    {
        if (value is < 0 or > 65535) throw new ArgumentOutOfRangeException(nameof(value));
        if (field == value) return;
        field = value;
        RefreshLayout(property);
    }

    private void RefreshLayout(string property)
    {
        CommonProperties.xClearPreferredSizeCache(this);
        PerformLayout(this, property);
        LayoutTransaction.DoLayoutIf(AutoSize, Parent, this, property);
        Invalidate();
    }

    /// <inheritdoc/>
    protected override void OnTextChanged(EventArgs e)
    {
        RefreshLayout(nameof(Text));
        Parent?.NotifyAccessibilityClients(AccessibleEvents.Reorder);
        base.OnTextChanged(e);
    }

    /// <inheritdoc/>
    protected internal override void OnThemeChanged(EventArgs e)
    {
        base.OnThemeChanged(e);
        RefreshLayout(PropertyNames.Font);
    }

    // Effective Visible is false for every unmounted control. Measure the local visibility
    // selection so a parent can query the right preferred size before it attaches the tree.
    internal Control? VisibleContent => Content is { IsDisposed: false, DesiredVisibility: true } child ? child : null;
    internal AccessibilityView DefaultView =>
        VisibleContent is { } child && child.AccessibilityObject.View != AccessibilityView.Hidden
            ? AccessibilityView.Control
            : !string.IsNullOrWhiteSpace(AccessibleName ?? (VisibleContent == null ? Text : null))
                ? AccessibilityView.Content : AccessibilityView.Hidden;

    /// <summary>Gets the layout engine that arranges the sole child in the caption slot.</summary>
    public override LayoutEngine LayoutEngine => DividerLayout.Instance;

    private sealed class DividerLayout : LayoutEngine
    {
        internal static readonly DividerLayout Instance = new();

        public override bool Layout(object container, LayoutEventArgs layoutEventArgs)
        {
            var owner = (Divider)container;
            var child = owner.VisibleContent;
            var bounds = child == null ? Rectangle.Empty :
                owner.Place(owner.LogicalPaddedClientRectangle, ChildSize(child), owner.inset);
            bool collapsed = child != null && (bounds.Width == 0 || bounds.Height == 0);
            bool slotChanged = owner.SlotCollapsed != collapsed;
            bool projectionChanged = owner.hadVisibleContent != (child != null) || slotChanged;
            owner.hadVisibleContent = child != null;
            owner.SlotCollapsed = collapsed;
            owner.SetControlBehavior(ControlBehaviors.ReceivesMouseEvents, child != null && !collapsed);
            if (child != null)
            {
                ((IArrangedElement)child).SetBounds(bounds, BoundsSpecified.None);
                // Do not write Visible or TabStop. Either may be edited while the slot is
                // collapsed. Retire the complete subtree through the existing focus scope.
                if (slotChanged && child.Parent == owner) child.OnDividerSlotVisibilityChanged();
            }
            if (projectionChanged)
            {
                owner.NotifyAccessibilityClients(AccessibleEvents.Reorder);
                owner.Parent?.NotifyAccessibilityClients(AccessibleEvents.Reorder);
            }
            owner.Invalidate();
            return owner.AutoSize && layoutEventArgs.AffectedControl != owner;
        }
    }

    // Use authored size for fixed children so a temporarily narrow host cannot erase it.
    private static Size ChildSize(Control child) => child.AutoSize ? child.PreferredSize : CommonProperties.GetSpecifiedBounds(child).Size;
    private bool Horizontal => orientation == Orientation.Horizontal;
    private bool HasText => !string.IsNullOrWhiteSpace(Text);
    private int IconGap => image != null && HasText ? LogicalToDeviceUnits(4) : 0;

    private Size CaptionSize(int width)
    {
        int w = image == null ? 0 : LogicalToDeviceUnits(image.Width) + IconGap;
        int h = image == null ? 0 : LogicalToDeviceUnits(image.Height);
        if (!HasText) return new(w, h);
        var style = CurrentStyle;
        var block = TextMeasurer.CreateTextBlock(Text, style.GetFont(), LogicalToDeviceUnits(style.GetFontSize()),
            new Size(wrap ? Math.Max(1, width - w) : int.MaxValue, int.MaxValue),
            maxLines: wrap ? null : 1, fontStyle: style.GetFontStyle(), lineHeight: style.GetLineHeight(),
            letterSpacing: TextMeasurer.GetDeviceLetterSpacing(this));
        return new(w + (int)Math.Ceiling(block.MeasuredWidth), Math.Max(h, (int)Math.Ceiling(block.MeasuredHeight)));
    }

    /// <inheritdoc/>
    internal override Size GetPreferredSizeCore(Size proposedSize)
    {
        var padding = Padding.Size;
        int width = Math.Max(1, proposedSize.Width - padding.Width - (Horizontal ? 2 * inset : 0));
        Size content;
        if (VisibleContent is { } child) content = ChildSize(child);
        else
        {
            var pixels = CaptionSize((int)Math.Min(int.MaxValue, width * Scaling));
            content = new((int)Math.Ceiling(pixels.Width / Scaling), (int)Math.Ceiling(pixels.Height / Scaling));
        }
        int length = Math.Max(desiredLength, (Horizontal ? content.Width : content.Height) + 2 * inset + (content.IsEmpty ? 0 : 2 * gap));
        int breadth = Math.Max(Math.Max(1, (int)Math.Ceiling(thickness)), Horizontal ? content.Height : content.Width);
        return padding + (Horizontal ? new Size(length, breadth) : new Size(breadth, length));
    }

    private Rectangle Place(Rectangle area, Size size, int margin)
    {
        int span = Horizontal ? area.Width : area.Height;
        margin = Math.Min(margin, span / 2);
        int available = span - 2 * margin;
        int length = Math.Clamp(Horizontal ? size.Width : size.Height, 0, available);
        int breadth = Math.Clamp(Horizontal ? size.Height : size.Width, 0, Horizontal ? area.Height : area.Width);
        double fraction = offset >= 0 ? offset : (int)alignment * .5;
        int start = margin + (int)Math.Round((available - length) * fraction);
        if (Horizontal && RightToLeft == RightToLeft.Yes) start = span - length - start;
        return Horizontal
            ? new(area.Left + start, area.Top + (area.Height - breadth) / 2, length, breadth)
            : new(area.Left + (area.Width - breadth) / 2, area.Top + start, breadth, length);
    }

    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e)
    {
        var area = PaddedClientRectangle;
        if (area.Width <= 0 || area.Height <= 0) return;
        var child = VisibleContent;
        int margin = LogicalToDeviceUnits(inset);
        Rectangle caption = child?.ScaledBounds ?? Place(area, CaptionSize(Math.Max(1, area.Width - (Horizontal ? 2 * margin : 0))), margin);
        int save = e.Canvas.Save();
        try
        {
            e.Canvas.ClipRect(new SKRect(area.Left, area.Top, area.Right, area.Bottom));
            DrawRule(e.Canvas, area, caption, margin);
            if (child != null) base.OnPaint(e);
            else if (caption.Width > 0 && caption.Height > 0)
            {
                e.Canvas.ClipRect(new SKRect(caption.Left, caption.Top, caption.Right, caption.Bottom));
                if (image != null)
                {
                    bool rtl = RightToLeft == RightToLeft.Yes;
                    int w = LogicalToDeviceUnits(image.Width), h = LogicalToDeviceUnits(image.Height);
                    e.Canvas.DrawBitmap(image, new Rectangle(rtl ? caption.Right - w : caption.Left,
                        caption.Top + (caption.Height - h) / 2, w, h), !Enabled);
                    if (!rtl) caption.X += w + IconGap;
                    caption.Width -= w + IconGap;
                }
                if (HasText && caption.Width > 0)
                    e.Canvas.DrawText(Text, caption, this, ContentAlignment.MiddleCenter, maxLines: wrap ? null : 1, ellipsis: !wrap);
            }
        }
        finally { e.Canvas.RestoreToCount(save); }
    }

    private void DrawRule(SKCanvas canvas, Rectangle area, Rectangle caption, int margin)
    {
        int start = (Horizontal ? area.Left : area.Top) + margin;
        int end = (Horizontal ? area.Right : area.Bottom) - margin;
        if (end <= start) return;

        // Buffers are already in device coordinates. Integer rectangle edges avoid fractional
        // stroke centers and a second DPI transform, including in nested, odd-sized hosts.
        int breadth = Horizontal ? area.Height : area.Width;
        int ink = Math.Clamp((int)Math.Round(thickness * Scaling), 1, breadth);
        int cross = (Horizontal ? area.Top : area.Left) + (breadth - ink) / 2;
        var solid = brush as Drawing.SolidColorBrush;
        using var custom = solid != null ? null : SkiaBrushPaintFactory.Create(brush,
            new SKRect(area.Left, area.Top, area.Right, area.Bottom), SKPaintStyle.Fill);
        if (brush != null && solid == null && custom == null) return;
        var paint = custom?.Paint ?? (solidPaint ??= new SKPaint());
        paint.IsAntialias = false;
        if (custom == null) paint.Color = solid == null ? CurrentStyle.GetForegroundColor()
            : SkiaBrushFactory.ApplyOpacity(solid.Color, solid.Opacity);

        if (caption.Width <= 0 || caption.Height <= 0) Segment(start, end);
        else
        {
            int space = LogicalToDeviceUnits(gap);
            Segment(start, Math.Min(end, (Horizontal ? caption.Left : caption.Top) - space));
            Segment(Math.Max(start, (Horizontal ? caption.Right : caption.Bottom) + space), end);
        }

        void Segment(int from, int to)
        {
            int run = dashStyle switch { DividerDashStyle.Dash => 3 * ink, DividerDashStyle.Dot => ink, _ => to - from };
            int skip = dashStyle == DividerDashStyle.Dash ? 2 * ink : ink;
            while (from < to)
            {
                int length = Math.Min(run, to - from);
                if (Horizontal) canvas.DrawRect(from, cross, length, ink, paint);
                else canvas.DrawRect(cross, from, ink, length, paint);
                from += length + skip;
            }
        }
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            solidPaint?.Dispose();
            solidPaint = null;
            image = null;
            brush = null;
        }
        base.Dispose(disposing);
    }
}
