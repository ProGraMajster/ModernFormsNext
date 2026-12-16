using ModernFormsNext.WindowKit.Platform;
using ModernFormsNext.WindowKit.Threading;

namespace ModernFormsNext;

public abstract partial class WindowBase
{
    /// <summary>Reads the display facts currently reported for this window.</summary>
    /// <returns>A detached snapshot. Unavailable fields are null or <see cref="DisplayOrientation.Unknown"/>.</returns>
    /// <remarks>
    /// Call on the UI thread. A backend can leave these facts unavailable before native attachment,
    /// after detachment, or when the display cannot be resolved. Read again after the window moves
    /// or the platform changes its display configuration. This method does not change window scale or layout.
    /// </remarks>
    /// <example>
    /// <code>
    /// var display = form.GetDisplayCapabilities();
    /// if (display.Scaling is { } scale)
    ///     form.Text = $"Display scale: {scale:P0}";
    /// </code>
    /// </example>
    public WindowDisplayCapabilities GetDisplayCapabilities()
    {
        Dispatcher.UIThread.VerifyAccess();
        return !backendClosed &&
            window.TryGetFeature(typeof(WindowDisplayCapabilities)) is WindowDisplayCapabilities display
            ? display
            : default;
    }
}
