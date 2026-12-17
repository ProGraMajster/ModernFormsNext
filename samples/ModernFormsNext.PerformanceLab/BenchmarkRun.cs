using System.Diagnostics;
using System.Drawing;
using System.Runtime;
using ModernFormsNext.Rendering;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.WindowKit.Rendering;
using ModernFormsNext.WindowKit.Threading;
using UiTimer = ModernFormsNext.Timer;

namespace ModernFormsNext.PerformanceLab;

/// <summary>Runs one scenario on the owning STA and captures detached evidence outside paint.</summary>
internal sealed class BenchmarkRun(
    BenchmarkScenario scenario,
    PerformanceProfiler profiler,
    Process process,
    ProcessSample initial,
    long enteredMain,
    long recorderStartLower,
    long recorderStartUpper,
    string? pacingMode,
    int warmupMs,
    CompositionSnapshotAdmission? compositionSnapshots,
    bool textureCacheEnabled,
    int snapshotEntryLimit,
    int? snapshotObserverLimit,
    bool useStockForm,
    IRenderingBackend? renderBackend,
    IReadOnlyList<CompositionGlUploads>? nativeUploads)
{
    private readonly UiTimer timer = new();
    private Form window = null!;
    private Action tick = null!;
    private PerformanceFrameMetrics firstFrame;
    private BenchmarkResult? result;
    private Exception? failure;
    private long shownAt;
    private ProcessSample? measuredStart;
    private TimeSpan? measuredStartOffset;
    private CompositionQualification? compositionQualification;
    private Dictionary<CompositionGlUploads, CompositionGlUploads.Counter[]>? uploadsBefore;

    private LabFramePacing? pacing;
    private FrameRequestCounts measuredRequests;
    private SyntheticInputObservation? syntheticInput;
    private int workloadUpdates;
    private long warmupStarted, lastJitCheck;
    private TimeSpan lastJit, measuredJit;
    private bool observedQuietJit;
    private int quietJitWindows;
    private readonly List<double> refreshPeriods = new(), refreshToUi = new(), synchronousPaint = new();
    private long previousRefresh;
    private string? nativeClock;
    private double warmupJitDeltaMs;

    internal Form Window => window;
    internal PerformanceProfiler Profiler => profiler;
    internal CollectionFrameObservation? CollectionFrames { get; set; }
    internal AnimationClockObservation? AnimationClock { get; set; }
    internal WarmWindowStartupObservation? WarmStartup { get; set; }

    internal PerformanceFrameMetrics FindWarmWindowPaint(TimeSpan openedAt) =>
        profiler.Capture().Frames.FirstOrDefault(frame => frame.SourceId != firstFrame.SourceId &&
            frame.Started >= openedAt && frame.Completed && IsWindowFrame(frame) &&
            frame.RenderInfo.Redraw == PerformanceRedraw.FullSurface && frame.Work.ControlsRepainted > 0);
    private SnapshotPhaseCheckpoint? snapshotPhaseStart;
    internal long PaintPasses
        => window is LabWindow lab ? lab.PaintPasses : profiler.ReadCompletedFrameCount();

    internal bool CanStartMeasuredWork
    {
        get
        {
            if (warmupMs == 0) return true;
            long now = Stopwatch.GetTimestamp();
            if (Stopwatch.GetElapsedTime(lastJitCheck, now).TotalMilliseconds >= 500)
            {
                var count = JitInfo.GetCompilationTime();
                warmupJitDeltaMs = (count - lastJit).TotalMilliseconds;
                quietJitWindows = warmupJitDeltaMs <= 5 ? quietJitWindows + 1 : 0;
                observedQuietJit = quietJitWindows >= 2;
                lastJit = count;
                lastJitCheck = now;
            }
            double elapsed = Stopwatch.GetElapsedTime(warmupStarted, now).TotalMilliseconds;
            return elapsed >= warmupMs && observedQuietJit || elapsed >= warmupMs + 6000;
        }
    }

    internal void SetWorkloadUpdates(int count) => workloadUpdates = count;
    internal void SetSyntheticInput(SyntheticInputObservation? observation) => syntheticInput = observation;

    internal BenchmarkResult Execute()
    {
        using (timer)
        using (window = !useStockForm ? new LabWindow() :
            renderBackend is null ? new Form() : new Form(renderBackend))
        {
            window.Text = $"ModernFormsNext PerformanceLab — {scenario.Id}";
            window.ClientSize = new Size(960, 640);
            window.CompositionSnapshotExperiment = compositionSnapshots;
            window.CompositionTextureCacheExperiment = textureCacheEnabled;
            window.CompositionSnapshotEntryLimit = snapshotEntryLimit;
            window.CompositionSnapshotObserverLimit = snapshotObserverLimit;
            window.Controls.Add(scenario.CreateContent());
            using var experiment = pacingMode is null ? null : new LabFramePacing(window, pacingMode == "refresh");
            pacing = experiment;
            window.Shown += (_, _) =>
            {
                shownAt = Stopwatch.GetTimestamp();
                Schedule(25, WaitForFirstFrame);
            };
            window.Closed += (_, _) =>
            {
                timer.Stop();
                profiler.Dispose();
            };
            timer.Tick += OnTick;
            Application.Run(window);
        }
        if (failure is not null)
            throw new InvalidOperationException("PerformanceLab could not complete the scenario.", failure);
        return result ?? throw new InvalidOperationException("The window closed before data collection completed.");
    }

    internal void Schedule(int interval, Action action)
    {
        tick = action;
        timer.Interval = interval;
        timer.Start();
    }

    internal void StopSchedule() => timer.Stop();

    internal void PostStep(Action action)
        => Dispatcher.UIThread.Post(() => {
            if (!window.IsBackendClosed)
                ExecuteStep(action);
        }, DispatcherPriority.Background);

    internal void SetNativeClock(string clock) => nativeClock = clock;

    internal void RecordClockPaint(long refresh, long startedPaint, long completedPaint)
    {
        if (refresh != 0) {
            if (previousRefresh != 0)
                refreshPeriods.Add(Stopwatch.GetElapsedTime(previousRefresh, refresh).TotalMilliseconds);
            refreshToUi.Add(Stopwatch.GetElapsedTime(refresh, startedPaint).TotalMilliseconds);
            previousRefresh = refresh;
        }
        synchronousPaint.Add(Stopwatch.GetElapsedTime(startedPaint, completedPaint).TotalMilliseconds);
    }

    /// <summary>Starts the timed phase after setup and warmup have finished.</summary>
    internal void BeginMeasurement()
    {
        measuredStartOffset = pacing is null ? profiler.Capture().Elapsed : profiler.ReadElapsedMark();
        if (compositionSnapshots is not null)
            snapshotPhaseStart = SnapshotPhaseCheckpoint.Read(window);
        if (pacing is { } probe)
            measuredRequests = probe.Counts;
        if (pacing is not null || warmupMs > 0)
            measuredJit = JitInfo.GetCompilationTime();
        measuredStart = ProcessSample.Capture(process);
        PhaseCpuProbe.Start();
        if (nativeUploads is not null) {
            uploadsBefore = nativeUploads.ToDictionary(probe => probe, probe => probe.Capture());
            compositionQualification = CompositionQualification.Start();
        }
    }

    internal void Complete(ScrollObservation? scroll = null)
    {
        timer.Stop();
        var measuredEnd = ProcessSample.Capture(process);
        PhaseCpuProbe.Stop();
        var compositionDetails = compositionQualification?.Complete();
        var uploads = uploadsBefore is null ? null : nativeUploads!.SelectMany(probe =>
            probe.Difference(uploadsBefore.GetValueOrDefault(probe) ?? [])).ToArray();
        bool recordJit = pacing is not null || warmupMs > 0;
        var endingJit = recordJit ? JitInfo.GetCompilationTime() : TimeSpan.Zero;
        var snapshot = profiler.Capture();
        if (snapshot.DroppedFrames != 0 || snapshot.DroppedScopes != 0 ||
            snapshot.DroppedSources != 0 || snapshot.RecorderFailures != 0)
            throw new InvalidOperationException("The capture is incomplete. Preserve the failure and inspect recorder limits.");

        var frames = measuredStartOffset is { } offset
            ? snapshot.Frames.Where(frame => frame.SourceId == firstFrame.SourceId && IsWindowFrame(frame)
                && frame.Started >= offset).ToArray()
            : [firstFrame];

        if ((frames.Length == 0 && !scenario.AllowsEmptyMeasurement) || frames.Any(frame => !frame.Completed))
            throw new InvalidOperationException("The workload has missing or incomplete render callbacks.");
        if (scroll is not null && (frames.Length < 2 ||
            frames.Any(frame => frame.RenderInfo.Scale != firstFrame.RenderInfo.Scale ||
                frame.RenderInfo.PixelWidth != firstFrame.RenderInfo.PixelWidth ||
                frame.RenderInfo.PixelHeight != firstFrame.RenderInfo.PixelHeight ||
                (frame.RenderInfo.ActiveMode != firstFrame.RenderInfo.ActiveMode ||
                 frame.RenderInfo.ActiveHardwareBackend != firstFrame.RenderInfo.ActiveHardwareBackend) ||
                frame.RenderInfo.HostGeneration != firstFrame.RenderInfo.HostGeneration ||
                frame.RenderInfo.BackingGeneration != firstFrame.RenderInfo.BackingGeneration)))
            throw new InvalidOperationException("The scroll capture requires multiple comparable frames from one viewport and backend.");

        double finishInProfiler = (firstFrame.Started + firstFrame.Duration).TotalMilliseconds;
        var startup = new StartupObservation(
            Stopwatch.GetElapsedTime(enteredMain, shownAt).TotalMilliseconds,
            Stopwatch.GetElapsedTime(enteredMain, recorderStartLower).TotalMilliseconds + finishInProfiler,
            Stopwatch.GetElapsedTime(enteredMain, recorderStartUpper).TotalMilliseconds + finishInProfiler,
            firstFrame.Sequence)
        {
            GpuInitializationCpuMs = firstFrame.RenderInfo.GpuInitializationCpuTime?.TotalMilliseconds
        };
        var processWindow = ProcessObservation.Compare(measuredStart ?? initial, measuredEnd);
        var environment = WindowsEnvironment.Read(window.PlatformHandle.Handle);
        var pacingObservation = pacing is not { } probe ? null : new PacingObservation(
            pacingMode!, probe.DisplayModeHz, probe.Counts.Since(measuredRequests),
            scroll?.Steps ?? workloadUpdates, warmupMs, observedQuietJit, warmupJitDeltaMs,
            (endingJit - measuredJit).TotalMilliseconds,
            syntheticInput, MatchCompletedPaints(syntheticInput, frames));
        result = new(1, scenario.Id, scenario.WorkloadVersion, DateTimeOffset.UtcNow, environment,
            startup, processWindow, FrameSummary.Create(frames, measuredStartOffset is not null, firstFrame.RenderInfo), scroll,
            measuredStartOffset?.TotalMilliseconds, frames.Select(frame => frame.Sequence).ToArray(), snapshot)
            {
                Pacing = pacingObservation,
                CollectionFrames = CollectionFrames,
                AnimationClock = AnimationClock,
                WarmWindowStartup = WarmStartup,
                Rendering = window.RenderingDiagnostics,
                CompositionSnapshots = window.CompositionSnapshotsForDiagnostics,
                SnapshotActivity = window.CompositionSnapshotActivityForDiagnostics,
                MeasuredSnapshots = snapshotPhaseStart is { } startSnapshot
                    ? new(startSnapshot, SnapshotPhaseCheckpoint.Read(window)) : null,
                FormType = window.GetType().FullName!,
                CompositionDetails = compositionDetails,
                GaneshUploadCalls = uploads,
                NativeClock = nativeClock is null ? null : new(nativeClock, Distribution.From(refreshPeriods),
                    Distribution.From(refreshToUi), Distribution.From(synchronousPaint)),
                JitWindow = recordJit ? new(warmupMs, observedQuietJit, warmupJitDeltaMs,
                    (endingJit - measuredJit).TotalMilliseconds) : null
            };

        window.Close();
    }

    private static Distribution? MatchCompletedPaints(SyntheticInputObservation? input, PerformanceFrameMetrics[] frames)
    {
        if (input is null) return null;
        var samples = from sample in input.Samples
                      let frame = frames.FirstOrDefault(frame =>
                          frame.Started <= sample.DrewAt && sample.DrewAt <= frame.Started + frame.Duration)
                      where frame.Completed
                      select (frame.Started + frame.Duration - sample.PostedAt).TotalMilliseconds;
        return Distribution.From(samples);
    }

    private static bool IsWindowFrame(PerformanceFrameMetrics frame)
        => frame.RenderInfo.Boundary == PerformanceFrameBoundary.NativePaint && !frame.RenderInfo.IsOffscreen;

    private void WaitForFirstFrame()
    {
        var diagnostics = window.RenderingDiagnostics;
        if (diagnostics.ActiveMode is null && diagnostics.FailureReason != RenderingFailureReason.None &&
            window.GetHardwareRenderingBackendAvailability(diagnostics.RequestedHardwareBackend) != RenderingAvailability.NotProbed)
            throw new InvalidOperationException($"Rendering failed: {diagnostics.FailureReason}. {diagnostics.FailureDetails}");

        // A full native callback with actual content rendering is the marker. Shown
        // and the timer only arrange a safe capture after the window message returns.
        firstFrame = profiler.Capture().Frames.FirstOrDefault(frame =>
            frame.Completed && IsWindowFrame(frame)
            && frame.RenderInfo.Redraw == PerformanceRedraw.FullSurface
            && frame.RenderInfo is { PixelWidth: > 0, PixelHeight: > 0, ActiveMode: not null }
            && frame.Work.ControlsRepainted > 0 && frame.Work.RenderTime > TimeSpan.Zero);
        if (firstFrame.Completed)
        {
            warmupStarted = lastJitCheck = Stopwatch.GetTimestamp();
            if (warmupMs > 0) lastJit = JitInfo.GetCompilationTime();
            scenario.Begin(this);
        }
    }

    private void OnTick(object? sender, EventArgs e) => ExecuteStep(tick);

    internal void ExecuteStep(Action action)
    {
        try
        {
            if (Stopwatch.GetElapsedTime(enteredMain) > TimeSpan.FromSeconds(30))
                throw new TimeoutException("Timed out waiting for the benchmark viewport and render callbacks.");
            action();
        }
        catch (Exception error)
        {
            failure = error;
            timer.Stop();
            window.Close();
        }
    }

    private sealed class LabWindow : Form
    {
        internal int PaintPasses { get; private set; }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            // Read only from a later dispatcher tick. The profiler records actual
            // callback completion, including the child paint and native boundary.
            PaintPasses++;
        }
    }
}
