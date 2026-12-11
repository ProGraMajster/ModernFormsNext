using System.Runtime.InteropServices;
using ModernFormsNext.WindowKit.Platform;
using static ModernFormsNext.WindowKit.Backend.Windows.Win32.AngleEglApi;
using static ModernFormsNext.WindowKit.Backend.Windows.Win32.Interop.UnmanagedMethods;

namespace ModernFormsNext.WindowKit.Backend.Windows.Win32;

internal sealed class AngleWindowContext : IWindowsGlContext
{
    private static readonly int[] WindowAttributes = [None];
    private static readonly int[] ContextAttributes = [0x3098, 3, None];
    private static readonly int[] CleanupAttributes = [0x3057, 1, 0x3056, 1, None];
    private readonly AngleEglApi egl = Instance;
    private readonly AngleD3D11Adapter adapter;
    private readonly nint window, config;
    private nint display, context, surface, cleanupSurface;
    private Binding previous;

    internal AngleWindowContext(nint window)
    {
        this.window = window;
        var (display, config, adapter) = egl.AcquireDisplay();
        this.display = display;
        this.config = config;
        this.adapter = adapter;
        var api = egl.GetClientApi();
        try {
            egl.Check(egl.BindClientApi(OpenGlesApi) != 0, "eglBindAPI", GpuTargetFailure.InitializationFailed);
            context = egl.CreateContext(display, config, 0, ContextAttributes);
            egl.Check(context != 0, "eglCreateContext", GpuTargetFailure.InitializationFailed);
            surface = egl.CreateWindowSurface(display, config, window, WindowAttributes);
            egl.Check(surface != 0, "eglCreateWindowSurface", GpuTargetFailure.InitializationFailed);
            // A live EGL context permits Skia cleanup even when the drawable was lost.
            cleanupSurface = egl.CreatePbufferSurface(display, config, CleanupAttributes);
            egl.Check(cleanupSurface != 0, "eglCreatePbufferSurface", GpuTargetFailure.InitializationFailed);
        }
        catch {
            Dispose();
            throw;
        }
        finally {
            if (api != OpenGlesApi) egl.BindClientApi(api);
        }
    }

    public bool ContextDestroyed { get; private set; }
    public bool UsesGles => true;
    public string? BudgetDeviceId => adapter.Luid != 0 ? $"DXGI:{adapter.Luid:X16}" : null;
    public nint Resolve(string name) => egl.Resolve(name);

    public void Enter()
    {
        previous = Current();
        try {
            egl.Check(egl.BindClientApi(OpenGlesApi) != 0 && egl.SetCurrent(display, surface, surface, context) != 0,
                "eglMakeCurrent", GpuTargetFailure.InitializationFailed);
        }
        catch {
            Leave();
            throw;
        }
    }

    public void Leave()
    {
        if (previous.Context == 0 ||
            egl.SetCurrent(previous.Display, previous.Draw, previous.Read, previous.Context) == 0)
            egl.SetCurrent(display, 0, 0, 0);
        if (previous.Api != OpenGlesApi) egl.BindClientApi(previous.Api);
    }

    public bool TryEnterForCleanup()
    {
        previous = Current();
        if (egl.BindClientApi(OpenGlesApi) != 0 && egl.SetCurrent(display, cleanupSurface, cleanupSurface, context) != 0)
            return true;
        Leave();
        return false;
    }

    public (string Device, string Vendor, string Version) ReadIdentity()
    {
        var read = Marshal.GetDelegateForFunctionPointer<ReadString>(Resolve("glGetString"));
        string? vendor = Marshal.PtrToStringAnsi(read(0x1F00));
        string? renderer = Marshal.PtrToStringAnsi(read(0x1F01));
        string? version = Marshal.PtrToStringAnsi(read(0x1F02));
        if (string.IsNullOrWhiteSpace(vendor) || string.IsNullOrWhiteSpace(version) ||
            renderer?.Contains("Direct3D11", StringComparison.OrdinalIgnoreCase) != true ||
            renderer.Contains("WARP", StringComparison.OrdinalIgnoreCase) ||
            renderer.Contains("SwiftShader", StringComparison.OrdinalIgnoreCase))
            throw AngleModule.Unavailable($"ANGLE did not report an OpenGL ES hardware D3D11 renderer: {renderer ?? "(unknown)"}.");
        return (adapter.Name, $"{vendor} (PCI {adapter.VendorId:X4}:{adapter.DeviceId:X4})",
            $"{version}; D3D11 feature level 0x{adapter.FeatureLevel:X4}");
    }

    internal PixelSize WindowSurfaceSize
    {
        get {
            egl.Check(egl.ReadSurface(display, surface, SurfaceWidth, out int width) != 0,
                "eglQuerySurface(width)", GpuTargetFailure.SurfaceLost);
            egl.Check(egl.ReadSurface(display, surface, SurfaceHeight, out int height) != 0,
                "eglQuerySurface(height)", GpuTargetFailure.SurfaceLost);
            return new(width, height);
        }
    }

    internal void RefreshWindowSurface(PixelSize expected)
    {
        // This ANGLE build can resize its DXGI buffers after posting the previous extent.
        // Replace the stale window surface before borrowing another framebuffer, while the
        // cleanup pbuffer keeps the existing GL context and its Ganesh owner alive.
        egl.Check(egl.SetCurrent(display, cleanupSurface, cleanupSurface, context) != 0,
            "eglMakeCurrent(resize cleanup)", GpuTargetFailure.ContextLost);
        egl.Check(egl.DestroySurface(display, surface) != 0, "eglDestroySurface(resize)", GpuTargetFailure.SurfaceLost);
        surface = 0;
        CheckWindowForRecreation(window);
        surface = egl.CreateWindowSurface(display, config, window, WindowAttributes);
        egl.Check(surface != 0, "eglCreateWindowSurface(resize)", GpuTargetFailure.SurfaceLost);
        egl.Check(egl.SetCurrent(display, surface, surface, context) != 0,
            "eglMakeCurrent(resized surface)", GpuTargetFailure.SurfaceLost);
        if (WindowSurfaceSize != expected)
            throw new GpuTargetException(GpuTargetFailure.SurfaceLost,
                "The refreshed ANGLE surface does not match the Windows drawable extent.", retryTarget: true);
    }

    internal static void CheckWindowForRecreation(nint window)
    {
        // The native ANGLE build can fault while creating a surface for a retired HWND.
        // Leave the context on its cleanup pbuffer and let the existing target retry.
        if (!IsWindow(window))
            throw new GpuTargetException(GpuTargetFailure.SurfaceLost,
                "The ANGLE drawable was destroyed before surface recreation.", retryTarget: true);
    }

    public void Swap() => egl.Check(egl.SwapBuffers(display, surface) != 0, "eglSwapBuffers", GpuTargetFailure.PresentationFailed);

    public void Dispose()
    {
        if (display == 0) return;
        if (context != 0 && egl.GetCurrentContext() == context) egl.SetCurrent(display, 0, 0, 0);
        if (surface != 0) egl.DestroySurface(display, surface);
        if (cleanupSurface != 0) egl.DestroySurface(display, cleanupSurface);
        if (context != 0) {
            // EGL can defer destruction of a still-current context despite reporting success.
            bool detached = egl.GetCurrentContext() != context;
            ContextDestroyed = egl.DestroyContext(display, context) != 0 && detached;
        }
        display = context = surface = cleanupSurface = 0;
        egl.ReleaseDisplay();
    }

    private Binding Current() => new(egl.GetCurrentDisplay(), egl.GetCurrentSurface(0x3059),
        egl.GetCurrentSurface(0x305A), egl.GetCurrentContext(), egl.GetClientApi());

    private readonly record struct Binding(nint Display, nint Draw, nint Read, nint Context, uint Api);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate nint ReadString(uint key);
}
