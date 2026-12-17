using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;

namespace ModernFormsNext.PerformanceLab;

/// <summary>Supplies a stable workload while the runner owns the window, profiler and report.</summary>
internal abstract class BenchmarkScenario
{
    internal abstract string Id { get; }
    internal abstract string WorkloadVersion { get; }
    internal abstract Control CreateContent();
    internal abstract void Begin(BenchmarkRun run);
    internal virtual bool AllowsEmptyMeasurement => false;
}

internal sealed class StartupScenario(bool warmWindow = false) : BenchmarkScenario
{
    internal override string Id => warmWindow ? "startup-warm-window" : "startup";
    internal override string WorkloadVersion => warmWindow ? "flow-96-controls-second-window-v1" : "flow-96-controls-v1";

    internal override Control CreateContent()
    {
        var content = new FlowLayoutPanel { Dock = DockStyle.Fill };
        content.SuspendLayout();
        try
        {
            for (int index = 0; index < 96; index++)
            {
                Control child = index % 4 == 0 ? new Button() : new Label();
                child.Text = FormattableString.Invariant($"Field {index:D2}");
                child.Size = new Size(140, 28);
                content.Controls.Add(child);
            }
        }
        finally
        {
            content.ResumeLayout();
        }
        return content;
    }

    internal override void Begin(BenchmarkRun run)
    {
        if (!warmWindow)
        {
            run.Complete();
            return;
        }

        // Snapshot readiness of the first window, then create the second through the same
        // Form path in the same process, dispatcher, configuration and Skia lifetime.
        TimeSpan openedAt = run.Profiler.ReadElapsedMark();
        TimeSpan? shownAt = null;
        var second = new Form { Text = "ModernFormsNext PerformanceLab warm window", ClientSize = run.Window.ClientSize };
        run.Window.Closed += (_, _) => second.Dispose();
        second.Controls.Add(CreateContent());
        second.Shown += (_, _) => shownAt = run.Profiler.ReadElapsedMark();
        second.Show();
        run.Schedule(25, () =>
        {
            var painted = run.FindWarmWindowPaint(openedAt);
            if (!shownAt.HasValue || !painted.Completed)
                return;
            run.WarmStartup = new((shownAt.Value - openedAt).TotalMilliseconds,
                (painted.Started + painted.Duration - openedAt).TotalMilliseconds, painted.Sequence, painted.RenderInfo);
            second.Close();
            run.Complete();
        });
    }
}

internal enum CollectionCacheWorkload { Original, Changing, Constant, Retained }

internal enum CollectionClockMode { DispatcherTimer, Throughput, DisplayVBlank }

internal sealed class VirtualizedScrollScenario(CollectionCacheWorkload cache = CollectionCacheWorkload.Original,
    CollectionClockMode clock = CollectionClockMode.DispatcherTimer, CollectionFrameOptions? matrix = null) : BenchmarkScenario
{
    private const int ItemCount = 100_000;
    private const int ItemHeight = 28;
    private const int CacheItems = 2;
    private const int StepPixels = 56;
    private const int StepIntervalMilliseconds = 16;
    private const int WarmupSteps = 12;
    private const int MeasuredSteps = 120;
    private CollectionView view = null!;

    private const string ConstantText = "Entry 000000";
    private bool Constant => cache is CollectionCacheWorkload.Constant or CollectionCacheWorkload.Retained;
    internal bool UsesNativeClock => matrix is not null || clock != CollectionClockMode.DispatcherTimer;
    internal override string Id => matrix is not null ? "virtualized-cache-frame-matrix" : clock switch {
        CollectionClockMode.Throughput => "virtualized-cache-throughput",
        CollectionClockMode.DisplayVBlank => "virtualized-cache-vblank",
        _ => TimerScenarioId
    };
    private string TimerScenarioId => cache switch {
        CollectionCacheWorkload.Changing => "virtualized-cache-changing",
        CollectionCacheWorkload.Constant => "virtualized-cache-constant",
        CollectionCacheWorkload.Retained => "virtualized-cache-retained",
        _ => "virtualized-scroll"
    };
    internal override string WorkloadVersion => cache == CollectionCacheWorkload.Original
        ? "collection-100k-fixed-56px-v1"
        : matrix is null ? Id + "-100k-fixed-56px-v1"
        : matrix.FixedSpeed ? "frame-matrix-100k-1120-logicalpx-per-second-v1" : "frame-matrix-100k-fixed-56px-v1";

    internal override Control CreateContent()
    {
        var rows = new string[ItemCount];
        for (int index = 0; index < rows.Length; index++)
            rows[index] = Constant ? ConstantText : FormattableString.Invariant($"Entry {index:D6}");

        view = cache == CollectionCacheWorkload.Retained ? new ConstantVisualCollection() : new CollectionView();
        view.Dock = DockStyle.Fill;
        view.ItemSize = new Size(360, ItemHeight);
        view.CacheItemCount = CacheItems;
        view.ItemsSource = rows;
        return view;
    }

    internal override void Begin(BenchmarkRun run)
    {
        var scroll = view.VerticalScrollProperties;
        int startPosition = scroll.Value;
        if (scroll.Maximum - startPosition < MeasuredSteps * StepPixels)
            throw new InvalidOperationException("The viewport does not expose the required scroll range.");

        if (matrix is not null) {
            new CollectionFrameExperiment(run, view, matrix, StepPixels, MeasuredSteps, WarmupSteps).Begin();
            return;
        }

        if (UsesNativeClock) {
            BeginNativeClock(run, scroll, startPosition);
            return;
        }

        int warmup = 0;
        int measured = 0;
        long resetPaint = 0;
        long lastStepPaint = 0;
        var initial = default(ItemVirtualizationSnapshot);

        run.Schedule(StepIntervalMilliseconds, WarmUp);

        void WarmUp()
        {
            scroll.Value += StepPixels;
            if (++warmup < WarmupSteps || !run.CanStartMeasuredWork)
                return;

            resetPaint = run.PaintPasses;
            scroll.Value = startPosition;
            run.Schedule(StepIntervalMilliseconds, WaitForResetPaint);
        }

        void WaitForResetPaint()
        {
            // The first measured step follows a complete repaint of the reset viewport.
            if (run.PaintPasses == resetPaint)
                return;
            initial = view.GetVirtualizationSnapshot();
            run.BeginMeasurement();
            run.Schedule(StepIntervalMilliseconds, Step);
        }

        void Step()
        {
            lastStepPaint = run.PaintPasses;
            scroll.Value += StepPixels;
            if (++measured == MeasuredSteps)
                run.Schedule(StepIntervalMilliseconds, WaitForFinalPaint);
        }

        void WaitForFinalPaint()
        {
            if (run.PaintPasses == lastStepPaint)
                return;
            Complete(run, scroll.Value, startPosition, warmup, StepIntervalMilliseconds, initial);
        }
    }

    private void BeginNativeClock(BenchmarkRun run, ScrollProperties scroll, int startPosition)
    {
        run.StopSchedule();
        var hwnd = run.Window.PlatformHandle.Handle;
        const uint defaultToNearestMonitor = 2;
        nint monitor = clock == CollectionClockMode.DisplayVBlank ? MonitorFromWindow(hwnd, defaultToNearestMonitor) : 0;
        run.SetNativeClock(clock.ToString());
        int warmup = 0, measured = 0;
        bool measuring = false;
        ItemVirtualizationSnapshot initial = default;

        LabVBlankClock? source = null;
        if (clock == CollectionClockMode.DisplayVBlank)
            source = new(monitor, stamp => run.PostStep(() => Step(stamp)), error => run.PostStep(() => throw error));
        run.Window.Closed += (_, _) => source?.Dispose();
        Request();

        void Request()
        {
            if (source is null)
                run.PostStep(() => Step(0));
            else
                source.RequestNext();
        }

        void Step(long refresh)
        {
            if (source is not null && MonitorFromWindow(hwnd, defaultToNearestMonitor) != monitor)
                throw new InvalidOperationException("The benchmark moved to another monitor during the capture.");

            long started = Stopwatch.GetTimestamp();
            long paints = run.PaintPasses;
            scroll.Value += StepPixels;
            PaintSynchronously(paints);

            if (!measuring) {
                if (++warmup < WarmupSteps || !run.CanStartMeasuredWork) {
                    Request();
                    return;
                }

                paints = run.PaintPasses;
                scroll.Value = startPosition;
                PaintSynchronously(paints);
                initial = view.GetVirtualizationSnapshot();
                run.BeginMeasurement();
                measuring = true;
                Request();
                return;
            }

            run.RecordClockPaint(refresh, started, Stopwatch.GetTimestamp());
            if (++measured < MeasuredSteps)
                Request();
            else
                Complete(run, scroll.Value, startPosition, warmup, null, initial);
        }

        void PaintSynchronously(long before)
        {
            if (!UpdateWindow(hwnd))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            if (run.PaintPasses <= before)
                throw new InvalidOperationException("The synchronous update did not complete a native paint.");
        }
    }

    private void Complete(BenchmarkRun run, int finalPosition, int startPosition, int warmup,
        int? timerInterval, ItemVirtualizationSnapshot initial)
    {
        var final = view.GetVirtualizationSnapshot();
        if (finalPosition - startPosition != MeasuredSteps * StepPixels ||
            final.RealizedRange.StartIndex <= initial.RealizedRange.StartIndex ||
            final.RealizedContainerCount >= final.ItemCount ||
            final.ReusedContainerCount <= initial.ReusedContainerCount)
            throw new InvalidOperationException("Expected movement and bounded container recycling were not observed.");

        if (Constant && view.GetItemContainer(final.RealizedRange.StartIndex)?.Text != ConstantText)
            throw new InvalidOperationException("The realized viewport did not keep its expected constant text.");

        run.Complete(new(ItemCount, ItemHeight, CacheItems, warmup, MeasuredSteps,
            StepPixels, timerInterval, startPosition, finalPosition, initial, final));
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint MonitorFromWindow(nint hwnd, uint flags);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool UpdateWindow(nint hwnd);

    // This diagnostic keeps one constant visual value across detach/reattach.
    // ItemsControl still clears bindings, retires item identity and reassigns the container.
    private sealed class ConstantVisualCollection : CollectionView
    {
        protected override void ClearItemContainer(Control container, object? item, int index) { }
    }
}
