using System.Runtime.InteropServices;
using ModernFormsNext.WindowKit.Platform;

namespace ModernFormsNext.WindowKit.Backend.Windows.Win32;

// ANGLE's packaged module exports a single dispatcher for the standard EGL and GLES
// entry points. Display lifetime is shared across our Windows targets on this process.
internal sealed class AngleEglApi
{
    private static readonly Lazy<AngleEglApi> instance = new(() => new(AngleModule.Load()));
    private static readonly int[] PlatformAttributes = [0x3203, 0x3208, 0x3209, 0x320A, None]; // D3D11 hardware.
    private static readonly int[] ConfigAttributes = [
        0x3024, 8, 0x3023, 8, 0x3022, 8, 0x3021, 8, 0x3026, 8, // RGBA8 and stencil.
        0x3033, 5, 0x3040, 0x40, None // Window + pbuffer and OpenGL ES 3.
    ];
    internal const int None = 0x3038;
    internal const int SurfaceWidth = 0x3057, SurfaceHeight = 0x3056;
    internal const uint OpenGlesApi = 0x30A0;
    internal static AngleEglApi Instance => instance.Value;
    private readonly object sync = new();
    private nint display, config;
    private AngleD3D11Adapter adapter;
    private int users;

    internal readonly GetProcAddress Resolve;
    internal readonly ReadError GetError;
    internal readonly BindApi BindClientApi;
    internal readonly QueryApi GetClientApi;
    internal readonly CurrentResource GetCurrentDisplay, GetCurrentContext;
    internal readonly CurrentSurface GetCurrentSurface;
    internal readonly CreateResource CreateContext, CreateWindowSurface;
    internal readonly CreatePbuffer CreatePbufferSurface;
    internal readonly DestroyResource DestroyContext, DestroySurface;
    internal readonly MakeCurrent SetCurrent;
    internal readonly Swap SwapBuffers;
    internal readonly QuerySurface ReadSurface;
    private readonly GetPlatformDisplay getPlatformDisplay;
    private readonly Initialize initialize;
    private readonly ChooseConfig chooseConfig;
    private readonly Terminate terminate;
    private readonly QueryDisplay queryDisplay;
    private readonly QueryDevice queryDevice;

    private AngleEglApi(nint module)
    {
        Resolve = Marshal.GetDelegateForFunctionPointer<GetProcAddress>(NativeLibrary.GetExport(module, "EGL_GetProcAddress"));
        GetError = Load<ReadError>("eglGetError");
        BindClientApi = Load<BindApi>("eglBindAPI");
        GetClientApi = Load<QueryApi>("eglQueryAPI");
        GetCurrentDisplay = Load<CurrentResource>("eglGetCurrentDisplay");
        GetCurrentContext = Load<CurrentResource>("eglGetCurrentContext");
        GetCurrentSurface = Load<CurrentSurface>("eglGetCurrentSurface");
        CreateContext = Load<CreateResource>("eglCreateContext");
        CreateWindowSurface = Load<CreateResource>("eglCreateWindowSurface");
        CreatePbufferSurface = Load<CreatePbuffer>("eglCreatePbufferSurface");
        DestroyContext = Load<DestroyResource>("eglDestroyContext");
        DestroySurface = Load<DestroyResource>("eglDestroySurface");
        SetCurrent = Load<MakeCurrent>("eglMakeCurrent");
        SwapBuffers = Load<Swap>("eglSwapBuffers");
        ReadSurface = Load<QuerySurface>("eglQuerySurface");
        getPlatformDisplay = Load<GetPlatformDisplay>("eglGetPlatformDisplayEXT");
        initialize = Load<Initialize>("eglInitialize");
        chooseConfig = Load<ChooseConfig>("eglChooseConfig");
        terminate = Load<Terminate>("eglTerminate");
        queryDisplay = Load<QueryDisplay>("eglQueryDisplayAttribEXT");
        queryDevice = Load<QueryDevice>("eglQueryDeviceAttribEXT");
    }

    internal (nint Display, nint Config, AngleD3D11Adapter Adapter) AcquireDisplay()
    {
        lock (sync) {
            if (users == 0) {
                var candidate = getPlatformDisplay(0x3202, 0, PlatformAttributes); // EGL_PLATFORM_ANGLE_ANGLE
                Check(candidate != 0, "eglGetPlatformDisplayEXT", GpuTargetFailure.HardwareUnavailable);
                Check(initialize(candidate, out _, out _) != 0, "eglInitialize", GpuTargetFailure.HardwareUnavailable);
                try {
                    if (queryDisplay(candidate, 0x322C, out var eglDevice) == 0 || eglDevice == 0 ||
                        queryDevice(eglDevice, 0x33A1, out var d3d11) == 0 || d3d11 == 0)
                        throw AngleModule.Unavailable("ANGLE did not expose a Direct3D 11 device for its EGL display.");
                    adapter = AngleD3D11Adapter.Read(d3d11);
                    Check(chooseConfig(candidate, ConfigAttributes, out config, 1, out int matches) != 0 && matches == 1,
                        "eglChooseConfig", GpuTargetFailure.InitializationFailed);
                    display = candidate;
                }
                catch {
                    terminate(candidate);
                    throw;
                }
            }
            users++;
            return (display, config, adapter);
        }
    }

    internal void ReleaseDisplay()
    {
        lock (sync) {
            if (--users != 0) return;
            terminate(display);
            display = config = 0;
            adapter = default;
        }
    }

    internal void Check(bool success, string operation, GpuTargetFailure fallback)
    {
        if (success) return;
        int error = GetError();
        string message = $"{operation} failed with EGL error 0x{error:X4} in ANGLE.";
        throw error switch {
            0x300E => new GpuTargetException(GpuTargetFailure.ContextLost, message),
            0x3007 or 0x300B or 0x300D => new GpuTargetException(GpuTargetFailure.SurfaceLost, message, retryTarget: true),
            _ => new GpuTargetException(fallback, message)
        };
    }

    private T Load<T>(string name) where T : Delegate
    {
        nint address = Resolve(name);
        if (address == 0) throw AngleModule.Unavailable($"The ANGLE module does not export {name}.");
        return Marshal.GetDelegateForFunctionPointer<T>(address);
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)] internal delegate nint GetProcAddress([MarshalAs(UnmanagedType.LPStr)] string name);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] internal delegate int ReadError();
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] internal delegate uint BindApi(uint api);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] internal delegate uint QueryApi();
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] internal delegate nint CurrentResource();
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] internal delegate nint CurrentSurface(int type);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] internal delegate nint CreateResource(nint display, nint config, nint handle, int[] attrs);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] internal delegate nint CreatePbuffer(nint display, nint config, int[] attrs);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] internal delegate uint DestroyResource(nint display, nint resource);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] internal delegate uint MakeCurrent(nint display, nint draw, nint read, nint context);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] internal delegate uint Swap(nint display, nint surface);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] internal delegate uint QuerySurface(nint display, nint surface, int attribute, out int value);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate nint GetPlatformDisplay(uint platform, nint display, int[] attrs);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate uint Initialize(nint display, out int major, out int minor);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate uint Terminate(nint display);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate uint ChooseConfig(nint display, int[] attrs, out nint config, int size, out int matches);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate uint QueryDisplay(nint display, int attr, out nint value);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate uint QueryDevice(nint device, int attr, out nint value);
}
