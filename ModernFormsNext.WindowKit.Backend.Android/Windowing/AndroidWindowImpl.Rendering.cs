using ModernFormsNext.WindowKit.Backend.Android.Rendering;
using ModernFormsNext.WindowKit.Platform;

namespace ModernFormsNext.WindowKit.Backend.Android.Windowing;

internal partial class AndroidWindowImpl
{
    private long gpuEpoch;
    private Func<IGpuRenderTarget>? createDrawable;
    private AndroidGpuWindowTarget? gpuTarget;

    internal bool IsGpuRendering => gpuTarget is { IsDisposed: false };

    GpuTechnology IGpuRenderTargetProvider.PreferredTechnology => GpuTechnology.OpenGLES;

    bool IGpuRenderTargetProvider.Supports(GpuTechnology technology) =>
        technology == GpuTechnology.OpenGLES && !IsClosed;

    IGpuRenderTarget IGpuRenderTargetProvider.CreateTarget(GpuTechnology technology)
    {
        Verify();
        if (technology != GpuTechnology.OpenGLES)
            throw new GpuTargetException(GpuTargetFailure.UnsupportedConfiguration, "Android uses OpenGL ES.");
        return gpuTarget = new AndroidGpuWindowTarget(() => createDrawable?.Invoke(), Platform.VerifyAccess);
    }

    internal void AttachGpuPresentation(long epoch, Func<IGpuRenderTarget> create)
    {
        if (PresentationEpoch != epoch) return;
        if (createDrawable is not null && gpuEpoch != epoch) gpuTarget?.Detach();
        gpuEpoch = epoch;
        createDrawable = create;
    }

    internal void ReleaseGpuPresentation(long epoch)
    {
        if (gpuEpoch != epoch) return;
        createDrawable = null;
        gpuTarget?.Detach();
    }
}
