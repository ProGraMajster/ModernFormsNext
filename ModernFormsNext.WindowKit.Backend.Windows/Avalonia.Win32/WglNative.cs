using System.Runtime.InteropServices;

namespace ModernFormsNext.WindowKit.Backend.Windows.Win32;

internal static class WglNative
{
    internal const uint DrawToWindow = 4, SupportOpenGL = 32, DoubleBuffer = 1, GenericFormat = 64;

    [StructLayout(LayoutKind.Sequential)]
    internal struct PixelFormatDescriptor
    {
        internal ushort Size, Version;
        internal uint Flags;
        internal byte PixelType, ColorBits, RedBits, RedShift, GreenBits, GreenShift, BlueBits, BlueShift,
            AlphaBits, AlphaShift, AccumBits, AccumRedBits, AccumGreenBits, AccumBlueBits, AccumAlphaBits,
            DepthBits, StencilBits, AuxBuffers, LayerType, Reserved;
        internal uint LayerMask, VisibleMask, DamageMask;
    }

    [DllImport("gdi32.dll", SetLastError = true)] internal static extern int ChoosePixelFormat(nint dc, ref PixelFormatDescriptor requested);
    [DllImport("gdi32.dll", SetLastError = true)] internal static extern int DescribePixelFormat(nint dc, int format, uint bytes, out PixelFormatDescriptor actual);
    [DllImport("gdi32.dll", SetLastError = true)] internal static extern bool SetPixelFormat(nint dc, int format, ref PixelFormatDescriptor actual);
    [DllImport("gdi32.dll", SetLastError = true)] internal static extern bool SwapBuffers(nint dc);
    [DllImport("user32.dll")] internal static extern bool IsIconic(nint window);

    [DllImport("opengl32.dll", SetLastError = true)] internal static extern nint wglCreateContext(nint dc);
    [DllImport("opengl32.dll")] internal static extern nint wglGetCurrentContext();
    [DllImport("opengl32.dll")] internal static extern nint wglGetCurrentDC();
    [DllImport("opengl32.dll", SetLastError = true)] internal static extern bool wglMakeCurrent(nint dc, nint context);
    [DllImport("opengl32.dll")] internal static extern bool wglDeleteContext(nint context);
    [DllImport("opengl32.dll", CharSet = CharSet.Ansi, ExactSpelling = true)] internal static extern nint wglGetProcAddress(string name);
    [DllImport("opengl32.dll")] internal static extern nint glGetString(uint name);
    [DllImport("opengl32.dll")] internal static extern void glGetIntegerv(uint name, out int value);

    internal static nint Resolve(string name)
    {
        nint address = wglGetProcAddress(name);
        // Some ICDs use non-null sentinel pointers for unsupported functions.
        if (address != 0 && address != 1 && address != 2 && address != 3 && address != -1) return address;
        nint module = Interop.UnmanagedMethods.GetModuleHandle("opengl32.dll");
        return module != 0 && NativeLibrary.TryGetExport(module, name, out address) ? address : 0;
    }

    // UI callbacks may run a nested paint on another HWND. Save both parts of
    // the thread binding so unwinding leaves the outer window's context current.
    internal readonly record struct Binding(nint Dc, nint Context)
    {
        internal static Binding Current() => new(wglGetCurrentDC(), wglGetCurrentContext());

        internal void Restore(nint retiringContext = 0)
        {
            nint context = Context == retiringContext ? 0 : Context;
            nint dc = context == 0 ? 0 : Dc;
            if (wglGetCurrentContext() == context && wglGetCurrentDC() == dc) return;
            if (!wglMakeCurrent(dc, context)) wglMakeCurrent(0, 0);
        }
    }
}
