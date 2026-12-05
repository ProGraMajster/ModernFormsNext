using System.Text.Json;
using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit.Platform;

namespace ModernFormsNext.GpuQualification;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length != 1) {
            Console.Error.WriteLine("Supply a local JSON evidence path.");
            return 2;
        }
        try {
            var frames = new List<WindowsGraphiteTarget.FrameObservation>();
            var scenario = new List<FrameworkFrameObservation>();
            var selection = new ExperimentalGpuSelection(GpuRenderingEngine.Graphite, GpuTechnology.Vulkan,
                window => WindowsGraphiteTarget.CreateProvider(window, frame => {
                    frames.Add(frame);
                    scenario.Add(new(frame.Generation, frame.Width, frame.Height, frame.Scale, frame.ValidationErrors));
                }));
            var backend = new GpuRenderingBackend(
                new RenderingSelection(RenderingMode.Hardware, FallbackPolicy: RenderingFallbackPolicy.Software), selection);
            using var form = new FrameworkQualificationForm(backend, scenario, GpuRenderingEngine.Graphite, GpuTechnology.Vulkan);
            Application.Run(form);
            if (form.Failure is not null) throw form.Failure;
            Require(form.Passed && form.ClosedNormally, "The fixture closed before completing the qualification.");
            Require(backend.Active.Mode is null, "The renderer still reports an active window after close.");
            File.WriteAllText(args[0], JsonSerializer.Serialize(new {
                Window = form.Text, form.Device, RequestedMode = "Hardware", RequestedEngine = "Graphite",
                RequestedTechnology = "Vulkan", ActiveEngine = "Graphite", ActiveTechnology = "Vulkan",
                Fallback = "Software", Frames = frames, form.Checks, form.ClosedNormally
            }, new JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }
        catch (Exception error) {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
