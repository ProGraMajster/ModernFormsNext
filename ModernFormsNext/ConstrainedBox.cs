using System.ComponentModel;
using System.Drawing;
using System.Runtime.CompilerServices;
using ModernFormsNext.Layout;

namespace ModernFormsNext;

/// <summary>Chooses a legal size near the scaled content target.</summary>
public enum ConstraintRounding
{
    /// <summary>Prefer the preceding multiple.</summary>
    Down,
    /// <summary>Prefer the closest multiple, resolving ties upward.</summary>
    Nearest,
    /// <summary>Prefer the following multiple.</summary>
    Up
}

/// <summary>Arranges one child in an aligned, optionally proportioned logical rectangle.</summary>
/// <remarks>
/// Configure on the UI thread. The host replaces child dock and anchor layout within its slot.
/// The normal Layout event precedes arrangement. Child bounds events observe the assigned geometry.
/// Removing or replacing content detaches it. Disposal follows the ordinary control tree.
/// </remarks>
/// <example><code>
/// var box = new ConstrainedBox { AspectRatio = new System.Drawing.Size(16, 9), Content = new Button() };
/// </code></example>
[DefaultProperty(nameof(Content))]
public sealed class ConstrainedBox : Control
{
    private Size ratio, increment, minimum, maximum;
    private double widthScale = 1, heightScale = 1;
    private ConstraintRounding rounding;
    private ContentAlignment alignment = ContentAlignment.MiddleCenter;

    /// <summary>Creates an empty, non-selectable host with centered, full-size content.</summary>
    public ConstrainedBox()
    {
        TabStop = false;
        SetControlBehavior(ControlBehaviors.Selectable, false);
    }

    /// <summary>Gets or replaces the sole child. Assignment reparents an existing control.</summary>
    /// <value>The attached control or null. Use null to detach without disposing.</value>
    /// <exception cref="ArgumentException">Assignment would create a parenting cycle.</exception>
    /// <remarks>A removal callback that disposes the host or reparents the incoming child supersedes this assignment.</remarks>
    /// <exception cref="ObjectDisposedException">The host or proposed child is disposed or disposing.</exception>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Control? Content
    {
        get => Controls.Count == 0 ? null : Controls[0];
        set {
            if (ReferenceEquals(Content, value)) return;
            if (value != null) ValidateChild(this, value);
            var source = value?.Parent;
            SuspendLayout();
            try {
                if (Content is { } old) Controls.Remove(old);
                // The removal event can dispose either control, supply replacement content
                // or assign the incoming child elsewhere. Preserve that newer ownership.
                if (value != null && !Disposing && !IsDisposed && !value.Disposing && !value.IsDisposed
                    && Content == null && value.Parent == source)
                    Controls.Add(value);
            }
            finally { ResumeLayout(); }
        }
    }

    private Control? Participant => Content is { } child && ((IArrangedElement)child).ParticipatesInLayout ? child : null;

    /// <summary>Gets the actual child bounds in host-relative logical pixels.</summary>
    /// <value>Empty when the host has no participating child.</value>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Rectangle ContentRectangle => Participant?.Bounds ?? Rectangle.Empty;

    /// <summary>Gets or sets the exact width to height proportion.</summary>
    /// <value>Two positive integers, or Size.Empty (default) for independent axes.</value>
    /// <exception cref="ArgumentOutOfRangeException">A nonempty pair has a nonpositive component.</exception>
    [DefaultValue(typeof(Size), "0, 0")]
    public Size AspectRatio
    {
        get => ratio;
        set {
            if (!value.IsEmpty && (value.Width <= 0 || value.Height <= 0))
                throw new ArgumentOutOfRangeException(nameof(value));
            Change(ref ratio, value);
        }
    }

    /// <summary>Gets or sets the target fraction of available width.</summary>
    /// <value>A finite value in (0, 1], default 1.</value>
    /// <exception cref="ArgumentOutOfRangeException">The fraction is outside the supported range.</exception>
    [DefaultValue(1d)]
    public double WidthScale { get => widthScale; set => Change(ref widthScale, Fraction(value)); }

    /// <summary>Gets or sets the target fraction of available height.</summary>
    /// <value>A finite value in (0, 1], default 1.</value>
    /// <exception cref="ArgumentOutOfRangeException">The fraction is outside the supported range.</exception>
    [DefaultValue(1d)]
    public double HeightScale { get => heightScale; set => Change(ref heightScale, Fraction(value)); }

    /// <summary>Gets or sets independent logical pixel multiples.</summary>
    /// <value>Zero disables an axis. Both axes default to zero.</value>
    /// <exception cref="ArgumentOutOfRangeException">A component is negative.</exception>
    [DefaultValue(typeof(Size), "0, 0")]
    public Size SizeIncrement { get => increment; set => Change(ref increment, NonNegative(value)); }

    /// <summary>Gets or sets preferred lower bounds inside the available slot.</summary>
    /// <value>Logical pixels, default zero on each axis. Available space and maximum take precedence.</value>
    /// <exception cref="ArgumentOutOfRangeException">A component is negative.</exception>
    [DefaultValue(typeof(Size), "0, 0")]
    public Size MinimumContentSize { get => minimum; set => Change(ref minimum, NonNegative(value)); }

    /// <summary>Gets or sets upper bounds on the child size.</summary>
    /// <value>Logical pixels, default zero (unbounded) on each axis. Child minimum takes precedence.</value>
    /// <exception cref="ArgumentOutOfRangeException">A component is negative.</exception>
    [DefaultValue(typeof(Size), "0, 0")]
    public Size MaximumContentSize { get => maximum; set => Change(ref maximum, NonNegative(value)); }

    /// <summary>Gets or sets the direction used to select a legal grid point.</summary>
    /// <value>Defaults to <see cref="ConstraintRounding.Down"/>. Hard limits always apply.</value>
    /// <exception cref="InvalidEnumArgumentException">The direction is undefined.</exception>
    [DefaultValue(ConstraintRounding.Down)]
    public ConstraintRounding Rounding { get => rounding; set => Change(ref rounding, Defined(value)); }

    /// <summary>Gets or sets physical alignment inside the padded area after margins.</summary>
    /// <value>MiddleCenter by default. Odd residual pixels go to the right or bottom.</value>
    /// <exception cref="InvalidEnumArgumentException">The alignment is undefined.</exception>
    [DefaultValue(ContentAlignment.MiddleCenter)]
    public ContentAlignment ContentAlignment { get => alignment; set => Change(ref alignment, Defined(value)); }

    /// <summary>Restores all content constraints and alignment in one layout transaction.</summary>
    /// <remarks>Retains the child, padding and inherited control properties.</remarks>
    public void ResetConstraints()
    {
        SuspendLayout();
        try {
            AspectRatio = SizeIncrement = MinimumContentSize = MaximumContentSize = Size.Empty;
            WidthScale = HeightScale = 1;
            Rounding = ConstraintRounding.Down;
            ContentAlignment = ContentAlignment.MiddleCenter;
        }
        finally { ResumeLayout(); }
    }

    private static T Defined<T>(T value) where T : struct, Enum =>
        Enum.IsDefined(value) ? value : throw new InvalidEnumArgumentException(nameof(value), Convert.ToInt32(value), typeof(T));

    private static double Fraction(double value) =>
        value is > 0 and <= 1 ? value : throw new ArgumentOutOfRangeException(nameof(value));

    private static Size NonNegative(Size value) =>
        value.Width >= 0 && value.Height >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));

    private void Change<T>(ref T field, T value, [CallerMemberName] string? property = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        LayoutTransaction.DoLayout(this, this, property);
    }

    private static void ValidateChild(Control owner, Control child)
    {
        ObjectDisposedException.ThrowIf(owner.IsDisposed || owner.Disposing, owner);
        ObjectDisposedException.ThrowIf(child.IsDisposed || child.Disposing, child);
        CheckParentingCycle(owner, child);
    }

    /// <inheritdoc/>
    protected override ControlCollection CreateControlsInstance() => new SingleChildCollection(this);

    private sealed class SingleChildCollection(Control owner) : ControlCollection(owner)
    {
        public override void Insert(int index, Control value)
        {
            ArgumentNullException.ThrowIfNull(value);
            ValidateChild(Owner, value);
            if (Count != 0 && this[0] != value) throw new InvalidOperationException("Replace the existing child through Content.");
            if ((uint)index > (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
            if (value.Parent is { } source && source != Owner) {
                // Detaching can run callbacks that populate this slot or redirect the child.
                // Recheck both assignments before the base collection inserts into its list.
                source.Controls.Remove(value);
                if (Count != 0 || value.Parent != null || value.IsDisposed || Owner.IsDisposed) return;
            }
            base.Insert(index, value);
        }

        public override void AddRange(params Control[] controls)
        {
            ArgumentNullException.ThrowIfNull(controls);
            if (controls.Length > 1) throw new InvalidOperationException("Only one child is supported.");
            base.AddRange(controls);
        }
    }

    /// <inheritdoc/>
    public override LayoutEngine LayoutEngine => Engine.Instance;

    private sealed class Engine : LayoutEngine
    {
        internal static readonly Engine Instance = new();

        private protected override bool LayoutCore(IArrangedElement container, LayoutEventArgs layoutEventArgs)
        {
            var host = (ConstrainedBox)container;
            if (host.Participant is { } child) host.Arrange(child);
            return host.AutoSize;
        }
    }

    private static int Limit(long value) => (int)Math.Clamp(value, 0, int.MaxValue);

    internal override Size GetPreferredSizeCore(Size proposedSize)
    {
        var child = Participant;
        var margin = child?.Margin ?? Padding.Empty;
        var padding = PresentationPadding;
        var border = CurrentStyle.Border;
        int dx = Limit((long)padding.Left + padding.Right + margin.Left + margin.Right + border.Left.GetWidth() + border.Right.GetWidth());
        int dy = Limit((long)padding.Top + padding.Bottom + margin.Top + margin.Bottom + border.Top.GetWidth() + border.Bottom.GetWidth());
        if (child == null) return new(dx, dy);

        // A zero proposal means unbounded to child controls, even when our actual slot ran out.
        static int Available(int proposal, int inset) => proposal == int.MaxValue ? int.MaxValue : Limit((long)proposal - inset);
        int w = Available(proposedSize.Width, dx), h = Available(proposedSize.Height, dy);
        // TableLayout.InflateColumns probes minimum width with (1, 0) before assigning
        // spare space to percent columns. Preserve the intrinsic request in that probe.
        // Actual cell bounds still constrain arrangement, including a one-pixel cell.
        if (AutoSize && Parent is TableLayoutPanel && proposedSize == new Size(1, int.MaxValue))
            w = int.MaxValue;
        static int Hint(int cap, double scale) => cap == int.MaxValue ? 0 : Math.Max(1, (int)ScaledTarget(cap, scale));
        var desired = child.GetPreferredSize(new(Hint(w, widthScale), Hint(h, heightScale)));
        var fit = Solve(child, w, h, desired);
        // Return the slot required by the content, so layout applies each fraction only once.
        static int Slot(int size, double scale, int cap)
        {
            double required = size / scale;
            if (required >= cap) return cap;
            int lower = (int)required;
            // Division can overshoot an exact whole slot (57 / .57). Only accept
            // the lower integer when it recreates the supplied fraction exactly.
            return lower > 0 && (double)size / lower == scale ? lower : (int)Math.Ceiling(required);
        }
        return new(Limit((long)dx + Slot(fit.Width, widthScale, w)), Limit((long)dy + Slot(fit.Height, heightScale, h)));
    }

    private static double ScaledTarget(int slot, double scale)
    {
        if (scale == 1 || slot == 0) return slot;
        double target = slot * scale;
        // Every integer grid boundary or nearest tie is a multiple of half a pixel.
        // Recover it only if the inverse ratio is exactly the caller's double.
        // A smaller slot or the adjacent representable scale must stay distinct.
        double boundary = Math.Round(target * 2) / 2;
        return boundary / slot == scale ? boundary : target;
    }

    private void Arrange(Control child)
    {
        var area = LogicalClientRectangle;
        var padding = PresentationPadding;
        var m = child.Margin;
        // Sum in 64 bits even when the four individual insets are valid Int32 values.
        int w = Limit((long)area.Width - padding.Left - padding.Right - m.Left - m.Right);
        int h = Limit((long)area.Height - padding.Top - padding.Bottom - m.Top - m.Bottom);
        var size = Solve(child, w, h, null);
        int x = alignment switch {
            ContentAlignment.TopLeft or ContentAlignment.MiddleLeft or ContentAlignment.BottomLeft => 0,
            ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight => w - size.Width,
            _ => (w - size.Width) / 2
        };
        int y = alignment switch {
            ContentAlignment.TopLeft or ContentAlignment.TopCenter or ContentAlignment.TopRight => 0,
            ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight => h - size.Height,
            _ => (h - size.Height) / 2
        };
        var bounds = new Rectangle(
            Limit((long)area.X + padding.Left + m.Left + Math.Max(0, x)),
            Limit((long)area.Y + padding.Top + m.Top + Math.Max(0, y)), size.Width, size.Height);
        if (child.Bounds != bounds) ((IArrangedElement)child).SetBounds(bounds, BoundsSpecified.None);
    }

    private Size Solve(Control child, int w, int h, Size? desired)
    {
        static int Max(int value) => value == 0 ? int.MaxValue : value;
        var min = child.MinimumSize;
        var max = child.MaximumSize;
        int right = Math.Max(min.Width, Math.Min(w, Math.Min(Max(max.Width), Max(maximum.Width))));
        int bottom = Math.Max(min.Height, Math.Min(h, Math.Min(Max(max.Height), Max(maximum.Height))));
        int left = Math.Min(right, Math.Max(min.Width, minimum.Width));
        int top = Math.Min(bottom, Math.Max(min.Height, minimum.Height));
        int sx = Math.Max(1, increment.Width), sy = Math.Max(1, increment.Height);
        double tx = desired?.Width ?? ScaledTarget(w, widthScale), ty = desired?.Height ?? ScaledTarget(h, heightScale);
        if (!ratio.IsEmpty) {
            int gcd = Gcd(ratio.Width, ratio.Height);
            int x = ratio.Width / gcd, y = ratio.Height / gcd;
            int first = Math.Max(Ceil(left, x), Ceil(top, y));
            int last = Math.Min(right / x, bottom / y);
            if (last >= Math.Max(1, first)) {
                // k*x and k*y must both land on their grids. The LCM fits in Int64.
                int a = sx / Gcd(sx, x), b = sy / Gcd(sy, y);
                long step = (long)(a / Gcd(a, b)) * b;
                double target = desired.HasValue ? Math.Ceiling(Math.Max(tx / x, ty / y)) : Math.Min(tx / x, ty / y);
                int k = Pick(target, first, last, step);
                return new(k * x, k * y);
            }
        }
        return new(Pick(tx, left, right, sx), Pick(ty, top, bottom, sy));
    }

    private int Pick(double target, int min, int max, long step)
    {
        // A grid without a positive solution is relaxed before sacrificing the ratio.
        if (step > max || Math.Max(1, Ceil(min, (int)step)) > max / step) step = 1;
        double units = target / step;
        double rounded = rounding switch {
            ConstraintRounding.Down => Math.Floor(units),
            ConstraintRounding.Up => Math.Ceiling(units),
            _ => Math.Round(units, MidpointRounding.AwayFromZero)
        };
        return (int)(Math.Clamp((long)rounded, Ceil(min, (int)step), max / step) * step);
    }

    private static int Ceil(int n, int d) => n / d + (n % d == 0 ? 0 : 1);

    private static int Gcd(int a, int b)
    {
        while (b != 0) (a, b) = (b, a % b);
        return a;
    }
}
