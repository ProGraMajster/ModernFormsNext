using System.Runtime.InteropServices;
using ModernFormsNext.WindowKit.Platform;
using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.KHR;
using SkiaSharp;

namespace ModernFormsNext.GpuQualification;

// The opaque WSI child keeps Vulkan presentation separate from the framework HWND's
// active GDI paint DC. WindowBase still owns input, resize, DPI and control painting.
internal sealed unsafe class WindowsVulkanTarget(ITopLevelImpl window, nint hwnd, WindowsVulkanTarget.Callbacks callbacks)
    : IGpuRenderTarget
{
    internal readonly record struct FrameObservation(long Generation, uint ImageIndex, int Width, int Height,
        double Scale, int ValidationErrors, VulkanProbe.TrackedImageState? StartState,
        VulkanProbe.TrackedImageState? EndState, bool Suboptimal, bool ExplicitState);

    internal readonly record struct Retirement(int Created, int Destroyed, int Aborted, int ValidationErrors);
    internal sealed record Callbacks(Action<FrameObservation> Observe,
        Func<VulkanProbe.PresentationDevice, VulkanProbe.IPresentationBackend>? CreateBackend = null,
        Action<VulkanProbe.PresentationStep>? BeforeOperation = null,
        Action? BeforeInitialize = null, Action<Retirement>? Retire = null,
        Func<bool>? ReportSuboptimal = null);

    private static readonly WindowProc windowProc = DrawableWindowProc;
    private static readonly Lazy<ushort> drawableClass = new(RegisterDrawable);
    private nint drawable;
    private VulkanProbe.PresentationSession? session;
    private VulkanProbe.PresentationSession.Frame? frame;
    private bool hasSwapchain, attemptedOutOfDateRecovery, explicitState;
    private int aborted;
    private long generation;
    private int width, height;
    private int saveCount;
    private double scale;

    internal static IGpuRenderTargetProvider? CreateProvider(ITopLevelImpl window, Action<FrameObservation> observe) =>
        CreateProvider(window, new Callbacks(observe));

    internal static IGpuRenderTargetProvider? CreateProvider(ITopLevelImpl window, Callbacks callbacks) =>
        window is IWindowBaseImpl { Handle.HandleDescriptor: "HWND" } native
            ? new Provider(window, native.Handle.Handle, callbacks) : null;

    public GpuTargetFrame? BeginFrame()
    {
        if (!TryGetDrawable(out var bounds)) return null;
        bool initializing = session is null;
        try {
            if (initializing) callbacks.BeforeInitialize?.Invoke();
            bool changedSize = bounds.Right != width || bounds.Bottom != height;
            if (drawable == 0) {
                drawable = CreateWindowEx(0x00000004, drawableClass.Value, null, 0x5C000000,
                    0, 0, bounds.Right, bounds.Bottom, hwnd, 0, GetModuleHandle(null), 0);
                if (drawable == 0) throw new InvalidOperationException("The Vulkan drawable could not be created.");
                UpdateWindow(drawable);
            } else if (changedSize && !SetWindowPos(drawable, 0, 0, 0, bounds.Right, bounds.Bottom, 0x0016)) {
                throw new InvalidOperationException("The Vulkan drawable could not be resized.");
            }
            session ??= new("VK_KHR_win32_surface", CreateSurface, callbacks.CreateBackend, callbacks.BeforeOperation,
                callbacks.ReportSuboptimal);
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
        catch (VulkanProbe.PresentationException error) when (session is not null &&
            error.Result == Silk.NET.Vulkan.Result.ErrorOutOfDateKhr && !attemptedOutOfDateRecovery) {
            // Acquire rejection did not signal the new synchronization objects. The
            // previous frame is already retired, so the next paint can replace its swapchain.
            attemptedOutOfDateRecovery = true;
            hasSwapchain = false;
            window.Invalidate(new(window.ClientSize));
            return null;
        }
        catch (Exception error) when (error is InvalidOperationException or DllNotFoundException or EntryPointNotFoundException) {
            throw MapFailure(error, initializing);
        }
    }

    public bool EndFrame(bool present)
    {
        try {
            using var lease = frame ?? throw new InvalidOperationException("No frame was acquired.");
            frame = null;
            lease.Target.Canvas.RestoreToCount(saveCount);
            bool visible = TryGetDrawable(out var bounds);
            if (!present || !visible || bounds.Right != width || bounds.Bottom != height || window.RenderScaling != scale) {
                // A reentrant resize or close invalidates the borrowed drawable. Retire
                // the recorded graphics before discarding the generation; no stale image is presented.
                lease.SubmitAndRetireWithoutPresent();
                aborted++;
                hasSwapchain = false;
                if (present && visible) window.Invalidate(new(window.ClientSize));
                return false;
            }

            uint index = lease.SubmitAndPresent(explicitState);
            if (lease.Suboptimal) hasSwapchain = false;
            attemptedOutOfDateRecovery = false;
            callbacks.Observe(new(generation, index, width, height, scale, session!.ValidationErrors,
                lease.StartState, lease.EndState, lease.Suboptimal, explicitState));
            explicitState = !explicitState;
            return true;
        }
        catch (InvalidOperationException error) {
            throw MapFailure(error, initializing: false);
        }
    }

    private static GpuTargetException MapFailure(Exception error, bool initializing)
    {
        if (error is GpuTargetException injected) return injected;
        if (error is VulkanProbe.PresentationException native) {
            return native.Result switch {
                Silk.NET.Vulkan.Result.ErrorDeviceLost => new(GpuTargetFailure.ContextLost, error.Message, error),
                Silk.NET.Vulkan.Result.ErrorSurfaceLostKhr or Silk.NET.Vulkan.Result.ErrorOutOfDateKhr =>
                    new(GpuTargetFailure.SurfaceLost, error.Message, error, retryTarget: true),
                _ => new(initializing ? GpuTargetFailure.InitializationFailed : GpuTargetFailure.PresentationFailed,
                    error.Message, error)
            };
        }

        return new(initializing ? GpuTargetFailure.InitializationFailed : GpuTargetFailure.PresentationFailed,
            error.Message, error);
    }

    public void Dispose()
    {
        // Hide the child before GpuRenderingBackend invalidates the parent for Software.
        if (drawable != 0) ShowWindow(drawable, 0);
        try {
            frame?.Dispose();
            frame = null;
            if (session is { } owned) {
                session = null;
                owned.Dispose();
                callbacks.Retire?.Invoke(new(owned.SwapchainsCreated, owned.SwapchainsDestroyed, aborted, owned.ValidationErrors));
                owned.CheckValidation();
            }
        }
        finally {
            if (drawable != 0) {
                DestroyWindow(drawable);
                drawable = 0;
            }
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

    private sealed class Provider(ITopLevelImpl window, nint hwnd, Callbacks callbacks)
        : IGpuRenderTargetProvider
    {
        public GpuTechnology PreferredTechnology => GpuTechnology.Vulkan;
        public bool Supports(GpuTechnology technology) => technology == GpuTechnology.Vulkan;
        public IGpuRenderTarget CreateTarget(GpuTechnology technology) => Supports(technology)
            ? new WindowsVulkanTarget(window, hwnd, callbacks)
            : throw new GpuTargetException(GpuTargetFailure.UnsupportedConfiguration, "The fixture requires Vulkan.");
    }

    private static ushort RegisterDrawable()
    {
        var type = new WndClass {
            Procedure = Marshal.GetFunctionPointerForDelegate(windowProc),
            Instance = GetModuleHandle(null), ClassName = "ModernFormsNext.VulkanQualification"
        };
        ushort result = RegisterClass(ref type);
        if (result == 0) throw new InvalidOperationException("Could not register the Vulkan drawable class.");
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
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint window, int command);

    [StructLayout(LayoutKind.Sequential)] internal struct NativeRect { public int Left, Top, Right, Bottom; }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandle(string? name);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern bool GetClientRect(nint window, out NativeRect bounds);
}
