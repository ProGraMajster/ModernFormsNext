using System.ComponentModel;
using ModernFormsNext.Accessibility;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;
using static ModernFormsNext.ControlCapture;

namespace ModernFormsNext;

public partial class Control
{
    /// <summary>Gets or sets whether this subtree must be excluded from runtime image export.</summary>
    /// <value>False locally by default. A descendant cannot override a protected ancestor.</value>
    /// <remarks>
    /// Set on the UI thread before assigning private data. A change revokes pending captures without
    /// changing layout or on-screen appearance. The current policy refuses the entire mounted host.
    /// This is not an operating-system screen protection or an access boundary against application code.
    /// </remarks>
    [DefaultValue(false), Category("Behavior")]
    public bool IsCaptureProtected
    {
        get;
        set
        {
            VerifyCaptureThread();
            if (field == value) return;
            Revoke();
            field = value;
        }
    }

    internal void VerifyCaptureThread()
    {
        if (focusThreadId != Environment.CurrentManagedThreadId)
            throw new InvalidOperationException("Capture requires the owning UI thread.");
    }

    internal virtual bool IsCaptureSurfaceRoot => false;

    // With a mask provider, MaskedTextBox applies the password character to the
    // provider itself and can leave the base TextBox password character empty.
    private bool CaptureProtected => IsCaptureProtected || this is TextBox { IsAccessibilitySensitive: true }
        or MaskedTextBox { UseSystemPasswordChar: true } or MaskedTextBox { PasswordChar: not '\0' };

    internal void CheckCapturePrivacy()
    {
        if (CaptureProtected)
            throw new Refusal(CaptureStatus.Protected);
        if (this is NativeViewHost) throw new Refusal(CaptureStatus.Unsupported);
        var peer = AccessibilityObject;
        if (peer.IsSensitive || (peer.State & AccessibleStates.Protected) != 0)
            throw new Refusal(CaptureStatus.Protected);
    }

    internal SKRectI CaptureViewport(CaptureFrame frame)
    {
        Control root = this;
        for (int depth = 0; root.parent is { } next; depth++)
        {
            if (depth >= 64) throw new Refusal(CaptureStatus.LimitExceeded);
            root = next;
        }

        if (!root.IsFocusRootAvailable || root == this || !root.IsCaptureSurfaceRoot && root is not ControlAdapter)
            throw new Refusal(CaptureStatus.Unavailable);
        if (root is ControlAdapter adapter)
        {
            var window = adapter.ParentForm;
            if (!window.Visible || window.window.TryGetFeature(typeof(IWindowHostPolicy)) is IWindowHostPolicy { IsHostManaged: true }
                && window.PlatformHandle.Handle == IntPtr.Zero)
                throw new Refusal(CaptureStatus.Unavailable);
        }

        // Check actual mounted children, including implicit chrome, before any painter or
        // intermediate bitmap. Hidden, clipped and overlapping islands are still boundaries.
        var mounted = new HashSet<Control>(ReferenceEqualityComparer.Instance);
        Inspect(root, 0, false);
        if (!mounted.Contains(this)) throw new Refusal(CaptureStatus.Unavailable);

        // Consult custom accessibility policy only after the bounded, callback-free tree walk.
        // Do not read text, patterns, values or virtual accessible children.
        foreach (var node in mounted)
        {
            frame.Check();
            node.CheckCapturePrivacy();
        }
        void Inspect(Control node, int depth, bool selected)
        {
            frame.Check();
            if (depth > 64 || mounted.Count >= 2048) throw new Refusal(CaptureStatus.LimitExceeded);
            if (!mounted.Add(node) || node.IsDisposed || node.Disposing || node.focusThreadId != focusThreadId)
                throw new Refusal(CaptureStatus.Unavailable);
            if (node.CaptureProtected)
                throw new Refusal(CaptureStatus.Protected);
            if (node is NativeViewHost) throw new Refusal(CaptureStatus.Unsupported);
            // These stock paths can generate document pages or change hit-test/layout
            // geometry during paint. Reject only in the selected subtree, before paint.
            selected |= ReferenceEquals(node, this);
            if (selected && node is PrintPreviewControl or DocumentViewer or DataGridView or LinkLabel
                or ListView or MenuBase or NavigationPane or Ribbon or TabStrip or TreeView or DateTimePickerCalendar)
                throw new Refusal(CaptureStatus.Unsupported);
            if (node.Properties.GetObject(s_controlsCollectionProperty) is not ControlCollection children) return;
            foreach (Control child in children.GetAllControls())
            {
                if (!ReferenceEquals(child.parent, node)) throw new Refusal(CaptureStatus.Stale);
                Inspect(child, depth + 1, selected);
            }
        }

        // Only translation preserves a rectangular source viewport along the ancestor chain.
        // Descendants still use the normal DrawBackBuffer transform and geometry clip.
        long x = 0, y = 0, left = 0, top = 0, right = ScaledWidth, bottom = ScaledHeight;
        for (Control? current = this; current != null; current = current.parent)
        {
            frame.Check();
            if (!current.Visible) throw new Refusal(CaptureStatus.Unavailable);
            if (current.HasRenderTransform || current.HasActiveLayoutTransition || current.HasDistinctPresentationBounds || current.ClipGeometry != null)
                throw new Refusal(CaptureStatus.Unsupported);
            if (current.IsCaptureSurfaceRoot) break;
            left = Math.Max(left, -x);
            top = Math.Max(top, -y);
            right = Math.Min(right, current.ScaledWidth - x);
            bottom = Math.Min(bottom, current.ScaledHeight - y);
            x += current.ScaledLeft;
            y += current.ScaledTop;
        }
        if (left >= right || top >= bottom) throw new Refusal(CaptureStatus.Unavailable);
        frame.Check();
        return new((int)left, (int)top, (int)right, (int)bottom);
    }
}
