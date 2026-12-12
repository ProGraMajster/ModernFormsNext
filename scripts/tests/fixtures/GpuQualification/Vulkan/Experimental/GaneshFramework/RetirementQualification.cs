using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit.Platform;

namespace ModernFormsNext.GpuQualification;

internal static partial class Program
{
    private static int RunRetirementPolicy(string outputPath)
    {
        var checks = new List<string>();
        string? failure = null;
        try {
            var one = new RetirementPolicyFixture(1);
            var first = one.Add();
            first.GraphicsRetired = true;
            Require(!one.Queue.CanAcquire(false) && !one.Queue.CanAcquire(false), "One slot admitted a second lease.");
            one.Queue.Tick();
            Require(!first.Disposed && one.Wakeups == 0, "Graphics completion alone allowed reuse.");
            first.PresentRetired = true;
            one.Queue.Tick();
            one.Queue.Tick();
            Require(first.Disposed && one.Wakeups == 1 && !one.TimerEnabled && one.Queue.CanAcquire(false),
                "Repeated requests did not coalesce into one wake after presentation retired.");
            checks.Add("One slot, separate retirement proof and a single coalesced wake");

            var two = new RetirementPolicyFixture(2);
            var older = two.Add();
            var younger = two.Add();
            Require(!two.Queue.CanAcquire(false), "Two slots admitted a third lease.");
            younger.Complete();
            two.Queue.Tick();
            Require(younger.Disposed && !older.Disposed && two.Wakeups == 1, "A slow present prevented the other slot from retiring.");
            Require(!two.Queue.CanAcquire(true), "A replacement generation overtook the older lease.");
            two.Queue.Tick();
            Require(two.Wakeups == 1, "A deferred generation woke before draining its last lease.");
            older.Complete();
            two.Queue.Tick();
            var drained = two.Queue.Close(0, unresolved: false);
            Require(two.Wakeups == 2 && drained is { PeakPending: 2, Retired: 2, Unresolved: false, GenerationDeferrals: 1 },
                "The old generation did not drain before replacement.");
            checks.Add("Two slots, independent retirement and a bounded generation transition");

            var acquire = new RetirementPolicyFixture(1);
            acquire.Queue.ImageUnavailable();
            acquire.Queue.Tick();
            Require(acquire.Wakeups == 1, "A zero-time acquisition miss did not request another paint.");
            acquire.Clock.Milliseconds = 2_001;
            VerifyException<VulkanProbe.PresentationException>(() => acquire.Queue.ImageUnavailable());
            acquire.Queue.ResetAcquisitionTimeout();
            acquire.Queue.ImageUnavailable();
            checks.Add("Acquisition retry, timeout and resetting the retry deadline");

            var timeout = new RetirementPolicyFixture(1);
            var pending = timeout.Add();
            pending.GraphicsRetired = true;
            timeout.Clock.Milliseconds = 2_001;
            timeout.Queue.Tick();
            VerifyException<VulkanProbe.RetirementUnprovenException>(() => timeout.Queue.CanAcquire(false));
            Require(!timeout.TimerEnabled && timeout.Wakeups == 1 && !pending.Disposed &&
                timeout.Queue.Close(0, unresolved: false).Unresolved, "Timeout discarded an unproven presentation lease.");
            checks.Add("Retirement timeout stops retries and retains unproven ownership");

            var sessionBudget = new WindowsVulkanSessionBudget(3);
            var firstTimeout = new RetirementPolicyFixture(1);
            var secondTimeout = new RetirementPolicyFixture(1);
            var healthy = new RetirementPolicyFixture(1);
            Require(sessionBudget.TryReserve(firstTimeout) && sessionBudget.TryReserve(secondTimeout) &&
                sessionBudget.TryReserve(healthy), "The bounded test could not admit three independent owners.");
            var heldA = firstTimeout.Add();
            var heldB = secondTimeout.Add();
            var healthyFrame = healthy.Add();
            heldA.GraphicsRetired = heldB.GraphicsRetired = true;
            healthyFrame.Complete();
            firstTimeout.Clock.Milliseconds = secondTimeout.Clock.Milliseconds = 2_001;
            firstTimeout.Queue.Tick();
            secondTimeout.Queue.Tick();
            healthy.Queue.Tick();
            Require(firstTimeout.Queue.Close(0, unresolved: false).Unresolved &&
                secondTimeout.Queue.Close(0, unresolved: false).Unresolved &&
                !heldA.Disposed && !heldB.Disposed && healthyFrame.Disposed && healthy.Queue.CanAcquire(false),
                "A timed-out queue reclaimed unproven work or prevented a peer from retiring.");
            Require(sessionBudget.Count == 3 && !sessionBudget.TryReserve(new object()) && sessionBudget.TryReserve(healthy),
                "Admission replaced an existing owner or blocked an admitted window.");
            sessionBudget.Release(healthy);
            Require(sessionBudget.Count == 2 && sessionBudget.TryReserve(new object()) && sessionBudget.Count == 3,
                "Only proven close should make capacity available.");
            checks.Add("Two quarantines retain distinct owners, healthy progress and capacity released after proof");

            var late = new RetirementPolicyFixture(1);
            var quarantine = new WindowsVulkanSessionBudget(1);
            var owner = new object();
            var replacement = new object();
            Require(quarantine.TryReserve(owner), "The late proof test could not reserve an owner.");
            var lateFrame = late.Add();
            late.Clock.Milliseconds = 2_001;
            late.Queue.Tick();
            Require(late.Queue.Close(0, unresolved: false).Unresolved && !lateFrame.Disposed,
                "The first close discarded a frame without a terminal witness.");
            lateFrame.GraphicsRetired = true;
            Require(late.Queue.Close(0, unresolved: false).Unresolved && !lateFrame.Disposed &&
                !quarantine.TryReserve(replacement), "Late graphics completion alone freed ownership.");
            lateFrame.PresentRetired = true;
            var lateProof = late.Queue.Close(0, unresolved: false);
            Require(!lateProof.Unresolved && lateProof.Retired == 1 && lateFrame.Disposed,
                "Independent late graphics and presentation completion did not retire the frame.");
            Require(!quarantine.TryReserve(replacement), "Retiring a frame implicitly released its native owner.");
            quarantine.Release(owner);
            Require(quarantine.TryReserve(replacement), "The owner release did not restore admission.");
            checks.Add("Late dual proof retires a timed-out frame before the owner explicitly releases admission");
        }
        catch (Exception error) {
            failure = error.ToString();
            Console.Error.WriteLine(error);
        }
        using var output = new FileStream(outputPath, FileMode.CreateNew);
        JsonSerializer.Serialize(output, new { Passed = failure is null, Checks = checks, Failure = failure },
            new JsonSerializerOptions { WriteIndented = true });
        return failure is null ? 0 : 1;

        static void VerifyException<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T) { return; }
            throw new InvalidOperationException($"Expected {typeof(T).Name}.");
        }
    }

    private sealed class RetirementPolicyFixture
    {
        internal RetirementPolicyFixture(int limit) => Queue = new(limit, () => Wakeups++, enabled => TimerEnabled = enabled, Clock);
        internal WindowsVulkanRetirement Queue { get; }
        internal PolicyClock Clock { get; } = new();
        internal int Wakeups { get; private set; }
        internal bool TimerEnabled { get; private set; }

        internal PolicyFrame Add()
        {
            Require(Queue.CanAcquire(false), "The test could not acquire an available slot.");
            var frame = new PolicyFrame();
            Queue.Add(frame);
            return frame;
        }
    }

    private sealed class PolicyClock : TimeProvider
    {
        internal long Milliseconds { get; set; }
        public override long TimestampFrequency => 1_000;
        public override long GetTimestamp() => Milliseconds;
    }

    private sealed class PolicyFrame : VulkanProbe.IQueuedFrame
    {
        internal bool GraphicsRetired { get; set; }
        internal bool PresentRetired { get; set; }
        internal bool Disposed { get; private set; }
        internal void Complete() => GraphicsRetired = PresentRetired = true;
        public bool TryRetire() => GraphicsRetired && PresentRetired;

        public void Dispose()
        {
            Require(!Disposed && TryRetire(), "The queue disposed an unproven or already retired frame.");
            Disposed = true;
        }
    }

    private static int RunRetirement(string[] args)
    {
        if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64 ||
            args is not [_, var outputPath, "ganesh" or "graphite", "1" or "2", "lifecycle" or "burst"]) {
            Console.Error.WriteLine("Usage: --retirement <unused evidence.json> <ganesh|graphite> <1|2> <lifecycle|burst>");
            return 2;
        }

        try {
            using var output = new FileStream(outputPath, FileMode.CreateNew);
            VerifyPair();
            var engine = args[2] == "ganesh" ? GpuRenderingEngine.Ganesh : GpuRenderingEngine.Graphite;
            int slots = args[3][0] - '0';
            bool lifecycle = args[4] == "lifecycle";
            var windowsFrames = new List<WindowsVulkanTarget.FrameObservation>(512);
            var visibleFrames = new List<FrameworkFrameObservation>(512);
            var retired = new List<WindowsVulkanTarget.Retirement>();
            var queues = new List<WindowsVulkanRetirement.Observation>();

            var callbacks = new WindowsVulkanTarget.Callbacks(
                frame => {
                    windowsFrames.Add(frame);
                    visibleFrames.Add(new(frame.Generation, frame.Width, frame.Height, frame.Scale, frame.ValidationErrors));
                },
                engine == GpuRenderingEngine.Ganesh ? device => VulkanProbe.CreateGaneshPresenter(device) : null,
                Retire: retired.Add, FrameLimit: slots, ObserveQueue: queues.Add,
                UseCoreDriverProperties: engine == GpuRenderingEngine.Graphite);
            var selection = new ExperimentalGpuSelection(engine, GpuTechnology.Vulkan,
                window => WindowsVulkanTarget.CreateProvider(window, callbacks));
            var backend = new GpuRenderingBackend(new RenderingSelection(RenderingMode.Hardware,
                FallbackPolicy: RenderingFallbackPolicy.Disabled), selection);

            string? failure = null, deviceName = null, nativeModule = null;
            object? workload = null;
            try {
                if (lifecycle) {
                    using var form = new FrameworkQualificationForm(backend, visibleFrames, engine, GpuTechnology.Vulkan,
                        exerciseLifecycle: true, closeWhilePainting: true, rejectFallback: true, resizePasses: 6);
                    Application.Run(form);
                    workload = form.Checks;
                    deviceName = form.Device;
                    if (form.Failure is not null) throw form.Failure;
                    Require(form.Passed && form.ClosedNormally, "The native lifecycle did not reach normal close.");
                    Require(retired.Count == 1 && retired[0].Created >= 8 && retired[0].Aborted >= 2 &&
                        windowsFrames.Select(frame => frame.Generation).Distinct().Count() >= 8,
                        "Repeated resize and stale or closing leases did not exercise the native generations.");
                } else {
                    using var form = new RetirementBurstForm(backend, windowsFrames, engine);
                    Application.Run(form);
                    deviceName = form.Device;
                    workload = new { form.Requests, form.QueuedDuringWindow, form.WindowMilliseconds,
                        form.CanvasTicks, StopwatchFrequency = Stopwatch.Frequency };
                    if (form.Failure is not null) throw form.Failure;
                    Require(form.QueuedDuringWindow >= 10, "The paint burst recorded too few queued frames.");
                }
                Require(backend.Active.Mode is null && retired.Count == 1 &&
                    retired[0].ValidationErrors == 0 && retired[0].Created == retired[0].Destroyed,
                    "The rendering backend or a swapchain remained active after close.");
                Require(queues.Count == 1 && queues[0] is { Unresolved: false, SynchronizationReuses: > 0 } queue &&
                    queue.PeakPending >= 1 && queue.PeakPending <= slots && queue.Retired == windowsFrames.Count + retired[0].Aborted,
                    "The bounded queue did not retire every accepted frame or reuse a proven synchronization slot.");
                Require(windowsFrames.All(frame => frame.ValidationErrors == 0 &&
                    (engine != GpuRenderingEngine.Ganesh || frame.EndState is { Layout: (uint)Silk.NET.Vulkan.ImageLayout.PresentSrcKhr })),
                    "A frame reported invalid Vulkan state.");
                nativeModule = VerifyLoadedNative();
            }
            catch (Exception error) {
                failure = error.ToString();
                Console.Error.WriteLine(error);
            }
            JsonSerializer.Serialize(output, new { Passed = failure is null, Failure = failure, Engine = engine.ToString(),
                Slots = slots, Device = deviceName, Runtime = RuntimeInformation.FrameworkDescription,
                ManagedSha256 = ManagedHash, NativeSha256 = NativeHash, NativeModule = nativeModule,
                Workload = args[4], Results = workload, Retired = retired, Queues = queues, Frames = windowsFrames
            }, new JsonSerializerOptions { WriteIndented = true });
            return failure is null ? 0 : 1;
        }
        catch (Exception error) {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private sealed class RetirementBurstForm : Form
    {
        private readonly QualificationScene scene = new(256);
        private readonly Timer timer = new() { Interval = 1 };
        private readonly Stopwatch time = new();
        private readonly List<WindowsVulkanTarget.FrameObservation> frames;
        private long warmedAt, measurementStart;
        private int frameStart, drawn;

        internal int Requests { get; private set; }
        internal int QueuedDuringWindow { get; private set; }
        internal string? Device { get; private set; }
        internal double WindowMilliseconds { get; private set; }
        internal List<long> CanvasTicks { get; } = new(512);
        internal Exception? Failure { get; private set; }

        internal RetirementBurstForm(IRenderingBackend backend, List<WindowsVulkanTarget.FrameObservation> frames,
            GpuRenderingEngine engine) : base(backend)
        {
            this.frames = frames;
            Text = $"ModernFormsNext {engine} Vulkan retirement burst";
            UseSystemDecorations = true;
            ClientSize = new(600, 440);
            StartPosition = FormStartPosition.Manual;
            Location = new(90, 90);
            Shown += (_, _) => { time.Start(); timer.Start(); };
            Closed += (_, _) => { timer.Dispose(); scene.Dispose(); };
            timer.Tick += (_, _) => Advance();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            long start = Stopwatch.GetTimestamp();
            scene.Draw(e.Canvas, e.LogicalToDeviceUnits(ClientSize.Width), e.LogicalToDeviceUnits(ClientSize.Height), drawn++);
            if (measurementStart != 0) CanvasTicks.Add(Stopwatch.GetTimestamp() - start);
        }

        private void Advance()
        {
            try {
                if (ExperimentalRenderingDiagnostics is { FailureReason: not RenderingFailureReason.None } failure)
                    throw new InvalidOperationException($"Vulkan burst failed: {failure}");
                Require(time.ElapsedMilliseconds < 8_000, "The paint burst exceeded its deadline.");
                if (warmedAt == 0 && frames.Count >= 3) warmedAt = Stopwatch.GetTimestamp();
                if (measurementStart == 0 && warmedAt != 0 && Stopwatch.GetElapsedTime(warmedAt).TotalMilliseconds >= 350) {
                    Device = RenderingDiagnostics.DeviceName;
                    measurementStart = Stopwatch.GetTimestamp();
                    frameStart = frames.Count;
                }
                if (measurementStart != 0) {
                    WindowMilliseconds = Stopwatch.GetElapsedTime(measurementStart).TotalMilliseconds;
                    if (WindowMilliseconds >= 1_000) {
                        QueuedDuringWindow = frames.Count - frameStart;
                        Close();
                        return;
                    }
                }
                // A fixed burst of real WM_PAINT requests exercises capacity
                // without adding artificial fence delays to the comparison.
                for (int i = 0; i < 4; i++) {
                    if (measurementStart != 0) Requests++;
                    Invalidate();
                    UpdateWindow(PlatformHandle.Handle);
                }
            }
            catch (Exception error) {
                Failure = error;
                Close();
            }
        }

        [DllImport("user32.dll")] private static extern bool UpdateWindow(nint hwnd);
    }
}
