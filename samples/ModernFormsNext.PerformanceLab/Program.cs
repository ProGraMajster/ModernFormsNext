using System.Diagnostics;
using ModernFormsNext.WindowKit.Backend.Windows.Win32;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit.Backend;
using IOPath = System.IO.Path;

namespace ModernFormsNext.PerformanceLab;

internal static class Program
{
    private const string Usage = "Usage: ModernFormsNext.PerformanceLab --scenario startup|virtualized-scroll|pacing-idle|pacing-tree|pacing-animation|pacing-resize|pacing-input --output <new directory> [--backend software|auto|opengl|angle] [--pacing reference|refresh] [--warmup-ms 0..8000]";

    [STAThread]
    private static int Main(string[] args)
    {
        long enteredMain = Stopwatch.GetTimestamp();
        if (args is ["--help"])
        {
            Console.WriteLine(Usage);
            Console.WriteLine("       ModernFormsNext.PerformanceLab --composition-probe software|wgl|angle baseline|snapshot|texture|damage|layers static|small|scroll|motion|dense|dpi --output <new file>");
            Console.WriteLine("       Collection diagnostics: virtualized-cache-changing | virtualized-cache-constant | virtualized-cache-retained");
            Console.WriteLine("       Native clocks: virtualized-cache-throughput | virtualized-cache-vblank");
            Console.WriteLine("       Animation clock: --scenario animation-clock-matrix --animation-clock scheduler-default|scheduler-native|lab-vblank|dispatcher|throughput [--animation-windows 1|2]");
            Console.WriteLine("       Startup windows: --scenario startup | startup-warm-window");
            Console.WriteLine("       Frame matrix: --scenario virtualized-cache-frame-matrix --frame-clock dispatcher|vblank|throughput --paint-mode invalidate|update-window --scroll-workload fixed-speed|fixed-step");
            Console.WriteLine("       ModernFormsNext.PerformanceLab --window-overhead software|opengl|angle --output <new directory>");
            Console.WriteLine("       Composition experiment: --scenario composition-static --composition snapshots|adaptive-snapshots");
            Console.WriteLine("       ModernFormsNext.PerformanceLab --gpu-retirement-probe wgl|angle --output <new file>");
            Console.WriteLine("       ModernFormsNext.PerformanceLab --row-texture-reuse wgl|angle fresh|reuse --output <new file>");
            Console.WriteLine("       ModernFormsNext.PerformanceLab --retained-form-probe opengl|angle|angle-direct --output <new file>");
            Console.WriteLine("       ModernFormsNext.PerformanceLab --glyph-composition-probe software|wgl|angle --output <new file>");
            Console.WriteLine("       Collection composition: --mixed-composition enabled|disabled");
            Console.WriteLine("       WGL and ANGLE opt-in: --retained-damage enabled|disabled");
            Console.WriteLine("       Snapshot experiment: --gpu-texture-cache enabled|disabled --snapshot-entry-limit 1..64 [--snapshot-observer-limit 1..64]");
            Console.WriteLine("       ModernFormsNext.PerformanceLab --text-quality-corpus software|wgl|angle --output <new directory>");
            return 0;
        }

        try
        {
            if (args is ["--text-quality-corpus", var textBackend, "--output", var textOutput])
                return TextQualityCorpus.Run(textBackend, IOPath.GetFullPath(textOutput));
            if (args is ["--row-texture-reuse", var textureBackend, var textureMode, "--output", var textureOutput])
                return GpuResourceRetirementProbe.RunRowTextureReuse(textureBackend, textureMode, IOPath.GetFullPath(textureOutput));
            if (args is ["--gpu-retirement-probe", var fenceBackend, "--output", var fenceOutput])
                return GpuResourceRetirementProbe.Run(fenceBackend, IOPath.GetFullPath(fenceOutput));
            if (args is ["--glyph-composition-probe", var glyphBackend, "--output", var glyphOutput])
                return GlyphCompositionProbe.Run(glyphBackend, IOPath.GetFullPath(glyphOutput));
            if (args is ["--composition-probe", var engine, var variant, var workload, "--output", var probeOutput])
                return CompositionUploadProbe.Run(engine, variant, workload, IOPath.GetFullPath(probeOutput));
            if (args is ["--retained-form-probe", var retainedBackend, "--output", var retainedResult])
                return RetainedFormQualification.Run(retainedBackend, IOPath.GetFullPath(retainedResult));
            if (args is ["--gpu-probe", var mode, "--output", var folder])
                return GpuQualification.Run(mode, folder);
            if (args is ["--window-overhead", var backend, "--output", var overheadPath])
                return WindowOverheadQualification.Run(backend, overheadPath);
            var options = ParseOptions(args);
            if (options.NativeAnimationClock)
                AppContext.SetSwitch(AnimationClockScenario.EnableNativeClock, true);
            if (options.MixedComposition is { } mixed)
                AppContext.SetSwitch(Control.ExperimentalDirectFormLabelsSwitch, mixed);
            using var process = Process.GetCurrentProcess();
            var initial = ProcessSample.Capture(process);
            Application.ConfigureRendering(options.Rendering);
            FrameworkBootstrap.EnsureInitialized();

            var profilerOptions = new PerformanceProfilerOptions
            {
                FrameCapacity = options.WarmupMs > 0 ? 2048 : 512,
                TrackAllocations = true,
                TrackGarbageCollections = true
            };
            // The recorder owns its epoch. Bracket its public Start call to bound the
            // conversion of a retained frame timestamp into time since Main.
            long recorderStartLower = Stopwatch.GetTimestamp();
            using var profiler = PerformanceProfiler.Start(profilerOptions);
            long recorderStartUpper = Stopwatch.GetTimestamp();
            List<CompositionGlUploads>? nativeUploads = Environment.GetEnvironmentVariable("MFN_LAB_COMPOSITION_DETAIL") == "1"
                ? new() : null;
            if (nativeUploads is not null)
                WindowsGlRenderTarget.GaneshQualificationResolver = resolve =>
                {
                    var probe = new CompositionGlUploads(resolve);
                    nativeUploads.Add(probe);
                    return probe.Resolve;
                };
            var run = new BenchmarkRun(options.Scenario, profiler, process, initial,
                enteredMain, recorderStartLower, recorderStartUpper, options.Pacing, options.WarmupMs, options.CompositionSnapshots,
                options.TextureCacheEnabled, options.SnapshotEntryLimit, options.SnapshotObserverLimit,
                options.RetainedDamage.HasValue || options.Scenario is VirtualizedScrollScenario { UsesNativeClock: true }
                    or AnimationClockScenario || options.Scenario.Id == "startup-warm-window",
                options.RetainedDamage == true
                    ? new GpuRenderingBackend(options.Rendering.CopySelection(), enableRetainedComposition: true)
                    : null, nativeUploads);
            BenchmarkResult result;
            try { result = run.Execute(); }
            finally { WindowsGlRenderTarget.GaneshQualificationResolver = null; }
            result = result with {
                MixedCompositionRequested = options.MixedComposition,
                RetainedDamageRequested = options.RetainedDamage,
                TextureCacheRequested = options.TextureCacheEnabled,
                SnapshotEntryLimit = options.SnapshotEntryLimit
            };
            BenchmarkReport.Save(options.Output, result);
            Console.WriteLine($"Recorded {result.Scenario} in {options.Output}");
            return 0;
        }
        catch (ArgumentException error)
        {
            Console.Error.WriteLine(error.Message);
            Console.Error.WriteLine(Usage);
            return 2;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static LabOptions ParseOptions(string[] args)
    {
        var arguments = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int index = 0; index < args.Length; index += 2)
        {
            string key = args[index];
            if (key is not ("--scenario" or "--output" or "--backend" or "--pacing" or "--warmup-ms" or "--composition" or "--mixed-composition" or "--retained-damage" or "--gpu-texture-cache" or "--snapshot-entry-limit" or "--snapshot-observer-limit" or "--frame-clock" or "--paint-mode" or "--scroll-workload" or "--animation-clock" or "--animation-windows") || index + 1 >= args.Length ||
                string.IsNullOrWhiteSpace(args[index + 1]) || !arguments.TryAdd(key, args[index + 1]))
                throw new ArgumentException($"Invalid or repeated option: {key}");
        }

        string? scenarioId = arguments.GetValueOrDefault("--scenario");
        if (scenarioId != "virtualized-cache-frame-matrix" &&
            (arguments.ContainsKey("--frame-clock") || arguments.ContainsKey("--paint-mode") || arguments.ContainsKey("--scroll-workload")))
            throw new ArgumentException("Frame-matrix options require virtualized-cache-frame-matrix.");

        string animationClock = arguments.GetValueOrDefault("--animation-clock", "scheduler-default");
        int animationWindows = arguments.GetValueOrDefault("--animation-windows", "1") switch {
            "1" => 1,
            "2" => 2,
            _ => throw new ArgumentException("Choose one or two animation windows.")
        };
        if (animationClock is not ("scheduler-default" or "scheduler-native" or "lab-vblank" or "dispatcher" or "throughput"))
            throw new ArgumentException("Choose a supported animation clock.");
        if (scenarioId != "animation-clock-matrix" &&
            (arguments.ContainsKey("--animation-clock") || arguments.ContainsKey("--animation-windows")))
            throw new ArgumentException("Animation matrix options require animation-clock-matrix.");

        BenchmarkScenario scenario = scenarioId switch
        {
            "startup" => new StartupScenario(),
            "startup-warm-window" => new StartupScenario(warmWindow: true),
            "animation-clock-matrix" => new AnimationClockScenario(animationClock, animationWindows),
            "virtualized-scroll" => new VirtualizedScrollScenario(),
            "virtualized-cache-changing" => new VirtualizedScrollScenario(CollectionCacheWorkload.Changing),
            "virtualized-cache-frame-matrix" => new VirtualizedScrollScenario(CollectionCacheWorkload.Changing,
                matrix: ParseFrameMatrix(arguments)),
            "virtualized-cache-throughput" => new VirtualizedScrollScenario(CollectionCacheWorkload.Changing, CollectionClockMode.Throughput),
            "virtualized-cache-vblank" => new VirtualizedScrollScenario(CollectionCacheWorkload.Changing, CollectionClockMode.DisplayVBlank),
            "virtualized-cache-constant" => new VirtualizedScrollScenario(CollectionCacheWorkload.Constant),
            "virtualized-cache-retained" => new VirtualizedScrollScenario(CollectionCacheWorkload.Retained),
            "composition-static" => new StaticCompositionScenario(),
            "pacing-idle" => new PacingScenario(PacingWorkload.Idle),
            "pacing-tree" => new PacingScenario(PacingWorkload.Tree),
            "pacing-animation" => new PacingScenario(PacingWorkload.Animation),
            "pacing-resize" => new PacingScenario(PacingWorkload.Resize),
            "pacing-input" => new PacingScenario(PacingWorkload.Input),
            _ => throw new ArgumentException("Choose one supported scenario.")
        };
        var backend = arguments.GetValueOrDefault("--backend", "software") switch
        {
            "software" => new RenderingOptions { Mode = RenderingMode.Software },
            "auto" => new RenderingOptions { Mode = RenderingMode.Auto },
            "opengl" => new RenderingOptions { Mode = RenderingMode.Hardware, HardwareBackend = HardwareRenderingBackend.OpenGL },
            "angle" => new RenderingOptions { Mode = RenderingMode.Hardware, HardwareBackend = HardwareRenderingBackend.AngleD3D11 },
            _ => throw new ArgumentException("Choose software, auto, opengl, or angle.")
        };
        if (!arguments.TryGetValue("--output", out string? requestedPath))
            throw new ArgumentException("Specify a new results directory.");

        string output = IOPath.GetFullPath(requestedPath);
        if (Directory.Exists(output) || File.Exists(output))
            throw new ArgumentException("The results path already exists.");

        string? pacing = arguments.GetValueOrDefault("--pacing");
        if (pacing is not (null or "reference" or "refresh"))
            throw new ArgumentException("Choose reference or refresh pacing.");
        if (scenario is (PacingScenario or AnimationClockScenario) && pacing is null) pacing = "reference";
        if (pacing is not null && scenario is VirtualizedScrollScenario { UsesNativeClock: true })
            throw new ArgumentException("Native clock scenarios already select their frame-request clock.");
        string? warmup = arguments.GetValueOrDefault("--warmup-ms");
        int warmupMs = 0;
        if (warmup is not null &&
            (!int.TryParse(warmup, System.Globalization.CultureInfo.InvariantCulture, out warmupMs) ||
             warmupMs is < 0 or > 8000 || (pacing is null && scenario is not VirtualizedScrollScenario) ||
             scenario is StartupScenario || scenario.AllowsEmptyMeasurement))
            throw new ArgumentException("A warmup of up to 8000 ms requires an active pacing or CollectionView workload.");
        CompositionSnapshotAdmission? compositionSnapshots = arguments.GetValueOrDefault("--composition") switch
        {
            null => null,
            "snapshots" => CompositionSnapshotAdmission.Eager,
            "adaptive-snapshots" => CompositionSnapshotAdmission.Adaptive,
            _ => throw new ArgumentException("Choose snapshots or adaptive-snapshots.")
        };
        bool? mixedComposition = arguments.GetValueOrDefault("--mixed-composition") switch {
            null => null,
            "enabled" => true,
            "disabled" => false,
            _ => throw new ArgumentException("Choose enabled or disabled mixed composition.")
        };
        bool? retainedDamage = arguments.GetValueOrDefault("--retained-damage") switch {
            null => null,
            "enabled" when backend.Mode == RenderingMode.Hardware => true,
            "enabled" => throw new ArgumentException("Retained damage requires opengl or angle."),
            "disabled" => false,
            _ => throw new ArgumentException("Choose enabled or disabled retained damage.")
        };
        bool textureCacheEnabled = arguments.GetValueOrDefault("--gpu-texture-cache") switch {
            null or "enabled" => true,
            "disabled" => false,
            _ => throw new ArgumentException("Choose enabled or disabled texture cache.")
        };
        int entryLimit = 8;
        if (arguments.TryGetValue("--snapshot-entry-limit", out var limit) &&
            (!int.TryParse(limit, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out entryLimit) ||
                entryLimit is < 1 or > 64))
            throw new ArgumentException("Choose a snapshot entry limit from 1 through 64.");

        int? observerLimit = null;
        if (arguments.TryGetValue("--snapshot-observer-limit", out var observers)) {
            if (compositionSnapshots != CompositionSnapshotAdmission.Adaptive ||
                !int.TryParse(observers, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture,
                    out int count) || count is < 1 or > 64)
                throw new ArgumentException("Choose a snapshot observer limit from 1 through 64 with adaptive snapshots.");
            observerLimit = count;
        }

        return new(scenario, backend, output, pacing, warmupMs, compositionSnapshots, mixedComposition, retainedDamage,
            textureCacheEnabled, entryLimit, observerLimit, animationClock == "scheduler-native");
    }

    private static CollectionFrameOptions ParseFrameMatrix(Dictionary<string, string> arguments)
    {
        var clock = arguments.GetValueOrDefault("--frame-clock") switch {
            "dispatcher" => CollectionClockMode.DispatcherTimer,
            "vblank" => CollectionClockMode.DisplayVBlank,
            "throughput" => CollectionClockMode.Throughput,
            _ => throw new ArgumentException("Choose dispatcher, vblank, or throughput as the frame clock.")
        };
        bool synchronous = arguments.GetValueOrDefault("--paint-mode") switch {
            "invalidate" => false, "update-window" => true,
            _ => throw new ArgumentException("Choose invalidate or update-window as the paint mode.")
        };
        bool fixedSpeed = arguments.GetValueOrDefault("--scroll-workload") switch {
            "fixed-speed" => true, "fixed-step" => false,
            _ => throw new ArgumentException("Choose fixed-speed or fixed-step as the scroll workload.")
        };
        return new(clock, synchronous, fixedSpeed);
    }

    private sealed record LabOptions(BenchmarkScenario Scenario, RenderingOptions Rendering, string Output, string? Pacing, int WarmupMs,
        CompositionSnapshotAdmission? CompositionSnapshots, bool? MixedComposition, bool? RetainedDamage,
        bool TextureCacheEnabled, int SnapshotEntryLimit, int? SnapshotObserverLimit, bool NativeAnimationClock);
}
