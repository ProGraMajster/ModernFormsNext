using ModernFormsNext.WindowKit.Controls;
using ModernFormsNext.WindowKit.Platform;
using ModernFormsNext.WindowKit.Rendering;
using static ModernFormsNext.WindowKit.Backend.Windows.Win32.Interop.UnmanagedMethods;

namespace ModernFormsNext.WindowKit.Backend.Windows.Win32;

internal partial class WindowImpl
{
    private RenderResourceBudget.Owner? renderResourceOwner;

    private RenderResourceBudget.Owner GetRenderResourceOwner()
        => renderResourceOwner ??= RenderResourceBudget.Shared.CreateOwner();

    GpuTechnology IGpuRenderTargetProvider.PreferredTechnology => GpuTechnology.OpenGL;

    bool IGpuRenderTargetProvider.Supports(GpuTechnology technology)
        => (technology is GpuTechnology.OpenGL or GpuTechnology.AngleD3D11) && SupportsGpuClient();

    IGpuRenderTarget IGpuRenderTargetProvider.CreateTarget(GpuTechnology technology)
    {
        if (!((IGpuRenderTargetProvider)this).Supports(technology))
            throw new GpuTargetException(GpuTargetFailure.UnsupportedConfiguration,
                "The current HWND configuration does not support the requested hardware renderer.");
        _gpuTarget?.Dispose();
        return _gpuTarget = new WindowsGlRenderTarget(_hwnd, technology, SupportsGpuClient, () => RenderScaling, GetRenderResourceOwner);
    }

    // Managed decorations are painted inside an opaque client area with zero DWM
    // margins. Layered windows and extended native glass require another surface.
    private bool SupportsGpuClient() => _hwnd != IntPtr.Zero &&
        (!_isClientAreaExtended || _extendChromeHints == ExtendClientAreaChromeHints.NoChrome) &&
        TransparencyLevel == WindowTransparencyLevel.None &&
        (GetExtendedStyle() & WindowStyles.WS_EX_LAYERED) == 0;
}
