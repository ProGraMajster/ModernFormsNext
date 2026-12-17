using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit.Platform;
using ModernFormsNext.WindowKit.Rendering;

namespace ModernFormsNext;

public abstract partial class WindowBase
{
    private CompositionSnapshotCache? compositionSnapshots;
    private long compositionSnapshotGeneration;
    private RenderResourceBudget.Owner? compositionResourceOwner;
    private (HardwareRenderingBackend? Backend, long? Generation, double Scale, CompositionSnapshotAdmission Admission, int EntryLimit, int? ObserverLimit) compositionTarget;

    internal CompositionSnapshotAdmission? CompositionSnapshotExperiment { get; set; }
    internal bool CompositionTextureCacheExperiment { get; set; } = true;
    internal int CompositionSnapshotEntryLimit { get; set; } = 8;
    internal int? CompositionSnapshotObserverLimit { get; set; }
    internal long CompositionSnapshotDiagnosticGeneration => compositionSnapshotGeneration;
    internal CompositionSnapshotMetrics? CompositionSnapshotsForDiagnostics => compositionSnapshots?.Metrics;
    internal CompositionSnapshotActivity? CompositionSnapshotActivityForDiagnostics => compositionSnapshots?.Activity;

    private CompositionSnapshotCache? PrepareCompositionSnapshots(IRenderFrame frame)
    {
        if (CompositionSnapshotExperiment is not { } admission || backendClosed) {
            ReleaseCompositionSnapshots();
            return null;
        }

        var rendering = frame.RenderInfo;
        if (rendering.ActiveMode != RenderingMode.Hardware) {
            ReleaseCompositionSnapshots();
            return null;
        }

        var target = (rendering.ActiveHardwareBackend, rendering.BackingGeneration, frame.Scale, admission,
            CompositionSnapshotEntryLimit, CompositionSnapshotObserverLimit);
        if (compositionTarget != target) {
            ReleaseCompositionSnapshots();
            compositionTarget = target;
        }

        if (compositionSnapshots is null) {
            compositionResourceOwner ??= window.TryGetFeature(typeof(RenderResourceBudget.Owner)) as RenderResourceBudget.Owner
                ?? RenderResourceBudget.Shared.CreateOwner();
            compositionSnapshotGeneration++;
            compositionSnapshots = new CompositionSnapshotCache(CompositionSnapshotEntryLimit,
                compositionResourceOwner.OpenGeneration(), admission, CompositionSnapshotObserverLimit);
        }
        return compositionSnapshots;
    }

    private void ReleaseCompositionSnapshots()
    {
        compositionSnapshots?.Dispose();
        compositionSnapshots = null;
    }

    /// <summary>Gets copied diagnostics for the rendering policy and the active renderer of this window.</summary>
    /// <remarks>Read on the UI thread. The property does not create a graphics context or render a frame.</remarks>
    public RenderingDiagnostics RenderingDiagnostics => renderSurface.Diagnostics;

    internal ExperimentalGpuDiagnostics? ExperimentalRenderingDiagnostics =>
        (renderSurface as GpuRenderingBackend.WindowSurface)?.ExperimentalDiagnostics;

    /// <summary>Gets availability of a rendering mode without initializing a renderer.</summary>
    /// <param name="mode">The requested software, hardware, or automatic mode.</param>
    /// <returns>The known availability for this window on its UI thread.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The mode is undefined.</exception>
    public RenderingAvailability GetRenderingModeAvailability(RenderingMode mode) => mode switch {
        RenderingMode.Auto or RenderingMode.Software => RenderingAvailability.Available,
        RenderingMode.Hardware => GetHardwareRenderingBackendAvailability(HardwareRenderingBackend.Auto),
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };

    /// <summary>Gets the availability of the selected rendering technology for the current window configuration.</summary>
    /// <param name="backend">A specific GPU technology or the platform's preferred candidate.</param>
    /// <returns>The known availability. A candidate that has yet to render reports <see cref="RenderingAvailability.NotProbed"/>.</returns>
    /// <remarks>
    /// Call on the UI thread. The query does not load a graphics driver or create a native surface.
    /// GPU selection inspects the platform's preferred hardware renderer.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The backend value is not defined.</exception>
    public RenderingAvailability GetHardwareRenderingBackendAvailability(HardwareRenderingBackend backend)
    {
        if (!Enum.IsDefined(backend)) throw new ArgumentOutOfRangeException(nameof(backend));
        if (renderSurface is GpuRenderingBackend.WindowSurface gpu) return gpu.GetAvailability(backend);
        var provider = window.TryGetFeature(typeof(IGpuRenderTargetProvider)) as IGpuRenderTargetProvider;
        return GpuRenderingBackend.SelectTechnology(backend, provider) is { } technology && provider?.Supports(technology) == true
            ? RenderingAvailability.NotProbed : RenderingAvailability.Unsupported;
    }

    /// <summary>Gets availability of a legacy rendering policy on the UI thread.</summary>
    /// <param name="backend">The legacy combined policy.</param>
    /// <returns>The known availability for this window.</returns>
    [Obsolete("Use GetRenderingModeAvailability or GetHardwareRenderingBackendAvailability.")]
    public RenderingAvailability GetRenderingBackendAvailability(RenderingBackend backend)
    {
        var selection = LegacyRenderingSelection.Resolve(backend);
        return selection.Mode == RenderingMode.Hardware
            ? GetHardwareRenderingBackendAvailability(selection.HardwareBackend)
            : GetRenderingModeAvailability(selection.Mode);
    }
}
