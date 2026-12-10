using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using ModernFormsNext;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.WindowKit.Backend.Android;
using ModernFormsNext.WindowKit.Backend.Android.Windowing;
using SkiaQualification;
using SkiaSharp;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Mfn = ModernFormsNext.Application;
using IOPath = System.IO.Path;

namespace ModernFormsNext.RenderingQualification;

/// <summary>Runs paired workloads against the real Android Form rendering path.</summary>
[Activity(Name = "com.modernformsnext.renderingqualification.ProductionActivity", MainLauncher = true,
    Exported = true, ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.Density)]
public sealed class ProductionActivity : AndroidWindowActivity
{
    private const string LogTag = "MfnRenderQualification";
    private static bool configured;
    private string mode = "", scenario = "", trial = "";
    private bool nativeInstrumentation;
    private long entered;
    private long recorderOffset;
    private PerformanceProfiler? profiler;
    private Handler? handler;

    /// <inheritdoc/>
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        entered = Stopwatch.GetTimestamp();
        mode = Intent?.GetStringExtra("renderer") ?? "software";
        scenario = Intent?.GetStringExtra("scenario") ?? "mixed";
        trial = Intent?.GetStringExtra("trial") ?? "local";
        nativeInstrumentation = Intent?.GetBooleanExtra("native-instrumentation", false) == true;
        if (trial.Length is < 1 or > 64 || trial.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-') ||
            scenario is not ("mixed" or "idle" or "resize" or "lifecycle" or "geometry"))
            throw new ArgumentException("Invalid qualification trial or scenario.");

        if (!configured)
        {
            var options = mode switch {
                "software" => new RenderingOptions { Mode = RenderingMode.Software },
                "gles" => new RenderingOptions { Mode = RenderingMode.Hardware, HardwareBackend = HardwareRenderingBackend.OpenGLES },
                "hardware" => new RenderingOptions { Mode = RenderingMode.Hardware },
                "gles-fallback" => new RenderingOptions {
                    Mode = RenderingMode.Hardware, HardwareBackend = HardwareRenderingBackend.OpenGLES,
                    FallbackPolicy = RenderingFallbackPolicy.Software
                },
                "fallback" => new RenderingOptions {
                    Mode = RenderingMode.Hardware, HardwareBackend = HardwareRenderingBackend.OpenGL,
                    FallbackPolicy = RenderingFallbackPolicy.Software
                },
                "strict" => new RenderingOptions { Mode = RenderingMode.Hardware, HardwareBackend = HardwareRenderingBackend.OpenGL },
                _ => throw new ArgumentException("Invalid qualification renderer.")
            };
            Mfn.ConfigureRendering(options);
            AndroidWindowKit.Initialize(new AndroidWindowKitOptions(this));
            configured = true;
        }
        base.OnCreate(savedInstanceState);
        Window?.AddFlags(WindowManagerFlags.KeepScreenOn);
        if (scenario == "lifecycle" && !nativeInstrumentation) StartLifecycleProbe();
    }

    /// <inheritdoc/>
    protected override void OnStartApplication()
    {
        if (scenario == "lifecycle")
        {
            Mfn.Run(nativeInstrumentation ? new Form() : new InteractionForm());
            return;
        }
        recorderOffset = Stopwatch.GetTimestamp();
        profiler = PerformanceProfiler.Start(new PerformanceProfilerOptions {
            FrameCapacity = 1200, TrackAllocations = true, TrackGarbageCollections = true
        });
        handler = new Handler(Looper.MainLooper!);
        var startup = Counters.Read();
        bool geometry = scenario == "geometry";
        var form = new WorkloadForm(verifyGeometry: geometry);
        int steps = 0, warmup = 0, drain = 0;
        long firstSequence = 0, startSequence = 0;
        var workloadStart = default(Counters);
        var startupEnd = default(Counters);
        double firstPaint = 0;
        PopupWindow? resizeWindow = null;
        System.Drawing.Point resizePosition = default;
        RenderingMode expected = mode is "gles" or "hardware" ? RenderingMode.Hardware : RenderingMode.Software;
        void Tick() {
            try {
                var diagnostics = form.RenderingDiagnostics;
                if (mode == "strict")
                {
                    if (diagnostics is { FailureReason: RenderingFailureReason.None, ActiveMode: null } &&
                        Stopwatch.GetElapsedTime(entered) < TimeSpan.FromSeconds(5))
                    {
                        handler.PostDelayed(Tick, 16);
                        return;
                    }
                    if (diagnostics.FailureReason != RenderingFailureReason.UnsupportedConfiguration || diagnostics.ActiveMode is not null)
                        throw new InvalidOperationException($"Unexpected strict request state: {diagnostics}");
                    Save(new { mode, scenario, trial, diagnostics, status = "Passed" });
                    return;
                }
                if (Stopwatch.GetElapsedTime(entered) > TimeSpan.FromSeconds(25))
                    throw new TimeoutException($"Workload did not finish. Rendering diagnostics: {diagnostics}");
                if (diagnostics.ActiveMode != expected)
                {
                    if (diagnostics.FailureReason != RenderingFailureReason.None && mode is not ("gles-fallback" or "fallback"))
                        throw new InvalidOperationException($"Requested renderer failed: {diagnostics}");
                    handler.PostDelayed(Tick, 16);
                    return;
                }
                if (firstSequence == 0)
                {
                    var first = profiler.Capture().Frames.FirstOrDefault(f => f.Completed &&
                        f.RenderInfo.Backend == "Android" && f.RenderInfo.ActiveMode == expected);
                    if (first.Sequence == 0) { handler.PostDelayed(Tick, 16); return; }
                    firstSequence = first.Sequence;
                    firstPaint = Stopwatch.GetElapsedTime(entered, recorderOffset).TotalMilliseconds + (first.Started + first.Duration).TotalMilliseconds;
                    startupEnd = Counters.Read();
                    if (scenario == "resize")
                    {
                        resizeWindow = new PopupWindow(form) { Size = new(160, 90) };
                        resizeWindow.Controls.Add(new WorkloadArtwork { Dock = DockStyle.Fill });
                        resizePosition = form.PointToScreen(new System.Drawing.Point(24, 120));
                        resizeWindow.Show(resizePosition);
                    }
                }
                if (startSequence == 0)
                {
                    if (geometry) form.VerifyPositionOnlyMove();
                    if (warmup++ < 45)
                    {
                        if (scenario == "mixed") form.Step(warmup);
                        handler.PostDelayed(Tick, 16);
                        return;
                    }
                    startSequence = profiler.Capture().Frames.Last().Sequence;
                    workloadStart = Counters.Read();
                }
                if (steps < (scenario == "resize" ? 80 : 140))
                {
                    if (scenario == "mixed" || geometry) form.Step(steps + 45);
                    if (resizeWindow is not null)
                    {
                        // Positioning sends the new size through the existing native popup layout.
                        resizeWindow.Size = new(160 + 2 * (steps % 40), 90 + steps % 24);
                        resizeWindow.Show(resizePosition);
                        resizeWindow.Invalidate();
                    }
                    steps++;
                    handler.PostDelayed(Tick, 16);
                    return;
                }
                if (drain++ < 5) { handler.PostDelayed(Tick, 16); return; }
                var end = Counters.Read();
                var capture = profiler.Capture();
                var frames = capture.Frames.Where(f => f.Sequence > startSequence && f.Completed &&
                    f.RenderInfo.Backend == "Android" && f.RenderInfo.ActiveMode == expected).ToArray();
                if ((scenario != "idle" && frames.Length == 0) || capture.RecorderFailures != 0 || capture.DroppedFrames != 0 ||
                    ((scenario == "mixed" || geometry) && form.Items.GetVirtualizationSnapshot().ReusedContainerCount == 0) ||
                    (geometry && !form.GeometryReuseVerified))
                    throw new InvalidOperationException("Frame, profiler, or virtualization evidence is incomplete.");
                if (scenario == "resize" && !frames.GroupBy(f => f.SourceId).Any(group =>
                    group.Select(f => (f.RenderInfo.PixelWidth, f.RenderInfo.PixelHeight)).Distinct().Count() >= 4))
                    throw new InvalidOperationException("The native popup framebuffer did not resize.");
                using var display = Window?.DecorView?.Display?.GetMode();
                Save(new {
                    trial, mode, scenario, steps, workload = $"android-production-{scenario}-{(scenario == "resize" ? "v2" : "v1")}",
                    corpus = TextCorpus.Version, form.GeometryReuseVerified,
                    firstPaintMs = firstPaint, startupCpuMs = startupEnd.CpuMs - startup.CpuMs,
                    measurement = end.Difference(workloadStart), diagnostics, runtime = RuntimeInformation.FrameworkDescription,
                    architecture = RuntimeInformation.ProcessArchitecture.ToString(), android = Build.VERSION.Release, model = Build.Model,
                    dpi = Resources!.DisplayMetrics!.DensityDpi.ToString(), nativeSkia = SkiaSharpVersion.Native.ToString(),
                    display = new { display?.PhysicalWidth, display?.PhysicalHeight, display?.RefreshRate },
                    virtualized = form.Items.GetVirtualizationSnapshot(), unavailable = new[] { "gpuExecution", "gpuMemory", "physicalScanout" },
                    frames = frames.Select(f => new {
                        f.Sequence, f.SourceId, wallMs = f.Duration.TotalMilliseconds, callbackMs = f.Interval?.TotalMilliseconds,
                        renderMs = f.Work.RenderTime.TotalMilliseconds, layoutMs = f.Work.LayoutTime.TotalMilliseconds,
                        swapCpuMs = f.RenderInfo.PresentationCpuTime?.TotalMilliseconds, f.AllocatedBytes,
                        f.RenderInfo.ActiveMode, f.RenderInfo.ActiveHardwareBackend, f.RenderInfo.HostGeneration,
                        f.RenderInfo.BackingGeneration, f.RenderInfo.PixelWidth, f.RenderInfo.PixelHeight
                    })
                });
                resizeWindow?.Close();
            }
            catch (Exception error) { global::Android.Util.Log.Error(LogTag, error.ToString()); }
        }
        handler.PostDelayed(Tick, 60);
        Mfn.Run(form);
    }

    private void Save(object value)
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        options.Converters.Add(new JsonStringEnumConverter());
        string path = IOPath.Combine(GetExternalFilesDir(null)!.AbsolutePath, trial + ".json");
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(value, options));
        File.Move(path + ".tmp", path, overwrite: true);
        global::Android.Util.Log.Info(LogTag, $"RESULT {trial}");
    }

    private void StartLifecycleProbe()
    {
        handler ??= new Handler(Looper.MainLooper!);
        var deadline = Stopwatch.StartNew();
        void Check() {
            if (Mfn.OpenForms.FirstOrDefault() is InteractionForm form && form.Check(this, out var result))
            {
                Save(new { mode, scenario, trial, result });
                return;
            }
            if (deadline.Elapsed < TimeSpan.FromSeconds(12)) handler.PostDelayed(Check, 80);
            else global::Android.Util.Log.Error(LogTag, "Lifecycle probe did not obtain a ready window.");
        }
        handler.PostDelayed(Check, 120);
    }

    /// <inheritdoc/>
    protected override void OnDestroy()
    {
        handler?.RemoveCallbacksAndMessages(null);
        handler?.Dispose();
        profiler?.Dispose();
        base.OnDestroy();
    }

    private readonly record struct Counters(long Timestamp, long CpuMs, long Allocated, int GC0, int GC1, int GC2,
        int PssKiB, int NativePssKiB)
    {
        internal static Counters Read() {
            using var info = new global::Android.OS.Debug.MemoryInfo();
            global::Android.OS.Debug.GetMemoryInfo(info);
            return new(Stopwatch.GetTimestamp(), global::Android.OS.Process.ElapsedCpuTime, GC.GetTotalAllocatedBytes(true),
                GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2), info.TotalPss, info.NativePss);
        }
        internal object Difference(Counters start) => new {
            wallMs = Stopwatch.GetElapsedTime(start.Timestamp, Timestamp).TotalMilliseconds, cpuMs = CpuMs - start.CpuMs,
            managedAllocatedBytes = Allocated - start.Allocated, gc = new[] { GC0 - start.GC0, GC1 - start.GC1, GC2 - start.GC2 },
            startPssKiB = start.PssKiB, endPssKiB = PssKiB, startNativePssKiB = start.NativePssKiB, endNativePssKiB = NativePssKiB
        };
    }
}
