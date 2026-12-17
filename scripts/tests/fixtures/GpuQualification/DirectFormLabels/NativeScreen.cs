using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;

namespace ModernFormsNext.DirectLabelsQualification;

/// <summary>Copies the bounded composed desktop region of the test window.</summary>
internal static class NativeScreen
{
    internal static void KeepAboveOtherWindows(nint hwnd)
    {
        const uint noSizeNoMoveNoActivate = 0x0013;
        if (!SetWindowPos(hwnd, -1, 0, 0, 0, 0, noSizeNoMoveNoActivate))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not keep the qualification window visible.");
    }

    internal static unsafe byte[] CopyBgr(nint hwnd, Point origin, int width, int height)
    {
        Marshal.ThrowExceptionForHR(DwmFlush());
        // The probe checks the app window owns the crop edges and center before reading pixels.
        foreach (var point in new Point[] {
            origin, new(origin.X + width - 1, origin.Y), new(origin.X, origin.Y + height - 1),
            new(origin.X + width - 1, origin.Y + height - 1), new(origin.X + width / 2, origin.Y + height / 2)
        }) {
            if (GetAncestor(WindowFromPoint(point), 2) != hwnd)
                throw new InvalidOperationException("The qualification crop was outside the test window or obscured.");
        }

        // Match WindowsFrameworkShared's single composed-desktop copy and top-down DIB.
        var info = new BitmapInfo { Size = 40, Width = width, Height = -height, Planes = 1, Bits = 32 };
        nint screen = GetDC(0), target = 0, dib = 0, previous = 0;
        try {
            if (screen == 0 || (target = CreateCompatibleDC(screen)) == 0)
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not create the desktop crop context.");

            dib = CreateDIBSection(target, ref info, 0, out nint bits, 0, 0);
            if (dib == 0 || bits == 0)
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not allocate the desktop crop.");

            previous = SelectObject(target, dib);
            if (previous == 0 || previous == -1 || !BitBlt(target, 0, 0, width, height, screen, origin.X, origin.Y, 0x00CC0020))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not copy the composed desktop crop.");

            int pixelCount = checked(width * height);
            var source = new ReadOnlySpan<byte>((void*)bits, checked(pixelCount * 4));
            var cropped = new byte[checked(pixelCount * 3)];
            // Ignore the reserved alpha byte from the desktop capture.
            for (int p = 0; p < pixelCount; p++)
                source.Slice(p * 4, 3).CopyTo(cropped.AsSpan(p * 3, 3));
            return cropped;
        } finally {
            if (previous != 0 && previous != -1) SelectObject(target, previous);
            if (dib != 0) DeleteObject(dib);
            if (target != 0) DeleteDC(target);
            if (screen != 0) ReleaseDC(0, screen);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        internal uint Size;
        internal int Width, Height;
        internal ushort Planes, Bits;
        internal uint Compression, ImageSize;
        internal int PixelsPerMeterX, PixelsPerMeterY;
        internal uint ColorsUsed, ImportantColors, FirstColor;
    }

    [DllImport("user32.dll")] internal static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint hwnd, uint flags);
    [DllImport("user32.dll", SetLastError = true)] private static extern nint GetDC(nint hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint hwnd, nint dc);
    [DllImport("gdi32.dll", SetLastError = true)] private static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern nint CreateDIBSection(nint dc, ref BitmapInfo info, uint colors, out nint bits, nint section, uint offset);
    [DllImport("gdi32.dll", SetLastError = true)] private static extern nint SelectObject(nint dc, nint obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint obj);
    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool BitBlt(nint target, int x, int y, int width, int height,
        nint source, int sourceX, int sourceY, uint operation);
    [DllImport("dwmapi.dll")] private static extern int DwmFlush();
}
