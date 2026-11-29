using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using ModernFormsNext.WindowKit.Diagnostics;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;
using static ModernFormsNext.WindowKit.Backend.Windows.Win32.Interop.UnmanagedMethods;

namespace ModernFormsNext.WindowKit.Backend.Windows.Win32;

/// <summary>Owns a WGL child drawable and Ganesh resources on one window's UI thread.</summary>
internal sealed class WglRenderTarget(nint parent, Func<bool> isSupported, Func<double> getScale) : IGpuRenderTarget
{
    internal const string WindowClass = "ModernFormsNext.WglSurface";
    private static readonly Lazy<ushort> windowClass = new(RegisterWindowClass);
    private static readonly WndProc windowProcedure = WindowProcedure;

    private nint child, dc, handle;
    private GRGlInterface? gl;
    private GRContext? context;
    private GRBackendRenderTarget? backing;
    private SKSurface? surface;
    private GetGraphicsResetStatus? getResetStatus;
    private string? vendor, device, version;
    private PixelSize size;
    private double scale;
    private long generation;
    private int saveCount, stencilBits, samples;
    private bool disposed, leased, shown, lost;
    private WglNative.Binding previous;

    internal Presentation? LastPresentation { get; private set; }
    internal readonly record struct Presentation(PixelSize Size, TimeSpan SwapCpuTime);
    internal void ClearPresentation() => LastPresentation = null;

    public GpuTargetFrame? BeginFrame()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (leased) throw new InvalidOperationException("This OpenGL drawable already has an active frame.");
        if (!IsWindowVisible(parent) || WglNative.IsIconic(parent)) return null;
        if (!isSupported())
            throw new GpuTargetException(GpuTargetFailure.UnsupportedConfiguration,
                "OpenGL requires an opaque window with a supported native client area.");
        if (!GetClientRect(parent, out var rect) || rect.right <= 0 || rect.bottom <= 0) return null;
        PixelSize requested = new(rect.right, rect.bottom);
        double requestedScale = getScale();

        try {
            if (child == 0) CreateDrawable(requested);
            if (!IsWindow(child)) throw Lost("The OpenGL drawable was destroyed.");
            if (requested != size && !SetWindowPos(child, WindowPosZOrder.HWND_BOTTOM, 0, 0,
                    requested.Width, requested.Height, SetWindowPosFlags.SWP_NOACTIVATE))
                throw Lost("Could not resize the OpenGL drawable.");

            previous = WglNative.Binding.Current();
            if (!WglNative.wglMakeCurrent(dc, handle)) {
                previous.Restore();
                throw Lost("Could not bind the OpenGL context.");
            }
            try {
                InitializeGanesh();
                CheckContext();
                if (surface is null || requested != size || requestedScale != scale)
                    ReplaceBacking(requested, requestedScale);
                var canvas = surface!.Canvas;
                // The framework normally receives a fresh raster canvas. Reset canvas state
                // here because this backing persists across paints and the control pass clips it.
                saveCount = canvas.Save();
                leased = true;
                return new(canvas, new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Opaque),
                    generation, device, vendor, version);
            }
            catch {
                previous.Restore();
                throw;
            }
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException or Win32Exception)
        {
            throw new GpuTargetException(GpuTargetFailure.InitializationFailed, error.Message, error);
        }
    }

    public bool EndFrame(bool present)
    {
        if (!leased) throw new InvalidOperationException("The OpenGL drawable has no active frame.");
        leased = false;
        try {
            surface!.Canvas.RestoreToCount(saveCount);
            if (!present || disposed || !IsWindowVisible(parent) || WglNative.IsIconic(parent)) return false;
            if (!IsWindow(child)) throw Lost("The OpenGL drawable disappeared before the buffer swap.");
            CheckContext();
            context!.Flush(surface);
            context.Submit(false);
            bool measure = PlatformPerformanceDiagnostics.IsEnabled;
            long started = measure ? Stopwatch.GetTimestamp() : 0;
            if (!WglNative.SwapBuffers(dc)) {
                CheckContext();
                throw new GpuTargetException(GpuTargetFailure.PresentationFailed,
                    new Win32Exception(Marshal.GetLastWin32Error()).Message);
            }

            if (measure) LastPresentation = new(size, Stopwatch.GetElapsedTime(started));
            if (!shown) {
                // Keep the old native contents visible until the first GPU swap has succeeded.
                shown = true;
                ShowWindow(child, ShowWindowCommand.ShowNoActivate);
            }
            return true;
        }
        finally {
            previous.Restore();
            if (disposed) Release();
        }
    }

    internal void Suspend()
    {
        if (shown && child != 0) ShowWindow(child, ShowWindowCommand.Hide);
        shown = false;
    }

    private void CreateDrawable(PixelSize requested)
    {
        const WindowStyles styles = WindowStyles.WS_CHILD | WindowStyles.WS_DISABLED | WindowStyles.WS_CLIPSIBLINGS;
        child = CreateWindowEx(0, windowClass.Value, null, (uint)styles, 0, 0, requested.Width, requested.Height,
            parent, 0, GetModuleHandle(null), 0);
        if (child == 0) throw new Win32Exception();
        dc = GetDC(child);
        if (dc == 0) throw new Win32Exception();

        // A window's pixel format is immutable. Set it on the child only, so GDI
        // can resume drawing into the original HWND after the child is retired.
        const uint required = WglNative.DrawToWindow | WglNative.SupportOpenGL | WglNative.DoubleBuffer;
        var request = new WglNative.PixelFormatDescriptor {
            Version = 1, Size = (ushort)Marshal.SizeOf<WglNative.PixelFormatDescriptor>(),
            Flags = required, ColorBits = 32, AlphaBits = 8, StencilBits = 8
        };
        int format = WglNative.ChoosePixelFormat(dc, ref request);
        if (format == 0 || WglNative.DescribePixelFormat(dc, format, request.Size, out var actual) == 0 ||
            (actual.Flags & required) != required || (actual.Flags & WglNative.GenericFormat) != 0 ||
            actual.PixelType != 0 || actual.RedBits != 8 || actual.GreenBits != 8 || actual.BlueBits != 8 ||
            actual.AlphaBits != 8 || actual.StencilBits < 8)
            throw new GpuTargetException(GpuTargetFailure.HardwareUnavailable,
                "The driver did not supply a hardware RGBA8 double-buffered OpenGL format with stencil support.");
        if (!WglNative.SetPixelFormat(dc, format, ref actual)) throw new Win32Exception();
        handle = WglNative.wglCreateContext(dc);
        if (handle == 0) throw new Win32Exception();
    }

    private void InitializeGanesh()
    {
        if (context is not null) return;
        vendor = Marshal.PtrToStringAnsi(WglNative.glGetString(0x1F00));
        device = Marshal.PtrToStringAnsi(WglNative.glGetString(0x1F01));
        version = Marshal.PtrToStringAnsi(WglNative.glGetString(0x1F02));
        if (string.IsNullOrWhiteSpace(device) || string.IsNullOrWhiteSpace(vendor) ||
            device.Contains("GDI Generic", StringComparison.OrdinalIgnoreCase) ||
            device.Contains("llvmpipe", StringComparison.OrdinalIgnoreCase) ||
            device.Contains("Software Rasterizer", StringComparison.OrdinalIgnoreCase) ||
            device.Contains("SwiftShader", StringComparison.OrdinalIgnoreCase))
            throw new GpuTargetException(GpuTargetFailure.HardwareUnavailable,
                $"OpenGL did not report a supported hardware renderer: {device ?? "(unknown)"}.");

        WglNative.glGetIntegerv(0x0D57, out stencilBits); // GL_STENCIL_BITS
        WglNative.glGetIntegerv(0x80A9, out samples); // GL_SAMPLES
        string? extensions = Marshal.PtrToStringAnsi(WglNative.glGetString(0x1F03)); // GL_EXTENSIONS on the WGL compatibility context.
        if (extensions?.Split(' ').Contains("GL_ARB_robustness") == true &&
            WglNative.Resolve("glGetGraphicsResetStatusARB") is var address && address != 0)
            getResetStatus = Marshal.GetDelegateForFunctionPointer<GetGraphicsResetStatus>(address);
        gl = GRGlInterface.CreateOpenGl(name => WglNative.Resolve(name));
        context = gl is null ? null : GRContext.CreateGl(gl);
        if (context is null)
            throw new GpuTargetException(GpuTargetFailure.InitializationFailed,
                "Skia Ganesh could not initialize the selected OpenGL context.");
    }

    private void ReplaceBacking(PixelSize requested, double requestedScale)
    {
        surface?.Dispose();
        surface = null;
        backing?.Dispose();
        backing = new(requested.Width, requested.Height, samples, stencilBits, new GRGlFramebufferInfo(0, 0x8058)); // GL_RGBA8
        surface = SKSurface.Create(context, backing, GRSurfaceOrigin.BottomLeft, SKColorType.Rgba8888);
        if (surface is null)
            throw new GpuTargetException(GpuTargetFailure.InitializationFailed,
                "Skia Ganesh could not wrap the OpenGL back buffer.");
        size = requested;
        scale = requestedScale;
        generation++;
    }

    private void CheckContext()
    {
        if (context?.IsAbandoned == true || getResetStatus?.Invoke() is > 0)
            throw Lost("The OpenGL graphics context reported a reset.");
    }

    private GpuTargetException Lost(string message)
    {
        lost = true;
        return new(GpuTargetFailure.ContextLost, message);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Suspend();
        if (!leased) Release();
    }

    private void Release()
    {
        if (child == 0) return;
        var binding = handle == 0 ? default : WglNative.Binding.Current();
        try {
            if (context is not null && (lost || !IsWindow(child) || !WglNative.wglMakeCurrent(dc, handle)))
                context.AbandonContext(releaseResources: false);
            surface?.Dispose();
            backing?.Dispose();
            context?.Dispose();
            gl?.Dispose();
        }
        finally {
            if (handle != 0) {
                binding.Restore(handle);
                WglNative.wglDeleteContext(handle);
            }
            if (dc != 0) ReleaseDC(child, dc);
            if (IsWindow(child)) DestroyWindow(child);
            surface = null;
            backing = null;
            context = null;
            gl = null;
            child = dc = handle = 0;
        }
    }

    private static ushort RegisterWindowClass()
    {
        var wc = new WNDCLASSEX {
            cbSize = Marshal.SizeOf<WNDCLASSEX>(), style = 0x0020, // CS_OWNDC
            lpfnWndProc = windowProcedure, hInstance = GetModuleHandle(null),
            lpszClassName = WindowClass, lpszMenuName = null!
        };
        ushort atom = RegisterClassEx(ref wc);
        return atom != 0 ? atom : throw new Win32Exception();
    }

    private static nint WindowProcedure(nint window, uint message, nint wParam, nint lParam)
    {
        switch ((WindowsMessage)message) {
            case WindowsMessage.WM_NCHITTEST: return new nint(-1); // HTTRANSPARENT
            case WindowsMessage.WM_ERASEBKGND: return new nint(1);
            case WindowsMessage.WM_PAINT:
                if (BeginPaint(window, out var paint) != 0) {
                    EndPaint(window, ref paint);
                    // Child expose can occur independently of the parent. Let its
                    // existing paint callback render the whole control tree once.
                    nint parent = GetParent(window);
                    if (parent != 0 && GetClientRect(parent, out var bounds))
                        InvalidateRect(parent, ref bounds, false);
                }
                return 0;
            default: return DefWindowProc(window, message, wParam, lParam);
        }
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate uint GetGraphicsResetStatus();
}
