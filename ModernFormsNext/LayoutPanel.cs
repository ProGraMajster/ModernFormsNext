using System;
using System.ComponentModel;
using System.Drawing;
using ModernFormsNext.Layout;

namespace ModernFormsNext;

/// <summary>A nonvirtualizing panel whose layout strategy can change without replacing its children.</summary>
/// <remarks>Use on the UI thread. The built-in vertical stack uses authored sizes or preferred sizes
/// for AutoSize children. Strategies own placement instead of Dock and Anchor. Hidden children retain
/// their bounds. A callback that continually requests layout fails after eight attempts.</remarks>
/// <example><code>
/// var panel = new LayoutPanel { Spacing = 8, AutoScroll = true };
/// panel.Controls.Add (new Button { Text = "Open" });
/// panel.Controls.Add (new Button { Text = "Save" });
/// </code></example>
public sealed class LayoutPanel : Panel
{
    private const int PassLimit = 8;
    private static readonly Engine engine = new ();
    private static readonly StackStrategy stack = new ();
    private PanelLayoutStrategy? strategy;
    private int spacing;
    private bool measuring;
    private bool arranging;
    private bool callback;
    internal bool Restart { get; private set; }

    /// <summary>Creates a panel with a vertical stack and no spacing.</summary>
    public LayoutPanel () { }

    /// <summary>Gets or sets the application-owned strategy. Null selects the built-in vertical stack.</summary>
    /// <remarks>Replacement detaches the previous invalidation handler before requesting layout. A swap
    /// inside a callback discards its pending results. Exceptions propagate with the new strategy installed.
    /// Assign null to recover. Neither replacement nor disposal disposes a strategy.</remarks>
    [Browsable (false), DesignerSerializationVisibility (DesignerSerializationVisibility.Hidden)]
    public PanelLayoutStrategy? Strategy {
        get => strategy;
        set {
            ObjectDisposedException.ThrowIf (IsDisposed || Disposing, this);
            if (ReferenceEquals (strategy, value))
                return;
            if (strategy != null)
                strategy.Invalidated -= StrategyChanged;
            strategy = value;
            if (value != null)
                value.Invalidated += StrategyChanged;
            RequestLayout (nameof (Strategy));
        }
    }

    /// <summary>Gets or sets the logical gap between stacked children. Custom strategies may read it from the context.</summary>
    /// <value>Zero by default. A change requests layout.</value>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    [DefaultValue (0)]
    public int Spacing {
        get => spacing;
        set {
            ArgumentOutOfRangeException.ThrowIfNegative (value);
            if (spacing == value)
                return;
            spacing = value;
            RequestLayout (nameof (Spacing));
        }
    }

    /// <inheritdoc/>
    public override LayoutEngine LayoutEngine => engine;

    private void StrategyChanged (object? sender, EventArgs e)
    {
        if (ReferenceEquals (sender, strategy))
            RequestLayout (nameof (Strategy));
    }

    private void RequestLayout (string property)
    {
        if (arranging || measuring)
            Restart = true;
        else
            LayoutTransaction.DoLayout (this, this, property);
    }

    internal Size WithPadding (Size content)
    {
        var p = PresentationPadding;
        return new Size (checked (content.Width + p.Left + p.Right), checked (content.Height + p.Top + p.Bottom));
    }

    /// <summary>Measures the active strategy and includes padding and panel size constraints.</summary>
    /// <param name="proposedSize">Logical outer constraint. Zero means unconstrained on that axis.</param>
    /// <returns>Preferred logical outer size.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is negative.</exception>
    /// <exception cref="OverflowException">The padded result exceeds the logical coordinate range.</exception>
    /// <exception cref="InvalidOperationException">Recursive measurement or repeated invalidation prevents completion.</exception>
    public override Size GetPreferredSize (Size proposedSize)
    {
        if (IsDisposed || Disposing)
            return Size.Empty;
        if (measuring || arranging)
            throw new InvalidOperationException ("Cannot measure the panel from its own layout callback.");
        PanelLayoutContext.Validate (proposedSize);
        for (int pass = 0; pass < PassLimit; pass++) {
            Restart = false;
            var padding = WithPadding (Size.Empty);
            var available = new Size (Constraint (proposedSize.Width, padding.Width),
                                      Constraint (proposedSize.Height, padding.Height));
            var context = new PanelLayoutContext (this, false);
            measuring = true;
            try {
                var result = (strategy ?? stack).Measure (context, available);
                if (IsDisposed || Disposing)
                    return Size.Empty;
                if (!Restart && context.Current (this))
                    return ApplySizeConstraints (WithPadding (PanelLayoutContext.Validate (result)));
            } catch (PanelLayoutContext.RetiredChildException error) when (error.Context == context) {
                if (IsDisposed || Disposing)
                    return Size.Empty;
            } finally {
                context.Close ();
                context.ReleaseChildren ();
                measuring = false;
            }

            // Arrangement can itself replace the strategy. Drain the invalidation before
            // measuring again so the caller receives the size of the final strategy.
            if (pass + 1 < PassLimit)
                RequestLayout (nameof (Strategy));
        }
        throw Unstable ();

        static int Constraint (int size, int inset) => size == 0 ? 0 : Math.Max (1, size - inset);
    }

    /// <inheritdoc/>
    protected override void OnLayout (LayoutEventArgs e)
    {
        if (IsDisposed || Disposing)
            return;
        if (measuring || arranging) {
            Restart = true;
            return;
        }

        // ScrollableControl computes ranges after the engine publishes its extent. Reflow when
        // that introduces or removes chrome, including the second bar on a narrow viewport.
        for (int pass = 0; pass < PassLimit; pass++) {
            Restart = false;
            var before = DisplayRectangle;
            base.OnLayout (e);
            if (IsDisposed || Disposing || (!Restart && before == DisplayRectangle))
                return;
        }
        throw Unstable ();
    }

    private static InvalidOperationException Unstable ()
        => new ("Layout did not stabilize in eight passes. Correct the strategy or reset Strategy to null.");

    private bool ArrangeChildren ()
    {
        if (arranging || measuring)
            throw new InvalidOperationException ("Recursive strategy execution.");
        if (IsDisposed || Disposing)
            return false;
        var viewport = DisplayRectangle;
        var context = new PanelLayoutContext (this, true);
        arranging = true;
        try {
            callback = true;
            try {
                (strategy ?? stack).Arrange (context, new Size (Math.Max (0, viewport.Width), Math.Max (0, viewport.Height)));
            } catch (PanelLayoutContext.RetiredChildException error) when (error.Context == context) {
                Restart = true;
                return false;
            } finally {
                callback = false;
                context.Close ();
            }
            if (IsDisposed || Disposing)
                return false;
            if (Restart || !context.Current (this) || viewport != DisplayRectangle) {
                Restart = true;
                return false;
            }
            var extent = context.Apply (this, viewport);
            if (!context.Current (this))
                Restart = true;
            if (!Restart)
                CommonProperties.SetLayoutBounds (this, extent);
            return !Restart && AutoSize;
        } finally {
            context.ReleaseChildren ();
            arranging = false;
        }
    }

    /// <inheritdoc/>
    protected override void Dispose (bool disposing)
    {
        if (disposing && strategy != null) {
            strategy.Invalidated -= StrategyChanged;
            strategy = null;
        }
        base.Dispose (disposing);
    }

    private sealed class Engine : LayoutEngine
    {
        private protected override bool LayoutCore (IArrangedElement container, LayoutEventArgs args)
            => ((LayoutPanel)container).ArrangeChildren ();

        internal override Size GetPreferredSize (IArrangedElement container, Size proposedConstraints)
            => ((LayoutPanel)container).GetPreferredSize (proposedConstraints);

        internal override void ProcessSuspendedLayoutEventArgs (IArrangedElement container, LayoutEventArgs args)
        {
            var panel = (LayoutPanel)container;
            if (panel.callback || panel.measuring)
                panel.Restart = true;
        }
    }

    private sealed class StackStrategy : PanelLayoutStrategy
    {
        public override Size Measure (PanelLayoutContext context, Size availableSize)
            => Stack (context, availableSize.Width, false);

        public override void Arrange (PanelLayoutContext context, Size finalSize)
            => Stack (context, finalSize.Width, true);

        private static Size Stack (PanelLayoutContext context, int width, bool arrange)
        {
            var result = Size.Empty;
            for (int i = 0; i < context.Count; i++) {
                var child = context[i];
                var size = child.AutoSize ? context.Measure (child, new Size (width, 0))
                    : CommonProperties.GetSpecifiedBounds (child).Size;
                if (i > 0)
                    result.Height = checked (result.Height + context.Spacing);
                if (arrange)
                    context.Arrange (child, new Rectangle (0, result.Height, size.Width, size.Height));
                result.Width = Math.Max (result.Width, size.Width);
                result.Height = checked (result.Height + size.Height);
            }
            return result;
        }
    }
}
