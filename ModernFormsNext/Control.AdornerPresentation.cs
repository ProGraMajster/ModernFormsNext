using System.Drawing;
using ModernFormsNext.Accessibility;
using SkiaSharp;

namespace ModernFormsNext;

public partial class Control
{
    internal void UpdateAdornerAvailability(AdornerHandle registration)
    {
        bool available = Visible && Parent != null && HasAdornerPixels();
        if (registration != Registration || available == !BlocksDecorationInput) return;
        SetState(States.UnavailableAdorner, !available);
        if (!available)
        {
            try { RetireUnavailableFocus(); }
            finally
            {
                if (registration == Registration && BlocksDecorationInput && Capture)
                    CancelCapturedPointerInteractionsInSubtree();
            }
        }
        if (registration == Registration && available == !BlocksDecorationInput)
            Parent?.NotifyAccessibilityClients(AccessibleEvents.Reorder);
    }

    // Carry the surviving region up one real presentation transform at a time.
    // Rectangular translation/scale uses only value types. A rotation or geometry
    // clip needs an actual path so a hole cannot leave a keyboard-only action.
    private bool HasAdornerPixels()
    {
        RectangleF visible = new(0, 0, ScaledWidth, ScaledHeight);
        SKPath? region = null;
        try
        {
            for (Control? node = this; node != null; node = node.Parent)
            {
                if (node.IsDisposed || node.Disposing || !(node.EffectiveOpacity >= 1f / 255)) return false;
                Rectangle bounds = node != this && node is ScrollableControl { AutoScroll: true } scroll
                    ? scroll.NativeHostingViewport : new(0, 0, node.ScaledWidth, node.ScaledHeight);
                if (region == null)
                {
                    visible.Intersect(bounds);
                    if (!(visible.Width > 0 && visible.Height > 0)) return false;
                }
                else
                {
                    using var rectangle = RectanglePath(bounds);
                    if (!Intersect(region, rectangle)) return false;
                }
                if (node.GetGeometryClipPath() is { } clip)
                {
                    region ??= RectanglePath(visible);
                    if (!Intersect(region, clip)) return false;
                }
                if (node.Parent == null) break;
                if (region == null && node.EffectiveRotation == 0)
                {
                    visible = node.DamageToParent(visible);
                    continue;
                }
                region ??= RectanglePath(visible);
                var origin = node.ClientPointToParentPresentation(PointF.Empty);
                var x = node.ClientPointToParentPresentation(new PointF(1, 0));
                var y = node.ClientPointToParentPresentation(new PointF(0, 1));
                region.Transform(new SKMatrix(x.X - origin.X, y.X - origin.X, origin.X,
                    x.Y - origin.Y, y.Y - origin.Y, origin.Y, 0, 0, 1));
            }
            return true;
        }
        finally { region?.Dispose(); }

        static SKPath RectanglePath(RectangleF bounds)
        {
            using var builder = new SKPathBuilder();
            builder.AddRect(new SKRect(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom));
            return builder.Detach();
        }

        static bool Intersect(SKPath region, SKPath clip)
            => region.Op(clip, SKPathOp.Intersect, region) && !region.Bounds.IsEmpty;
    }
}
