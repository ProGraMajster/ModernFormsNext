using System.Runtime.InteropServices;
using SkiaSharp;

namespace ModernFormsNext.GpuQualification;

internal sealed class PresentationWindow : IDisposable
{
    internal PresentationWindow(int width, int height)
    {
        // A topmost, non-activating popup avoids changing the user's keyboard focus.
        Handle = CreateWindowEx(0x00000008, "STATIC", "ModernFormsNext Direct3D 12 qualification",
            0x80000000, 100, 100, width, height, 0, 0, GetModuleHandle(null), 0);
        if (Handle == 0) throw new InvalidOperationException("Could not create the qualification HWND.");
        ShowWindow(Handle, 4); // SW_SHOWNOACTIVATE
        UpdateWindow(Handle);
    }

    internal nint Handle { get; private set; }

    internal (int Width, int Height) Extent
    {
        get {
            if (!GetClientRect(Handle, out Rect rect)) throw new InvalidOperationException("Could not read the client extent.");
            return (rect.Right - rect.Left, rect.Bottom - rect.Top);
        }
    }

    internal void Resize(int width, int height)
    {
        if (!SetWindowPos(Handle, 0, 0, 0, width, height, 0x0016))
            throw new InvalidOperationException("Could not resize the qualification HWND.");
        UpdateWindow(Handle);
    }

    internal object VerifyMarkers(SKColor marker, SKColor anchor)
    {
        var (width, height) = Extent;
        Point top = new() { X = 8, Y = 8 };
        Point bottom = new() { X = width - 12, Y = height - 12 };
        if (!ClientToScreen(Handle, ref top) || !ClientToScreen(Handle, ref bottom))
            throw new InvalidOperationException("Could not locate the qualification markers on the desktop.");

        uint expectedTop = ToColorRef(marker);
        uint expectedBottom = ToColorRef(anchor);
        uint observedTop = 0;
        uint observedBottom = 0;
        for (int attempt = 0; attempt < 30; attempt++) {
            Marshal.ThrowExceptionForHR(DwmFlush());
            nint screen = GetDC(0);
            if (screen == 0) throw new InvalidOperationException("Could not acquire the screen DC.");
            try {
                observedTop = GetPixel(screen, top.X, top.Y);
                observedBottom = GetPixel(screen, bottom.X, bottom.Y);
                nint desktop = GetDesktopWindow();
                if (observedTop == expectedTop && observedBottom == expectedBottom &&
                    ChildWindowFromPointEx(desktop, top, 1) == Handle && ChildWindowFromPointEx(desktop, bottom, 1) == Handle) {
                    return new {
                        Top = new { top.X, top.Y, ColorRef = $"0x{observedTop:X8}" },
                        Bottom = new { bottom.X, bottom.Y, ColorRef = $"0x{observedBottom:X8}" },
                        BothPointsOwnedByWindow = true
                    };
                }
            }
            finally {
                ReleaseDC(0, screen);
            }
            Thread.Sleep(16);
        }
        throw new InvalidOperationException($"Composed desktop pixels differed: {observedTop:X8}/{observedBottom:X8}, expected {expectedTop:X8}/{expectedBottom:X8}.");
    }

    private static uint ToColorRef(SKColor color) => (uint)(color.Red | color.Green << 8 | color.Blue << 16);

    public void Dispose()
    {
        if (Handle == 0) return;
        DestroyWindow(Handle);
        Handle = 0;
    }

    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandle(string? name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint CreateWindowEx(
        uint exStyle, string className, string title, uint style, int x, int y, int width, int height,
        nint parent, nint menu, nint instance, nint parameter);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(nint window);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint window, int command);
    [DllImport("user32.dll")] private static extern bool UpdateWindow(nint window);
    [DllImport("user32.dll")] private static extern bool GetClientRect(nint window, out Rect rect);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(nint window, ref Point point);
    [DllImport("user32.dll")] private static extern nint GetDC(nint window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint window, nint dc);
    [DllImport("user32.dll")] private static extern nint GetDesktopWindow();
    [DllImport("user32.dll")] private static extern nint ChildWindowFromPointEx(nint window, Point point, uint flags);
    [DllImport("gdi32.dll")] private static extern uint GetPixel(nint dc, int x, int y);
    [DllImport("dwmapi.dll")] private static extern int DwmFlush();
}
