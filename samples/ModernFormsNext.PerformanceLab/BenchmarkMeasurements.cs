using System.Diagnostics;
using System.Text.Json.Serialization;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit.Rendering;

namespace ModernFormsNext.PerformanceLab;

internal sealed record NativeClockObservation(string Mode, Distribution? RefreshIntervalsMs,
    Distribution? RefreshToUpdateMs, Distribution? SynchronousUpdateMs);

internal sealed record JitWindowObservation(int RequestedWarmupMs, bool QuietGateReached,
    double LastWarmupWindowJitMs, double MeasuredJitMs);

internal sealed record BenchmarkResult(
    int SchemaVersion,
    string Scenario,
    string WorkloadVersion,
    DateTimeOffset RecordedAtUtc,
    LabEnvironment Environment,
    StartupObservation Startup,
    ProcessObservation Process,
    FrameSummary Frames,
    ScrollObservation? Scroll,
    double? MeasuredStartOffsetMs,
    long[] MeasuredFrameSequences,
    PerformanceSnapshot Recorder)
{
    public PacingObservation? Pacing { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CollectionFrameObservation? CollectionFrames { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AnimationClockObservation? AnimationClock { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WarmWindowStartupObservation? WarmWindowStartup { get; init; }
    public RenderingDiagnostics Rendering { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CompositionSnapshotMetrics? CompositionSnapshots { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CompositionSnapshotActivity? SnapshotActivity { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SnapshotPhaseObservation? MeasuredSnapshots { get; init; }
    public bool TextureCacheRequested { get; init; }
    public int SnapshotEntryLimit { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeClockObservation? NativeClock { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JitWindowObservation? JitWindow { get; init; }
    public bool? MixedCompositionRequested { get; init; }
    public string FormType { get; init; } = string.Empty;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, CompositionQualification.Observation>? CompositionDetails { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CompositionGlUploads.Counter[]? GaneshUploadCalls { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? RetainedDamageRequested { get; init; }

    public IReadOnlyDictionary<string, string> UnavailableMeasurements
    {
        get
        {
            var observations = new Dictionary<string, string>
            {
                ["isolatedRasterTime"] = "The framework render category measures shared drawing on the CPU timeline.",
                ["physicalScanout"] = "Native paint and display-mode refresh do not observe physical scanout.",
                ["droppedDisplayedFrames"] = "Neither merged damage nor a native callback counts dropped display frames.",
                ["physicalInputLatency"] = "The lab can time a synthetic application message, not a physical input device."
            };
            if (Frames.GpuExecutionMs is null)
                observations["gpuExecution"] = "The selected renderer did not report GPU execution time.";
            if (!Frames.PresentationTimestampAvailable)
                observations["compositorPresentation"] = "The selected renderer did not report presentation timestamps.";
            if (Environment.ReportedRefreshHz is null)
                observations["displayModeRefresh"] = "Windows did not supply a usable mode for the window monitor.";
            return observations;
        }
    }
}

internal sealed record PacingObservation(
    string Mode, int? DisplayModeHz, FrameRequestCounts Requests, int WorkloadUpdates,
    int MinimumWarmupMs, bool ObservedQuietJit, double LastWarmupJitDeltaMs, double MeasuredJitMs,
    SyntheticInputObservation? SyntheticInput, Distribution? InputToCompletedNativePaintMs)
{
    public Distribution? SyntheticQueueToHandlerMs => SyntheticInput is { } input
        ? Distribution.From(input.Samples.Select(item => (item.HandledAt - item.PostedAt).TotalMilliseconds)) : null;
}

internal sealed record SnapshotPhaseCheckpoint(long Generation, CompositionSnapshotMetrics? Metrics,
    CompositionSnapshotActivity? Activity)
{
    internal static SnapshotPhaseCheckpoint Read(Form window) => new(window.CompositionSnapshotDiagnosticGeneration,
        window.CompositionSnapshotsForDiagnostics, window.CompositionSnapshotActivityForDiagnostics);
}

internal sealed record SnapshotPhaseObservation(SnapshotPhaseCheckpoint Start, SnapshotPhaseCheckpoint End)
{
    // A replacement backing, explicit fallback, or cache release invalidates the interval.
    // Keep both boundary observations while leaving its delta unavailable.
    public SnapshotPhaseDelta? Delta => Start.Generation == End.Generation &&
        Start.Metrics is { } before && End.Metrics is { } after &&
        Start.Activity is { } beforeActivity && End.Activity is { } afterActivity ? new(
            after.Created - before.Created, after.Reused - before.Reused, after.Released - before.Released,
            after.CopiedBytes - before.CopiedBytes,
            afterActivity.Requests - beforeActivity.Requests,
            afterActivity.DeniedEntryLimit - beforeActivity.DeniedEntryLimit,
            afterActivity.DeniedActiveImageLimit - beforeActivity.DeniedActiveImageLimit,
            afterActivity.DeniedReservation - beforeActivity.DeniedReservation,
            afterActivity.TextureRequests - beforeActivity.TextureRequests,
            afterActivity.TextureResults - beforeActivity.TextureResults) : null;
}

internal sealed record SnapshotPhaseDelta(int Created, int Reused, int Released, long CopiedBytes, long ImageRequests,
    long DeniedEntryLimit, long DeniedActiveImageLimit, long DeniedReservation, long TextureRequests, long TextureResults);

internal sealed record WarmWindowStartupObservation(double OpenToShownMs, double OpenToFirstCompletePaintMs,
    long NativePaintSequence, PerformanceRenderInfo RenderInfo);

internal sealed record StartupObservation(
    double MainToShownMs,
    double MainToFirstCompletePaintLowerMs,
    double MainToFirstCompletePaintUpperMs,
    long FirstCompletePaintSequence)
{
    public double? GpuInitializationCpuMs { get; init; }

    public double MainToFirstCompletePaintEstimateMs =>
        (MainToFirstCompletePaintLowerMs + MainToFirstCompletePaintUpperMs) / 2;
}

internal sealed record ScrollObservation(
    int LogicalItemCount, int RowHeight, int CacheItems, int WarmupSteps, int Steps,
    int StepLogicalPixels, int? RequestedIntervalMs, int StartOffset, int EndOffset,
    ItemVirtualizationSnapshot Before, ItemVirtualizationSnapshot After);

internal readonly record struct ProcessSample(
    long Timestamp, double CpuMs, long WorkingSetBytes, long PrivateBytes, long ManagedAllocatedBytes)
{
    internal static ProcessSample Capture(Process process)
    {
        long timestamp = Stopwatch.GetTimestamp();
        process.Refresh();
        return new(timestamp, process.TotalProcessorTime.TotalMilliseconds, process.WorkingSet64,
            process.PrivateMemorySize64, GC.GetTotalAllocatedBytes(precise: true));
    }
}

internal sealed record ProcessObservation(
    double WallMs, double TotalCpuMs, double CpuPercentOfOneLogicalCore,
    ProcessSample Start, ProcessSample End)
{
    internal static ProcessObservation Compare(ProcessSample start, ProcessSample end)
    {
        double wall = Stopwatch.GetElapsedTime(start.Timestamp, end.Timestamp).TotalMilliseconds;
        double cpu = end.CpuMs - start.CpuMs;
        if (wall <= 0 || cpu < 0 || end.ManagedAllocatedBytes < start.ManagedAllocatedBytes)
            throw new InvalidOperationException("The process counters are inconsistent.");
        return new(wall, cpu, cpu / wall * 100, start, end);
    }

    public long ManagedAllocatedBytes => End.ManagedAllocatedBytes - Start.ManagedAllocatedBytes;
}

internal sealed record Distribution(int Samples, double P50, double P95, double P99)
{
    internal static Distribution? From(IEnumerable<double> source)
    {
        double[] sorted = source.Order().ToArray();
        if (sorted.Length == 0)
            return null;

        double Rank(double fraction) => sorted[(int)Math.Ceiling(fraction * sorted.Length) - 1];
        return new(sorted.Length, Rank(0.50), Rank(0.95), Rank(0.99));
    }
}

internal sealed record FrameSummary(
    int SampleCount,
    PerformanceRenderInfo RenderInfo,
    Distribution? NativePaintWallMs,
    Distribution? LayoutWallMs,
    Distribution? FrameworkRenderWallMs,
    Distribution? CallbackIntervalMs,
    Distribution? InputDispatchWallMs,
    Distribution? SubmissionWallMs,
    Distribution? ManagedUiAllocationBytes,
    Distribution? GpuExecutionMs,
    bool PresentationTimestampAvailable)
{
    public Distribution? GpuFlushCpuMs { get; init; }
    public Distribution? GpuSubmitCpuMs { get; init; }

    internal static FrameSummary Create(PerformanceFrameMetrics[] frames, bool isMeasuredWindow, PerformanceRenderInfo firstPaintInfo)
        => new(frames.Length, frames.Length > 0 ? frames[0].RenderInfo : firstPaintInfo,
            Distribution.From(frames.Select(frame => frame.Duration.TotalMilliseconds)),
            Distribution.From(frames.Select(frame =>
                (frame.ThreadWorkSincePreviousFrame.LayoutTime + frame.Work.LayoutTime).TotalMilliseconds)),
            Distribution.From(frames.Select(frame => frame.Work.RenderTime.TotalMilliseconds)),
            // The first retained interval can cross the warmup/measurement boundary.
            Distribution.From(frames.Skip(isMeasuredWindow ? 1 : 0)
                .Where(frame => frame.Interval.HasValue)
                .Select(frame => frame.Interval!.Value.TotalMilliseconds)),
            Distribution.From(frames.Where(frame =>
                    frame.ThreadWorkSincePreviousFrame.InputEvents + frame.Work.InputEvents > 0)
                .Select(frame => (frame.ThreadWorkSincePreviousFrame.InputTime + frame.Work.InputTime).TotalMilliseconds)),
            Distribution.From(frames.Where(frame => frame.RenderInfo.PresentationCpuTime.HasValue)
                .Select(frame => frame.RenderInfo.PresentationCpuTime!.Value.TotalMilliseconds)),
            Distribution.From(frames.Where(frame => frame.AllocatedBytes.HasValue)
                .Select(frame => (double)frame.AllocatedBytes!.Value)),
            Distribution.From(frames.Where(frame => frame.RenderInfo.GpuDuration.HasValue)
                .Select(frame => frame.RenderInfo.GpuDuration!.Value.TotalMilliseconds)),
            frames.Any(frame => frame.RenderInfo.PresentationTimestamp.HasValue))
        {
            GpuFlushCpuMs = Distribution.From(frames.Where(frame => frame.RenderInfo.GpuFlushCpuTime.HasValue)
                .Select(frame => frame.RenderInfo.GpuFlushCpuTime!.Value.TotalMilliseconds)),
            GpuSubmitCpuMs = Distribution.From(frames.Where(frame => frame.RenderInfo.GpuSubmitCpuTime.HasValue)
                .Select(frame => frame.RenderInfo.GpuSubmitCpuTime!.Value.TotalMilliseconds))
        };
}
