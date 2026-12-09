using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;
using Vortice.Direct3D12;
using Vortice.Direct3D12.Debug;
using static Vortice.Direct3D12.D3D12;

namespace ModernFormsNext.GpuQualification;

internal static partial class Program
{
    private const string NativeHash = "8e47413425d46eb3207ff6c75a46e4aa012c7faa93bc554da4f6421e052ab112";
    private const string ManagedHash = "ac85ce96b323c18ec5c5b93a909d27bc0051e5511550bdfd2f1c72edb49180d3";

    [STAThread]
    private static int Main(string[] args)
    {
        if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64 ||
            args.Length is < 1 or > 2 || !TryReadMode(args.Length == 2 ? args[1] : "", out var mode)) {
            Console.Error.WriteLine("Usage: <unused evidence.json> [--probe-debug|--probe-rtx|--probe-intel|--debug|--debug-intel|--composition-rtx|--composition-intel|--gpu-validation|--fault-initialize|--fault-present|--fault-resize|--fault-drawable|--fault-removal|--close-during-paint]");
            return 2;
        }

        try {
            using var output = new FileStream(args[0], FileMode.CreateNew);
            var json = new JsonSerializerOptions { WriteIndented = true };
            if (mode.Probe || mode.Debug) {
                var result = D3D12GetDebugInterface<ID3D12Debug>(out var debug);
                using (debug) {
                    if (result.Failure || debug is null || mode.Probe) {
                        bool available = result.Success && debug is not null;
                        JsonSerializer.Serialize(output, new { DebugLayer = available ? "Available" : "Unavailable", HResult = $"0x{result.Code:X8}" }, json);
                        return available ? 0 : 3;
                    }
                    debug.EnableDebugLayer();
                    if (mode.GpuValidation) {
                        using var settings = debug.QueryInterface<ID3D12Debug1>();
                        settings.SetEnableGPUBasedValidation(true);
                    }
                }
            }

            VerifyPair();
            var dredResult = D3D12GetDebugInterface<ID3D12DeviceRemovedExtendedDataSettings1>(out var dred);
            using (dred) {
                if (dred is not null) {
                    dred.SetAutoBreadcrumbsEnablement(DredEnablement.ForcedOn);
                    dred.SetPageFaultEnablement(DredEnablement.ForcedOn);
                    dred.SetBreadcrumbContextEnablement(DredEnablement.ForcedOn);
                }
            }

            if (mode.AdapterProbe) return ProbeAdapter(output, json, mode.Intel, dredResult.Code);
            if (mode.Composition) return ProbeComposition(output, json, mode.Intel);

            var qualification = new Direct3D12Qualification(mode.Debug, mode.Fault, mode.SimulateRemoval, mode.Intel);
            var selection = new ExperimentalGpuSelection(GpuRenderingEngine.Ganesh, GpuTechnology.Direct3D12,
                window => Direct3D12Target.CreateProvider(window, qualification));
            var backend = new GpuRenderingBackend(
                new RenderingSelection(RenderingMode.Hardware, FallbackPolicy: RenderingFallbackPolicy.Software), selection);
            bool initialFault = mode.Fault == FaultPoint.Initialize;
            Action<FrameworkQualificationForm>? inject = mode.Fault == FaultPoint.None || initialFault ? null : form => {
                qualification.FaultArmed = true;
                if (mode.Fault == FaultPoint.Resize) form.ClientSize = new(590, 450);
            };

            using var form = new FrameworkQualificationForm(backend, qualification.VisibleFrames,
                GpuRenderingEngine.Ganesh, GpuTechnology.Direct3D12, exerciseLifecycle: true, inject, initialFault, mode.CloseWhilePainting);
            string? failure = null;
            try {
                Application.Run(form);
                if (form.Failure is not null) throw form.Failure;
                Require(form.Passed && form.ClosedNormally && backend.Active.Mode is null, "The Form did not finish and release its renderer.");
                Require(qualification.DebugErrors == 0, "Direct3D validation reported errors.");
                Require(qualification.RetainedSessions == 0 && qualification.ActualDeviceRemovals == 0, "Unexpected Direct3D device failure or retained session.");
                Require(qualification.InitializedSessions == qualification.RetiredSessions, "A session did not retire.");
                VerifyLoadedNative();
                if (mode.CloseWhilePainting)
                    Require(form.Checks.Any(check => check.Contains("frame lease was still active", StringComparison.Ordinal)),
                        "The Form did not close during a borrowed frame.");
                if (mode.Fault == FaultPoint.None) {
                    Require(qualification.Frames.Select(frame => frame.BufferIndex).Distinct().Count() == 2 &&
                        qualification.Frames.Select(frame => frame.Generation).Distinct().Count() >= 3, "The run did not exercise both buffers and all extents.");
                    Require(qualification.Frames.All(frame => frame is { State: 0, FlushSucceeded: true, SemaphoresScheduled: false, Submitted: true, PresentHResult: 0 }),
                        "A presented frame violated the checked handoff.");
                }
                else {
                    int attempts = mode.SimulateRemoval ? 2 : 1;
                    Require(qualification.InjectedFailures == attempts && qualification.TargetAttempts == attempts,
                        "The simulated failure did not use the bounded recovery and fallback policy.");
                }
            }
            catch (Exception error) {
                failure = error.ToString();
                Console.Error.WriteLine(error);
            }

            JsonSerializer.Serialize(output, new {
                Window = form.Text, Passed = failure is null, Failure = failure, form.ClosedNormally,
                qualification.DeviceName, Runtime = RuntimeInformation.FrameworkDescription,
                NativeSha256 = NativeHash, ManagedSha256 = ManagedHash,
                mode.Debug, mode.GpuValidation, mode.CloseWhilePainting, DredSettings = $"0x{dredResult.Code:X8}",
                Fault = mode.Fault.ToString(), mode.SimulateRemoval, qualification.TargetAttempts,
                qualification.InjectedFailures, qualification.ActualDeviceRemovals, qualification.InitializedSessions,
                qualification.RetiredSessions, qualification.RetainedSessions, qualification.Frames,
                form.Checks, form.TransitionFailures, qualification.DebugErrors, qualification.DebugMessages,
                qualification.RetirementDiagnostics
            }, json);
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
        Require(System.IO.Path.GetFullPath(managed).Equals(System.IO.Path.Combine(AppContext.BaseDirectory, "SkiaSharp.dll"), StringComparison.OrdinalIgnoreCase),
            "The experimental managed assembly did not load from the fixture directory.");
        Require(HashFile(managed) == ManagedHash && HashFile(System.IO.Path.Combine(AppContext.BaseDirectory, "libSkiaSharp.dll")) == NativeHash,
            "The SkiaSharp assets do not match the qualified managed and native pair.");
    }

    private static void VerifyLoadedNative()
    {
        using var process = Process.GetCurrentProcess();
        string path = process.Modules.Cast<ProcessModule>()
            .Single(module => module.ModuleName.Equals("libSkiaSharp.dll", StringComparison.OrdinalIgnoreCase)).FileName;
        Require(System.IO.Path.GetFullPath(path).Equals(System.IO.Path.Combine(AppContext.BaseDirectory, "libSkiaSharp.dll"), StringComparison.OrdinalIgnoreCase),
            "The process loaded native Skia from an unexpected directory.");
    }

    private static string HashFile(string path)
    {
        using var file = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant();
    }

    private static bool TryReadMode(string value, out Mode mode)
    {
        mode = value switch {
            "" => new(),
            "--probe-debug" => new(Probe: true),
            "--probe-rtx" => new(Debug: true, AdapterProbe: true),
            "--probe-intel" => new(Debug: true, AdapterProbe: true, Intel: true),
            "--debug" => new(Debug: true),
            "--debug-intel" => new(Debug: true, Intel: true),
            "--composition-rtx" => new(Debug: true, Composition: true),
            "--composition-intel" => new(Debug: true, Intel: true, Composition: true),
            "--gpu-validation" => new(Debug: true, GpuValidation: true),
            "--close-during-paint" => new(Debug: true, CloseWhilePainting: true),
            "--fault-initialize" => new(Fault: FaultPoint.Initialize),
            "--fault-present" => new(Debug: true, Fault: FaultPoint.Present),
            "--fault-resize" => new(Debug: true, Fault: FaultPoint.Resize),
            "--fault-drawable" => new(Debug: true, Fault: FaultPoint.Drawable),
            "--fault-removal" => new(Debug: true, Fault: FaultPoint.Present, SimulateRemoval: true),
            _ => default
        };
        return value is "" or "--probe-debug" or "--probe-rtx" or "--probe-intel" or "--debug" or "--debug-intel" or "--composition-rtx" or "--composition-intel" or "--gpu-validation" or
            "--fault-initialize" or "--fault-present" or "--fault-resize" or "--fault-drawable" or "--fault-removal" or "--close-during-paint";
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private readonly record struct Mode(bool Probe = false, bool Debug = false, bool GpuValidation = false,
        FaultPoint Fault = FaultPoint.None, bool SimulateRemoval = false, bool CloseWhilePainting = false,
        bool AdapterProbe = false, bool Intel = false, bool Composition = false);
}
