using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.Json;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit.Backend;
using SkiaSharp;

namespace ModernFormsNext.PerformanceLab;

/// <summary>Visible Form correctness qualification for the opt-in retained Ganesh target.</summary>
internal static class RetainedFormQualification
{
    internal static int Run(string backend, string output)
    {
        bool retained = backend != "angle-direct";
        var selection = backend switch {
            "opengl" => HardwareRenderingBackend.OpenGL,
            "angle" or "angle-direct" => HardwareRenderingBackend.AngleD3D11,
            _ => throw new ArgumentException("Choose opengl, angle or angle-direct for the retained Form probe.")
        };
        if (File.Exists(output) || Directory.Exists(output))
            throw new ArgumentException("Specify a new retained Form result file.");

        FrameworkBootstrap.EnsureInitialized();
        var renderer = new GpuRenderingBackend(new(RenderingMode.Hardware, selection, RenderingFallbackPolicy.Disabled),
            enableRetainedComposition: retained);
        using var form = new Form(renderer) {
            Text = $"Retained Form qualification ({backend})",
            StartPosition = FormStartPosition.Manual,
            Location = new(80, 80),
            UseSystemDecorations = true,
            ClientSize = new(320, 180)
        };
        form.Style.BackgroundColor = SKColors.White;
        var probe = form.Controls.Add(new Control { Bounds = new Rectangle(24, 26, 30, 28) });
        probe.Style.BackgroundColor = SKColors.Crimson;
        var fixedControl = form.Controls.Add(new Control { Bounds = new Rectangle(240, 110, 30, 24) });
        fixedControl.Style.BackgroundColor = SKColors.Blue;
        var growthMarker = form.Controls.Add(new Control { Bounds = new Rectangle(334, 26, 30, 28) });
        growthMarker.Style.BackgroundColor = SKColors.ForestGreen;

        using var profiler = PerformanceProfiler.Start();
        using var timer = new Timer { Interval = 60 };
        var clock = new Stopwatch();
        var phases = new List<PerformanceRenderInfo>(5);
        var pixelSamples = new List<PixelSample>(11);
        var initialColor = SKColors.Crimson;
        long previous = 0;
        bool requested = false;
        int phase = 0;
        nint hwnd = 0, child = 0;
        string childClass = selection == HardwareRenderingBackend.OpenGL
            ? "ModernFormsNext.WglSurface" : "ModernFormsNext.AngleSurface";
        Exception? failure = null;
        PerformanceRenderInfo? lastCandidate = null;
        PixelSample[] lastPixels = [];

        form.Shown += (_, _) => {
            hwnd = form.PlatformHandle.Handle;
            clock.Start();
            timer.Start();
        };
        timer.Tick += (_, _) => {
            try {
                Require(clock.Elapsed < TimeSpan.FromSeconds(10),
                    $"Timed out waiting for phase {phase} to present the expected owned pixels.");
                if (!requested) {
                    previous = profiler.Capture().LatestFrame?.Sequence ?? 0;
                    switch (phase) {
                        case 0:
                            // Keep the qualification window above unrelated desktop content. The
                            // HWND is owned by this process and closing it removes the z-order change.
                            Require(SetWindowPos(hwnd, -1, 0, 0, 0, 0, 0x0013),
                                "Could not raise the qualification window.");
                            form.Invalidate();
                            break;
                        case 1:
                            probe.Style.BackgroundColor = SKColors.DarkOrange;
                            probe.Invalidate();
                            break;
                        case 2:
                            Require(InvalidateRect(child, 0, false) && UpdateWindow(child),
                                "Could not dispatch an independent drawable exposure.");
                            break;
                        case 3:
                            form.ClientSize = new(384, 208);
                            break;
                        case 4:
                            form.ClientSize = new(320, 180);
                            break;
                    }
                    Require(UpdateWindow(hwnd), "Could not dispatch the parent paint.");
                    requested = true;
                    return;
                }

                Require(form.RenderingDiagnostics.FailureReason == RenderingFailureReason.None,
                    $"The renderer could not present: {form.RenderingDiagnostics.FailureDetails}");
                var frame = profiler.Capture().Frames.LastOrDefault(candidate => candidate.Sequence > previous &&
                    candidate.Completed && candidate.RenderInfo.Boundary == PerformanceFrameBoundary.NativePaint &&
                    candidate.RenderInfo.ActiveHardwareBackend == selection);
                if (frame.Sequence <= previous)
                    return;
                var render = frame.RenderInfo;
                lastCandidate = render;
                Require(render.ActiveMode == RenderingMode.Hardware && render.FallbackPolicy == RenderingFallbackPolicy.Disabled,
                    "The qualification must use the requested hardware renderer without fallback.");
                if (phase == 0) child = FindWindowEx(hwnd, 0, childClass, null);
                Require(child != 0, "The hardware child HWND is missing.");

                // A completed native paint receipt is separate from the desktop bitmap becoming
                // visible. Wait on later dispatcher ticks for the same owned window's pixels.
                Require(DwmFlush() == 0, "Could not flush desktop composition.");
                var movingSample = ReadPixel(hwnd, probe.PointToScreen(new Point(11, 12)),
                    phase == 0 ? initialColor : SKColors.DarkOrange);
                var fixedSample = ReadPixel(hwnd, fixedControl.PointToScreen(new Point(11, 11)), SKColors.Blue);
                lastPixels = phase == 3
                    ? [movingSample, fixedSample, ReadPixel(hwnd, growthMarker.PointToScreen(new Point(11, 12)), SKColors.ForestGreen)]
                    : [movingSample, fixedSample];
                if (lastPixels.Any(sample => !sample.Matched))
                    return;

                if (phase == 1 && retained) {
                    Require(render.Redraw == PerformanceRedraw.PartialSurface &&
                        render.BackingGeneration == phases[0].BackingGeneration,
                        "A localized visible control color change did not use the qualified partial paint.");
                }
                else {
                    Require(render.Redraw == PerformanceRedraw.FullSurface, $"Phase {phase} requires a full paint.");
                    if (phase == 3)
                        Require(render.BackingGeneration > phases[2].BackingGeneration && render.PixelWidth > phases[2].PixelWidth,
                            "Growth must rebuild the complete drawable generation.");
                    if (phase == 4)
                        Require(render.BackingGeneration > phases[3].BackingGeneration && render.PixelWidth < phases[3].PixelWidth,
                            "Shrink must rebuild the complete drawable generation.");
                }

                phases.Add(render);
                pixelSamples.AddRange(lastPixels);
                requested = false;
                if (++phase == 5) {
                    timer.Stop();
                    form.Close();
                }
            }
            catch (Exception error) {
                failure = error;
                timer.Stop();
                form.Close();
            }
        };
        Application.Run(form);
        bool passed = failure is null && phase == 5;
        using (var file = new FileStream(output, FileMode.CreateNew))
            JsonSerializer.Serialize(file, new {
                passed, backend, retained, device = form.RenderingDiagnostics.DeviceName, phase, phases, pixelSamples,
                lastCandidate, lastPixels, failure = failure?.Message, physicalScanoutTimingMeasured = false
            }, new JsonSerializerOptions { WriteIndented = true });
        if (!passed) throw new InvalidOperationException("Retained Form qualification failed.", failure);
        return 0;
    }

    private static PixelSample ReadPixel(nint hwnd, Point screen, SKColor color)
    {
        var point = new NativePoint { X = screen.X, Y = screen.Y };
        var owner = GetAncestor(WindowFromPoint(point), 2); // GA_ROOT
        uint expected = (uint)(color.Red | color.Green << 8 | color.Blue << 16);
        if (owner != hwnd)
            return new(false, false, null, expected);

        nint dc = GetDC(0);
        Require(dc != 0, "Could not acquire the screen DC.");
        uint read;
        try { read = GetPixel(dc, point.X, point.Y); }
        finally { ReleaseDC(0, dc); }
        return new(read == expected, true, read, expected);
    }

    private sealed record PixelSample(bool Matched, bool Owned, uint? Actual, uint Expected);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint { public int X, Y; }

    [DllImport("dwmapi.dll")] private static extern int DwmFlush();
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(NativePoint point);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint window, uint kind);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint window, nint after,
        int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern nint GetDC(nint window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint window, nint context);
    [DllImport("gdi32.dll")] private static extern uint GetPixel(nint context, int x, int y);
    [DllImport("user32.dll")] private static extern bool InvalidateRect(nint window, nint rectangle, bool erase);
    [DllImport("user32.dll")] private static extern bool UpdateWindow(nint window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint FindWindowEx(nint parent, nint after, string? windowClass, string? name);
}
