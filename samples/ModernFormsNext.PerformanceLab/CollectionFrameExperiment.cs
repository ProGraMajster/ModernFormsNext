using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using ModernFormsNext.WindowKit.Backend.Windows.Win32;
using ModernFormsNext.WindowKit.Threading;

namespace ModernFormsNext.PerformanceLab;

internal sealed record CollectionFrameOptions(CollectionClockMode Clock, bool SynchronousPaint, bool FixedSpeed);

internal sealed record FrameRequestSample(long RequestedQpc, long? NominalDueQpc, long? WakeQpc,
    long UiStartedQpc, long InvalidatedQpc, long? ScrollMutationReturnedQpc, long PaintStartedQpc, long PaintCompletedQpc,
    int NativeTimerMessages, int Offset);

internal sealed record CollectionFrameObservation(string Clock, string Paint, int? TargetLogicalPixelsPerSecond,
    int MaxOutstandingRequests, int Requests, int SameOffsetRequests, int ExtraPaintMessages,
    long QpcFrequency, FrameRequestSample[] Samples)
{
    public Distribution? RequestToUiMs => Distribution.From(Samples
        .Select(sample => Elapsed(sample.RequestedQpc, sample.UiStartedQpc)));
    public Distribution? AfterMutationToPaintMs => Distribution.From(Samples
        .Where(sample => sample.ScrollMutationReturnedQpc is { } returned && returned <= sample.PaintStartedQpc)
        .Select(sample => Elapsed(sample.ScrollMutationReturnedQpc!.Value, sample.PaintStartedQpc)));
    public Distribution? RequestedToWakeMs => Distribution.From(Samples
        .Where(sample => sample.WakeQpc.HasValue)
        .Select(sample => Elapsed(sample.RequestedQpc, sample.WakeQpc!.Value)));
    public Distribution? WakeToUiMs => Distribution.From(Samples
        .Where(sample => sample.WakeQpc.HasValue)
        .Select(sample => Elapsed(sample.WakeQpc!.Value, sample.UiStartedQpc)));
    public Distribution? DueToUiMs => Distribution.From(Samples
        .Where(sample => sample.NominalDueQpc.HasValue)
        .Select(sample => Elapsed(sample.NominalDueQpc!.Value, sample.UiStartedQpc)));
    public Distribution? InvalidationToPaintMs => Distribution.From(Samples
        .Select(sample => Elapsed(sample.InvalidatedQpc, sample.PaintStartedQpc)));
    public Distribution? NativePaintWallMs => Distribution.From(Samples
        .Select(sample => Elapsed(sample.PaintStartedQpc, sample.PaintCompletedQpc)));
    public Distribution? CompletedPaintIntervalMs => Distribution.From(Intervals());
    public Distribution? CompletedPaintJitterMs
    {
        get
        {
            var intervals = Intervals().ToArray();
            var median = Distribution.From(intervals)?.P50;
            return median.HasValue ? Distribution.From(intervals.Select(value => Math.Abs(value - median.Value))) : null;
        }
    }

    private IEnumerable<double> Intervals() => Samples.Zip(Samples.Skip(1),
        (previous, next) => Elapsed(previous.PaintCompletedQpc, next.PaintCompletedQpc));
    private double Elapsed(long start, long end) => (end - start) * 1000d / QpcFrequency;
}

// Each arm owns one update until its native paint has returned. This makes the
// asynchronous routes comparable without hiding multiple updates in one paint.
internal sealed class CollectionFrameExperiment(BenchmarkRun run, CollectionView view,
    CollectionFrameOptions options, int stepSize, int measuredSteps, int warmupSteps)
{
    private const int IntervalMs = 16;
    private const int Speed = 1120;
    private const int SpeedDistance = 2688;
    private const uint WmPaint = 0x000F, WmTimer = 0x0113;
    private readonly List<FrameRequestSample> samples = new(512);
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(IntervalMs) };
    private MatrixWindowProbe? paintProbe, timerProbe;
    private LabVBlankClock? vblank;
    private ScrollProperties scroll = null!;
    private nint hwnd, monitor;
    private int startPosition, warmup, requests, sameOffset, extraPaints;
    private long measuringFrom, requested, nominalDue, lastWake, uiStarted, invalidated, scrollReturned, paintStarted;
    private int timerMessages;
    private bool awaitingPaint, awaitingClock, resetting;
    private ItemVirtualizationSnapshot initial;

    internal void Begin()
    {
        scroll = view.VerticalScrollProperties;
        startPosition = scroll.Value;
        hwnd = run.Window.PlatformHandle.Handle;
        monitor = MonitorFromWindow(hwnd, 2);
        run.StopSchedule();
        run.Window.Closed += (_, _) => Dispose();
        paintProbe = new(hwnd, WmPaint, 0, OnPaintEntry, OnPaintExit);
        if (options.Clock == CollectionClockMode.DispatcherTimer)
        {
            timerProbe = new(Win32Platform.Instance.Handle, WmTimer, Win32Platform.TIMERID_DISPATCHER, () =>
            {
                if (awaitingClock) {
                    lastWake = Stopwatch.GetTimestamp();
                    timerMessages++;
                }
            });
            timer.Tick += (_, _) => run.ExecuteStep(() =>
            {
                timer.Stop();
                Update(lastWake);
            });
        }
        else if (options.Clock == CollectionClockMode.DisplayVBlank)
            vblank = new(monitor, stamp => run.PostStep(() => Update(stamp)), error => run.PostStep(() => throw error));

        Request();
    }

    private void Request()
    {
        awaitingClock = true;
        requested = Stopwatch.GetTimestamp();
        lastWake = 0;
        timerMessages = 0;
        if (measuringFrom != 0)
            requests++;
        switch (options.Clock)
        {
            case CollectionClockMode.DispatcherTimer:
                nominalDue = requested + Stopwatch.Frequency * IntervalMs / 1000;
                timer.Start();
                break;
            case CollectionClockMode.DisplayVBlank:
                vblank!.RequestNext();
                break;
            default:
                run.PostStep(() => Update(0));
                break;
        }
    }

    private void Update(long wake)
    {
        if (MonitorFromWindow(hwnd, 2) != monitor)
            throw new InvalidOperationException("The window moved to a different display during the frame matrix.");
        awaitingClock = false;
        uiStarted = Stopwatch.GetTimestamp();
        lastWake = wake;
        int offset = resetting ? startPosition : scroll.Value + stepSize;
        if (measuringFrom != 0 && options.FixedSpeed)
        {
            int target = Math.Min(SpeedDistance, (int)(Stopwatch.GetElapsedTime(measuringFrom, uiStarted).TotalSeconds * Speed));
            offset = startPosition + target;
            if (offset == scroll.Value)
            {
                sameOffset++;
                Request();
                return;
            }
        }

        invalidated = Stopwatch.GetTimestamp();
        awaitingPaint = true;
        scrollReturned = 0;
        scroll.Value = offset;
        scrollReturned = Stopwatch.GetTimestamp();
        if (options.SynchronousPaint && (!UpdateWindow(hwnd) || awaitingPaint))
            throw new InvalidOperationException("The synchronous request did not complete a WM_PAINT.");
    }

    private void OnPaintEntry()
    {
        if (awaitingPaint)
            paintStarted = Stopwatch.GetTimestamp();
        else if (measuringFrom != 0)
            extraPaints++;
    }

    private void OnPaintExit()
    {
        if (!awaitingPaint)
            return;
        awaitingPaint = false;
        long paintCompleted = Stopwatch.GetTimestamp();
        if (measuringFrom != 0)
            samples.Add(new(requested, nominalDue == 0 ? null : nominalDue, lastWake == 0 ? null : lastWake,
                uiStarted, invalidated, scrollReturned == 0 ? null : scrollReturned,
                paintStarted, paintCompleted, timerMessages, scroll.Value));
        // A posted continuation is also used for UpdateWindow so disposal and new
        // demand happen outside the native paint callback on both routes.
        run.PostStep(AfterPaint);
    }

    private void AfterPaint()
    {
        if (measuringFrom == 0)
        {
            if (resetting)
            {
                initial = view.GetVirtualizationSnapshot();
                run.BeginMeasurement();
                measuringFrom = Stopwatch.GetTimestamp();
                resetting = false;
            }
            else if (++warmup >= warmupSteps && run.CanStartMeasuredWork)
            {
                resetting = true;
                Update(0);
                return;
            }
        }
        else if (options.FixedSpeed ? scroll.Value == startPosition + SpeedDistance : samples.Count == measuredSteps)
        {
            var final = view.GetVirtualizationSnapshot();
            if (final.ReusedContainerCount <= initial.ReusedContainerCount ||
                final.RealizedRange.StartIndex <= initial.RealizedRange.StartIndex ||
                final.RealizedContainerCount >= final.ItemCount)
                throw new InvalidOperationException("The frame matrix did not observe bounded recycling.");
            run.CollectionFrames = new(options.Clock.ToString(),
                options.SynchronousPaint ? "update-window" : "invalidate", options.FixedSpeed ? Speed : null,
                1, requests, sameOffset, extraPaints, Stopwatch.Frequency, samples.ToArray());
            run.Complete(new(final.ItemCount, 28, view.CacheItemCount, warmup, samples.Count,
                options.FixedSpeed ? 0 : stepSize, options.Clock == CollectionClockMode.DispatcherTimer ? IntervalMs : null,
                startPosition, scroll.Value, initial, final));
            return;
        }
        Request();
    }

    private void Dispose()
    {
        timer.Stop();
        vblank?.Dispose();
        paintProbe?.Dispose();
        timerProbe?.Dispose();
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint MonitorFromWindow(nint hwnd, uint flags);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool UpdateWindow(nint hwnd);

    private sealed class MatrixWindowProbe : IDisposable
    {
        private readonly nint hwnd;
        private readonly SubclassProc callback;

        internal MatrixWindowProbe(nint hwnd, uint message, nuint parameter, Action enter, Action? exit = null)
        {
            this.hwnd = hwnd;
            callback = (window, id, wp, lp, _, _) =>
            {
                bool observed = id == message && (parameter == 0 || wp == parameter);
                if (observed) enter();
                nint result = DefSubclassProc(window, id, wp, lp);
                if (observed) exit?.Invoke();
                return result;
            };
            if (!SetWindowSubclass(hwnd, callback, 1, 0))
                throw new Win32Exception("Could not attach the lab window message probe.");
        }

        public void Dispose() => RemoveWindowSubclass(hwnd, callback, 1);

        private delegate nint SubclassProc(nint window, uint message, nuint wparam, nint lparam, nuint id, nuint context);

        [DllImport("comctl32.dll", ExactSpelling = true)]
        private static extern bool SetWindowSubclass(nint window, SubclassProc callback, nuint id, nuint context);
        [DllImport("comctl32.dll", ExactSpelling = true)]
        private static extern bool RemoveWindowSubclass(nint window, SubclassProc callback, nuint id);
        [DllImport("comctl32.dll", ExactSpelling = true)]
        private static extern nint DefSubclassProc(nint window, uint message, nuint wparam, nint lparam);
    }
}
