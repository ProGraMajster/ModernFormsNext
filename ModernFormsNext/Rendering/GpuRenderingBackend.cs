using ModernFormsNext.Diagnostics;
using ModernFormsNext.WindowKit;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;

namespace ModernFormsNext.Rendering;

/// <summary>Resolves an explicit GPU request per window and retains the existing raster adapter as fallback.</summary>
internal sealed class GpuRenderingBackend(RenderingBackend requested, RenderingFallbackPolicy fallback) : IRenderingBackend
{
    private readonly object sync = new();
    private int gpuWindows, softwareWindows;

    public RenderingBackend RequestedBackend => requested;
    public string Renderer => "Skia Ganesh (OpenGL)";
    public RenderingBackend? ActiveBackend
    {
        get {
            lock (sync)
                return (gpuWindows > 0, softwareWindows > 0) switch {
                    (true, false) => RenderingBackend.OpenGL,
                    (false, true) => RenderingBackend.Software,
                    _ => null
                };
        }
    }

    public IWindowRenderSurface CreateSurface(ITopLevelImpl window) => new WindowSurface(this, window, fallback);

    private void ChangeActive(RenderingBackend? previous, RenderingBackend? current)
    {
        if (previous == current) return;
        lock (sync) {
            if (previous == RenderingBackend.OpenGL) gpuWindows--;
            if (previous == RenderingBackend.Software) softwareWindows--;
            if (current == RenderingBackend.OpenGL) gpuWindows++;
            if (current == RenderingBackend.Software) softwareWindows++;
        }
    }

    internal sealed class WindowSurface(GpuRenderingBackend policy, ITopLevelImpl window,
        RenderingFallbackPolicy fallback) : IWindowRenderSurface
    {
        private readonly int ownerThread = Environment.CurrentManagedThreadId;
        private IGpuRenderTarget? target;
        private IWindowRenderSurface? software;
        private RenderingDiagnostics diagnostics = new() { RequestedBackend = policy.RequestedBackend };
        private bool attemptedRecovery, terminal, closed, drawing;
        private long lastGeneration, generationOffset;
        private GpuRenderingBackend Policy => policy;

        public RenderingDiagnostics Diagnostics
        {
            get { VerifyAccess(); return diagnostics; }
        }

        internal RenderingAvailability Availability
        {
            get {
                VerifyAccess();
                if (closed) return RenderingAvailability.Unsupported;
                if (terminal)
                    return diagnostics.FailureReason == RenderingFailureReason.UnsupportedConfiguration
                        ? RenderingAvailability.Unsupported : RenderingAvailability.Failed;
                if (diagnostics.ActiveBackend == RenderingBackend.OpenGL) return RenderingAvailability.Available;
                return Provider is { } provider && provider.Supports(GpuTechnology.OpenGL)
                    ? RenderingAvailability.NotProbed : RenderingAvailability.Unsupported;
            }
        }

        private IGpuRenderTargetProvider? Provider =>
            window.TryGetFeature(typeof(IGpuRenderTargetProvider)) as IGpuRenderTargetProvider;

        public IRenderFrame? AcquireFrame(Rect damage)
        {
            VerifyAccess();
            ObjectDisposedException.ThrowIf(closed, this);
            // User callbacks can pump messages. The window has one native back buffer;
            // other windows may paint on the same UI thread using their own context.
            if (drawing) return null;
            if (terminal) return AcquireSoftware(damage);

            try {
                if (target is null) {
                    if (Provider is not { } provider || !provider.Supports(GpuTechnology.OpenGL))
                        throw new GpuTargetException(GpuTargetFailure.UnsupportedConfiguration,
                            "The window configuration has no supported hardware rendering target.");
                    target = provider.CreateTarget(GpuTechnology.OpenGL);
                }
                if (target.BeginFrame() is not { } native) return null;
                drawing = true;
                lastGeneration = generationOffset + native.Generation;
                return new Frame(this, native, window.ClientSize, window.RenderScaling, lastGeneration);
            }
            catch (GpuTargetException error) {
                return HandleFailure(error) ? null : AcquireSoftware(damage);
            }
        }

        private IRenderFrame? AcquireSoftware(Rect damage)
        {
            var frame = software?.AcquireFrame(damage);
            if (frame is not null) SetActive(RenderingBackend.Software, RenderingCapabilities.PartialRedraw);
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
                GpuTargetFailure.PresentationFailed => RenderingFailureReason.PresentationFailed,
                _ => RenderingFailureReason.InitializationFailed
            };
            SetActive(null, RenderingCapabilities.None);
            diagnostics = diagnostics with { FailureReason = reason, FailureDetails = error.Message };
            bool hadTarget = target is not null;
            RetireTarget();

            if (reason == RenderingFailureReason.ContextLost && !attemptedRecovery) {
                attemptedRecovery = true;
                generationOffset = lastGeneration;
                window.Invalidate(new Rect(window.ClientSize));
                return true;
            }

            terminal = true;
            if (fallback == RenderingFallbackPolicy.Software) {
                software = new SoftwareRenderingBackend(policy.RequestedBackend, reason).CreateSurface(window);
                if (hadTarget) window.Invalidate(new Rect(window.ClientSize));
            }
            return hadTarget;
        }

        private void FinishFrame(GpuTargetFrame native, bool present)
        {
            try {
                if (target!.EndFrame(present && !closed) && !closed) {
                    diagnostics = diagnostics with {
                        DeviceName = native.DeviceName, Vendor = native.Vendor, DriverVersion = native.DriverVersion
                    };
                    SetActive(RenderingBackend.OpenGL, RenderingCapabilities.HardwareAcceleration);
                }
            }
            catch (GpuTargetException error) when (!closed) { HandleFailure(error); }
            finally {
                drawing = false;
                if (closed) RetireTarget();
            }
        }

        private void SetActive(RenderingBackend? current, RenderingCapabilities capabilities)
        {
            policy.ChangeActive(diagnostics.ActiveBackend, current);
            diagnostics = diagnostics with { ActiveBackend = current, Capabilities = capabilities };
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
            SetActive(null, RenderingCapabilities.None);
            if (!drawing) RetireTarget();
            software?.Dispose();
        }

        private void VerifyAccess()
        {
            if (Environment.CurrentManagedThreadId != ownerThread)
                throw new InvalidOperationException("Render surfaces and frames belong to their creating UI thread.");
        }

        private sealed class Frame(WindowSurface owner, GpuTargetFrame native, Size size, double scale, long generation) : IRenderFrame
        {
            private bool completed, released;
            private void VerifyDrawing()
            {
                owner.VerifyAccess();
                ObjectDisposedException.ThrowIf(completed || released, this);
            }

            public SKCanvas Canvas { get { VerifyDrawing(); return native.Canvas; } }
            public SKImageInfo ImageInfo { get { VerifyDrawing(); return native.ImageInfo; } }
            public Size LogicalSize { get { VerifyDrawing(); return size; } }
            public double Scale { get { VerifyDrawing(); return scale; } }
            // A double-buffered drawable may expose different backing after every swap.
            public Rect Damage { get { VerifyDrawing(); return new Rect(size); } }
            public PerformanceRenderInfo RenderInfo
            {
                get {
                    VerifyDrawing();
                    return new() {
                        RequestedBackend = owner.Policy.RequestedBackend, ActiveBackend = RenderingBackend.OpenGL,
                        Renderer = owner.Policy.Renderer, Acceleration = PerformanceAcceleration.Hardware,
                        Boundary = PerformanceFrameBoundary.SharedRender, Redraw = PerformanceRedraw.FullSurface,
                        LogicalWidth = (int)size.Width, LogicalHeight = (int)size.Height,
                        PixelWidth = native.ImageInfo.Width, PixelHeight = native.ImageInfo.Height,
                        PixelFormat = "RGBA8888", Scale = scale, BackingGeneration = generation
                    };
                }
            }

            public void Complete() { VerifyDrawing(); completed = true; }
            public void Dispose()
            {
                if (released) return;
                owner.VerifyAccess();
                released = true;
                owner.FinishFrame(native, completed);
            }
        }
    }
}
