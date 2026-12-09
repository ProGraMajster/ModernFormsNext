using Android.OS;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.WindowKit.Backend.Android;
using SkiaSharp;
using System.Diagnostics;
using Mfn = ModernFormsNext.Application;

namespace ModernFormsNext.RenderingQualification;

public sealed partial class ProductionActivity
{
    private sealed record RetentionSample(string Phase, int Cycle, int SizeStep,
        double ElapsedMilliseconds, int PssKiB, int NativePssKiB, long NativeHeapAllocatedBytes,
        long ManagedAllocatedBytes, long ProcessCpuMilliseconds, long PaintSequence,
        long SourceId, long? BackingGeneration, int? PixelWidth, int? PixelHeight);

    private void StartRetentionProbe()
    {
        if (mode is not ("software" or "gles"))
            throw new ArgumentException("Retention qualification requires explicit Software or OpenGL ES.");

        RenderingMode expected = mode == "gles" ? RenderingMode.Hardware : RenderingMode.Software;
        var form = new WorkloadForm();
        var samples = new List<RetentionSample>();
        var timer = Stopwatch.StartNew();
        profiler = PerformanceProfiler.Start(new PerformanceProfilerOptions { FrameCapacity = 1024 });
        handler = new Handler(Looper.MainLooper!);

        PerformanceFrameMetrics mainFrame = default;
        PerformanceFrameMetrics popupFrame = default;
        PopupWindow? popup = null;
        System.Drawing.Point position = default;
        int cycle = 0;
        int sizeStep = 0;
        long popupSequence = 0;
        bool closed = false;
        TimeSpan nextPhase = TimeSpan.Zero;
        TimeSpan idleStart = TimeSpan.Zero;
        int idleIndex = 0;
        int[] idleSeconds = [5, 15, 30];

        void Sample(string phase, PerformanceFrameMetrics frame)
        {
            var counts = Counters.Read();
            var render = frame.RenderInfo;
            samples.Add(new(phase, cycle, sizeStep, timer.Elapsed.TotalMilliseconds,
                counts.PssKiB, counts.NativePssKiB, global::Android.OS.Debug.NativeHeapAllocatedSize,
                counts.Allocated, counts.CpuMs, frame.Sequence, frame.SourceId,
                render.BackingGeneration, render.PixelWidth, render.PixelHeight));
        }

        void SetPopupExtent()
        {
            popup!.Size = new(160 + 24 * sizeStep, 100 + 16 * sizeStep);
            popup.Show(position);
            popup.Invalidate();
        }

        void Tick()
        {
            try
            {
                if (timer.Elapsed > TimeSpan.FromSeconds(60))
                    throw new TimeoutException("The resize, close, or idle phase did not complete.");

                var capture = profiler.Capture();
                var frames = capture.Frames.Where(frame => frame.Completed && frame.RenderInfo.Backend == "Android" &&
                    frame.RenderInfo.ActiveMode == expected);
                if (mainFrame.Sequence == 0)
                {
                    if (form.RenderingDiagnostics.FailureReason != RenderingFailureReason.None)
                        throw new InvalidOperationException($"Requested renderer failed: {form.RenderingDiagnostics}");
                    mainFrame = frames.FirstOrDefault();
                    if (mainFrame.Sequence != 0)
                    {
                        position = form.PointToScreen(new System.Drawing.Point(24, 120));
                        // Let the first frame and its ordinary startup work settle before collecting a baseline.
                        nextPhase = timer.Elapsed.Add(TimeSpan.FromSeconds(2));
                    }
                }
                else if (idleStart != TimeSpan.Zero)
                {
                    if (timer.Elapsed - idleStart >= TimeSpan.FromSeconds(idleSeconds[idleIndex]))
                    {
                        Sample($"idle-{idleSeconds[idleIndex]}s", mainFrame);
                        if (++idleIndex == idleSeconds.Length)
                        {
                            if (capture.RecorderFailures != 0 || capture.DroppedFrames != 0)
                                throw new InvalidOperationException("The frame recorder lost lifecycle evidence.");
                            Save(new {
                                status = "Passed", trial, mode, workload = "android-production-egl-retention-v1",
                                model = Build.Model, android = Build.VERSION.Release,
                                dpi = Resources!.DisplayMetrics!.DensityDpi.ToString(),
                                runtime = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
                                nativeSkia = SkiaSharpVersion.Native.ToString(), samples
                            });
                            return;
                        }
                    }
                }
                else if (timer.Elapsed >= nextPhase)
                {
                    if (popup is null)
                    {
                        if (cycle == 0) Sample("main-baseline", mainFrame);
                        cycle++;
                        sizeStep = 0;
                        popupFrame = default;
                        popupSequence = capture.Frames.Last().Sequence;
                        closed = false;
                        popup = new PopupWindow(form);
                        popup.Closed += (_, _) => closed = true;
                        popup.Controls.Add(new WorkloadArtwork { Dock = DockStyle.Fill });
                        SetPopupExtent();
                    }
                    else if (sizeStep == 4)
                    {
                        var windows = AndroidWindowKit.Current.GetWindowingDiagnostics().Windows;
                        if (closed && !windows.Any(window => window.Popup && window.Attached))
                        {
                            popup.Dispose();
                            popup = null;
                            Sample("popup-closed", mainFrame);
                            if (cycle == 3) idleStart = timer.Elapsed;
                            else nextPhase = timer.Elapsed.Add(TimeSpan.FromSeconds(1));
                        }
                    }
                    else
                    {
                        var current = frames.LastOrDefault(frame => frame.SourceId != mainFrame.SourceId &&
                            frame.Sequence > popupSequence);
                        if (current.Sequence != 0 && (popupFrame.Sequence == 0 ||
                            (current.SourceId == popupFrame.SourceId &&
                            current.RenderInfo.PixelWidth != popupFrame.RenderInfo.PixelWidth &&
                            current.RenderInfo.PixelHeight != popupFrame.RenderInfo.PixelHeight)))
                        {
                            popupFrame = current;
                            popupSequence = current.Sequence;
                            Sample("popup-painted", current);
                            if (++sizeStep == 4) popup.Close();
                            else SetPopupExtent();
                        }
                    }
                }

                int delay = idleStart == TimeSpan.Zero ? 100 : Math.Max(1,
                    (int)Math.Ceiling((TimeSpan.FromSeconds(idleSeconds[idleIndex]) - (timer.Elapsed - idleStart)).TotalMilliseconds));
                handler.PostDelayed(Tick, delay);
            }
            catch (Exception error)
            {
                global::Android.Util.Log.Error(LogTag, error.ToString());
                Save(new { status = "Failed", trial, mode, error = error.ToString(), samples });
                popup?.Close();
            }
        }

        handler.PostDelayed(Tick, 100);
        Mfn.Run(form);
    }
}
