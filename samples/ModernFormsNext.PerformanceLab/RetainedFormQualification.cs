using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.Json;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit.Backend;
using ModernFormsNext.WindowKit.Threading;
using SkiaSharp;

namespace ModernFormsNext.PerformanceLab;

/// <summary>Visible Form correctness qualification for the opt-in retained Ganesh target.</summary>
internal static class RetainedFormQualification
{
    internal static int Run(string backend, string output)
    {
        var selection = backend switch {
            "opengl" => HardwareRenderingBackend.OpenGL,
            "angle" => HardwareRenderingBackend.AngleD3D11,
            _ => throw new ArgumentException("Choose opengl or angle for the retained Form probe.")
        };
        if (File.Exists(output) || Directory.Exists(output))
            throw new ArgumentException("Specify a new retained Form result file.");

        FrameworkBootstrap.EnsureInitialized();
        var renderer = new GpuRenderingBackend(new(RenderingMode.Hardware, selection, RenderingFallbackPolicy.Disabled),
            enableRetainedComposition: true);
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

        Exception? failure = null;
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() => {
            try {
                using var profiler = PerformanceProfiler.Start();
                nint hwnd = form.PlatformHandle.Handle;
                string childClass = selection == HardwareRenderingBackend.OpenGL
                    ? "ModernFormsNext.WglSurface" : "ModernFormsNext.AngleSurface";
                var initial = Paint(form.Invalidate);
                Require(initial.Redraw == PerformanceRedraw.FullSurface, "The initial frame must initialize the complete backing.");
                nint child = FindWindowEx(hwnd, 0, childClass, null);
                Require(child != 0, "The hardware child HWND is missing.");
                RequirePixel(hwnd, initial.Scale, 35, 38, SKColors.Crimson);
                RequirePixel(hwnd, initial.Scale, 251, 121, SKColors.Blue);

                probe.Style.BackgroundColor = SKColors.DarkOrange;
                var partial = Paint(probe.Invalidate);
                Require(partial.Redraw == PerformanceRedraw.PartialSurface &&
                    partial.BackingGeneration == initial.BackingGeneration,
                    "A localized visible control color change did not use the qualified partial paint.");
                RequirePixel(hwnd, partial.Scale, 35, 38, SKColors.DarkOrange);
                RequirePixel(hwnd, partial.Scale, 251, 121, SKColors.Blue);

                var exposure = Paint(() => {
                    Require(InvalidateRect(child, 0, false) && UpdateWindow(child),
                        "Could not dispatch an independent drawable exposure.");
                });
                Require(exposure.Redraw == PerformanceRedraw.FullSurface, "Child-window exposure requires a full paint.");
                RequirePixel(hwnd, exposure.Scale, 35, 38, SKColors.DarkOrange);
                RequirePixel(hwnd, exposure.Scale, 251, 121, SKColors.Blue);

                var resized = Paint(() => form.ClientSize = new(384, 208));
                Require(resized.Redraw == PerformanceRedraw.FullSurface &&
                    resized.BackingGeneration > exposure.BackingGeneration &&
                    resized.PixelWidth > exposure.PixelWidth,
                    "Resize must rebuild the complete retained generation.");
                RequirePixel(hwnd, resized.Scale, 35, 38, SKColors.DarkOrange);
                RequirePixel(hwnd, resized.Scale, 251, 121, SKColors.Blue);

                using var file = new FileStream(output, FileMode.CreateNew);
                JsonSerializer.Serialize(file, new {
                    backend, device = form.RenderingDiagnostics.DeviceName,
                    initial, partial, exposure, resized,
                    composedPixelChecks = 8,
                    physicalScanoutTimingMeasured = false
                }, new JsonSerializerOptions { WriteIndented = true });

                PerformanceRenderInfo Paint(Action invalidate)
                {
                    long previous = profiler.Capture().LatestFrame?.Sequence ?? 0;
                    invalidate();
                    Require(UpdateWindow(hwnd), "Could not dispatch the parent paint.");
                    var frame = profiler.Capture().LatestFrame ??
                        throw new InvalidOperationException("No completed frame was recorded.");
                    Require(frame.Sequence > previous && frame.RenderInfo.ActiveHardwareBackend == selection,
                        "The expected hardware frame did not complete.");
                    return frame.RenderInfo;
                }
            }
            catch (Exception error) { failure = error; }
            finally { form.Close(); }
        });
        Application.Run(form);
        if (failure is not null) throw new InvalidOperationException("Retained Form qualification failed.", failure);
        return 0;
    }

    private static void RequirePixel(nint hwnd, double scale, int x, int y, SKColor color)
    {
        Require(DwmFlush() == 0, "Could not flush desktop composition.");
        var point = new NativePoint { X = (int)Math.Round(x * scale), Y = (int)Math.Round(y * scale) };
        Require(ClientToScreen(hwnd, ref point), "Could not map the pixel coordinate to the desktop.");
        nint dc = GetDC(0);
        Require(dc != 0, "Could not acquire the screen DC.");
        uint read;
        try { read = GetPixel(dc, point.X, point.Y); }
        finally { ReleaseDC(0, dc); }
        uint expected = (uint)(color.Red | color.Green << 8 | color.Blue << 16);
        Require(read == expected, $"Unexpected screen pixel at ({x}, {y}): 0x{read:X8}, expected 0x{expected:X8}.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint { public int X, Y; }

    [DllImport("dwmapi.dll")] private static extern int DwmFlush();
    [DllImport("user32.dll")] private static extern bool ClientToScreen(nint window, ref NativePoint point);
    [DllImport("user32.dll")] private static extern nint GetDC(nint window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint window, nint context);
    [DllImport("gdi32.dll")] private static extern uint GetPixel(nint context, int x, int y);
    [DllImport("user32.dll")] private static extern bool InvalidateRect(nint window, nint rectangle, bool erase);
    [DllImport("user32.dll")] private static extern bool UpdateWindow(nint window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint FindWindowEx(nint parent, nint after, string? windowClass, string? name);
}
