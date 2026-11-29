using System.Runtime.InteropServices;

namespace ModernFormsNext.GpuQualification;

/// <summary>Owns one EGL display, ES context and window surface on the callback thread.</summary>
internal sealed class EglWindowContext : IDisposable
{
    private const int None = 0x3038;
    private readonly Func<string, nint> esExport;
    private readonly GetProcAddress getProcAddress;
    private readonly GetError getError;
    private readonly MakeCurrent makeCurrent;
    private readonly DestroyResource destroySurface, destroyContext;
    private readonly Terminate terminate;
    private readonly Swap swapBuffers;
    private readonly SwapInterval swapInterval;
    private nint display, context, surface;

    internal EglWindowContext(Func<string, nint> eglExport, Func<string, nint> esExport, nint window, bool angle)
    {
        this.esExport = esExport;
        T Load<T>(string name) where T : Delegate => GlTarget.Load<T>(eglExport, name);
        getProcAddress = Load<GetProcAddress>("eglGetProcAddress");
        getError = Load<GetError>("eglGetError");
        makeCurrent = Load<MakeCurrent>("eglMakeCurrent");
        destroySurface = Load<DestroyResource>("eglDestroySurface");
        destroyContext = Load<DestroyResource>("eglDestroyContext");
        terminate = Load<Terminate>("eglTerminate");
        swapBuffers = Load<Swap>("eglSwapBuffers");
        swapInterval = Load<SwapInterval>("eglSwapInterval");

        try
        {
            if (angle)
            {
                nint getPlatformAddress = getProcAddress("eglGetPlatformDisplayEXT");
                if (getPlatformAddress == 0) throw new InvalidOperationException("ANGLE platform display is unavailable.");
                var getPlatform = Marshal.GetDelegateForFunctionPointer<GetPlatformDisplay>(getPlatformAddress);
                // Explicit ANGLE/D3D11/hardware. The default translator and WARP are excluded.
                display = getPlatform(0x3202, 0, [0x3203, 0x3208, 0x3209, 0x320A, None]);
            }
            else display = Load<GetDisplay>("eglGetDisplay")(0);

            Check(display != 0, "eglGetDisplay");
            Check(Load<Initialize>("eglInitialize")(display, out int major, out int minor) != 0, "eglInitialize");
            Version = $"{major}.{minor}";
            Check(Load<BindApi>("eglBindAPI")(0x30A0) != 0, "eglBindAPI");
            Check(Load<ChooseConfig>("eglChooseConfig")(display,
                [0x3024, 8, 0x3023, 8, 0x3022, 8, 0x3021, 8, 0x3026, 8, 0x3033, 4, 0x3040, 0x40, None],
                out nint config, 1, out int count) != 0 && count == 1, "eglChooseConfig");
            context = Load<CreateResource>("eglCreateContext")(display, config, 0, [0x3098, 3, None]);
            Check(context != 0, "eglCreateContext");
            surface = Load<CreateResource>("eglCreateWindowSurface")(display, config, window, [None]);
            Check(surface != 0, "eglCreateWindowSurface");
            Check(makeCurrent(display, surface, surface, context) != 0, "eglMakeCurrent");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal string Version { get; }
    internal nint Resolve(string name)
    {
        nint address = esExport(name);
        return address != 0 ? address : getProcAddress(name);
    }

    internal bool SetSwapInterval(int value) => swapInterval(display, value) != 0;
    internal void Present() => Check(swapBuffers(display, surface) != 0, "eglSwapBuffers");

    private void Check(bool condition, string operation)
    {
        if (!condition) throw new EglFailure(operation, getError());
    }

    public void Dispose()
    {
        if (display == 0) return;
        makeCurrent(display, 0, 0, 0);
        if (surface != 0) destroySurface(display, surface);
        if (context != 0) destroyContext(display, context);
        terminate(display);
        display = context = surface = 0;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate nint GetDisplay(nint display);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate nint GetPlatformDisplay(uint platform, nint display, int[] attrs);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate nint GetProcAddress([MarshalAs(UnmanagedType.LPStr)] string name);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate int GetError();
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate uint Initialize(nint display, out int major, out int minor);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate uint BindApi(uint api);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate uint ChooseConfig(nint display, int[] attrs, out nint config, int size, out int count);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate nint CreateResource(nint display, nint config, nint handle, int[] attrs);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate uint MakeCurrent(nint display, nint draw, nint read, nint context);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate uint DestroyResource(nint display, nint resource);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate uint Terminate(nint display);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate uint Swap(nint display, nint surface);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate uint SwapInterval(nint display, int interval);
}

internal sealed class EglFailure(string operation, int error)
    : InvalidOperationException($"{operation} returned EGL error 0x{error:X4}.")
{
    internal bool ContextLost => error == 0x300E;
}
