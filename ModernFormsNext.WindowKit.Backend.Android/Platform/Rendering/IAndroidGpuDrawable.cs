using ModernFormsNext.WindowKit.Platform;

namespace ModernFormsNext.WindowKit.Backend.Android.Rendering;

// Presentation telemetry belongs to the drawable. AndroidSkiaHostView owns the
// input, IME, accessibility and scheduling contracts for every renderer.
internal interface IAndroidGpuDrawable : IGpuRenderTarget
{
    AndroidGpuSwapObservation? LastSwap { get; }
    void ClearSwapObservation();
}

internal readonly record struct AndroidGpuSwapObservation(int Width, int Height, TimeSpan? CpuTime);
