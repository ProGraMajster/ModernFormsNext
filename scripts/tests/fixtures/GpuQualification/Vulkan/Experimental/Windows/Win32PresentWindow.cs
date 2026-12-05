using System.Runtime.InteropServices;
using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.KHR;

namespace ModernFormsNext.GpuQualification;

internal sealed unsafe class Win32PresentWindow : IDisposable
{
    private readonly nint module = GetModuleHandle(null);
    private nint handle;

    internal Win32PresentWindow()
    {
        handle = CreateWindowEx(0x00000008, "STATIC", "ModernFormsNext Graphite Vulkan qualification",
            0x00CF0000, 100, 100, 480, 430, 0, 0, module, 0);
        if (handle == 0) throw new InvalidOperationException("Could not create the Win32 qualification window.");
    }

    internal void Show()
    {
        ShowWindow(handle, 4); // SW_SHOWNOACTIVATE
        UpdateWindow(handle);
    }

    internal void Resize()
    {
        if (!SetWindowPos(handle, 0, 0, 0, 560, 470, 0x0016))
            throw new InvalidOperationException("The Win32 qualification window did not resize.");
        UpdateWindow(handle);
    }

    internal bool VerifyMarker(byte red, byte green, byte blue)
    {
        Point marker = new() { X = 8, Y = 8 };
        if (!ClientToScreen(handle, ref marker)) return false;
        uint expected = (uint)(red | green << 8 | blue << 16);
        uint lastPixel = 0;
        nint lastRoot = 0;
        for (int attempt = 0; attempt < 30; attempt++) {
            DwmFlush();
            nint dc = GetDC(0);
            if (dc == 0) throw new InvalidOperationException("Could not acquire the screen DC.");
            try {
                // WindowFromPoint can skip the STATIC probe window during hit testing.
                lastRoot = ChildWindowFromPointEx(GetDesktopWindow(), marker, 1);
                lastPixel = GetPixel(dc, marker.X, marker.Y);
                if (lastRoot == handle && lastPixel == expected) return true;
            }
            finally { ReleaseDC(0, dc); }
            Thread.Sleep(16);
        }
        Console.Error.WriteLine($"Composed marker at {marker.X},{marker.Y}: pixel {lastPixel:X8}, expected {expected:X8}; root {lastRoot:X}, expected {handle:X}.");
        return false;
    }

    internal SurfaceKHR CreateSurface(Vk vk, Instance instance)
    {
        if (!vk.TryGetInstanceExtension(instance, out KhrWin32Surface extension))
            throw new InvalidOperationException("VK_KHR_win32_surface is unavailable.");
        using (extension) {
            var info = new Win32SurfaceCreateInfoKHR {
                SType = StructureType.Win32SurfaceCreateInfoKhr, Hinstance = module, Hwnd = handle
            };
            VulkanProbe.Check(extension.CreateWin32Surface(instance, &info, null, out var surface), "vkCreateWin32SurfaceKHR");
            return surface;
        }
    }

    public void Dispose()
    {
        if (handle == 0) return;
        DestroyWindow(handle);
        handle = 0;
    }

    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandle(string? name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint CreateWindowEx(
        uint exStyle, string className, string title, uint style, int x, int y, int width, int height,
        nint parent, nint menu, nint instance, nint parameter);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(nint window);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint window, int command);
    [DllImport("user32.dll")] private static extern bool UpdateWindow(nint window);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(nint window, ref Point point);
    [DllImport("user32.dll")] private static extern nint GetDC(nint window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint window, nint dc);
    [DllImport("user32.dll")] private static extern nint GetDesktopWindow();
    [DllImport("user32.dll")] private static extern nint ChildWindowFromPointEx(nint window, Point point, uint flags);
    [DllImport("gdi32.dll")] private static extern uint GetPixel(nint dc, int x, int y);
    [DllImport("dwmapi.dll")] private static extern int DwmFlush();
}
