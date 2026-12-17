using System.Diagnostics;
using System.Drawing;
using System.Text.Json;
using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;

namespace ModernFormsNext.GpuQualification;

internal static partial class Program
{
    private static int RunMultiwindowRetirement(string outputPath, string name)
    {
        using var output = new FileStream(outputPath, FileMode.CreateNew);
        var engine = name == "graphite" ? GpuRenderingEngine.Graphite : GpuRenderingEngine.Ganesh;
        var start = Stopwatch.StartNew();
        var samples = new List<object>();
        string? failure = null;
        int phase = 0, healthyAtFault = 0, ticks = 0;
        try {
            VerifyPair();
            var left = new MultiwindowState("Vulkan timeout A", new(80, 90), engine);
            var right = new MultiwindowState("Vulkan timeout B", new(430, 90), engine);
            var healthy = new MultiwindowState("Vulkan peer", new(80, 400), engine);
            var refused = new MultiwindowState("Vulkan admission", new(430, 400), engine);
            using var leftForm = left.Form;
            using var rightForm = right.Form;
            using var healthyForm = healthy.Form;
            using var refusedForm = refused.Form;
            using var timer = new Timer { Interval = 30 };

            void Sample(string label)
            {
                using var process = Process.GetCurrentProcess();
                samples.Add(new {
                    Label = label, TimeMs = start.Elapsed.TotalMilliseconds, DispatcherTicks = ticks,
                    Owners = WindowsVulkanTarget.ReservedSessions, process.PrivateMemorySize64, process.WorkingSet64,
                    Left = left.Observation, Right = right.Observation, Healthy = healthy.Observation,
                    Refused = refused.Observation
                });
            }

            void Stop()
            {
                timer.Stop();
                refusedForm.Close();
                rightForm.Close();
                leftForm.Close();
                healthyForm.Close();
            }

            healthyForm.Shown += (_, _) => {
                leftForm.Show();
                rightForm.Show();
                timer.Start();
            };
            timer.Tick += (_, _) => {
                ticks++;
                try {
                    Require(start.Elapsed < TimeSpan.FromSeconds(12), "The multiwindow scenario timed out.");
                    healthyForm.Invalidate();
                    switch (phase) {
                        case 0:
                            if (left.Presents < 2) leftForm.Invalidate();
                            if (right.Presents < 2) rightForm.Invalidate();
                            if (Math.Min(Math.Min(left.Presents, right.Presents), healthy.Presents) < 2) return;
                            Require(WindowsVulkanTarget.ReservedSessions == 3, "The three Vulkan sessions did not open.");
                            Sample("Three active Vulkan windows");
                            left.HoldProof = right.HoldProof = true;
                            leftForm.Invalidate();
                            rightForm.Invalidate();
                            phase = 1;
                            break;
                        case 1:
                            if (!left.Unresolved || !right.Unresolved || !left.Software || !right.Software) return;
                            Require(WindowsVulkanTarget.ReservedSessions == 3, "A timeout lost a reservation.");
                            healthyAtFault = healthy.Presents;
                            refusedForm.Show();
                            Sample("Two unresolved owners and a Vulkan peer");
                            phase = 2;
                            break;
                        case 2:
                            if (!refused.Software || healthy.Presents < healthyAtFault + 8) return;
                            Require(refused.Presents == 0 && !refused.Unresolved &&
                                WindowsVulkanTarget.ReservedSessions == 3, "A new target exceeded the limit.");
                            Require(healthyForm.ExperimentalRenderingDiagnostics is { ActiveEngine: var activeEngine }
                                && activeEngine == engine, "The healthy peer left Vulkan.");
                            Sample("New window uses Software and the healthy peer continues");
                            Stop();
                            break;
                    }
                }
                catch (Exception error) {
                    Sample($"Failed at phase {phase}");
                    failure = error.ToString();
                    Stop();
                }
            };
            Application.Run(healthyForm);
            Require(failure is null && phase == 2 && samples.Count == 3, failure ?? "The scenario ended early.");
            Require(left.ValidationErrors == 0 && right.ValidationErrors == 0 &&
                healthy.Retired is { ValidationErrors: 0 } retired && retired.Created == retired.Destroyed &&
                WindowsVulkanTarget.ReservedSessions == 2,
                "A proven close failed to retire resources independently of the two held owners.");
            Sample("Healthy Vulkan session closed");
        }
        catch (Exception error) {
            failure = error.ToString();
            Console.Error.WriteLine(error);
        }
        JsonSerializer.Serialize(output, new { Passed = failure is null, Failure = failure, Engine = name,
            Samples = samples }, new JsonSerializerOptions { WriteIndented = true });
        return failure is null ? 0 : 1;
    }

    private sealed class MultiwindowState
    {
        internal readonly Form Form;
        internal bool HoldProof;
        internal int Presents, ValidationErrors;
        internal WindowsVulkanTarget.FrameObservation? LastPresent;
        internal WindowsVulkanRetirement.Observation? Queue;
        internal WindowsVulkanTarget.Retirement? Retired;
        internal bool Unresolved => Queue is { Unresolved: true };
        internal bool Software => Form.RenderingDiagnostics.ActiveMode == RenderingMode.Software;
        internal object Observation => new { Presents, ValidationErrors, Queue, Retired, Software, Form.Visible, Form.ClientSize, Render = Form.ExperimentalRenderingDiagnostics?.ToString() };

        internal MultiwindowState(string title, Point position, GpuRenderingEngine engine, Size? extent = null)
        {
            var callbacks = new WindowsVulkanTarget.Callbacks(frame => { Presents++; ValidationErrors = frame.ValidationErrors; LastPresent = frame; },
                engine == GpuRenderingEngine.Ganesh ? device => VulkanProbe.CreateGaneshPresenter(device) : null, Retire: value => Retired = value,
                FrameLimit: 2, ObserveQueue: value => Queue = value, ObserveRetirement: () => !HoldProof,
                UseCoreDriverProperties: extent.HasValue && engine == GpuRenderingEngine.Graphite);
            var selection = new ExperimentalGpuSelection(engine, GpuTechnology.Vulkan,
                window => WindowsVulkanTarget.CreateProvider(window, callbacks));
            Form = new MultiwindowForm(new GpuRenderingBackend(new RenderingSelection(RenderingMode.Hardware, FallbackPolicy: RenderingFallbackPolicy.Software), selection)) {
                Text = title, Location = position, ClientSize = extent ?? new(300, 240),
                UseSystemDecorations = true, StartPosition = FormStartPosition.Manual,
            };
        }
    }

    private sealed class MultiwindowForm(IRenderingBackend backend) : Form(backend)
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Canvas.Clear(SKColors.DarkSlateBlue);
        }
    }
}
