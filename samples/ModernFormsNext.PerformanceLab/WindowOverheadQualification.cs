using System.Diagnostics;
using System.Drawing;
using System.Text.Json;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.WindowKit.Backend;
using IOPath = System.IO.Path;

namespace ModernFormsNext.PerformanceLab;

/// <summary>Measures two real framework windows and observes resource release outside paint.</summary>
internal static class WindowOverheadQualification
{
    private sealed record Observation(string Phase, ProcessSample Process, int OpenWindows);

    internal static int Run(string backend, string outputPath)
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
        PerformanceFrameMetrics firstPrimary = default, firstSecondary = default;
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
                        secondary!.Close();
                        secondary.Dispose();
                        secondary = null;
                        break;

                    case 2:
                        if (!Settled()) return;
                        Record("secondary-closed", 1);
                        // Environment queries stay outside the measured phases.
                        environment = WindowsEnvironment.Read(primary.PlatformHandle.Handle);
                        timer.Stop();
                        primary.Close();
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
        if (phase != 3 || environment is null)
            throw new InvalidOperationException("The multiwindow diagnostic did not finish.");

        Record("both-closed", 0);
        Directory.CreateDirectory(output);
        using var stream = new FileStream(IOPath.Combine(output, "window-overhead.json"), FileMode.CreateNew);
        JsonSerializer.Serialize(stream, new {
            Schema = 1, Workload = workload.WorkloadVersion, RequestedBackend = backend, Environment = environment,
            FirstCompleteNativePaints = new[] { firstPrimary, firstSecondary }, Phases = observations
        }, new JsonSerializerOptions { WriteIndented = true });
        return 0;

        bool Settled() => Stopwatch.GetElapsedTime(phaseStart).TotalMilliseconds >= 450;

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
}
