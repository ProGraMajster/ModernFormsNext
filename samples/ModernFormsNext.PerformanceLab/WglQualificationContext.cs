using System.Runtime.InteropServices;

namespace ModernFormsNext.PerformanceLab;

internal interface IQualificationGlContext : IDisposable
{
    nint Resolve(string name);
    bool UsesGles { get; }
    bool SetSwapInterval(int interval);
    void Present();
}

/// <summary>Desktop OpenGL context for the qualification HWND. Owns the HGLRC and module.</summary>
internal sealed class WglQualificationContext : IQualificationGlContext
{
    private nint module = NativeLibrary.Load("opengl32.dll");
    private readonly nint dc;
    private nint context;

    internal WglQualificationContext(nint dc)
    {
        this.dc = dc;
        try
        {
            var info = new PixelFormat
            {
                Size = (ushort)Marshal.SizeOf<PixelFormat>(), Version = 1,
                Flags = 0x00000004 | 0x00000020 | 0x00000001, ColorBits = 32, AlphaBits = 8, StencilBits = 8
            };
            int format = ChoosePixelFormat(dc, ref info);
            QualificationWindow.Check(format != 0 && SetPixelFormat(dc, format, ref info));
            context = wglCreateContext(dc);
            QualificationWindow.Check(context != 0 && wglMakeCurrent(dc, context));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public bool UsesGles => false;

    public nint Resolve(string name)
    {
        nint address = wglGetProcAddress(name);
        if (address != 0 && address != 1 && address != 2 && address != 3 && address != -1)
            return address;
        return NativeLibrary.TryGetExport(module, name, out address) ? address : 0;
    }

    public bool SetSwapInterval(int interval)
    {
        nint address = Resolve("wglSwapIntervalEXT");
        return address != 0 && Marshal.GetDelegateForFunctionPointer<SwapInterval>(address)(interval) != 0;
    }

    public void Present() => QualificationWindow.Check(SwapBuffers(dc));

    public void Dispose()
    {
        if (context != 0)
        {
            wglMakeCurrent(0, 0);
            wglDeleteContext(context);
            context = 0;
        }
        if (module != 0) NativeLibrary.Free(module);
        module = 0;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int SwapInterval(int interval);

    [StructLayout(LayoutKind.Sequential)]
    private struct PixelFormat
    {
        internal ushort Size, Version;
        internal uint Flags;
        internal byte Type, ColorBits, RedBits, RedShift, GreenBits, GreenShift, BlueBits, BlueShift,
            AlphaBits, AlphaShift, AccumBits, AccumRed, AccumGreen, AccumBlue, AccumAlpha, DepthBits,
            StencilBits, AuxBuffers, LayerType, Reserved;
        internal uint LayerMask, VisibleMask, DamageMask;
    }
    [DllImport("gdi32.dll", SetLastError = true)] private static extern int ChoosePixelFormat(nint dc, ref PixelFormat format);
    [DllImport("gdi32.dll", SetLastError = true)] private static extern bool SetPixelFormat(nint dc, int id, ref PixelFormat format);
    [DllImport("gdi32.dll", SetLastError = true)] private static extern bool SwapBuffers(nint dc);
    [DllImport("opengl32.dll", SetLastError = true)] private static extern nint wglCreateContext(nint dc);
    [DllImport("opengl32.dll", SetLastError = true)] private static extern bool wglDeleteContext(nint context);
    [DllImport("opengl32.dll", SetLastError = true)] private static extern bool wglMakeCurrent(nint dc, nint context);
    [DllImport("opengl32.dll", CharSet = CharSet.Ansi, ExactSpelling = true)] private static extern nint wglGetProcAddress(string name);
}
