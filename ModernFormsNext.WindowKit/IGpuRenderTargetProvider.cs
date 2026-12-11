using SkiaSharp;

namespace ModernFormsNext.WindowKit.Platform;

// A window feature that hands native target ownership to the existing shared frame adapter.
// The platform owns context affinity, backing, and presentation. WindowBase still owns painting.
// Other technologies can be added without exposing a handle or changing the control paint path.
internal interface IGpuRenderTargetProvider
{
    GpuTechnology PreferredTechnology { get; }
    bool Supports(GpuTechnology technology);
    IGpuRenderTarget CreateTarget(GpuTechnology technology);
}

internal enum GpuTechnology { OpenGL, OpenGLES, AngleD3D11, Vulkan, Direct3D12 }

internal interface IGpuRenderTarget : IDisposable
{
    // Null means the window is temporarily not drawable. An acquired canvas may only be
    // accessed by its UI thread between BeginFrame and EndFrame.
    GpuTargetFrame? BeginFrame();
    // Opt-in providers may borrow a complete context-owned image instead of the native drawable.
    GpuTargetFrame? BeginFrame(bool retainComposition) => BeginFrame();
    bool EndFrame(bool present);
}

internal readonly record struct GpuTargetFrame(SKCanvas Canvas, SKImageInfo ImageInfo, long Generation,
    string? DeviceName, string? Vendor, string? DriverVersion, bool PreservesPreviousFrame = false, IGpuCompositionTextures? CompositionTextures = null);

/// <summary>Supplies a synchronously borrowed GPU image for an active native frame.</summary>
internal interface IGpuCompositionTextures
{
    /// <summary>Try to reuse or upload the immutable CPU source. A null result keeps the raster source.</summary>
    SKImage? GetTexture(SKImage image);
}

internal enum GpuTargetFailure
{
    UnsupportedConfiguration,
    HardwareUnavailable,
    InitializationFailed,
    ContextLost,
    PresentationFailed,
    SurfaceLost
}

internal sealed class GpuTargetException(GpuTargetFailure failure, string message, Exception? inner = null,
    bool retryTarget = false)
    : InvalidOperationException(message, inner)
{
    internal GpuTargetFailure Failure { get; } = failure;
    internal bool CanRecreateTarget { get; } = retryTarget || failure == GpuTargetFailure.ContextLost;
}
