using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit.Platform;

namespace ModernFormsNext.GpuQualification;

internal static partial class Program
{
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
                Retire: retired.Add, FrameLimit: slots, ObserveQueue: queues.Add);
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
