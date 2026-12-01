using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.Json;
using ModernFormsNext;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.WindowKit.Threading;
using SkiaSharp;

// Real HWND coverage uses the ordinary paint callback. Destroying its private drawable
// exercises the bounded recovery path without manufacturing a device or resetting a driver.
internal static class WglScenario
{
    private const string SurfaceClass = "ModernFormsNext.WglSurface";

    internal static int Run(bool requireHardware)
    {
        try {
            Application.ConfigureRendering(new RenderingOptions {
                Mode = RenderingMode.Hardware, HardwareBackend = HardwareRenderingBackend.OpenGL, FallbackPolicy = RenderingFallbackPolicy.Software
            });
            using var first = new MarkerForm { Text = "WGL lifecycle", ClientSize = new(320, 180),
                StartPosition = FormStartPosition.Manual, Location = new(80, 80) };
            Exception? failure = null;
            first.Shown += (_, _) => Dispatcher.UIThread.Post(() => {
                try { Check(first, requireHardware); }
                catch (Exception error) { failure = error; }
                finally { first.Close(); }
            });
            Application.Run(first);
            if (failure is not null) throw failure;
            return 0;
        }
        catch (Exception error) {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static void Check(Form first, bool requireHardware)
    {
        using var profiler = PerformanceProfiler.Start();
        nint hwnd = first.PlatformHandle.Handle;
        Paint(first);
        Paint(first);
        var initial = first.RenderingDiagnostics;
        Require(ReadPixelFormat(hwnd) == 0, "The framework HWND must remain available to the GDI renderer.");
        if (initial.ActiveMode == RenderingMode.Software) {
            Require(!requireHardware && initial.FailureReason != RenderingFailureReason.None,
                $"Hardware was required or fallback had no reason: {initial.FailureReason}. {initial.FailureDetails}");
            Require(Child(hwnd) == 0 && profiler.Capture().LatestFrame?.RenderInfo.FallbackCode == initial.FailureReason,
                "The software fallback left a native drawable or lost the reason.");
            Console.WriteLine("WGL:PASS:SoftwareFallback:" + initial.FailureReason);
            return;
        }

        Require(initial is { ActiveHardwareBackend: HardwareRenderingBackend.OpenGL, DeviceName.Length: > 0 },
            "The window did not report an active hardware renderer.");
        Require(first.GetHardwareRenderingBackendAvailability(HardwareRenderingBackend.OpenGL) == RenderingAvailability.Available,
            "Capability discovery did not observe the active renderer.");
        nint child = Child(hwnd);
        Require(child != 0 && ReadPixelFormat(child) > 0 && IsWindowVisible(child), "The WGL child was not correctly presented.");
        var original = RequireFrame(profiler);

        first.ClientSize = new(410, 220);
        Paint(first);
        var resized = RequireFrame(profiler);
        Require(resized.PixelWidth > original.PixelWidth && resized.BackingGeneration > original.BackingGeneration,
            "The resized framebuffer did not change size and generation.");
        ApplyDpi(hwnd, 216);
        Paint(first);
        var scaled = RequireFrame(profiler);
        Require(scaled.Scale == 2.25 && scaled.BackingGeneration > resized.BackingGeneration,
            "The WGL framebuffer did not follow the synthetic 225% native DPI transition.");

        first.Hide();
        Require(!IsWindowVisible(child), "Hiding the parent left the drawable visible.");
        first.Show();
        Paint(first);
        Require(Child(hwnd) == child && IsWindowVisible(child), "Showing the window did not resume its drawable.");
        first.WindowState = FormWindowState.Minimized;
        Dispatcher.UIThread.RunJobs();
        Require(!IsWindowVisible(child) || IsIconic(hwnd), "Minimization did not suspend the drawable.");
        first.WindowState = FormWindowState.Normal;
        Dispatcher.UIThread.RunJobs();
        Paint(first);
        Require(first.RenderingDiagnostics.ActiveHardwareBackend == HardwareRenderingBackend.OpenGL, "Restore did not resume WGL.");

        using (var second = new Form { UseSystemDecorations = true, ClientSize = new(220, 130) }) {
            second.Controls.Add(new Label { Text = "Second GPU window", Dock = DockStyle.Fill });
            second.Show();
            Paint(second);
            nint other = Child(second.PlatformHandle.Handle);
            Require(other != 0 && other != child && second.RenderingDiagnostics.ActiveHardwareBackend == HardwareRenderingBackend.OpenGL,
                "The second native window did not obtain its own drawable.");
            second.Close();
            Require(!IsWindow(other), "Closing a window leaked its drawable.");
        }

        first.Activate();
        using (var popup = new PopupWindow(first) { Size = new(120, 90) }) {
            popup.Controls.Add(new Label { Text = "Popup" });
            var point = first.PointToScreen(new Point(20, 55));
            popup.Show(point.X, point.Y);
            Paint(popup);
            Require(popup.RenderingDiagnostics.ActiveHardwareBackend == HardwareRenderingBackend.OpenGL,
                $"An ordinary popup did not paint with WGL: {popup.RenderingDiagnostics.FailureReason}");
            nint popupChild = Child(popup.PlatformHandle.Handle);
            popup.Close();
            Require(popupChild != 0 && !IsWindow(popupChild), "Closing a popup leaked its drawable.");
        }

        Paint(first);
        if (requireHardware) RequireMarker(hwnd);
        Require(DestroyWindow(child), "Could not retire the first WGL drawable.");
        Paint(first);
        Paint(first);
        nint replacement = Child(hwnd);
        Require(replacement != 0 && replacement != child && first.RenderingDiagnostics.ActiveHardwareBackend == HardwareRenderingBackend.OpenGL,
            $"The window failed to recreate its drawable: {first.RenderingDiagnostics.FailureDetails}");
        Require(DestroyWindow(replacement), "Could not retire the replacement WGL drawable.");
        Paint(first);
        Paint(first);
        Require(first.RenderingDiagnostics is { ActiveMode: RenderingMode.Software, FailureReason: RenderingFailureReason.ContextLost }
            && Child(hwnd) == 0 && ReadPixelFormat(hwnd) == 0, "The second loss did not fall back to the untouched HWND.");
        var raster = profiler.Capture().LatestFrame?.RenderInfo;
        Require(raster is { Acceleration: PerformanceAcceleration.Software, FallbackCode: RenderingFailureReason.ContextLost,
            Redraw: PerformanceRedraw.FullSurface }, "The fallback did not repaint the complete GDI surface.");
        if (requireHardware) RequireMarker(hwnd);
        Console.WriteLine("WGL:PASS:Hardware:" + JsonSerializer.Serialize(new {
            initial.DeviceName, initial.DriverVersion, resized.PixelWidth, DpiScale = scaled.Scale,
            Replacement = true, GdiFallback = true, MarkerVerified = requireHardware
        }));
    }

    private static PerformanceRenderInfo RequireFrame(PerformanceProfiler profiler)
    {
        var render = profiler.Capture().LatestFrame?.RenderInfo;
        Require(render is { Acceleration: PerformanceAcceleration.Hardware, ActiveHardwareBackend: HardwareRenderingBackend.OpenGL,
            Boundary: PerformanceFrameBoundary.NativePaint, Redraw: PerformanceRedraw.FullSurface,
            PresentationCpuTime: not null, GpuDuration: null, PresentationTimestamp: null }, "The WGL frame metadata is incorrect.");
        return render!.Value;
    }

    private static void Paint(WindowBase window)
    {
        nint hwnd = window.PlatformHandle.Handle;
        Require(InvalidateRect(hwnd, 0, false) && UpdateWindow(hwnd), "The native paint could not be dispatched.");
    }

    private static nint Child(nint parent) => FindWindowEx(parent, 0, SurfaceClass, null);

    private static int ReadPixelFormat(nint hwnd)
    {
        nint dc = GetDC(hwnd);
        Require(dc != 0, "Could not read the window's DC.");
        try { return GetPixelFormat(dc); }
        finally { ReleaseDC(hwnd, dc); }
    }

    private static void RequireMarker(nint hwnd)
    {
        // Read an opaque point from the visible, composed desktop after a native paint.
        // This qualifies pixels and coordinate orientation, without timing presentation.
        DwmFlush();
        var point = new NativePoint { X = 50, Y = 100 };
        Require(ClientToScreen(hwnd, ref point), "Failed to find the marker on the desktop.");
        nint dc = GetDC(0);
        Require(dc != 0, "The desktop DC was unavailable.");
        uint pixel;
        try { pixel = GetPixel(dc, point.X, point.Y); }
        finally { ReleaseDC(0, dc); }
        Require(pixel == 0x003962eb, $"Unexpected marker pixel: 0x{pixel:X8}.");
    }

    private static void ApplyDpi(nint hwnd, int dpi)
    {
        Require(GetWindowRect(hwnd, out var bounds), "Cannot read the native window rectangle.");
        nint memory = Marshal.AllocHGlobal(Marshal.SizeOf<NativeRect>());
        try {
            Marshal.StructureToPtr(bounds, memory, false);
            SendMessage(hwnd, 0x02E0, (dpi << 16) | dpi, memory);
        }
        finally { Marshal.FreeHGlobal(memory); }
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }

    private sealed class MarkerForm : Form
    {
        private readonly SKPaint marker = new() { Color = new SKColor(0xeb, 0x62, 0x39) };
        protected override void OnPaint(PaintEventArgs e) => e.Canvas.DrawRect(35, 85, 30, 30, marker);
        protected override void Dispose(bool disposing)
        {
            if (disposing) marker.Dispose();
            base.Dispose(disposing);
        }
    }

    [StructLayout(LayoutKind.Sequential)] private struct NativePoint { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint FindWindowEx(nint parent, nint after, string? className, string? title);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(nint window);
    [DllImport("user32.dll")] private static extern bool InvalidateRect(nint window, nint rectangle, bool erase);
    [DllImport("user32.dll")] private static extern bool UpdateWindow(nint window);
    [DllImport("user32.dll")] private static extern bool IsWindow(nint window);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint window, out NativeRect rectangle);
    [DllImport("user32.dll")] private static extern nint SendMessage(nint window, uint message, nint wParam, nint lParam);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(nint window, ref NativePoint point);
    [DllImport("user32.dll")] private static extern nint GetDC(nint window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint window, nint dc);
    [DllImport("gdi32.dll")] private static extern uint GetPixel(nint dc, int x, int y);
    [DllImport("gdi32.dll")] private static extern int GetPixelFormat(nint dc);
    [DllImport("dwmapi.dll")] private static extern int DwmFlush();
}
