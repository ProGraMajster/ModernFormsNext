using System.ComponentModel;
using System.Runtime.InteropServices;

namespace ModernFormsNext.PerformanceLab;

/// <summary>Real HWND owned by the isolated GPU qualification process.</summary>
internal sealed class QualificationWindow : IDisposable
{
    private static readonly WindowProc Procedure = DefWindowProc;
    private static bool registered;
    private bool disposed;

    internal QualificationWindow(bool show = true)
    {
        // DPI awareness belongs only to the qualification process.
        SetProcessDpiAwarenessContext(new nint(-4));
        var module = GetModuleHandle(null);
        var wc = new WindowClass { Style = 0x20, Procedure = Procedure, Instance = module, Name = "MfnGpuQualification" };
        if (!registered)
        {
            Check(RegisterClass(ref wc) != 0);
            registered = true;
        }
        Handle = CreateWindow(0, wc.Name, "ModernFormsNext GPU qualification", 0x00CF0000,
            unchecked((int)0x80000000), 0, 980, 680, 0, 0, module, 0);
        Check(Handle != 0);
        Dc = GetDC(Handle);
        if (Dc == 0)
        {
            DestroyWindow(Handle);
            throw new Win32Exception();
        }
        if (show) ShowWindow(Handle, 5);
        Pump();
    }

    internal nint Handle { get; }
    internal nint Dc { get; }
    internal uint Dpi => GetDpiForWindow(Handle);

    internal (int Width, int Height) Size
    {
        get { Check(GetClientRect(Handle, out var rect)); return (rect.Right - rect.Left, rect.Bottom - rect.Top); }
    }

    internal void Resize()
    {
        Check(SetWindowPos(Handle, 0, 0, 0, 860, 618, 0x0002 | 0x0004 | 0x0010));
        Pump();
    }

    internal void Pump()
    {
        while (PeekMessage(out var message, 0, 0, 0, 1))
        {
            TranslateMessage(ref message);
            DispatchMessage(ref message);
        }
        if (!IsWindow(Handle)) throw new InvalidOperationException("The qualification window closed.");
    }

    internal void RasterPresent(int width, int height, nint pixels)
    {
        var header = new BitmapHeader { Size = 40, Width = width, Height = -height, Planes = 1, Bits = 32 };
        Check(SetDIBitsToDevice(Dc, 0, 0, (uint)width, (uint)height, 0, 0, 0, (uint)height,
            pixels, ref header, 0) != 0);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        ReleaseDC(Handle, Dc);
        DestroyWindow(Handle);
    }

    internal static void Check(bool condition)
    {
        if (!condition) throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint WindowProc(nint wnd, uint msg, nint wparam, nint lparam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WindowClass
    {
        internal uint Style;
        internal WindowProc Procedure;
        internal int ClassExtra, WindowExtra;
        internal nint Instance, Icon, Cursor, Background, Menu;
        internal string Name;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { internal int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        internal nint Window;
        internal uint Id;
        internal nint WParam, LParam;
        internal uint Time;
        internal int X, Y;
        internal uint Private;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapHeader
    {
        internal uint Size;
        internal int Width, Height;
        internal ushort Planes, Bits;
        internal uint Compression, SizeImage;
        internal int XPixels, YPixels;
        internal uint Used, Important;
    }

    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode)]
    private static extern nint GetModuleHandle(string? name);
    [DllImport("user32.dll")] private static extern bool SetProcessDpiAwarenessContext(nint value);
    [DllImport("user32.dll", EntryPoint = "RegisterClassW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClass(ref WindowClass wc);
    [DllImport("user32.dll", EntryPoint = "CreateWindowExW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateWindow(uint ex, string cls, string name, uint style, int x, int y, int w, int h,
        nint parent, nint menu, nint instance, nint param);
    [DllImport("user32.dll", EntryPoint = "DefWindowProcW")] private static extern nint DefWindowProc(nint h, uint m, nint w, nint l);
    [DllImport("user32.dll")] private static extern nint GetDC(nint h);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint h, nint dc);
    [DllImport("user32.dll")] private static extern bool IsWindow(nint h);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(nint h);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint h, int command);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool GetClientRect(nint h, out Rect rect);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint h);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(nint h, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll", EntryPoint = "PeekMessageW")] private static extern bool PeekMessage(out Message msg, nint h, uint lo, uint hi, uint remove);
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref Message message);
    [DllImport("user32.dll", EntryPoint = "DispatchMessageW")] private static extern nint DispatchMessage(ref Message message);
    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern int SetDIBitsToDevice(nint dc, int x, int y, uint w, uint h, int srcX, int srcY,
        uint start, uint lines, nint data, ref BitmapHeader info, uint usage);
}
