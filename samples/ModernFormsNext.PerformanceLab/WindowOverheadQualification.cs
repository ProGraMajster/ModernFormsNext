using System.Diagnostics;
using System.Drawing;
using System.Text.Json;
using System.Runtime.InteropServices;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.WindowKit.Backend;
using IOPath = System.IO.Path;

namespace ModernFormsNext.PerformanceLab;

/// <summary>Measures two real framework windows and observes resource release outside paint.</summary>
internal static class WindowOverheadQualification
{
    private sealed record Observation(string Phase, ProcessSample Process, int OpenWindows);

    internal static int Run(string backend, string outputPath, bool retention = false)
    {
        var requested = backend switch
        {
            "software" => HardwareRenderingBackend.Auto,
            "opengl" => HardwareRenderingBackend.OpenGL,
            "angle" => HardwareRenderingBackend.AngleD3D11,
            _ => throw new ArgumentException("Choose software, opengl, or angle.")
        };
        bool software = backend == "software";
        string output = IOPath.GetFullPath(outputPath);
        if (Directory.Exists(output) || File.Exists(output))
            throw new ArgumentException("The results path already exists.");

        using var process = Process.GetCurrentProcess();
        var workload = new StartupScenario();
        var observations = new List<Observation> { new("before-bootstrap", ProcessSample.Capture(process), 0) };
        Application.ConfigureRendering(new RenderingOptions {
            Mode = software ? RenderingMode.Software : RenderingMode.Hardware,
            HardwareBackend = requested
        });
        FrameworkBootstrap.EnsureInitialized();

        using var profiler = PerformanceProfiler.Start(new PerformanceProfilerOptions { FrameCapacity = 512 });
        using var primary = CreateWindow("Primary", new(40, 100));
        using var timer = new Timer { Interval = 25 };

        Form? secondary = null;
        PerformanceFrameMetrics firstPrimary = default, firstSecondary = default, dpiFrame = default;
        double secondaryCloseMs = 0, primaryCloseMs = 0;
        LabEnvironment? environment = null;
        Exception? failure = null;
        var scenarioClock = Stopwatch.StartNew();
        long phaseStart = Stopwatch.GetTimestamp();
        int phase = 0;
        primary.Shown += (_, _) => timer.Start();
        timer.Tick += (_, _) =>
        {
            try
            {
                if (scenarioClock.Elapsed > TimeSpan.FromSeconds(15))
                    throw new TimeoutException($"Window overhead measurement timed out in phase {phase}.");

                switch (phase)
                {
                    case 0:
                        firstPrimary = FirstFrame(primary, 0);
                        if (!firstPrimary.Completed || !Settled()) return;
                        Record("one-window", 1);
                        secondary = CreateWindow("Secondary", new(540, 100));
                        secondary.Show();
                        break;

                    case 1:
                        firstSecondary = FirstFrame(secondary!, firstPrimary.SourceId);
                        if (!firstSecondary.Completed || !Settled()) return;
                        Record("two-windows", 2);
                        if (retention)
                        {
                            ApplySyntheticDpi(secondary!.PlatformHandle.Handle);
                            break;
                        }
                        CloseSecondary();
                        phase = 2;
                        break;

                    case 2:
                        dpiFrame = profiler.Capture().Frames.FirstOrDefault(frame =>
                            frame.Completed && frame.SourceId == firstSecondary.SourceId &&
                            frame.Sequence > firstSecondary.Sequence &&
                            frame.RenderInfo is { Boundary: PerformanceFrameBoundary.NativePaint, Scale: 1.5 });
                        if (!dpiFrame.Completed || !Settled()) return;
                        if (secondary!.RenderingDiagnostics.FailureReason != RenderingFailureReason.None)
                            throw new InvalidOperationException("The selected renderer failed during synthetic DPI.");
                        Record("secondary-dpi-144", 2);
                        CloseSecondary();
                        break;

                    case 3:
                        if (!Settled()) return;
                        Record("secondary-closed", 1);
                        // Environment queries stay outside the measured phases.
                        environment = WindowsEnvironment.Read(primary.PlatformHandle.Handle);
                        timer.Stop();
                        long closing = Stopwatch.GetTimestamp();
                        primary.Close();
                        primaryCloseMs = Stopwatch.GetElapsedTime(closing).TotalMilliseconds;
                        break;
                }
                phaseStart = Stopwatch.GetTimestamp();
                phase++;
            }
            catch (Exception error)
            {
                failure = error;
                timer.Stop();
                primary.Close();
            }
        };
        try { Application.Run(primary); }
        finally { secondary?.Dispose(); }
        if (failure is not null) throw failure;
        if (phase != 4 || environment is null)
            throw new InvalidOperationException("The multiwindow diagnostic did not finish.");

        Record("both-closed", 0);
        if (retention)
        {
            long closed = Stopwatch.GetTimestamp();
            foreach (int seconds in new[] { 5, 15 })
            {
                var delay = TimeSpan.FromSeconds(seconds) - Stopwatch.GetElapsedTime(closed);
                if (delay > TimeSpan.Zero) Thread.Sleep(delay);
                Record($"both-closed-idle-{seconds}s", 0);
            }
        }
        Directory.CreateDirectory(output);
        using var stream = new FileStream(IOPath.Combine(output, retention ? "window-retention.json" : "window-overhead.json"), FileMode.CreateNew);
        if (retention)
        {
            JsonSerializer.Serialize(stream, new {
                Schema = 1, Workload = workload.WorkloadVersion, RequestedBackend = backend, Environment = environment,
                ProcessId = process.Id, Stopwatch.Frequency, FirstCompleteNativePaints = new[] { firstPrimary, firstSecondary },
                SyntheticDpiFrame = dpiFrame, SecondaryCloseMs = secondaryCloseMs, PrimaryCloseMs = primaryCloseMs,
                Phases = observations
            }, new JsonSerializerOptions { WriteIndented = true });
            return 0;
        }
        JsonSerializer.Serialize(stream, new {
            Schema = 1, Workload = workload.WorkloadVersion, RequestedBackend = backend, Environment = environment,
            FirstCompleteNativePaints = new[] { firstPrimary, firstSecondary }, Phases = observations
        }, new JsonSerializerOptions { WriteIndented = true });
        return 0;

        bool Settled() => Stopwatch.GetElapsedTime(phaseStart).TotalMilliseconds >= (retention ? 1000 : 450);

        void CloseSecondary()
        {
            long closing = Stopwatch.GetTimestamp();
            secondary!.Close();
            secondary.Dispose();
            secondaryCloseMs = Stopwatch.GetElapsedTime(closing).TotalMilliseconds;
            secondary = null;
        }

        void Record(string label, int windows) => observations.Add(new(label, ProcessSample.Capture(process), windows));

        Form CreateWindow(string label, Point position)
        {
            var form = new Form {
                Text = $"ModernFormsNext PerformanceLab — {label}",
                ClientSize = new(420, 400), StartPosition = FormStartPosition.Manual,
                Location = position, UseSystemDecorations = true
            };
            form.Controls.Add(workload.CreateContent());
            return form;
        }

        PerformanceFrameMetrics FirstFrame(Form form, long otherWindow)
        {
            var state = form.RenderingDiagnostics;
            if (state.FailureReason != RenderingFailureReason.None)
                throw new InvalidOperationException($"{form.Text} could not use {backend}. {state.FailureDetails}");
            if (state.ActiveMode != (software ? RenderingMode.Software : RenderingMode.Hardware) ||
                (!software && state.ActiveHardwareBackend != requested))
                return default;
            return profiler.Capture().Frames.FirstOrDefault(frame =>
                frame.Completed && frame.SourceId != otherWindow &&
                frame.RenderInfo is { Boundary: PerformanceFrameBoundary.NativePaint, IsOffscreen: false,
                    Redraw: PerformanceRedraw.FullSurface, PixelWidth: > 0, PixelHeight: > 0 } &&
                frame.Work.ControlsRepainted > 0);
        }
    }

    private static void ApplySyntheticDpi(nint window)
    {
        if (!GetWindowRect(window, out var bounds))
            throw new InvalidOperationException("The secondary window does not have a native rectangle.");
        const int dpi = 144;
        // Deliver the notification to the owned HWND without changing display settings.
        SendMessage(window, 0x02E0, (nuint)((dpi << 16) | dpi), ref bounds); // WM_DPICHANGED
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        internal int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint hwnd, out NativeRect bounds);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint hwnd, uint message, nuint value, ref NativeRect bounds);
}
