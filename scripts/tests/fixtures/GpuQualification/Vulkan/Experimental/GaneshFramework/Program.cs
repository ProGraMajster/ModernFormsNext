using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit.Platform;
using Silk.NET.Vulkan;
using SkiaSharp;

namespace ModernFormsNext.GpuQualification;

internal static partial class Program
{
    private const string NativeHash = "e70758f087da790b60cd8ad5778acfcc082df492d48517375d2d2bad544bede9";
    private const string ManagedHash = "efb2b1956a41f4588d74adcc40705083e4530725aeed8e69793729802a6d72f1";
    private enum Fault { None, Initialize, Acquire, Submit, Present, Recreate, DeviceLost, SurfaceLost, OutOfDate, Suboptimal }

    [STAThread]
    private static int Main(string[] args)
    {
        if (args is ["--retirement", ..]) return RunRetirement(args);
        if (args is ["--retirement-multiwindow-soak", var largePath, "ganesh" or "graphite"])
            return RunMultiwindowSoak(largePath, args[2]);
        if (args is ["--retirement-multiwindow", var multiwindowPath, "ganesh" or "graphite"])
            return RunMultiwindowRetirement(multiwindowPath, args[2]);
        if (args is ["--retirement-policy", var outputPath]) return RunRetirementPolicy(outputPath);
        if (args is ["--maintenance-policy"]) return VerifyMaintenancePolicy();
        if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64 ||
            args.Length is < 1 or > 3 || !Enum.TryParse(args.Length > 1 ? args[1] : "None", ignoreCase: true, out Fault fault) ||
            !Enum.IsDefined(fault) || (args.Length == 3 && args[2] != "--deny-fallback")) {
            Console.Error.WriteLine("Usage: <unused evidence.json> [None|Initialize|Acquire|Submit|Present|Recreate|DeviceLost|SurfaceLost|OutOfDate|Suboptimal] [--deny-fallback]");
            return 2;
        }

        try {
            using var output = new FileStream(args[0], FileMode.CreateNew);
            VerifyPair();
            bool deny = args.Length == 3;
            var scenario = new Qualification(fault);
            var selection = new ExperimentalGpuSelection(GpuRenderingEngine.Ganesh, GpuTechnology.Vulkan,
                window => WindowsVulkanTarget.CreateProvider(window, scenario.Callbacks));
            var backend = new GpuRenderingBackend(new RenderingSelection(RenderingMode.Hardware,
                FallbackPolicy: deny ? RenderingFallbackPolicy.Disabled : RenderingFallbackPolicy.Software), selection);

            Action<FrameworkQualificationForm>? armFault =
                fault is Fault.None or Fault.Initialize or Fault.OutOfDate or Fault.Suboptimal ? null : scenario.Arm;
            using var form = new FrameworkQualificationForm(backend, scenario.VisibleFrames,
                GpuRenderingEngine.Ganesh, GpuTechnology.Vulkan, exerciseLifecycle: true, armFault,
                expectInitialFallback: fault == Fault.Initialize, closeWhilePainting: fault == Fault.None,
                rejectFallback: deny, resizePasses: fault == Fault.None ? 6 : 1);
            string? failure = null;
            string? nativeModule = null;
            try {
                Application.Run(form);
                if (form.Failure is not null) throw form.Failure;
                Require(form.Passed && form.ClosedNormally && backend.Active.Mode is null,
                    "The Form did not finish and release its renderer.");
                scenario.Verify();
                if (fault != Fault.Initialize || !deny) nativeModule = VerifyLoadedNative();
            }
            catch (Exception error) {
                failure = error.ToString();
                Console.Error.WriteLine(error);
            }

            JsonSerializer.Serialize(output, new {
                Window = form.Text, Passed = failure is null, Failure = failure, form.ClosedNormally, form.Device,
                Runtime = RuntimeInformation.FrameworkDescription, NativeSha256 = NativeHash, ManagedSha256 = ManagedHash,
                NativeModule = nativeModule, Fault = fault.ToString(), DenyFallback = deny,
                scenario.Injected, scenario.Frames, scenario.Retirement, form.Checks, form.TransitionFailures
            }, new JsonSerializerOptions { WriteIndented = true });
            return failure is null ? 0 : 1;
        }
        catch (Exception error) {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static void VerifyPair()
    {
        string managed = typeof(GRContext).Assembly.Location;
        string native = System.IO.Path.Combine(AppContext.BaseDirectory, "libSkiaSharp.dll");
        Require(System.IO.Path.GetFullPath(managed).Equals(System.IO.Path.Combine(AppContext.BaseDirectory, "SkiaSharp.dll"), StringComparison.OrdinalIgnoreCase),
            "The experimental managed assembly did not load from the fixture directory.");
        Require(HashFile(managed) == ManagedHash && HashFile(native) == NativeHash,
            "The SkiaSharp files do not match the qualified Windows x64 pair.");
    }

    private static string VerifyLoadedNative()
    {
        using var process = Process.GetCurrentProcess();
        string path = process.Modules.Cast<ProcessModule>()
            .Single(module => module.ModuleName.Equals("libSkiaSharp.dll", StringComparison.OrdinalIgnoreCase)).FileName;
        Require(System.IO.Path.GetFullPath(path).Equals(System.IO.Path.Combine(AppContext.BaseDirectory, "libSkiaSharp.dll"), StringComparison.OrdinalIgnoreCase) &&
            HashFile(path) == NativeHash, "The process loaded native Skia from an unexpected path or revision.");
        return path;
    }

    private static string HashFile(string path)
    {
        using var file = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant();
    }

    private static int VerifyMaintenancePolicy()
    {
        const string surface = "VK_KHR_get_surface_capabilities2";
        const string extSurface = "VK_EXT_surface_maintenance1";
        const string khrSurface = "VK_KHR_surface_maintenance1";
        const string swapchain = "VK_KHR_swapchain";
        const string ext = "VK_EXT_swapchain_maintenance1";
        const string khr = "VK_KHR_swapchain_maintenance1";
        Require(VulkanProbe.SelectMaintenance1([surface, extSurface, khrSurface], [swapchain, ext, khr], true) == khr,
            "The supported KHR promotion should be preferred.");
        Require(VulkanProbe.SelectMaintenance1([surface, extSurface], [swapchain, ext], true) == ext,
            "The complete EXT profile should stay supported.");
        Require(VulkanProbe.SelectMaintenance1([surface, extSurface], [swapchain, khr], true) is null,
            "KHR device support requires the KHR surface dependency.");
        Require(VulkanProbe.SelectMaintenance1([surface, khrSurface], [swapchain, khr], false) is null,
            "An extension name cannot substitute the feature bit.");
        Require(VulkanProbe.SelectMaintenance1([khrSurface], [khr], true) is null &&
            VulkanProbe.SelectMaintenance1([surface, khrSurface], [khr], true) is null &&
            VulkanProbe.SelectMaintenance1([khrSurface], [swapchain, khr], true) is null,
            "Both base swapchain and surface query support are required.");
        Console.WriteLine("Passed 5 maintenance profile checks.");
        return 0;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class Qualification(Fault fault)
    {
        private bool armed = fault == Fault.Initialize;
        internal List<FrameworkFrameObservation> VisibleFrames { get; } = [];
        internal List<WindowsVulkanTarget.FrameObservation> Frames { get; } = [];
        internal List<WindowsVulkanTarget.Retirement> Retirement { get; } = [];
        internal int Injected { get; private set; }

        internal WindowsVulkanTarget.Callbacks Callbacks => new(Observe, CreatePresenter,
            BeforeOperation, BeforeInitialize, Retirement.Add, ReportSuboptimal);

        private VulkanProbe.IPresentationBackend CreatePresenter(VulkanProbe.PresentationDevice device) =>
            VulkanProbe.CreateGaneshPresenter(device, () => BeforeOperation(VulkanProbe.PresentationStep.Submit));

        internal void Arm(FrameworkQualificationForm form)
        {
            armed = true;
            if (fault == Fault.Recreate) form.ClientSize = new(590, 450);
        }

        private bool ReportSuboptimal()
        {
            if (fault != Fault.Suboptimal || Injected != 0) return false;
            Injected++;
            return true;
        }

        private void Observe(WindowsVulkanTarget.FrameObservation frame)
        {
            Frames.Add(frame);
            VisibleFrames.Add(new(frame.Generation, frame.Width, frame.Height, frame.Scale, frame.ValidationErrors));
            if (fault == Fault.OutOfDate && Frames.Count == 1) armed = true;
        }

        private void BeforeInitialize()
        {
            if (fault != Fault.Initialize || !armed) return;
            Injected++;
            throw new GpuTargetException(GpuTargetFailure.InitializationFailed, "Injected initialization failure.");
        }

        private void BeforeOperation(VulkanProbe.PresentationStep step)
        {
            if (!armed || Injected >= (fault is Fault.DeviceLost or Fault.SurfaceLost ? 2 : 1)) return;
            var expected = fault switch {
                Fault.Acquire or Fault.SurfaceLost or Fault.OutOfDate => VulkanProbe.PresentationStep.Acquire,
                Fault.Submit => VulkanProbe.PresentationStep.Submit,
                Fault.Present or Fault.DeviceLost => VulkanProbe.PresentationStep.Present,
                Fault.Recreate => VulkanProbe.PresentationStep.Recreate,
                _ => throw new InvalidOperationException("The selected failure is outside the WSI operation sequence.")
            };
            if (step != expected) return;
            Injected++;
            if (fault is Fault.DeviceLost or Fault.SurfaceLost or Fault.OutOfDate) {
                var status = fault switch {
                    Fault.DeviceLost => Result.ErrorDeviceLost,
                    Fault.SurfaceLost => Result.ErrorSurfaceLostKhr,
                    _ => Result.ErrorOutOfDateKhr
                };
                throw new VulkanProbe.PresentationException(status, $"Injected {step} failure {Injected}");
            }
            var failure = fault == Fault.Recreate ? GpuTargetFailure.SurfaceLost : GpuTargetFailure.PresentationFailed;
            throw new GpuTargetException(failure, $"Injected {step} failure {Injected}.");
        }

        internal void Verify()
        {
            Require(Retirement.All(run => run.Created == run.Destroyed && run.ValidationErrors == 0),
                "A Vulkan swapchain was retained or Vulkan validation reported an error.");
            Require(Frames.All(frame => frame.ValidationErrors == 0 &&
                frame.EndState is { Layout: (uint)ImageLayout.PresentSrcKhr } end &&
                frame.StartState is { } start && start.QueueFamily == end.QueueFamily &&
                start.Layout is (uint)ImageLayout.Undefined or (uint)ImageLayout.PresentSrcKhr),
                "A displayed frame has invalid Vulkan state.");
            if (fault == Fault.None) {
                Require(Frames.Select(frame => frame.Generation).Distinct().Count() >= 8 &&
                    Frames.Any(frame => frame.ExplicitState) && Frames.Any(frame => !frame.ExplicitState),
                    "The run did not present every resize and both checked present paths.");
                Require(Retirement.Count == 1 && Retirement[0].Aborted >= 2,
                    "A stale or closing frame was not retired without presentation.");
            } else {
                int expected = fault is Fault.DeviceLost or Fault.SurfaceLost ? 2 : 1;
                Require(Injected == expected, "The expected bounded failure sequence did not run.");
                if (fault is Fault.OutOfDate or Fault.Suboptimal)
                    Require(Retirement.Count == 1 && Frames[1].Generation > Frames[0].Generation &&
                        Frames[0].Suboptimal == (fault == Fault.Suboptimal),
                        "The WSI status did not trigger a new swapchain in the original session.");
            }
        }
    }
}
