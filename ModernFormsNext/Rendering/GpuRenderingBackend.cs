using ModernFormsNext.Diagnostics;
using ModernFormsNext.WindowKit;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;

namespace ModernFormsNext.Rendering;

/// <summary>Resolves an explicit GPU request per window and retains the existing raster adapter as fallback.</summary>
internal sealed class GpuRenderingBackend(RenderingSelection requested, ExperimentalGpuSelection? experimental = null,
    bool enableRetainedComposition = false)
    : IRenderingBackend
{
    private readonly object sync = new();
    private bool UseRetainedComposition => enableRetainedComposition && experimental is null;
    private readonly Dictionary<ActiveRenderingSelection, int> activeWindows = new();

    public ActiveRenderingSelection Active
    {
        get {
            lock (sync) {
                if (activeWindows.Count == 1) return activeWindows.Keys.First();
                return activeWindows.Count > 1 && activeWindows.Keys.All(value => value.Mode == RenderingMode.Hardware)
                    ? new(RenderingMode.Hardware) : default;
            }
        }
    }

    public IWindowRenderSurface CreateSurface(ITopLevelImpl window) => new WindowSurface(this, window, requested, experimental);

    private void ChangeActive(ActiveRenderingSelection previous, ActiveRenderingSelection current)
    {
        if (previous == current) return;
        lock (sync) {
            if (previous.Mode.HasValue) {
                int count = activeWindows[previous];
                if (count == 1) activeWindows.Remove(previous);
                else activeWindows[previous] = count - 1;
            }
            if (current.Mode.HasValue) activeWindows[current] = activeWindows.GetValueOrDefault(current) + 1;
        }
    }

    internal static GpuTechnology? SelectTechnology(HardwareRenderingBackend backend, IGpuRenderTargetProvider? provider) =>
        backend switch {
            HardwareRenderingBackend.Auto => provider?.PreferredTechnology,
            HardwareRenderingBackend.OpenGL => GpuTechnology.OpenGL,
            HardwareRenderingBackend.OpenGLES => GpuTechnology.OpenGLES,
            HardwareRenderingBackend.AngleD3D11 => GpuTechnology.AngleD3D11,
            _ => throw new ArgumentOutOfRangeException(nameof(backend))
        };

    private static HardwareRenderingBackend? ToBackend(GpuTechnology technology) => technology switch {
        GpuTechnology.OpenGL => HardwareRenderingBackend.OpenGL,
        GpuTechnology.OpenGLES => HardwareRenderingBackend.OpenGLES,
        GpuTechnology.AngleD3D11 => HardwareRenderingBackend.AngleD3D11,
        GpuTechnology.Vulkan or GpuTechnology.Direct3D12 => null, // Experimental technologies have no public backend value.
        _ => throw new ArgumentOutOfRangeException(nameof(technology))
    };

    internal sealed class WindowSurface(GpuRenderingBackend policy, ITopLevelImpl window,
        RenderingSelection requested, ExperimentalGpuSelection? experimental) : IWindowRenderSurface
    {
        private readonly int ownerThread = Environment.CurrentManagedThreadId;
        private IGpuRenderTarget? target;
        private IWindowRenderSurface? software;
        private RenderingDiagnostics diagnostics = new() {
            RequestedMode = requested.Mode,
            RequestedHardwareBackend = requested.HardwareBackend,
            FallbackPolicy = requested.FallbackPolicy
        };
        private GpuTechnology? attemptedTechnology;
        private bool attemptedRecovery, terminal, closed, drawing, missedPaint;
        private (long Generation, Size LogicalSize, double Scale, int Width, int Height)? completeBacking;

        internal bool RetainedCompositionEnabled => policy.UseRetainedComposition;
        private long lastGeneration, generationOffset;

        public RenderingDiagnostics Diagnostics
        {
            get { VerifyAccess(); return diagnostics; }
        }

        internal RenderingAvailability GetAvailability(HardwareRenderingBackend backend)
        {
            VerifyAccess();
            if (closed) return RenderingAvailability.Unsupported;
            var provider = Provider;
            if (ResolveTechnology(backend, provider) is not { } selected) return RenderingAvailability.Unsupported;
            if (selected == attemptedTechnology && terminal)
                return diagnostics.FailureReason == RenderingFailureReason.UnsupportedConfiguration
                    ? RenderingAvailability.Unsupported : RenderingAvailability.Failed;
            if (provider?.Supports(selected) != true) return RenderingAvailability.Unsupported;
            return diagnostics.ActiveMode == RenderingMode.Hardware && diagnostics.ActiveHardwareBackend == ToBackend(selected)
                ? RenderingAvailability.Available : RenderingAvailability.NotProbed;
        }

        private IGpuRenderTargetProvider? Provider => experimental is null
            ? window.TryGetFeature(typeof(IGpuRenderTargetProvider)) as IGpuRenderTargetProvider
            : experimental.Provider(window);

        private GpuTechnology? ResolveTechnology(HardwareRenderingBackend backend, IGpuRenderTargetProvider? provider) =>
            experimental is null ? SelectTechnology(backend, provider)
                : backend == HardwareRenderingBackend.Auto ? experimental.Technology : null;

        internal ExperimentalGpuDiagnostics? ExperimentalDiagnostics
        {
            get {
                VerifyAccess();
                if (experimental is null) return null;
                bool active = diagnostics.ActiveMode == RenderingMode.Hardware;
                return new(experimental.Engine, experimental.Technology,
                    active ? experimental.Engine : null, active ? experimental.Technology : null,
                    diagnostics.FailureReason, diagnostics.FailureDetails);
            }
        }

        public IRenderFrame? AcquireFrame(Rect damage) => AcquireFrame(damage, retainComposition: false);

        internal IRenderFrame? AcquireFrame(Rect damage, bool retainComposition)
        {
            VerifyAccess();
            ObjectDisposedException.ThrowIf(closed, this);
            // User callbacks can pump messages. The window has one native back buffer;
            // other windows may paint on the same UI thread using their own context.
            if (drawing) {
                // BeginPaint may consume a nested region while a prior lease is active.
                if (RetainedCompositionEnabled) missedPaint = true;
                return null;
            }
            if (terminal) return AcquireSoftware(damage);

            retainComposition &= RetainedCompositionEnabled;
            var previousBacking = completeBacking;
            completeBacking = null;
            bool leased = false;
            if (RetainedCompositionEnabled) drawing = true;
            try {
                if (target is null) {
                    var provider = Provider;
                    attemptedTechnology = ResolveTechnology(requested.HardwareBackend, provider);
                    if (provider is null || attemptedTechnology is not { } technology || !provider.Supports(technology))
                        throw new GpuTargetException(GpuTargetFailure.UnsupportedConfiguration,
                            "The window configuration has no supported hardware rendering target.");
                    target = provider.CreateTarget(technology);
                }
                Size size = window.ClientSize;
                double scale = window.RenderScaling;
                var activeTarget = target;
                if (closed) return null;
                var acquired = retainComposition ? activeTarget.BeginFrame(retainComposition: true) : activeTarget.BeginFrame();
                if (acquired is not { } native) return null;
                if (closed) { activeTarget.EndFrame(present: false); return null; }
                drawing = leased = true;
                lastGeneration = generationOffset + native.Generation;
                var full = new Rect(size);
                var paint = full;
                // The native proof covers stored pixels. The shared proof also covers lost
                // paint callbacks, geometry and the expected device extent.
                if (retainComposition && native.PreservesPreviousFrame && !missedPaint &&
                    previousBacking == (lastGeneration, size, scale, native.ImageInfo.Width, native.ImageInfo.Height)) {
                    var clipped = damage.Intersect(full);
                    if (clipped.Width > 0 && clipped.Height > 0) paint = clipped;
                }
                return new Frame(this, native, size, scale, lastGeneration, paint, requested, attemptedTechnology!.Value,
                    experimental?.Engine ?? GpuRenderingEngine.Ganesh);
            }
            catch (GpuTargetException error) {
                return HandleFailure(error) ? null : AcquireSoftware(damage);
            }
            finally {
                if (RetainedCompositionEnabled && !leased) FinishDrawing();
            }
        }

        private IRenderFrame? AcquireSoftware(Rect damage)
        {
            var frame = software?.AcquireFrame(damage);
            if (frame is not null) SetActive(new(RenderingMode.Software), RenderingCapabilities.PartialRedraw);
            return frame;
        }

        // Returns true when a fresh paint is needed. BeginPaint's device context may
        // have excluded the GPU child, so software must not use that same context.
        private bool HandleFailure(GpuTargetException error)
        {
            var reason = error.Failure switch {
                GpuTargetFailure.UnsupportedConfiguration => RenderingFailureReason.UnsupportedConfiguration,
                GpuTargetFailure.HardwareUnavailable => RenderingFailureReason.HardwareUnavailable,
                GpuTargetFailure.ContextLost => RenderingFailureReason.ContextLost,
                GpuTargetFailure.SurfaceLost => RenderingFailureReason.SurfaceLost,
                GpuTargetFailure.PresentationFailed => RenderingFailureReason.PresentationFailed,
                _ => RenderingFailureReason.InitializationFailed
            };
            SetActive(default, RenderingCapabilities.None);
            diagnostics = diagnostics with { FailureReason = reason, FailureDetails = error.Message };
            bool hadTarget = target is not null;
            RetireTarget();

            if (error.CanRecreateTarget && !attemptedRecovery) {
                attemptedRecovery = true;
                generationOffset = lastGeneration;
                window.Invalidate(new Rect(window.ClientSize));
                return true;
            }

            terminal = true;
            if (requested.FallbackPolicy == RenderingFallbackPolicy.Software) {
                software = new SoftwareRenderingBackend(requested, reason).CreateSurface(window);
                if (hadTarget) window.Invalidate(new Rect(window.ClientSize));
            }
            return hadTarget;
        }

        private void FinishFrame(GpuTargetFrame native, Size size, double scale, GpuTechnology technology, bool present)
        {
            try {
                if (target!.EndFrame(present && !closed) && !closed) {
                    if (present && RetainedCompositionEnabled && !missedPaint)
                        completeBacking = (lastGeneration, size, scale, native.ImageInfo.Width, native.ImageInfo.Height);
                    diagnostics = diagnostics with {
                        DeviceName = native.DeviceName, Vendor = native.Vendor, DriverVersion = native.DriverVersion
                    };
                    SetActive(new(RenderingMode.Hardware, ToBackend(technology)), RenderingCapabilities.HardwareAcceleration);
                }
            }
            catch (GpuTargetException error) when (!closed) { HandleFailure(error); }
            finally { FinishDrawing(); }
        }

        private void FinishDrawing()
        {
            drawing = false;
            if (closed) RetireTarget();
            else if (missedPaint) {
                missedPaint = false;
                window.Invalidate(new Rect(window.ClientSize));
            }
        }

        private void SetActive(ActiveRenderingSelection current, RenderingCapabilities capabilities)
        {
            policy.ChangeActive(new(diagnostics.ActiveMode, diagnostics.ActiveHardwareBackend), current);
            diagnostics = diagnostics with {
                ActiveMode = current.Mode, ActiveHardwareBackend = current.HardwareBackend, Capabilities = capabilities
            };
        }

        private void RetireTarget()
        {
            var old = target;
            target = null;
            old?.Dispose();
        }

        public void Dispose()
        {
            VerifyAccess();
            if (closed) return;
            closed = true;
            SetActive(default, RenderingCapabilities.None);
            if (!drawing) RetireTarget();
            software?.Dispose();
        }

        private void VerifyAccess()
        {
            if (Environment.CurrentManagedThreadId != ownerThread)
                throw new InvalidOperationException("Render surfaces and frames belong to their creating UI thread.");
        }

        private sealed class Frame(WindowSurface owner, GpuTargetFrame native, Size size, double scale,
            long generation, Rect paint, RenderingSelection requested, GpuTechnology technology, GpuRenderingEngine engine) : IRenderFrame
        {
            private bool completed, released;
            private void VerifyDrawing()
            {
                owner.VerifyAccess();
                ObjectDisposedException.ThrowIf(completed || released, this);
            }

            public IGpuCompositionTextures? CompositionTextures { get { VerifyDrawing(); return native.CompositionTextures; } }
            public SKCanvas Canvas { get { VerifyDrawing(); return native.Canvas; } }
            public SKImageInfo ImageInfo { get { VerifyDrawing(); return native.ImageInfo; } }
            public Size LogicalSize { get { VerifyDrawing(); return size; } }
            public double Scale { get { VerifyDrawing(); return scale; } }
            public Rect Damage { get { VerifyDrawing(); return paint; } }
            public PerformanceRenderInfo RenderInfo
            {
                get {
                    VerifyDrawing();
                    return new() {
                        RequestedMode = requested.Mode, RequestedHardwareBackend = requested.HardwareBackend,
                        ActiveMode = RenderingMode.Hardware, ActiveHardwareBackend = ToBackend(technology), FallbackPolicy = requested.FallbackPolicy,
                        Renderer = technology switch {
                            GpuTechnology.OpenGL => "Skia Ganesh (OpenGL)",
                            GpuTechnology.AngleD3D11 => "Skia Ganesh (ANGLE/D3D11)",
                            GpuTechnology.OpenGLES => "Skia Ganesh (OpenGL ES)",
                            _ => $"Skia {engine} ({technology})"
                        },
                        Acceleration = PerformanceAcceleration.Hardware,
                        Boundary = PerformanceFrameBoundary.SharedRender,
                        Redraw = paint == new Rect(size) ? PerformanceRedraw.FullSurface : PerformanceRedraw.PartialSurface,
                        LogicalWidth = (int)size.Width, LogicalHeight = (int)size.Height,
                        PixelWidth = native.ImageInfo.Width, PixelHeight = native.ImageInfo.Height,
                        PixelFormat = native.ImageInfo.ColorType == SKColorType.Bgra8888 ? "BGRA8888" : "RGBA8888",
                        Scale = scale, BackingGeneration = generation
                    };
                }
            }

            public void Complete() { VerifyDrawing(); completed = true; }
            public void Dispose()
            {
                if (released) return;
                owner.VerifyAccess();
                released = true;
                owner.FinishFrame(native, size, scale, technology, completed);
            }
        }
    }
}
