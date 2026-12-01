using System.Runtime.InteropServices;

namespace ModernFormsNext.WindowKit.Backend.Android.Rendering;

// EGLBoolean is a 32-bit unsigned integer, and EGLint is a signed 32-bit integer.
internal static class AndroidEglNative
{
    private const string Egl = "libEGL.so";
    private const string Gl = "libGLESv2.so";
    internal const int None = 0x3038;
    internal const int Width = 0x3057, Height = 0x3056;
    internal const int Draw = 0x3059, Read = 0x305A;
    internal const uint OpenGlesApi = 0x30A0;
    internal const int ContextLost = 0x300E, BadCurrentSurface = 0x3007, BadNativeWindow = 0x300B, BadSurface = 0x300D;

    [DllImport(Egl)] internal static extern nint eglGetDisplay(nint nativeDisplay);
    [DllImport(Egl)] internal static extern uint eglInitialize(nint display, out int major, out int minor);
    [DllImport(Egl)] internal static extern uint eglTerminate(nint display);
    [DllImport(Egl)] internal static extern int eglGetError();
    [DllImport(Egl)] internal static extern uint eglQueryAPI();
    [DllImport(Egl)] internal static extern uint eglBindAPI(uint api);
    [DllImport(Egl)] internal static extern uint eglChooseConfig(nint display, int[] attributes, out nint config, int count, out int matches);
    [DllImport(Egl)] internal static extern nint eglCreateContext(nint display, nint config, nint shared, int[] attributes);
    [DllImport(Egl)] internal static extern uint eglDestroyContext(nint display, nint context);
    [DllImport(Egl)] internal static extern nint eglCreateWindowSurface(nint display, nint config, nint window, int[] attributes);
    [DllImport(Egl)] internal static extern nint eglCreatePbufferSurface(nint display, nint config, int[] attributes);
    [DllImport(Egl)] internal static extern uint eglDestroySurface(nint display, nint surface);
    [DllImport(Egl)] internal static extern nint eglGetCurrentDisplay();
    [DllImport(Egl)] internal static extern nint eglGetCurrentSurface(int type);
    [DllImport(Egl)] internal static extern nint eglGetCurrentContext();
    [DllImport(Egl)] internal static extern uint eglMakeCurrent(nint display, nint draw, nint read, nint context);
    [DllImport(Egl)] internal static extern uint eglQuerySurface(nint display, nint surface, int attribute, out int value);
    [DllImport(Egl)] internal static extern uint eglSwapBuffers(nint display, nint surface);
    [DllImport(Egl)] internal static extern nint eglGetProcAddress([MarshalAs(UnmanagedType.LPStr)] string name);
    [DllImport(Gl)] internal static extern nint glGetString(uint name);
    [DllImport(Gl)] internal static extern void glGetIntegerv(uint name, out int value);
    [DllImport("libandroid.so")] internal static extern nint ANativeWindow_fromSurface(nint env, nint surface);
    [DllImport("libandroid.so")] internal static extern void ANativeWindow_release(nint window);

    internal readonly record struct Binding(nint Display, nint DrawSurface, nint ReadSurface, nint Context, uint Api)
    {
        internal static Binding Capture() => new(eglGetCurrentDisplay(), eglGetCurrentSurface(Draw),
            eglGetCurrentSurface(Read), eglGetCurrentContext(), eglQueryAPI());

        internal void Restore(nint ownDisplay, nint retiring = 0)
        {
            if (Context == 0 || Context == retiring || eglMakeCurrent(Display, DrawSurface, ReadSurface, Context) == 0)
                eglMakeCurrent(ownDisplay, 0, 0, 0);
            if (Api != OpenGlesApi) eglBindAPI(Api);
        }
    }
}
