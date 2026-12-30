using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.ExceptionServices;

namespace ModernFormsNext.Layout;

/// <summary>Measures and places the existing children of a <see cref="LayoutPanel"/> on its UI thread.</summary>
/// <remarks>Instances remain application-owned. Keep pass state local because multiple panels may share a strategy.
/// Do not change the control tree or set bounds directly during a callback.</remarks>
public abstract class PanelLayoutStrategy
{
    /// <summary>Initializes a strategy without attaching it to a panel.</summary>
    protected PanelLayoutStrategy () { }

    internal event EventHandler? Invalidated;

    /// <summary>Requests new measurement and arrangement on attached panels after a setting changes.</summary>
    /// <remarks>Call on the UI thread. Outside layout suspension this can invoke callbacks synchronously.
    /// All attached panels receive the request in subscription order before the first callback error is rethrown.</remarks>
    protected void InvalidateLayout ()
    {
        ExceptionDispatchInfo? failure = null;
        foreach (var notify in Delegate.EnumerateInvocationList (Invalidated)) {
            try {
                notify (this, EventArgs.Empty);
            } catch (Exception error) {
                // One panel's application code must not leave other users of the strategy stale.
                failure ??= ExceptionDispatchInfo.Capture (error);
            }
        }
        failure?.Throw ();
    }

    /// <summary>Computes the desired content size without changing child bounds.</summary>
    /// <param name="context">A measurement-only view valid for this call.</param>
    /// <param name="availableSize">Logical content constraint excluding padding. Zero denotes an unconstrained axis.</param>
    /// <returns>Nonnegative logical content size excluding padding, including any spacing.</returns>
    public abstract Size Measure (PanelLayoutContext context, Size availableSize);

    /// <summary>Stages one content-relative rectangle per participating child.</summary>
    /// <param name="context">An arrangement view valid for this call.</param>
    /// <param name="finalSize">Logical viewport excluding padding and visible scrollbars. Zero denotes no room.</param>
    public abstract void Arrange (PanelLayoutContext context, Size finalSize);
}

/// <summary>Provides callback-scoped access to visible, explicit children in collection order.</summary>
/// <remarks>All coordinates are logical pixels. The panel applies padding, scrolling and horizontal mirroring.
/// Use the control's Margin, AutoSize, Tag or application metadata to choose placement. Changes to Tag
/// alone do not request layout. Access after return throws <see cref="InvalidOperationException"/>.</remarks>
public sealed class PanelLayoutContext
{
    private LayoutPanel? owner;
    private readonly List<Control> children = new ();
    private readonly Dictionary<Control, Rectangle>? placements;
    private readonly int thread = Environment.CurrentManagedThreadId;

    internal PanelLayoutContext (LayoutPanel panel, bool arrange)
    {
        owner = panel;
        if (arrange)
            placements = new (panel.Controls.Count, ReferenceEqualityComparer.Instance);
        foreach (var child in panel.Controls)
            if (Participates (child))
                children.Add (child);
    }

    private static bool Participates (Control child)
        => !child.IsDisposed && !child.Disposing && ((IArrangedElement)child).ParticipatesInLayout;

    private LayoutPanel Owner => owner is not null && thread == Environment.CurrentManagedThreadId
        ? owner : throw new InvalidOperationException ("Use the context only during its layout callback.");

    /// <summary>Gets the number of participating children at the start of this callback.</summary>
    public int Count { get { _ = Owner; return children.Count; } }

    /// <summary>Gets a participating child with its existing metadata and bindings.</summary>
    /// <param name="index">Zero-based collection position among participating children.</param>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside the snapshot.</exception>
    public Control this[int index] {
        get {
            var panel = Owner;
            var child = children[index];
            if (child.Parent != panel || !Participates (child))
                throw new RetiredChildException (this);
            return child;
        }
    }

    /// <summary>Gets the panel's effective physical padding, already excluded from callback sizes.</summary>
    public Padding Padding => Owner.PresentationPadding;

    /// <summary>Gets the resolved horizontal direction. Supply rectangles from the leading edge in either direction.</summary>
    public RightToLeft RightToLeft => Owner.RightToLeft;

    /// <summary>Gets the panel's current logical gap for strategies that honor spacing.</summary>
    public int Spacing => Owner.Spacing;

    /// <summary>Measures a participating child using its preferred-size implementation.</summary>
    /// <param name="child">A child of this panel.</param>
    /// <param name="availableSize">Nonnegative logical constraint, with zero for an unconstrained axis.</param>
    /// <returns>The child's preferred size without margins.</returns>
    /// <exception cref="ArgumentException">The child is not participating or a dimension is negative.</exception>
    public Size Measure (Control child, Size availableSize)
    {
        ValidateChild (child);
        Validate (availableSize);
        return Validate (child.GetPreferredSize (availableSize));
    }

    /// <summary>Stages a rectangle without modifying the live tree until the callback succeeds.</summary>
    /// <param name="child">A participating child, once per arrangement.</param>
    /// <param name="bounds">Nonnegative leading and top offsets and size excluding any margin.</param>
    /// <exception cref="ArgumentException">The child is ineligible or a coordinate, size or edge is out of range.</exception>
    /// <exception cref="InvalidOperationException">Called outside arrangement or twice for one child.</exception>
    public void Arrange (Control child, Rectangle bounds)
    {
        ValidateChild (child);
        Validate (bounds.Size);
        if (bounds.X < 0 || bounds.Y < 0 || bounds.Right < 0 || bounds.Bottom < 0)
            throw new ArgumentOutOfRangeException (nameof (bounds));
        if (placements is null || !placements.TryAdd (child, bounds))
            throw new InvalidOperationException ("Arrange each child exactly once during arrangement.");
    }

    private void ValidateChild (Control child)
    {
        var panel = Owner;
        ArgumentNullException.ThrowIfNull (child);
        if (child.Parent == panel && Participates (child))
            return;

        // A strategy can cache a sibling before measuring another child. Only a member
        // of this snapshot can retire. A foreign argument remains an application error.
        foreach (var participant in children)
            if (ReferenceEquals (participant, child))
                throw new RetiredChildException (this);
        throw new ArgumentException ("Expected a participating child.", nameof (child));
    }

    internal static Size Validate (Size size)
    {
        if (size.Width < 0 || size.Height < 0)
            throw new ArgumentOutOfRangeException (nameof (size));
        return size;
    }

    // Catch only the marker for this particular pass, never a child or strategy exception.
    internal sealed class RetiredChildException (PanelLayoutContext context) : Exception
    {
        internal PanelLayoutContext Context { get; } = context;
    }

    internal void Close () => owner = null;

    internal void ReleaseChildren ()
    {
        // A consumer may keep the expired context. Drop both the snapshot and dictionary
        // keys after internal validation and placement, including failed or retried passes.
        children.Clear ();
        placements?.Clear ();
    }

    internal bool Current (LayoutPanel panel)
    {
        int index = 0;
        foreach (var child in panel.Controls)
            if (Participates (child) && (index == children.Count || children[index++] != child))
                return false;
        return index == children.Count;
    }

    internal Size Apply (LayoutPanel panel, Rectangle viewport)
    {
        if (placements!.Count != children.Count)
            throw new InvalidOperationException ("Every participating child needs a rectangle.");

        var extent = Size.Empty;
        foreach (var child in children) {
            var rect = placements[child];
            rect.Size = child.ApplySizeConstraints (rect.Size);
            extent.Width = Math.Max (extent.Width, checked (rect.X + rect.Width));
            extent.Height = Math.Max (extent.Height, checked (rect.Y + rect.Height));
            placements[child] = rect;
        }

        // Validate every translated edge before the first SetBounds can raise application events.
        panel.WithPadding (extent);
        foreach (var child in children) {
            var rect = placements[child];
            if (panel.RightToLeft == RightToLeft.Yes)
                rect.X = Math.Max (extent.Width, viewport.Width) - rect.Right;
            checked {
                rect.X += viewport.X;
                rect.Y += viewport.Y;
                _ = rect.X + rect.Width;
                _ = rect.Y + rect.Height;
            }
            placements[child] = rect;
        }

        foreach (var child in children) {
            if (panel.Restart || child.Parent != panel || !Participates (child))
                break;
            if (child.Bounds != placements[child])
                ((IArrangedElement)child).SetBounds (placements[child], BoundsSpecified.None);
        }
        return extent;
    }
}
