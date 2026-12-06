using ModernFormsNext.WindowKit.Backend.Android.Rendering;
using ModernFormsNext.WindowKit.Platform;

namespace ModernFormsNext.WindowKit.Backend.Android.Windowing;

internal partial class AndroidWindowImpl
{
    private long gpuEpoch;
    private Func<GpuTechnology, IGpuRenderTarget>? createDrawable;
    private bool experimentalVulkan;
    private AndroidGpuWindowTarget? gpuTarget;

    internal bool IsGpuRendering => gpuTarget is { IsDisposed: false };

    GpuTechnology IGpuRenderTargetProvider.PreferredTechnology => GpuTechnology.OpenGLES;

    bool IGpuRenderTargetProvider.Supports(GpuTechnology technology) =>
        !IsClosed && (technology == GpuTechnology.OpenGLES || technology == GpuTechnology.Vulkan && experimentalVulkan);

    IGpuRenderTarget IGpuRenderTargetProvider.CreateTarget(GpuTechnology technology)
    {
        Verify();
        if (!((IGpuRenderTargetProvider)this).Supports(technology))
            throw new GpuTargetException(GpuTargetFailure.UnsupportedConfiguration, "The Android presentation does not offer this GPU technology.");
        return gpuTarget = new AndroidGpuWindowTarget(() => createDrawable?.Invoke(technology), Platform.VerifyAccess);
    }

    internal void AttachGpuPresentation(long epoch, Func<GpuTechnology, IGpuRenderTarget> create, bool offersVulkan)
    {
        if (PresentationEpoch != epoch) return;
        if (createDrawable is not null && gpuEpoch != epoch) gpuTarget?.Detach();
        gpuEpoch = epoch;
        createDrawable = create;
        experimentalVulkan = offersVulkan;
    }

    internal void ReleaseGpuPresentation(long epoch)
    {
        if (gpuEpoch != epoch) return;
        createDrawable = null;
        experimentalVulkan = false;
        gpuTarget?.Detach();
    }
}
