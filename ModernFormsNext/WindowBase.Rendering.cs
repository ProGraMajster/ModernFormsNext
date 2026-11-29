using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit.Platform;

namespace ModernFormsNext;

public abstract partial class WindowBase
{
    /// <summary>Gets copied diagnostics for the rendering policy and the active renderer of this window.</summary>
    /// <remarks>Read on the UI thread. The property does not create a graphics context or render a frame.</remarks>
    public RenderingDiagnostics RenderingDiagnostics => renderSurface.Diagnostics;

    /// <summary>Gets the availability of the selected rendering technology for the current window configuration.</summary>
    /// <param name="backend">A rendering policy or a concrete backend to inspect.</param>
    /// <returns>The known availability. A candidate that has yet to render reports <see cref="RenderingAvailability.NotProbed"/>.</returns>
    /// <remarks>
    /// Call on the UI thread. The query does not load a graphics driver or create a native surface.
    /// In this version, GPU selection and explicit OpenGL both choose the desktop OpenGL candidate.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The backend value is not defined.</exception>
    public RenderingAvailability GetRenderingBackendAvailability(RenderingBackend backend) => backend switch {
        RenderingBackend.Auto or RenderingBackend.Software => RenderingAvailability.Available,
        RenderingBackend.Gpu or RenderingBackend.OpenGL => renderSurface is GpuRenderingBackend.WindowSurface gpu
            ? gpu.Availability
            : window.TryGetFeature(typeof(IGpuRenderTargetProvider)) is IGpuRenderTargetProvider provider &&
              provider.Supports(GpuTechnology.OpenGL) ? RenderingAvailability.NotProbed : RenderingAvailability.Unsupported,
        _ => throw new ArgumentOutOfRangeException(nameof(backend))
    };
}
