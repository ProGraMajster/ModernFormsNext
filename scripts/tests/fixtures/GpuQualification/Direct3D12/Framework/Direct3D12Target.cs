using System.Runtime.InteropServices;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;

namespace ModernFormsNext.GpuQualification;

internal sealed class Direct3D12Target(
    ITopLevelImpl window, nint parent, Direct3D12Qualification qualification) : IGpuRenderTarget
{
    private static readonly WindowProc WindowProcedure = DrawableProcedure;
    private static readonly Lazy<ushort> DrawableClass = new(RegisterDrawable);
    private nint drawable;
    private Direct3D12Session? session;
    private BackBuffer? activeBuffer;
    private int width, height, canvasSaveCount;
    private double scale;
    private long generation;

    internal static IGpuRenderTargetProvider? CreateProvider(ITopLevelImpl window, Direct3D12Qualification qualification) =>
        window is IWindowBaseImpl { Handle.HandleDescriptor: "HWND" } native
            ? new Provider(window, native.Handle.Handle, qualification) : null;

    public GpuTargetFrame? BeginFrame()
    {
        if (!TryReadExtent(out var bounds)) return null;
        bool initializing = session is null;
        try {
            if (initializing) {
                qualification.TargetAttempts++;
                qualification.Inject(FaultPoint.Initialize);
                drawable = CreateWindowEx(0x00000004, DrawableClass.Value, null, 0x5C000000,
                    0, 0, bounds.Right, bounds.Bottom, parent, 0, GetModuleHandle(null), 0);
                if (drawable == 0) throw new InvalidOperationException("The Direct3D drawable could not be created.");
                session = new Direct3D12Session(drawable, bounds.Right, bounds.Bottom, qualification);
            }

            var renderSession = session!;
            double newScale = window.RenderScaling;
            if (bounds.Right != width || bounds.Bottom != height || newScale != scale) {
                if (!initializing) {
                    if (!SetWindowPos(drawable, 0, 0, 0, bounds.Right, bounds.Bottom, 0x0016))
                        throw new GpuTargetException(GpuTargetFailure.SurfaceLost, "The Direct3D drawable could not be resized.");
                    renderSession.Resize(bounds.Right, bounds.Bottom);
                }
                (width, height, scale) = (bounds.Right, bounds.Bottom, newScale);
                generation = ++qualification.LastGeneration;
            }

            if (activeBuffer is not null) throw new InvalidOperationException("A Direct3D frame is already borrowed.");
            activeBuffer = renderSession.Acquire();
            var canvas = activeBuffer.Surface.Canvas;
            canvasSaveCount = canvas.Save();
            return new(canvas, new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque),
                generation, renderSession.DeviceName, qualification.Intel ? "Intel" : "NVIDIA", null);
        }
        catch (Exception error) when (error is not GpuTargetException &&
            error is InvalidOperationException or SharpGen.Runtime.SharpGenException or DllNotFoundException or EntryPointNotFoundException) {
            var failure = initializing ? GpuTargetFailure.InitializationFailed : GpuTargetFailure.PresentationFailed;
            throw session?.MapFailure(failure, error.Message, error) ?? new GpuTargetException(failure, error.Message, error);
        }
    }

    public bool EndFrame(bool present)
    {
        var buffer = activeBuffer ?? throw new InvalidOperationException("No Direct3D frame is borrowed.");
        activeBuffer = null;
        buffer.Surface.Canvas.RestoreToCount(canvasSaveCount);
        bool hasExtent = TryReadExtent(out var bounds);
        if (!hasExtent || bounds.Right != width || bounds.Bottom != height || scale != window.RenderScaling) {
            if (present && hasExtent) window.Invalidate(new(window.ClientSize));
            present = false;
        }
        try {
            var frame = session!.Finish(buffer, present);
            if (!present || frame.PresentHResult != 0) return false;
            qualification.Frames.Add(new(generation, frame.Index, width, height, scale, frame.State,
                frame.FlushSucceeded, frame.SemaphoresScheduled, frame.Submitted, frame.PresentHResult, frame.Fence));
            qualification.VisibleFrames.Add(new(generation, width, height, scale));
            return true;
        }
        catch (GpuTargetException error) when (!present) {
            qualification.RetirementDiagnostics.Add($"Aborted frame: {error.Message}");
            return false;
        }
        catch (SharpGen.Runtime.SharpGenException error) {
            throw session!.MapFailure(GpuTargetFailure.PresentationFailed, error.Message, error);
        }
    }

    public void Dispose()
    {
        if (drawable != 0) ShowWindow(drawable, 0); // Restore the parent's GDI paint area before Software activation.
        session?.Dispose();
        session = null;
        activeBuffer = null;
        if (drawable == 0) return;
        DestroyWindow(drawable);
        drawable = 0;
    }

    private bool TryReadExtent(out NativeRect bounds)
    {
        bounds = default;
        return IsWindowVisible(parent) && !IsIconic(parent) && GetClientRect(parent, out bounds) &&
            bounds.Right > 0 && bounds.Bottom > 0;
    }

    private sealed class Provider(ITopLevelImpl window, nint parent, Direct3D12Qualification qualification)
        : IGpuRenderTargetProvider
    {
        public GpuTechnology PreferredTechnology => GpuTechnology.Direct3D12;
        public bool Supports(GpuTechnology technology) => technology == GpuTechnology.Direct3D12;
        public IGpuRenderTarget CreateTarget(GpuTechnology technology) => Supports(technology)
            ? new Direct3D12Target(window, parent, qualification)
            : throw new GpuTargetException(GpuTargetFailure.UnsupportedConfiguration, "The fixture requires Ganesh Direct3D12.");
    }

    private static ushort RegisterDrawable()
    {
        var type = new WndClass {
            Procedure = Marshal.GetFunctionPointerForDelegate(WindowProcedure),
            Instance = GetModuleHandle(null),
            ClassName = "ModernFormsNext.Direct3D12Qualification"
        };
        ushort registered = RegisterClass(ref type);
        return registered != 0 ? registered : throw new InvalidOperationException("Could not register the Direct3D drawable.");
    }

    private static nint DrawableProcedure(nint window, uint message, nint wParam, nint lParam) => message switch {
        0x0084 => -1, // HTTRANSPARENT routes input to the framework's parent HWND.
        0x0014 => 1,  // The full opaque image covers the drawable.
        _ => DefWindowProc(window, message, wParam, lParam)
    };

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

    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandle(string? name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern ushort RegisterClass(ref WndClass type);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint CreateWindowEx(uint exStyle, ushort type,
        string? title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint DefWindowProc(nint window, uint message, nint wParam, nint lParam);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint window, int command);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(nint window);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern bool GetClientRect(nint window, out NativeRect bounds);
}
