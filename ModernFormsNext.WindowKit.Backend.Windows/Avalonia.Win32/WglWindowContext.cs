using System.ComponentModel;
using System.Runtime.InteropServices;
using ModernFormsNext.WindowKit.Platform;
using static ModernFormsNext.WindowKit.Backend.Windows.Win32.Interop.UnmanagedMethods;

namespace ModernFormsNext.WindowKit.Backend.Windows.Win32;

internal sealed class WglWindowContext : IWindowsGlContext
{
    private readonly nint window;
    private nint dc, handle;
    private WglNative.Binding previous;
    private GetGraphicsResetStatus? getResetStatus;

    internal WglWindowContext(nint window)
    {
        this.window = window;
        dc = GetDC(window);
        if (dc == 0) throw new Win32Exception();
        try {
            // The pixel format belongs only to the private GPU child. GDI can
            // resume drawing to the original parent HWND after retirement.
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
        catch {
            Dispose();
            throw;
        }
    }

    public bool ContextDestroyed { get; private set; }
    public bool UsesGles => false;
    public nint Resolve(string name) => WglNative.Resolve(name);
    public void Enter()
    {
        if (!TryEnterForCleanup())
            throw new GpuTargetException(GpuTargetFailure.ContextLost, "Could not bind the OpenGL context.");
    }
    public void Leave() => previous.Restore();

    public bool TryEnterForCleanup()
    {
        previous = WglNative.Binding.Current();
        if (WglNative.wglMakeCurrent(dc, handle)) return true;
        previous.Restore();
        return false;
    }

    public (string Device, string Vendor, string Version) ReadIdentity()
    {
        string? vendor = Marshal.PtrToStringAnsi(WglNative.glGetString(0x1F00));
        string? renderer = Marshal.PtrToStringAnsi(WglNative.glGetString(0x1F01));
        if (string.IsNullOrWhiteSpace(renderer) || string.IsNullOrWhiteSpace(vendor) ||
            renderer.Contains("GDI Generic", StringComparison.OrdinalIgnoreCase) ||
            renderer.Contains("llvmpipe", StringComparison.OrdinalIgnoreCase) ||
            renderer.Contains("Software Rasterizer", StringComparison.OrdinalIgnoreCase) ||
            renderer.Contains("SwiftShader", StringComparison.OrdinalIgnoreCase))
            throw new GpuTargetException(GpuTargetFailure.HardwareUnavailable,
                $"OpenGL did not report a supported hardware renderer: {renderer ?? "(unknown)"}.");

        string? extensions = Marshal.PtrToStringAnsi(WglNative.glGetString(0x1F03));
        if (extensions?.Split(' ').Contains("GL_ARB_robustness") == true &&
            Resolve("glGetGraphicsResetStatusARB") is var address && address != 0)
            getResetStatus = Marshal.GetDelegateForFunctionPointer<GetGraphicsResetStatus>(address);
        return (renderer, vendor, Marshal.PtrToStringAnsi(WglNative.glGetString(0x1F02)) ?? "");
    }

    public void CheckStatus()
    {
        if (getResetStatus?.Invoke() is > 0)
            throw new GpuTargetException(GpuTargetFailure.ContextLost, "The OpenGL graphics context reported a reset.");
    }

    public void Swap()
    {
        if (WglNative.SwapBuffers(dc)) return;
        int error = Marshal.GetLastWin32Error();
        CheckStatus();
        throw new GpuTargetException(GpuTargetFailure.PresentationFailed, new Win32Exception(error).Message);
    }

    public void Dispose()
    {
        if (handle != 0) {
            WglNative.Binding.Current().Restore(handle);
            ContextDestroyed = WglNative.wglDeleteContext(handle);
        }
        if (dc != 0) ReleaseDC(window, dc);
        dc = handle = 0;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate uint GetGraphicsResetStatus();
}
