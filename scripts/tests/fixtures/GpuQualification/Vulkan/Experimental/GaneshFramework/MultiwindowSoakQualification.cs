using System.Diagnostics;
using System.Text.Json;
using ModernFormsNext.Rendering;

namespace ModernFormsNext.GpuQualification;

internal static partial class Program
{
    private static int RunMultiwindowSoak(string outputPath, string name)
    {
        using var output = new FileStream(outputPath, FileMode.CreateNew);
        var engine = name == "graphite" ? GpuRenderingEngine.Graphite : GpuRenderingEngine.Ganesh;
        var start = Stopwatch.StartNew();
        var samples = new List<object>();
        string? failure = null;
        string? nativeModule = null;
        try {
            VerifyPair();
            var main = new MultiwindowState("Vulkan persistent peer", new(72, 72), engine, new(1440, 900));
            using var mainForm = main.Form;
            using var timer = new Timer { Interval = 60 };
            MultiwindowState? left = null, right = null;
            long leftGeneration = 0, rightGeneration = 0;
            int cycle = 0, phase = 0, liveDispatcherTicks = 0, idleSample = 0;
            TimeSpan idleStart = TimeSpan.Zero;
            int[] idleSeconds = [5, 15, 25];

            void Sample(string label)
            {
                using var process = Process.GetCurrentProcess();
                samples.Add(new {
                    Label = label, Cycle = cycle, TimeMs = start.Elapsed.TotalMilliseconds,
                    DispatcherTicks = liveDispatcherTicks, Owners = WindowsVulkanTarget.ReservedSessions,
                    process.PrivateMemorySize64, process.WorkingSet64,
                    Peer = main.Observation, Left = left?.LastPresent, Right = right?.LastPresent,
                    LeftRetired = left?.Retired, RightRetired = right?.Retired,
                });
            }

            void CloseTemporary()
            {
                left?.Form.Close();
                right?.Form.Close();
            }

            void Stop()
            {
                timer.Stop();
                CloseTemporary();
                mainForm.Close();
            }

            mainForm.Shown += (_, _) => timer.Start();
            timer.Tick += (_, _) => {
                liveDispatcherTicks++;
                try {
                    Require(start.Elapsed < TimeSpan.FromSeconds(55), "The larger-surface observation timed out.");
                    Require(!main.Software && left?.Software != true && right?.Software != true,
                        "A larger-surface fixture fell back to Software.");
                    if (phase != 3) mainForm.Invalidate();
                    switch (phase) {
                        case 0:
                            if (main.Presents < 4) return;
                            if (cycle == 0) Sample("Persistent peer ready");
                            cycle++;
                            left = new MultiwindowState("Vulkan large window A", new(120, 110), engine, new(1080, 700));
                            right = new MultiwindowState("Vulkan large window B", new(390, 220), engine, new(1080, 700));
                            left.Form.Show();
                            right.Form.Show();
                            phase = 1;
                            break;
                        case 1:
                            if (left!.LastPresent is not { } l || right!.LastPresent is not { } r) return;
                            Require(WindowsVulkanTarget.ReservedSessions == 3, "The three live sessions did not open.");
                            leftGeneration = l.Generation;
                            rightGeneration = r.Generation;
                            left.Form.ClientSize = new(1280, 800);
                            right.Form.ClientSize = new(1220, 760);
                            left.Form.Invalidate();
                            right.Form.Invalidate();
                            phase = 2;
                            break;
                        case 2:
                            if (left!.LastPresent is not { } a || a.Generation <= leftGeneration ||
                                right!.LastPresent is not { } b || b.Generation <= rightGeneration) return;
                            Require(a.Width >= 1_200 && a.Height >= 700 && b.Width >= 1_200 && b.Height >= 700,
                                "The successor surfaces did not reach the requested larger extent.");
                            Sample("Larger successor surfaces presented");
                            CloseTemporary();
                            Require(ClosedWithProof(left) && ClosedWithProof(right) && WindowsVulkanTarget.ReservedSessions == 1,
                                "Closing the new surfaces did not retire their independent sessions.");
                            Sample("Temporary windows closed and retired");
                            left.Form.Dispose();
                            right.Form.Dispose();
                            left = right = null;
                            phase = 0;
                            if (cycle == 4) {
                                idleStart = start.Elapsed;
                                phase = 3;
                            }
                            break;
                        case 3:
                            if (start.Elapsed - idleStart < TimeSpan.FromSeconds(idleSeconds[idleSample])) return;
                            Sample($"Idle {idleSeconds[idleSample]} seconds");
                            if (++idleSample == idleSeconds.Length) {
                                nativeModule = VerifyLoadedNative();
                                Stop();
                            }
                            break;
                    }
                }
                catch (Exception error) {
                    failure = error.ToString();
                    Stop();
                }
            };
            Application.Run(mainForm);
            Require(failure is null && cycle == 4 && idleSample == idleSeconds.Length && ClosedWithProof(main) &&
                WindowsVulkanTarget.ReservedSessions == 0, failure ?? "The larger-surface scenario ended early.");
            Sample("Persistent peer closed and retired");
        }
        catch (Exception error) {
            failure = error.ToString();
            Console.Error.WriteLine(error);
        }
        JsonSerializer.Serialize(output, new { Passed = failure is null, Failure = failure, Engine = name,
            NativeSha256 = NativeHash, NativeModule = nativeModule, Samples = samples },
            new JsonSerializerOptions { WriteIndented = true });
        return failure is null ? 0 : 1;

        static bool ClosedWithProof(MultiwindowState state) =>
            state.Queue is { Unresolved: false } &&
            state.Retired is { ValidationErrors: 0 } retired && retired.Created == retired.Destroyed;
    }
}
