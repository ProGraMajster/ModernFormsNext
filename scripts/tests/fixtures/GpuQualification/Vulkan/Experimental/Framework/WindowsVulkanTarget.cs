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
        double Scale, int ValidationErrors, uint ContextApiVersion, VulkanProbe.TrackedImageState? StartState,
        VulkanProbe.TrackedImageState? EndState, bool Suboptimal, bool ExplicitState, string? MaintenanceExtension);

    internal readonly record struct Retirement(int Created, int Destroyed, int Aborted, int ValidationErrors);
    internal sealed record Callbacks(Action<FrameObservation> Observe,
        Func<VulkanProbe.PresentationDevice, VulkanProbe.IPresentationBackend>? CreateBackend = null,
        Action<VulkanProbe.PresentationStep>? BeforeOperation = null,
        Action? BeforeInitialize = null, Action<Retirement>? Retire = null,
        Func<bool>? ReportSuboptimal = null, int FrameLimit = 0,
        Action<WindowsVulkanRetirement.Observation>? ObserveQueue = null,
        Func<bool>? ObserveRetirement = null, bool UseCoreDriverProperties = false);

    private static readonly WindowProc windowProc = DrawableWindowProc;
    private static readonly Lazy<ushort> drawableClass = new(RegisterDrawable);
    // Reserve capacity before creating a queued session. A later timeout
    // keeps the original reservation, so two failures cannot overwrite an owner.
    private static readonly WindowsVulkanSessionBudget sessionBudget = new(3);
    private bool quarantined;

    internal static int ReservedSessions => sessionBudget.Count;
    private nint drawable;
    private WindowsVulkanRetirement? retirement;
    private Timer? retirementTimer;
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
        if (!TryGetDrawable(out var bounds)) {
            retirement?.ResetAcquisitionTimeout();
            return null;
        }
        if (frame is not null) throw new InvalidOperationException("The window already owns a Canvas lease.");
        bool initializing = session is null;
        try {
            if (initializing) callbacks.BeforeInitialize?.Invoke();
            if (callbacks.FrameLimit != 0 && retirement is null) {
                if (!sessionBudget.TryReserve(this))
                    throw new InvalidOperationException("The queued Vulkan session budget is exhausted.");
                retirement = CreateRetirementQueue();
            }
            bool changedSize = bounds.Right != width || bounds.Bottom != height;
            double requestedScale = window.RenderScaling;
            bool replacingGeneration = !hasSwapchain || changedSize || requestedScale != scale;
            // Keep at most one live generation, including during repeated resize
            // and DPI notifications. Native resize follows the old retirement proof.
            if (retirement is not null && !retirement.CanAcquire(replacingGeneration)) return null;
            if (drawable == 0) {
                drawable = CreateWindowEx(0x00000004, drawableClass.Value, null, 0x5C000000,
                    0, 0, bounds.Right, bounds.Bottom, hwnd, 0, GetModuleHandle(null), 0);
                if (drawable == 0) throw new InvalidOperationException("The Vulkan drawable could not be created.");
                UpdateWindow(drawable);
            } else if (changedSize && !SetWindowPos(drawable, 0, 0, 0, bounds.Right, bounds.Bottom, 0x0016)) {
                throw new InvalidOperationException("The Vulkan drawable could not be resized.");
            }
            session ??= new("VK_KHR_win32_surface", CreateSurface, callbacks.CreateBackend, callbacks.BeforeOperation,
                callbacks.ReportSuboptimal, retainUnprovenRetirement: retirement is not null,
                useCoreDriverProperties: callbacks.UseCoreDriverProperties);
            if (replacingGeneration) {
                session.ReplaceSwapchain();
                width = checked((int)session.Extent.Width);
                height = checked((int)session.Extent.Height);
                if (width != bounds.Right || height != bounds.Bottom)
                    throw new InvalidOperationException("The swapchain does not match the framework HWND client extent.");
                scale = requestedScale;
                generation++;
                hasSwapchain = true;
            }

            frame = retirement is null ? session.AcquireFrame() : session.TryAcquireFrame();
            if (frame is null) {
                retirement!.ImageUnavailable();
                return null;
            }
            retirement?.ResetAcquisitionTimeout();
            var canvas = frame.Target.Canvas;
            saveCount = canvas.Save();
            var colorType = session.ImageFormat == Format.B8G8R8A8Unorm ? SKColorType.Bgra8888 : SKColorType.Rgba8888;
            return new(canvas, new SKImageInfo(width, height, colorType, SKAlphaType.Opaque),
                generation, session.DeviceName, null, null);
        }
        catch (VulkanProbe.PresentationException error) when (session is not null &&
            error.Result == Silk.NET.Vulkan.Result.ErrorOutOfDateKhr && !attemptedOutOfDateRecovery) {
            // Rejected acquisition leaves no new lease. The next valid paint
            // can replace the generation after previously accepted frames retire.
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
        var lease = frame ?? throw new InvalidOperationException("No frame was acquired.");
        frame = null;
        bool queued = false;
        try {
            lease.Target.Canvas.RestoreToCount(saveCount);
            bool visible = TryGetDrawable(out var bounds);
            if (!present || !visible || bounds.Right != width || bounds.Bottom != height || window.RenderScaling != scale) {
                // A reentrant resize or close invalidates the borrowed drawable. Retire
                // the recorded graphics before discarding the generation; no stale image is presented.
                if (retirement is null) lease.SubmitAndRetireWithoutPresent();
                else {
                    lease.QueueWithoutPresent();
                    retirement.Add(lease);
                    queued = true;
                }
                aborted++;
                hasSwapchain = false;
                if (present && visible) window.Invalidate(new(window.ClientSize));
                return false;
            }

            uint index;
            if (retirement is null) index = lease.SubmitAndPresent(explicitState);
            else {
                index = lease.QueuePresent(explicitState);
                retirement.Add(lease);
                queued = true;
            }
            if (lease.Suboptimal) hasSwapchain = false;
            attemptedOutOfDateRecovery = false;
            callbacks.Observe(new(generation, index, width, height, scale, session!.ValidationErrors, session.ContextApiVersion,
                lease.StartState, lease.EndState, lease.Suboptimal, explicitState, session.MaintenanceExtension));
            explicitState = !explicitState;
            return true;
        }
        catch (InvalidOperationException error) {
            throw MapFailure(error, initializing: false);
        }
        finally {
            if (!queued) {
                try { lease.Dispose(); }
                catch (VulkanProbe.RetirementUnprovenException) when (retirement is not null) {
                    // Preserve the original submission failure. Session ownership
                    // moves to quarantine when GpuRenderingBackend retires the target.
                }
            }
        }
    }

    private void RequestPaint()
    {
        if (TryGetDrawable(out _)) window.Invalidate(new(window.ClientSize));
    }

    private WindowsVulkanRetirement CreateRetirementQueue()
    {
        var timer = new Timer { Interval = 4 };
        var queue = new WindowsVulkanRetirement(callbacks.FrameLimit, RequestPaint, enabled => timer.Enabled = enabled,
            observeRetirement: callbacks.ObserveRetirement);
        timer.Tick += (_, _) => queue.Tick();
        retirementTimer = timer;
        return queue;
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
        if (quarantined) return;
        try {
            try { frame?.Dispose(); }
            catch (VulkanProbe.RetirementUnprovenException) when (retirement is not null) {
                // The session keeps the failed acquisition alive with the pending slots.
            }
            frame = null;
            if (retirement is { } queue) {
                retirementTimer?.Dispose();
                retirementTimer = null;
                retirement = null;
                var outcome = queue.Close(session?.SynchronizationReuses ?? 0, session?.HasUnresolvedRetirement == true);
                if (outcome.Unresolved) {
                    quarantined = true;
                    retirement = queue;
                }
                callbacks.ObserveQueue?.Invoke(outcome);
                if (outcome.Unresolved) return;
            }
            if (session is { } owned) {
                try { owned.Dispose(); }
                catch when (callbacks.FrameLimit != 0) {
                    quarantined = true;
                    throw;
                }
                session = null;
                sessionBudget.Release(this);
                callbacks.Retire?.Invoke(new(owned.SwapchainsCreated, owned.SwapchainsDestroyed, aborted, owned.ValidationErrors));
                owned.CheckValidation();
            } else {
                sessionBudget.Release(this);
            }
        }
        finally {
            if (drawable != 0 && !quarantined) {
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
