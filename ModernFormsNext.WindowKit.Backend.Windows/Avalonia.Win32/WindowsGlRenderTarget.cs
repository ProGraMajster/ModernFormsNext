using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using ModernFormsNext.WindowKit.Diagnostics;
using ModernFormsNext.WindowKit.Platform;
using ModernFormsNext.WindowKit.Rendering;
using ModernFormsNext.WindowKit.Threading;
using SkiaSharp;
using static ModernFormsNext.WindowKit.Backend.Windows.Win32.Interop.UnmanagedMethods;

namespace ModernFormsNext.WindowKit.Backend.Windows.Win32;

// One child HWND, Ganesh backing and lease implementation serves WGL and ANGLE.
// The parent HWND retains its software paint path and native-view airspace.
internal sealed class WindowsGlRenderTarget(nint parent, GpuTechnology technology,
    Func<bool> isSupported, Func<double> getScale, Func<RenderResourceBudget.Owner> getResourceOwner) : IGpuRenderTarget
{
    private static readonly Lazy<ushort> wglClass = new(() => RegisterWindowClass("ModernFormsNext.WglSurface"));
    private static readonly Lazy<ushort> angleClass = new(() => RegisterWindowClass("ModernFormsNext.AngleSurface"));
    private static readonly WndProc windowProcedure = WindowProcedure;
    private nint child;
    private IWindowsGlContext? driver;
    private GRGlInterface? gl;
    private GRContext? context;
    private GRBackendRenderTarget? backing;
    private SKSurface? surface, drawingSurface;
    private WindowsGlRetainedResources? retainedResources;
    private WindowsGlRetainedResources.ColorBacking? retainedBacking;
    private SKPaint? retainedCopyPaint;
    private IDisposable? retirementPoll;
    private int remainingIdlePolls;
    private bool probedRetainedResources;
    private SKSurface? RetainedSurface => retainedBacking?.Surface;
    private bool retainedContentValid;
    private string? vendor, device, version;
    private PixelSize size, drawableSize;
    private double scale;
    private long generation;
    private int saveCount, stencilBits, samples;
    private bool disposed, leased, nativeBindingActive, shown, lost;
    private TimeSpan? initialization;

    internal Presentation? LastPresentation { get; private set; }
    internal readonly record struct Presentation(PixelSize Size, TimeSpan? InitializationCpuTime,
        TimeSpan FlushCpuTime, TimeSpan SubmitCpuTime, TimeSpan SwapCpuTime, bool CopiedRetainedBacking);
    internal void ClearPresentation() => LastPresentation = null;
    internal bool HasRetainedBacking => RetainedSurface is not null;

    public GpuTargetFrame? BeginFrame() => BeginFrame(false);

    public GpuTargetFrame? BeginFrame(bool retainComposition)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (leased) throw new InvalidOperationException("The Windows graphics drawable already has an active frame.");
        if (nativeBindingActive) return null;
        if (!IsWindowVisible(parent) || WglNative.IsIconic(parent)) {
            retainedContentValid = false;
            return null;
        }
        if (!isSupported())
            throw new GpuTargetException(GpuTargetFailure.UnsupportedConfiguration,
                "Hardware rendering requires an opaque window with a supported native client area.");
        if (!GetClientRect(parent, out var rect) || rect.right <= 0 || rect.bottom <= 0) {
            retainedContentValid = false;
            return null;
        }
        PixelSize requested = new(rect.right, rect.bottom);
        double requestedScale = getScale();
        bool measureInitialization = driver is null && PlatformPerformanceDiagnostics.IsEnabled;
        long start = measureInitialization ? Stopwatch.GetTimestamp() : 0;

        try {
            if (child == 0) CreateDrawable(requested);
            if (!IsWindow(child)) throw DrawableLost("The Windows graphics drawable was destroyed.");
            if (requested != drawableSize && !TryResizeDrawable(requested))
                throw DrawableLost("Could not resize the Windows graphics drawable.");

            var native = driver!;
            bool entered = false;
            nativeBindingActive = true;
            try {
                native.Enter();
                entered = true;
                if (disposed) return null;
                InitializeGanesh(native);
                CheckContext(native);
                if (retainComposition && !probedRetainedResources) {
                    retainedResources = WindowsGlRetainedResources.TryCreate(native.Resolve, context!,
                        getResourceOwner(), native.BudgetDeviceId);
                    probedRetainedResources = true;
                }
                if (retainedResources is { } resources) {
                    using var sample = CompositionQualification.Measure(CompositionQualification.Phase.RetentionMaintenance);
                    resources.BeginFrame(retainComposition);
                }
                if (retainedResources?.IsQuarantined == true)
                    ReleaseRetainedBacking(canSubmit: false);
                else if (retainedResources?.IsUnderPressure == true)
                    ReleaseRetainedBacking();
                if (requested != size && native is AngleWindowContext angle && angle.WindowSurfaceSize != requested) {
                    ReleaseDrawableBacking();
                    angle.RefreshWindowSurface(requested);
                    // The same EGL context now has a different default framebuffer.
                    context!.ResetContext(GRBackendState.All);
                }
                if (surface is null || requested != size || requestedScale != scale)
                    ReplaceBacking(requested, requestedScale);
                if (disposed) return null;
                if (measureInitialization) initialization = Stopwatch.GetElapsedTime(start);
                var info = new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Opaque);
                if (!retainComposition) ReleaseRetainedBacking();
                drawingSurface = retainComposition ? GetRetainedBacking(info) ?? surface! : surface!;
                bool usesRetainedColor = drawingSurface == RetainedSurface;
                if (retainComposition)
                    CompositionQualification.Count(usesRetainedColor ? CompositionQualification.Phase.RetainedBackingUsed :
                        CompositionQualification.Phase.RetainedBackingUnavailable);
                bool preservesPrevious = usesRetainedColor && retainedContentValid;
                // Ganesh wraps an external texture with premultiplied alpha even on
                // an opaque HWND. Report the borrowed canvas rather than its destination.
                var drawInfo = usesRetainedColor ? info.WithAlphaType(SKAlphaType.Premul) : info;
                retainedContentValid = false;
                var canvas = drawingSurface.Canvas;
                saveCount = canvas.Save();
                leased = true;
                return new(canvas, drawInfo, generation, device, vendor, version, preservesPrevious,
                    retainComposition ? retainedResources : null);
            }
            finally {
                if (!leased) FinishBinding(native, entered);
            }
        }
        catch (GpuTargetException error) {
            lost |= error.Failure == GpuTargetFailure.ContextLost;
            throw;
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException or Win32Exception) {
            throw new GpuTargetException(GpuTargetFailure.InitializationFailed, error.Message, error);
        }
    }

    public bool EndFrame(bool present)
    {
        if (!leased) throw new InvalidOperationException("The Windows graphics drawable has no active frame.");
        leased = false;
        var native = driver!;
        try {
            var image = drawingSurface!;
            image.Canvas.RestoreToCount(saveCount);
            drawingSurface = null;
            if (!present || disposed || !IsWindowVisible(parent) || WglNative.IsIconic(parent)) return false;
            if (!IsWindow(child)) throw DrawableLost("The Windows graphics drawable disappeared before the buffer swap.");
            if (!GetClientRect(parent, out var bounds)) return false;
            if (bounds.right != size.Width || bounds.bottom != size.Height || scale != getScale() || !isSupported()) {
                // A reentrant native resize or DPI change can invalidate the frame
                // while user drawing is still on the stack. Request its successor.
                InvalidateRect(parent, ref bounds, false);
                return false;
            }
            CheckContext(native);
            bool measure = PlatformPerformanceDiagnostics.IsEnabled;
            long flush = measure ? Stopwatch.GetTimestamp() : 0;
            bool copiedRetained = image == RetainedSurface;
            if (copiedRetained) {
                // Every native post still owns a complete window image. The source stays
                // on the owning Ganesh queue; no CPU readback or swap-preservation assumption.
                image.Draw(surface!.Canvas, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest), retainedCopyPaint);
            }
            context!.Flush(surface);
            long submit = measure ? Stopwatch.GetTimestamp() : 0;
            context.Submit(false);
            long swap = measure ? Stopwatch.GetTimestamp() : 0;
            native.Swap();
            retainedContentValid = copiedRetained;
            if (measure) LastPresentation = new(size, initialization, Stopwatch.GetElapsedTime(flush, submit),
                Stopwatch.GetElapsedTime(submit, swap), Stopwatch.GetElapsedTime(swap), copiedRetained);
            initialization = null;
            if (!shown) {
                shown = true;
                ShowWindow(child, ShowWindowCommand.ShowNoActivate);
            }
            return true;
        }
        catch (GpuTargetException error) {
            lost |= error.Failure == GpuTargetFailure.ContextLost;
            throw;
        }
        finally {
            FinishBinding(native, entered: true);
            if (!disposed) ScheduleIdleRetirement();
        }
    }

    private void FinishBinding(IWindowsGlContext native, bool entered)
    {
        try {
            if (entered) native.Leave();
        }
        finally {
            nativeBindingActive = false;
            if (disposed) Release();
        }
    }

    private void ScheduleIdleRetirement()
    {
        if (retirementPoll is not null || retainedResources?.HasPendingRetirement != true)
            return;

        remainingIdlePolls = 30;
        retirementPoll = DispatcherTimer.Run(PollIdleRetirement, TimeSpan.FromMilliseconds(16), DispatcherPriority.Background);
    }

    private bool PollIdleRetirement()
    {
        // A nested dispatcher frame can run in paint or in the surrounding native
        // acquire/present transitions. A cleanup bind would overwrite the saved binding.
        if (nativeBindingActive)
            return true;

        var resources = retainedResources;
        if (!disposed && resources?.HasPendingRetirement == true) {
            var native = driver!;
            bool entered = false;
            nativeBindingActive = true;
            try {
                entered = !lost && native.TryEnterForCleanup();
                if (entered && !disposed) {
                    CheckContext(native);
                    resources.Collect();
                    context!.ResetContext(GRBackendState.All);
                }
            }
            catch (GpuTargetException error) {
                lost |= error.Failure == GpuTargetFailure.ContextLost;
                resources.Quarantine();
            }
            finally {
                FinishBinding(native, entered);
            }

            if (!disposed && resources.HasPendingRetirement) {
                if (--remainingIdlePolls > 0 && !lost)
                    return true;

                // Bound background work. Keep the charge until proven native teardown.
                resources.Quarantine();
            }
        }

        retirementPoll = null;
        return false;
    }

    internal void PrepareDrawableForPaint()
    {
        if (leased || child == 0 || !shown || !IsWindow(child) || WglNative.IsIconic(parent)) return;
        if (!GetClientRect(parent, out var rect) || rect.right <= 0 || rect.bottom <= 0) return;
        PixelSize requested = new(rect.right, rect.bottom);
        if (requested == drawableSize || !TryResizeDrawable(requested)) return;

        // Forward the resize exposure and any already pending child damage through the
        // regular child WM_PAINT before BeginPaint captures the parent's update region.
        // Damage queued by user painting below that boundary remains independent.
        UpdateWindow(child);
    }

    private bool TryResizeDrawable(PixelSize requested)
    {
        if (!SetWindowPos(child, WindowPosZOrder.HWND_BOTTOM, 0, 0, requested.Width, requested.Height,
                SetWindowPosFlags.SWP_NOACTIVATE)) return false;
        drawableSize = requested;
        return true;
    }

    internal void Suspend()
    {
        retainedContentValid = false;
        if (shown && child != 0) ShowWindow(child, ShowWindowCommand.Hide);
        shown = false;
    }

    private void CreateDrawable(PixelSize requested)
    {
        bool angle = technology == GpuTechnology.AngleD3D11;
        const WindowStyles styles = WindowStyles.WS_CHILD | WindowStyles.WS_DISABLED | WindowStyles.WS_CLIPSIBLINGS;
        child = CreateWindowEx(0, angle ? angleClass.Value : wglClass.Value, null, (uint)styles, 0, 0,
            requested.Width, requested.Height, parent, 0, GetModuleHandle(null), 0);
        if (child == 0) throw new Win32Exception();
        drawableSize = requested;
        driver = angle ? new AngleWindowContext(child) : new WglWindowContext(child);
    }

    [ThreadStatic] internal static Func<Func<string, nint>, Func<string, nint>>? GaneshQualificationResolver;

    private void InitializeGanesh(IWindowsGlContext native)
    {
        if (context is not null) return;
        (device, vendor, version) = native.ReadIdentity();
        var read = Marshal.GetDelegateForFunctionPointer<ReadInteger>(native.Resolve("glGetIntegerv"));
        read(0x0D57, out stencilBits); // GL_STENCIL_BITS
        read(0x80A9, out samples); // GL_SAMPLES
        Func<string, nint> resolve = native.Resolve;
        if (GaneshQualificationResolver is { } observe)
            resolve = observe(resolve);
        gl = native.UsesGles ? GRGlInterface.CreateGles(resolve.Invoke) : GRGlInterface.CreateOpenGl(resolve.Invoke);
        context = gl is null ? null : GRContext.CreateGl(gl);
        if (context is null)
            throw new GpuTargetException(GpuTargetFailure.InitializationFailed,
                "Skia Ganesh could not initialize the selected graphics context.");
    }

    private void ReplaceBacking(PixelSize requested, double requestedScale)
    {
        ReleaseDrawableBacking();
        backing = new(requested.Width, requested.Height, samples, stencilBits, new GRGlFramebufferInfo(0, 0x8058)); // GL_RGBA8
        surface = SKSurface.Create(context, backing, GRSurfaceOrigin.BottomLeft, SKColorType.Rgba8888);
        if (surface is null)
            throw new GpuTargetException(GpuTargetFailure.InitializationFailed, "Skia Ganesh could not wrap the Windows back buffer.");
        size = requested;
        scale = requestedScale;
        generation++;
    }

    private void ReleaseDrawableBacking(bool canSubmit = true)
    {
        ReleaseRetainedBacking(canSubmit);
        surface?.Dispose();
        surface = null;
        backing?.Dispose();
        backing = null;
    }

    private SKSurface? GetRetainedBacking(SKImageInfo info)
    {
        using var sample = CompositionQualification.Measure(CompositionQualification.Phase.RetainedBackingLookup);
        if (retainedBacking is not null) return RetainedSurface;
        if (samples != 0) return null;
        retainedBacking = retainedResources?.TryCreateColorBacking(info);
        if (retainedBacking is null) return null;

        retainedCopyPaint ??= new SKPaint { BlendMode = SKBlendMode.Src };
        return RetainedSurface;
    }

    private void ReleaseRetainedBacking(bool canSubmit = true)
    {
        retainedContentValid = false;
        if (retainedBacking is not { } backing) return;

        retainedResources!.Retire(backing, canSubmit);
        retainedBacking = null;
    }

    private void CheckContext(IWindowsGlContext native)
    {
        if (context?.IsAbandoned == true)
            throw new GpuTargetException(GpuTargetFailure.ContextLost, "Skia Ganesh abandoned the Windows graphics context.");
        native.CheckStatus();
    }

    private GpuTargetException DrawableLost(string message) => technology == GpuTechnology.AngleD3D11
        ? new(GpuTargetFailure.SurfaceLost, message, retryTarget: true)
        : new(GpuTargetFailure.ContextLost, message);

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        retirementPoll?.Dispose();
        retirementPoll = null;
        Suspend();
        if (!nativeBindingActive) Release();
    }

    private void Release()
    {
        if (child == 0) return;
        var native = driver;
        bool canConfirmResources = retainedResources?.TryBeginOwnerTeardown() == true;
        bool entered = false;
        try {
            if (context is not null) {
                entered = !lost && native!.TryEnterForCleanup();
                if (!entered) context.AbandonContext(releaseResources: false);
            }
            retainedResources?.ReleaseCachedImageWrappers();
            ReleaseDrawableBacking(canSubmit: false);
            retainedCopyPaint?.Dispose();
            context?.Dispose();
            gl?.Dispose();
        }
        finally {
            try {
                if (entered) native!.Leave();
                native?.Dispose();
                if (canConfirmResources && native?.ContextDestroyed == true)
                    retainedResources!.ConfirmOwnerDestroyed();
                else if (retainedResources is not null)
                    Trace.TraceWarning("Windows GL composition resources remain charged because native teardown was not confirmed.");
            }
            finally {
                if (IsWindow(child)) DestroyWindow(child);
                surface = null;
                retainedResources = null;
                retainedCopyPaint = null;
                backing = null;
                context = null;
                gl = null;
                driver = null;
                child = 0;
            }
        }
    }

    private static ushort RegisterWindowClass(string name)
    {
        var wc = new WNDCLASSEX {
            cbSize = Marshal.SizeOf<WNDCLASSEX>(), style = 0x0020, // CS_OWNDC
            lpfnWndProc = windowProcedure, hInstance = GetModuleHandle(null),
            lpszClassName = name, lpszMenuName = null!
        };
        ushort atom = RegisterClassEx(ref wc);
        return atom != 0 ? atom : throw new Win32Exception();
    }

    private static nint WindowProcedure(nint window, uint message, nint wParam, nint lParam)
    {
        switch ((WindowsMessage)message) {
            case WindowsMessage.WM_NCHITTEST: return new nint(-1); // HTTRANSPARENT
            case WindowsMessage.WM_ERASEBKGND: return new nint(1);
            case WindowsMessage.WM_PAINT:
                if (BeginPaint(window, out var paint) != 0) {
                    EndPaint(window, ref paint);
                    // The child can be exposed independently. The normal parent
                    // paint callback redraws the existing control tree.
                    nint parent = GetParent(window);
                    if (parent != 0 && GetClientRect(parent, out var bounds))
                        InvalidateRect(parent, ref bounds, false);
                }
                return 0;
            default: return DefWindowProc(window, message, wParam, lParam);
        }
    }

    [DllImport("user32.dll")] private static extern bool UpdateWindow(nint window);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void ReadInteger(uint name, out int value);
}
