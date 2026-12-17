using ModernFormsNext.WindowKit.Platform;

namespace ModernFormsNext.GpuQualification;

internal enum FaultPoint { None, Initialize, Present, Resize, Drawable }

internal sealed class Direct3D12Qualification(bool debug, FaultPoint fault, bool simulateRemoval, bool intel = false)
{
    internal sealed record Frame(long Generation, int BufferIndex, int Width, int Height, double Scale,
        uint State, bool FlushSucceeded, bool SemaphoresScheduled, bool Submitted, int PresentHResult, ulong Fence);

    internal List<Frame> Frames { get; } = [];
    internal List<FrameworkFrameObservation> VisibleFrames { get; } = [];
    internal List<string> DebugMessages { get; } = [];
    internal List<string> RetirementDiagnostics { get; } = [];
    internal string? DeviceName { get; set; }
    internal bool Debug => debug;
    internal bool Intel => intel;
    internal bool FaultArmed { get; set; } = fault == FaultPoint.Initialize;
    internal int DebugErrors { get; set; }
    internal long LastGeneration { get; set; }
    internal int TargetAttempts { get; set; }
    internal int InjectedFailures { get; private set; }
    internal int ActualDeviceRemovals { get; set; }
    internal int InitializedSessions { get; set; }
    internal int RetainedSessions { get; set; }
    internal int RetiredSessions { get; set; }

    internal void Inject(FaultPoint point)
    {
        if (!FaultArmed || fault != point) return;
        int maximum = simulateRemoval ? 2 : 1;
        if (InjectedFailures >= maximum) return;
        InjectedFailures++;
        var reason = simulateRemoval ? GpuTargetFailure.ContextLost : point switch {
            FaultPoint.Initialize => GpuTargetFailure.InitializationFailed,
            FaultPoint.Resize or FaultPoint.Drawable => GpuTargetFailure.SurfaceLost,
            _ => GpuTargetFailure.PresentationFailed
        };
        throw new GpuTargetException(reason, $"Injected {point} failure {InjectedFailures}. Physical device reset was not requested.");
    }
}
