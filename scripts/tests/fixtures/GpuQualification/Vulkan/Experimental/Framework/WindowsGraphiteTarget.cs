using System.Runtime.InteropServices;
using ModernFormsNext.WindowKit.Platform;
using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.KHR;
using SkiaSharp;

namespace ModernFormsNext.GpuQualification;

// The opaque WSI child keeps Vulkan presentation separate from the framework HWND's
// active GDI paint DC. WindowBase still owns input, resize, DPI and control painting.
internal sealed unsafe class WindowsGraphiteTarget(ITopLevelImpl window, nint hwnd, Action<WindowsGraphiteTarget.FrameObservation> observe)
    : IGpuRenderTarget
{
    internal readonly record struct FrameObservation(long Generation, uint ImageIndex, int Width, int Height,
        double Scale, int ValidationErrors);

    private static readonly WindowProc windowProc = DrawableWindowProc;
    private static readonly Lazy<ushort> drawableClass = new(RegisterDrawable);
    private nint drawable;
    private VulkanProbe.PresentationSession? session;
    private VulkanProbe.PresentationSession.Frame? frame;
    private bool hasSwapchain;
    private long generation;
    private int width, height;
    private int saveCount;
    private double scale;

    internal static IGpuRenderTargetProvider? CreateProvider(ITopLevelImpl window, Action<FrameObservation> observe) =>
        window is IWindowBaseImpl { Handle.HandleDescriptor: "HWND" } native
            ? new Provider(window, native.Handle.Handle, observe) : null;

    public GpuTargetFrame? BeginFrame()
    {
        if (!TryGetDrawable(out var bounds)) return null;
        bool initializing = session is null;
        try {
            bool changedSize = bounds.Right != width || bounds.Bottom != height;
            if (drawable == 0) {
                drawable = CreateWindowEx(0x00000004, drawableClass.Value, null, 0x5C000000,
                    0, 0, bounds.Right, bounds.Bottom, hwnd, 0, GetModuleHandle(null), 0);
                if (drawable == 0) throw new InvalidOperationException("The Graphite drawable could not be created.");
                UpdateWindow(drawable);
            } else if (changedSize && !SetWindowPos(drawable, 0, 0, 0, bounds.Right, bounds.Bottom, 0x0016)) {
                throw new InvalidOperationException("The Graphite drawable could not be resized.");
            }
            session ??= new("VK_KHR_win32_surface", CreateSurface);
            double requestedScale = window.RenderScaling;
            if (!hasSwapchain || changedSize || requestedScale != scale) {
                session.ReplaceSwapchain();
                width = checked((int)session.Extent.Width);
                height = checked((int)session.Extent.Height);
                if (width != bounds.Right || height != bounds.Bottom)
                    throw new InvalidOperationException("The swapchain does not match the framework HWND client extent.");
                scale = requestedScale;
                generation++;
                hasSwapchain = true;
            }

            frame = session.AcquireFrame();
            var canvas = frame.Target.Canvas;
            saveCount = canvas.Save();
            var colorType = session.ImageFormat == Format.B8G8R8A8Unorm ? SKColorType.Bgra8888 : SKColorType.Rgba8888;
            return new(canvas, new SKImageInfo(width, height, colorType, SKAlphaType.Opaque),
                generation, session.DeviceName, null, null);
        }
        catch (Exception error) when (error is InvalidOperationException or DllNotFoundException or EntryPointNotFoundException) {
            throw new GpuTargetException(initializing ? GpuTargetFailure.InitializationFailed : GpuTargetFailure.PresentationFailed,
                error.Message, error);
        }
    }

    public bool EndFrame(bool present)
    {
        using var lease = frame ?? throw new InvalidOperationException("No frame was acquired.");
        frame = null;
        lease.Target.Canvas.RestoreToCount(saveCount);
        bool drawable = TryGetDrawable(out var bounds);
        if (!present || !drawable || bounds.Right != width || bounds.Bottom != height || window.RenderScaling != scale) {
            // The borrowed image is retired together with its generation when no recording
            // can be presented, including a reentrant resize during control painting.
            hasSwapchain = false;
            if (present && drawable) window.Invalidate(new(window.ClientSize));
            return false;
        }
        try {
            uint index = lease.SubmitAndPresent();
            observe(new(generation, index, width, height, scale, session!.ValidationErrors));
            return true;
        }
        catch (InvalidOperationException error) {
            throw new GpuTargetException(GpuTargetFailure.PresentationFailed, error.Message, error);
        }
    }

    public void Dispose()
    {
        frame?.Dispose();
        frame = null;
        session?.Dispose();
        session?.CheckValidation();
        session = null;
        if (drawable != 0) {
            DestroyWindow(drawable);
            drawable = 0;
        }
    }

    private bool TryGetDrawable(out NativeRect bounds)
    {
        bounds = default;
        return IsWindowVisible(hwnd) && !IsIconic(hwnd) && GetClientRect(hwnd, out bounds)
            && bounds.Right > 0 && bounds.Bottom > 0;
    }

    private SurfaceKHR CreateSurface(Vk vk, Instance instance)
    {
        if (!vk.TryGetInstanceExtension(instance, out KhrWin32Surface extension))
            throw new InvalidOperationException("VK_KHR_win32_surface is unavailable.");
        using (extension) {
            var info = new Win32SurfaceCreateInfoKHR {
                SType = StructureType.Win32SurfaceCreateInfoKhr, Hinstance = GetModuleHandle(null), Hwnd = drawable
            };
            VulkanProbe.Check(extension.CreateWin32Surface(instance, &info, null, out var surface), "vkCreateWin32SurfaceKHR");
            return surface;
        }
    }

    private sealed class Provider(ITopLevelImpl window, nint hwnd, Action<FrameObservation> observe)
        : IGpuRenderTargetProvider
    {
        public GpuTechnology PreferredTechnology => GpuTechnology.Vulkan;
        public bool Supports(GpuTechnology technology) => technology == GpuTechnology.Vulkan;
        public IGpuRenderTarget CreateTarget(GpuTechnology technology) => Supports(technology)
            ? new WindowsGraphiteTarget(window, hwnd, observe)
            : throw new GpuTargetException(GpuTargetFailure.UnsupportedConfiguration, "The fixture requires Graphite Vulkan.");
    }

    private static ushort RegisterDrawable()
    {
        var type = new WndClass {
            Procedure = Marshal.GetFunctionPointerForDelegate(windowProc),
            Instance = GetModuleHandle(null), ClassName = "ModernFormsNext.GraphiteQualification"
        };
        ushort result = RegisterClass(ref type);
        if (result == 0) throw new InvalidOperationException("Could not register the Graphite drawable class.");
        return result;
    }

    private static nint DrawableWindowProc(nint window, uint message, nint wParam, nint lParam)
    {
        return message switch {
            0x0084 => -1, // HTTRANSPARENT
            0x0014 => 1,  // The full opaque image covers the drawable.
            _ => DefWindowProc(window, message, wParam, lParam)
        };
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint WindowProc(nint window, uint message, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WndClass
    {
        internal uint Style;
        internal nint Procedure;
        internal int ClassExtra, WindowExtra;
        internal nint Instance, Icon, Cursor, Background;
        internal string? Menu;
        internal string ClassName;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern ushort RegisterClass(ref WndClass type);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint CreateWindowEx(uint exStyle, ushort type,
        string? title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint DefWindowProc(nint window, uint message, nint wParam, nint lParam);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(nint window);
    [DllImport("user32.dll")] private static extern bool UpdateWindow(nint window);

    [StructLayout(LayoutKind.Sequential)] internal struct NativeRect { public int Left, Top, Right, Bottom; }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandle(string? name);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern bool GetClientRect(nint window, out NativeRect bounds);
}
