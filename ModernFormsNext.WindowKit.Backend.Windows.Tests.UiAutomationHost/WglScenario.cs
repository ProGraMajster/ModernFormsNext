using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.Json;
using ModernFormsNext;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.WindowKit.Backend.Windows.Win32;
using ModernFormsNext.WindowKit.Threading;
using SkiaSharp;

// Real HWND coverage uses the ordinary paint callback. Destroying its private drawable
// exercises the bounded recovery path without manufacturing a device or resetting a driver.
internal static class WglScenario
{
    internal static int Run(HardwareRenderingBackend backend, bool requireHardware, bool resizeQualification = false)
    {
        try {
            Application.ConfigureRendering(new RenderingOptions {
                Mode = RenderingMode.Hardware, HardwareBackend = backend, FallbackPolicy = RenderingFallbackPolicy.Software
            });
            using var first = new MarkerForm { Text = $"{backend} lifecycle", ClientSize = new(320, 180),
                StartPosition = FormStartPosition.Manual, Location = new(80, 80) };
            Exception? failure = null;
            first.Shown += (_, _) => Dispatcher.UIThread.Post(() => {
                try { Check(first, backend, requireHardware, resizeQualification); }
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

    private static void Check(MarkerForm first, HardwareRenderingBackend backend, bool requireHardware, bool resizeQualification = false)
    {
        bool angle = backend == HardwareRenderingBackend.AngleD3D11;
        string name = angle ? "ANGLE" : "WGL";
        string surfaceClass = $"ModernFormsNext.{(angle ? "Angle" : "Wgl")}Surface";
        var expectedLoss = angle ? RenderingFailureReason.SurfaceLost : RenderingFailureReason.ContextLost;
        nint Child(nint parent) => FindWindowEx(parent, 0, surfaceClass, null);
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
            Console.WriteLine($"{name}:PASS:SoftwareFallback:" + initial.FailureReason);
            return;
        }

        Require(initial.ActiveHardwareBackend == backend && initial.DeviceName is { Length: > 0 },
            "The window did not report an active hardware renderer.");
        Require(first.GetHardwareRenderingBackendAvailability(backend) == RenderingAvailability.Available,
            "Capability discovery did not observe the active renderer.");
        nint child = Child(hwnd);
        Require(child != 0 && (angle || ReadPixelFormat(child) > 0) && IsWindowVisible(child),
            "The graphics child was not correctly presented.");
        var original = RequireFrame(profiler, backend);
        if (requireHardware) RequireMarker(first, "initial hardware paint");

        nint eglContext = angle && resizeQualification ? ReadAngleContext(first) : 0;
        bool firstResizedMarker = false;
        first.ClientSize = new(410, 220);
        if (resizeQualification) {
            Require(UpdateWindow(hwnd), "Could not dispatch the resize exposure.");
            RequireMarker(first, "first resized paint", extraPaint: false, growthMarker: true);
            if (angle) Require(ReadAngleContext(first) == eglContext, "ANGLE replaced the EGL context while resizing.");
            firstResizedMarker = true;
        }
        Paint(first);
        var resized = RequireFrame(profiler, backend);
        Require(resized.PixelWidth > original.PixelWidth && resized.BackingGeneration > original.BackingGeneration,
            "The resized framebuffer did not change size and generation.");
        Require(!GetUpdateRect(child, 0, false),
            "The completed resized GPU frame left the child repaint queued.");
        Require(InvalidateRect(child, 0, false) && UpdateWindow(child) && GetUpdateRect(hwnd, 0, false),
            "An independent child exposure did not request a parent repaint.");
        Paint(first);
        Require(RequireFrame(profiler, backend).BackingGeneration == resized.BackingGeneration,
            "An independent exposure replaced unchanged GPU backing.");
        // Pending child damage before the next resize can join that full parent frame.
        // Fresh native damage from the resized paint itself must request another frame.
        Require(InvalidateRect(child, 0, false), "Could not queue child damage ahead of resize.");
        bool injected = false;
        first.AfterPaint = e => {
            if (e.Info.Width <= resized.PixelWidth) return;
            injected = true;
            first.AfterPaint = null;
            Require(InvalidateRect(child, 0, false) && GetUpdateRect(child, 0, false),
                "The child did not receive new damage during the resized callback.");
        };
        first.ClientSize = new(420, 230);
        Paint(first);
        Require(injected, "The resized frame did not execute the independent invalidation probe.");
        if (GetUpdateRect(child, 0, false)) Require(UpdateWindow(child), "Could not dispatch the late child paint.");
        Require(GetUpdateRect(hwnd, 0, false), "The late child damage did not schedule a successor parent paint.");
        long beforeSuccessor = profiler.Capture().LatestFrame!.Value.Sequence;
        Require(UpdateWindow(hwnd) && profiler.Capture().LatestFrame!.Value.Sequence > beforeSuccessor,
            "The successor did not paint without an additional invalidation.");
        var successor = RequireFrame(profiler, backend);
        Require(successor.BackingGeneration > resized.BackingGeneration,
            "The successor did not use the resized framebuffer.");
        if (requireHardware) RequireMarker(first, "late child damage after resize");
        ApplyDpi(hwnd, 216);
        Paint(first);
        var scaled = RequireFrame(profiler, backend);
        Require(scaled.Scale == 2.25 && scaled.BackingGeneration > successor.BackingGeneration,
            "The graphics framebuffer did not follow the synthetic 225% native DPI transition.");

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
        Require(first.RenderingDiagnostics.ActiveHardwareBackend == backend, "Restore did not resume the hardware renderer.");

        using (var second = new Form { UseSystemDecorations = true, ClientSize = new(220, 130) }) {
            second.Controls.Add(new Label { Text = "Second GPU window", Dock = DockStyle.Fill });
            second.Show();
            Paint(second);
            nint other = Child(second.PlatformHandle.Handle);
            Require(other != 0 && other != child && second.RenderingDiagnostics.ActiveHardwareBackend == backend,
                "The second native window did not obtain its own drawable.");
            second.Close();
            Require(!IsWindow(other), "Closing a window leaked its drawable.");
        }

        if (resizeQualification) {
            CheckRapidResize(first, angle, backend);
            if (angle) CheckFailedEglRecreation();
        }

        first.Activate();
        using (var popup = new PopupWindow(first) { Size = new(120, 90) }) {
            popup.Controls.Add(new Label { Text = "Popup" });
            var point = first.PointToScreen(new Point(20, 55));
            popup.Show(point.X, point.Y);
            Paint(popup);
            Require(popup.RenderingDiagnostics.ActiveHardwareBackend == backend,
                $"An ordinary popup did not paint with the selected backend: {popup.RenderingDiagnostics.FailureReason}");
            nint popupChild = Child(popup.PlatformHandle.Handle);
            popup.Close();
            Require(popupChild != 0 && !IsWindow(popupChild), "Closing a popup leaked its drawable.");
        }

        Paint(first);
        if (requireHardware) RequireMarker(first, "hardware paint after resize and restore");
        bool drawableDestroyed = false;
        first.AfterPaint = _ => {
            first.AfterPaint = null;
            drawableDestroyed = DestroyWindow(child);
        };
        Paint(first);
        Require(drawableDestroyed, "The drawable loss did not occur during an active paint.");
        Paint(first);
        Paint(first);
        nint replacement = Child(hwnd);
        Require(replacement != 0 && replacement != child && first.RenderingDiagnostics.ActiveHardwareBackend == backend,
            $"The window failed to recreate its drawable: {first.RenderingDiagnostics.FailureDetails}");
        Require(DestroyWindow(replacement), "Could not retire the replacement graphics drawable.");
        Paint(first);
        Paint(first);
        Require(first.RenderingDiagnostics.ActiveMode == RenderingMode.Software && first.RenderingDiagnostics.FailureReason == expectedLoss
            && Child(hwnd) == 0 && ReadPixelFormat(hwnd) == 0, "The second loss did not fall back to the untouched HWND.");
        var raster = profiler.Capture().LatestFrame?.RenderInfo;
        Require(raster is { Acceleration: PerformanceAcceleration.Software, Redraw: PerformanceRedraw.FullSurface }
            && raster.Value.FallbackCode == expectedLoss, "The fallback did not repaint the complete GDI surface.");
        if (requireHardware) RequireMarker(first, "software fallback paint");
        Console.WriteLine($"{name}:PASS:Hardware:" + JsonSerializer.Serialize(new {
            initial.DeviceName, initial.DriverVersion, resized.PixelWidth, DpiScale = scaled.Scale,
            FirstResizedMarker = firstResizedMarker, LateChildDamage = true, LossDuringPaint = true, Replacement = true, GdiFallback = true, MarkerVerified = requireHardware
        }));
    }

    private static PerformanceRenderInfo RequireFrame(PerformanceProfiler profiler, HardwareRenderingBackend backend)
    {
        var render = profiler.Capture().LatestFrame?.RenderInfo;
        Require(render is { Acceleration: PerformanceAcceleration.Hardware,
            Boundary: PerformanceFrameBoundary.NativePaint, Redraw: PerformanceRedraw.FullSurface,
            PresentationCpuTime: not null, GpuFlushCpuTime: not null, GpuSubmitCpuTime: not null,
            GpuDuration: null, PresentationTimestamp: null } && render.Value.ActiveHardwareBackend == backend,
            "The hardware frame metadata is incorrect.");
        return render!.Value;
    }

    private static void Paint(WindowBase window)
    {
        nint hwnd = window.PlatformHandle.Handle;
        Require(InvalidateRect(hwnd, 0, false) && UpdateWindow(hwnd), "The native paint could not be dispatched.");
    }

    private static int ReadPixelFormat(nint hwnd)
    {
        nint dc = GetDC(hwnd);
        Require(dc != 0, "Could not read the window's DC.");
        try { return GetPixelFormat(dc); }
        finally { ReleaseDC(hwnd, dc); }
    }

    private static nint ReadAngleContext(MarkerForm form)
    {
        var egl = AngleEglApi.Instance;
        nint context = 0;
        form.AfterPaint = _ => context = egl.GetCurrentContext();
        try { Paint(form); }
        finally { form.AfterPaint = null; }
        Require(context != 0, "The ANGLE paint did not bind an EGL context.");
        return context;
    }

    private static void CheckRapidResize(MarkerForm first, bool angle, HardwareRenderingBackend backend)
    {
        using var second = new MarkerForm { Text = $"{backend} second resize window", ClientSize = new(320, 180),
            StartPosition = FormStartPosition.Manual, Location = new(540, 80) };
        second.Show();
        Paint(second);
        nint firstContext = angle ? ReadAngleContext(first) : 0;
        nint secondContext = angle ? ReadAngleContext(second) : 0;
        if (angle) Require(firstContext != secondContext, "The two HWNDs unexpectedly share an EGL context.");

        const int steps = 32;
        var milliseconds = new double[steps];
        for (int i = 0; i < steps; i++) {
            var form = i % 2 == 0 ? first : second;
            int width = 365 + i % 7 * 9;
            int height = 190 + i % 5 * 5;
            nint current = 0;
            if (angle) form.AfterPaint = _ => current = AngleEglApi.Instance.GetCurrentContext();
            long start = Stopwatch.GetTimestamp();
            form.ClientSize = new(width, height);
            Require(UpdateWindow(form.PlatformHandle.Handle), "The rapid resize did not dispatch an exposure.");
            milliseconds[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            form.AfterPaint = null;

            Require(form.RenderingDiagnostics.ActiveHardwareBackend == backend, "Rapid resize lost hardware rendering.");
            if (angle) Require(current == (i % 2 == 0 ? firstContext : secondContext),
                "A rapid resize painted using the wrong or replaced EGL context.");
        }

        RequireMarker(first, "first HWND after rapid resize", extraPaint: false);
        RequireMarker(second, "second HWND after rapid resize", extraPaint: false);
        Console.WriteLine($"{backend}:RapidResize:" + JsonSerializer.Serialize(new {
            Steps = steps, ElapsedIncludesFullResizeAndPaint = true, ElapsedMilliseconds = milliseconds
        }));
    }

    private static void CheckFailedEglRecreation()
    {
        // An independent hidden HWND exercises EGL recreation and its recovery paths
        // without disturbing either of the Form renderers.
        nint window = CreateWindowEx(0, "STATIC", null, 0x80000000, 0, 0, 320, 180, 0, 0, 0, 0);
        Require(window != 0, "Could not create the EGL recreation probe window.");
        try {
            using var context = new AngleWindowContext(window);
            context.Enter();
            try {
                nint priorContext = AngleEglApi.Instance.GetCurrentContext();
                var elapsed = new double[16];
                for (int i = 0; i < elapsed.Length; i++) {
                    int width = 340 + i * 4;
                    int height = 190 + i * 3;
                    Require(SetWindowPos(window, 0, 0, 0, width, height, 0x0016), "Could not resize the native probe.");
                    long start = Stopwatch.GetTimestamp();
                    context.RefreshWindowSurface(new(width, height));
                    elapsed[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                    Require(AngleEglApi.Instance.GetCurrentContext() == priorContext,
                        "Native EGL recreation replaced its GL context.");
                }
                // A competing native size can leave a newly created surface unsuitable
                // for this frame. Reject that result while preserving the GL context.
                try {
                    context.RefreshWindowSurface(new(401, 235));
                    throw new InvalidOperationException("EGL recreation unexpectedly accepted a mismatched extent.");
                }
                catch (Exception error) when (error.Message == "The refreshed ANGLE surface does not match the Windows drawable extent.") {
                    Require(AngleEglApi.Instance.GetCurrentContext() == priorContext,
                        "Rejecting the mismatched surface replaced the current GL context.");
                }
                context.RefreshWindowSurface(new(400, 235));
                try {
                    // The validation path must reject a missing window before any
                    // native EGL call receives it.
                    AngleWindowContext.CheckWindowForRecreation(0);
                    throw new InvalidOperationException("The liveness guard accepted a missing HWND.");
                }
                catch (Exception error) when (error.Message == "The ANGLE drawable was destroyed before surface recreation.") {
                    Console.WriteLine("ANGLE:EglRecreation:" + JsonSerializer.Serialize(new {
                        MissingDrawable = error.Message, MismatchedExtentRejected = true, ContextPreserved = true,
                        ElapsedMilliseconds = elapsed
                    }));
                }
            }
            finally { context.Leave(); }
        }
        finally { if (IsWindow(window)) DestroyWindow(window); }
    }

    private static void RequireMarker(Form form, string phase, bool extraPaint = true, bool growthMarker = false)
    {
        // Read an opaque point from the visible, composed desktop after a native paint.
        // This qualifies pixels and coordinate orientation, without timing presentation.
        // Restoring and closing a popup can change desktop z-order. Keep the
        // test window above unrelated desktop windows while sampling its pixels.
        Require(SetWindowPos(form.PlatformHandle.Handle, -1, 0, 0, 0, 0, 0x0013),
            "Could not bring the marker window into the visible desktop composition.");
        if (extraPaint) Paint(form);
        Point point = form.PointToScreen(growthMarker ? new Point(360, 150) : new Point(50, 75));
        long start = Stopwatch.GetTimestamp();
        uint pixel;
        nint visibleRoot;
        do {
            DwmFlush();
            visibleRoot = GetAncestor(WindowFromPoint(new NativePoint { X = point.X, Y = point.Y }), 2); // GA_ROOT
            nint dc = GetDC(0);
            Require(dc != 0, "The desktop DC was unavailable.");
            try { pixel = GetPixel(dc, point.X, point.Y); }
            finally { ReleaseDC(0, dc); }

            if (visibleRoot == form.PlatformHandle.Handle && pixel == 0x003962eb) return;
            // EGL and DWM can publish the just-submitted buffer on different ticks.
            Thread.Sleep(16);
        } while (Stopwatch.GetElapsedTime(start) < TimeSpan.FromMilliseconds(250));
        throw new InvalidOperationException(
            $"Unexpected marker pixel during {phase}: 0x{pixel:X8} at ({point.X}, {point.Y}), " +
            $"scale {form.Scaling}, visible HWND 0x{visibleRoot:X}, expected 0x{form.PlatformHandle.Handle:X}.");
    }

    internal static void ApplyDpi(nint hwnd, int dpi)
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
        internal Action<PaintEventArgs>? AfterPaint { get; set; }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Canvas.DrawRect(e.LogicalToDeviceUnits(35), e.LogicalToDeviceUnits(60),
                e.LogicalToDeviceUnits(30), e.LogicalToDeviceUnits(30), marker);
            e.Canvas.DrawRect(e.LogicalToDeviceUnits(350), e.LogicalToDeviceUnits(140),
                e.LogicalToDeviceUnits(25), e.LogicalToDeviceUnits(25), marker);
            AfterPaint?.Invoke(e);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) marker.Dispose();
            base.Dispose(disposing);
        }
    }

    [StructLayout(LayoutKind.Sequential)] private struct NativePoint { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint FindWindowEx(nint parent, nint after, string? className, string? title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint CreateWindowEx(uint exStyle, string className,
        string? text, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(nint window);
    [DllImport("user32.dll")] private static extern bool InvalidateRect(nint window, nint rectangle, bool erase);
    [DllImport("user32.dll")] private static extern bool UpdateWindow(nint window);
    [DllImport("user32.dll")] private static extern bool GetUpdateRect(nint window, nint rectangle, bool erase);
    [DllImport("user32.dll")] private static extern bool IsWindow(nint window);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint window, out NativeRect rectangle);
    [DllImport("user32.dll")] private static extern nint SendMessage(nint window, uint message, nint wParam, nint lParam);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint window, uint flags);
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(NativePoint point);
    [DllImport("user32.dll")] private static extern nint GetDC(nint window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint window, nint dc);
    [DllImport("gdi32.dll")] private static extern uint GetPixel(nint dc, int x, int y);
    [DllImport("gdi32.dll")] private static extern int GetPixelFormat(nint dc);
    [DllImport("dwmapi.dll")] private static extern int DwmFlush();
}
