using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using ModernFormsNext.Animations;
using ModernFormsNext.WindowKit.Backend;
using ModernFormsNext.WindowKit.Threading;
using SkiaSharp;

namespace ModernFormsNext.PerformanceLab;

internal sealed record AnimationClockObservation(string Clock, string PlatformSource, int Windows,
    long SchedulerTicks, long Completed, long Faulted, int PropertyUpdates, int StateChanges,
    int LayoutTargets, int ScrollChanges, int RowChanges, int MainPaints, int SecondaryPaints,
    Dictionary<string, object?>? NativeSource);

internal sealed class AnimationClockScenario(string clock, int windowCount) : BenchmarkScenario
{
    internal const string EnableNativeClock = "ModernFormsNext.Windows.ExperimentalNativeAnimationClock";
    private AnimationScene primary = null!;

    internal override string Id => "animation-clock-matrix";
    internal override string WorkloadVersion => $"scheduler-controls-{windowCount}-window-v1";
    internal override Control CreateContent() => primary = new();

    internal override void Begin(BenchmarkRun run)
    {
        var scene = windowCount == 2 ? new AnimationScene() : null;
        Form? secondary = scene is null ? null : new() {
            Text = "ModernFormsNext animation clock secondary", ClientSize = new Size(480, 420),
            Location = new Point(Math.Max(0, run.Window.Location.X + run.Window.ClientSize.Width + 8), run.Window.Location.Y)
        };
        if (secondary is not null) {
            secondary.Controls.Add(scene!);
            secondary.Show();
        }

        LabSchedulerFrameSource? lab = clock is "lab-vblank" or "dispatcher" or "throughput"
            ? new(run, clock) : null;
        if (lab is not null)
            PlatformServiceRegistry.Register<IPlatformAnimationFrameSource>(lab);
        var source = PlatformServiceRegistry.GetService<IPlatformAnimationFrameSource>();
        var sourceType = source?.GetType().Name ?? "ThreadPoolAnimationTickSource";
        if (clock == "scheduler-native")
            (secondary ?? run.Window).Activate();
        if ((clock == "scheduler-native" && sourceType != "WindowsNativeAnimationFrameSource") ||
            (clock == "scheduler-default" && source is not null))
            throw new InvalidOperationException($"Unexpected platform animation clock: {sourceType}.");

        int mainPaints = 0, secondaryPaints = 0;
        NativeMessageBoundary mainProbe = new(run.Window.PlatformHandle.Handle, 0x000F, 0,
            static () => { }, () => { mainPaints++; lab?.AfterPaint(); });
        NativeMessageBoundary? secondaryProbe = secondary is null ? null : new(secondary.PlatformHandle.Handle, 0x000F, 0,
            static () => { }, () => secondaryPaints++);
        AnimationScheduler scheduler = AnimationScheduler.Default;
        AnimationHandle[] handles = [];
        run.Window.Closed += (_, _) => {
            foreach (var handle in handles) handle.Dispose();
            mainProbe.Dispose();
            secondaryProbe?.Dispose();
            lab?.Dispose();
            secondary?.Dispose();
        };

        handles = StartScenes();
        run.Schedule(80, Warm);

        AnimationHandle[] StartScenes() => scene is null ? primary.Start() : [.. primary.Start(), .. scene.Start()];

        void Warm()
        {
            if (!run.CanStartMeasuredWork) {
                if (handles[0].Completion.IsCompleted)
                    handles = StartScenes();
                return;
            }

            foreach (var handle in handles) handle.Dispose();
            primary.ResetCounts();
            scene?.ResetCounts();
            mainPaints = secondaryPaints = 0;
            var baseline = scheduler.GetDiagnostics();
            var sourceBaseline = ReadNativeObservation(source);
            long started = Stopwatch.GetTimestamp();
            run.BeginMeasurement();
            handles = StartScenes();
            run.Schedule(55, () => {
                if (!handles.All(handle => handle.Completion.IsCompleted) &&
                    Stopwatch.GetElapsedTime(started).TotalSeconds < 4)
                    return;
                var end = scheduler.GetDiagnostics();
                if (end.TickCount == baseline.TickCount || mainPaints < 2 ||
                    (secondary is not null && secondaryPaints < 2) ||
                    primary.PropertyUpdates == 0 || primary.StateChanges == 0 || primary.LayoutTargets == 0 ||
                    primary.ScrollChanges == 0 || primary.RowChanges == 0 || end.FaultedCount > baseline.FaultedCount ||
                    handles.Any(handle => handle.State != AnimationState.Completed))
                    throw new InvalidOperationException($"The animation workload did not complete as expected. Paints {mainPaints}/{secondaryPaints}, ticks {end.TickCount - baseline.TickCount}, scroll {primary.ScrollChanges}, rows {primary.RowChanges}.");

                var nativeActivity = NativeActivitySince(sourceBaseline, ReadNativeObservation(source));
                if (clock == "scheduler-native" &&
                    (nativeActivity is null || nativeActivity.GetValueOrDefault("NativeSignals") is not long signals || signals == 0))
                    throw new InvalidOperationException("The scheduler did not receive any native DXGI animation signals.");

                run.AnimationClock = new(clock, sourceType, windowCount, end.TickCount - baseline.TickCount,
                    end.CompletedCount - baseline.CompletedCount, end.FaultedCount - baseline.FaultedCount,
                    primary.PropertyUpdates + (scene?.PropertyUpdates ?? 0),
                    primary.StateChanges + (scene?.StateChanges ?? 0),
                    primary.LayoutTargets + (scene?.LayoutTargets ?? 0),
                    primary.ScrollChanges + (scene?.ScrollChanges ?? 0),
                    primary.RowChanges + (scene?.RowChanges ?? 0), mainPaints, secondaryPaints,
                    nativeActivity);
                run.Complete();
            });
        }
    }

    private static Dictionary<string, object?>? NativeActivitySince(
        Dictionary<string, object?>? start, Dictionary<string, object?>? end)
    {
        if (start is null || end is null)
            return null;
        return end.ToDictionary(item => item.Key, item =>
            item.Value is long after && start[item.Key] is long before ? after - before : item.Value);
    }

    private static Dictionary<string, object?>? ReadNativeObservation(IPlatformAnimationFrameSource? source)
    {
        if (source?.GetType().Name != "WindowsNativeAnimationFrameSource")
            return null;
        // The qualification binary can combine the independently reviewed Windows prototype
        // with this lab. Do not add a framework API or dependency on the diagnostic type.
        var counters = source.GetType().GetMethod("GetObservation", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.Invoke(source, null);
        return counters?.GetType().GetProperties().ToDictionary(property => property.Name, property => property.GetValue(counters));
    }

    private sealed class AnimationScene : Panel
    {
        private readonly Panel[] swatches = new Panel[10];
        private readonly Button state = new() { Text = "Visual state", Location = new Point(12, 12), Width = 112 };
        private readonly Label layout = new() { Text = "Animated layout", Location = new Point(138, 12), Width = 148 };
        private readonly CollectionView list = new() { Bounds = new Rectangle(12, 102, 410, 280),
            ItemSize = new Size(300, 24), CacheItemCount = 2,
            ItemsSource = Enumerable.Range(0, 100000).Select(i => $"Animated row {i:D6}").ToArray() };
        private int lastStage = -1;
        internal int PropertyUpdates, StateChanges, LayoutTargets, ScrollChanges, RowChanges;

        internal AnimationScene()
        {
            Dock = DockStyle.Fill;
            Controls.Add(state);
            Controls.Add(layout);
            Controls.Add(list);
            layout.LayoutTransition = new LayoutTransition { Duration = TimeSpan.FromMilliseconds(110) };
            state.StyleFocused.BackgroundColor = SKColors.CornflowerBlue;
            state.StyleTransitions.Add(VisualState.Normal, VisualState.Focused,
                new VisualStateTransition { Duration = TimeSpan.FromMilliseconds(120) });
            state.StyleTransitions.Add(VisualState.Focused, VisualState.Normal,
                new VisualStateTransition { Duration = TimeSpan.FromMilliseconds(120) });

            for (int i = 0; i < swatches.Length; i++)
            {
                swatches[i] = new Panel { Bounds = new Rectangle(12 + i * 36, 57, 28, 27), BackColor = SKColors.Teal };
                Controls.Add(swatches[i]);
            }
        }

        internal AnimationHandle[] Start()
        {
            lastStage = -1;
            var options = new AnimationOptions { Duration = TimeSpan.FromSeconds(2) };
            var scheduler = AnimationScheduler.Default;
            var active = new AnimationHandle[7];
            active[0] = scheduler.Start(this, "AnimationClockScenario", Update, options);
            for (int i = 1; i < active.Length; i++)
            {
                var cell = swatches[i - 1];
                float phase = i * 0.6f;
                active[i] = scheduler.Start(cell, "AnimationClockIndependentCell",
                    progress => cell.TranslationX = MathF.Sin(phase + progress * MathF.Tau * 3) * 2, options);
            }
            return active;
        }

        internal void ResetCounts() => PropertyUpdates = StateChanges = LayoutTargets = ScrollChanges = RowChanges = 0;

        private void Update(float progress)
        {
            float wave = (float)Math.Sin(progress * Math.PI * 4);
            foreach (var swatch in swatches)
            {
                swatch.Opacity = 0.75f + wave * 0.23f;
                swatch.TranslationY = 3 + wave * 3;
                swatch.BackColor = new SKColor(0, (byte)(100 + 50 * wave), 130);
                PropertyUpdates++;
            }
            int stage = (int)(progress * 8);
            if (stage != lastStage)
            {
                lastStage = stage;
                state.SetVisualFocus((stage & 1) != 0);
                layout.Left = (stage & 1) != 0 ? 164 : 138;
                StateChanges++;
                LayoutTargets++;
            }

            int position = (int)(progress * 1600);
            if (list.VerticalScrollProperties.Value != position)
            {
                list.VerticalScrollProperties.Value = position;
                ScrollChanges++;
            }
            var visible = list.GetVirtualizationSnapshot().RealizedRange;
            if (list.GetItemContainer(visible.StartIndex + 1) is { } row)
            {
                row.Opacity = 0.84f + 0.13f * wave;
                RowChanges++;
            }
        }
    }

    // Laboratory sources drive the normal scheduler registration. The two
    // paint-acknowledged sources deliberately hold their frame slot until WM_PAINT.
    private sealed class LabSchedulerFrameSource : IPlatformAnimationFrameSource, IDisposable
    {
        private readonly object sync = new();
        private readonly BenchmarkRun run;
        private readonly string clock;
        private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
        private readonly LabVBlankClock? vblank;
        private Action? callback;
        private bool posted, awaitingPaint, disposed;
        private int version, signalVersion;

        internal LabSchedulerFrameSource(BenchmarkRun run, string clock)
        {
            (this.run, this.clock) = (run, clock);
            timer.Tick += (_, _) => { timer.Stop(); Signal(signalVersion); };
            if (clock == "lab-vblank")
                vblank = new(MonitorFromWindow(run.Window.PlatformHandle.Handle, 2),
                    _ => run.PostStep(() => Signal(signalVersion)),
                    error => run.PostStep(() => throw error));
        }

        public bool IsCallbackPending { get { lock (sync) return callback is not null && (posted || awaitingPaint); } }

        public void Start(Action frameRequested)
        {
            lock (sync)
            {
                ObjectDisposedException.ThrowIf(disposed, this);
                callback = frameRequested;
                QueueLocked();
            }
        }

        public void Stop()
        {
            lock (sync)
            {
                callback = null;
                awaitingPaint = false;
                version++;
            }
        }

        public void Dispose()
        {
            Stop();
            lock (sync) disposed = true;
            timer.Stop();
            vblank?.Dispose();
        }

        internal void AfterPaint()
        {
            lock (sync)
            {
                if (!awaitingPaint)
                    return;
                awaitingPaint = false;
                QueueLocked();
            }
        }

        private void QueueLocked()
        {
            if (disposed || callback is null || posted || awaitingPaint)
                return;
            posted = true;
            signalVersion = version;
            int requestVersion = version;
            run.PostStep(() => {
                if (vblank is not null) vblank.RequestNext();
                else if (clock == "dispatcher") timer.Start();
                else Signal(requestVersion);
            });
        }

        private void Signal(int expected)
        {
            Action? next;
            lock (sync)
            {
                posted = false;
                next = expected == version ? callback : null;
                if (next is not null && clock != "dispatcher")
                    awaitingPaint = true;
            }
            next?.Invoke();
            lock (sync) QueueLocked();
        }

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern nint MonitorFromWindow(nint hwnd, uint flags);
    }
}
