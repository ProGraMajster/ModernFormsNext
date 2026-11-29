using ModernFormsNext.WindowKit.Controls;
using ModernFormsNext.WindowKit.Platform;
using static ModernFormsNext.WindowKit.Backend.Windows.Win32.Interop.UnmanagedMethods;

namespace ModernFormsNext.WindowKit.Backend.Windows.Win32;

internal partial class WindowImpl
{
    GpuTechnology IGpuRenderTargetProvider.PreferredTechnology => GpuTechnology.OpenGL;

    bool IGpuRenderTargetProvider.Supports(GpuTechnology technology)
        => technology == GpuTechnology.OpenGL && SupportsWgl();

    IGpuRenderTarget IGpuRenderTargetProvider.CreateTarget(GpuTechnology technology)
    {
        if (technology != GpuTechnology.OpenGL || !SupportsWgl())
            throw new GpuTargetException(GpuTargetFailure.UnsupportedConfiguration,
                "The current HWND configuration does not support OpenGL rendering.");
        _wglTarget?.Dispose();
        return _wglTarget = new WglRenderTarget(_hwnd, SupportsWgl, () => RenderScaling);
    }

    // Managed decorations are painted inside an opaque client area with zero DWM
    // margins. Layered windows and extended native glass require another surface.
    private bool SupportsWgl() => _hwnd != IntPtr.Zero &&
        (!_isClientAreaExtended || _extendChromeHints == ExtendClientAreaChromeHints.NoChrome) &&
        TransparencyLevel == WindowTransparencyLevel.None &&
        (GetExtendedStyle() & WindowStyles.WS_EX_LAYERED) == 0;
}
