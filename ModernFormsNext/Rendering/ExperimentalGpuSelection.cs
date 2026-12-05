using ModernFormsNext.WindowKit.Platform;

namespace ModernFormsNext.Rendering;

// The window adapter resolves an explicit experimental engine and technology on a single
// form. The production selector still uses the platform feature and public rendering options.
internal enum GpuRenderingEngine { Ganesh, Graphite }

internal sealed record ExperimentalGpuSelection(GpuRenderingEngine Engine, GpuTechnology Technology,
    Func<ITopLevelImpl, IGpuRenderTargetProvider?> Provider);

internal readonly record struct ExperimentalGpuDiagnostics(GpuRenderingEngine RequestedEngine,
    GpuTechnology RequestedTechnology, GpuRenderingEngine? ActiveEngine, GpuTechnology? ActiveTechnology,
    RenderingFailureReason FailureReason, string? FailureDetails);
