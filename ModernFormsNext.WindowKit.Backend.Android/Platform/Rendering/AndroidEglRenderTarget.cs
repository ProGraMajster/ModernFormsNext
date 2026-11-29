using Android.Graphics;
using Android.Views;
using Android.Widget;
using ModernFormsNext.WindowKit.Diagnostics;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;

namespace ModernFormsNext.WindowKit.Backend.Android.Rendering;

// TextureView composes as a normal sibling under native controls and popups.
// AndroidSkiaHostView remains the sole input, accessibility, and paint scheduler.
internal sealed class AndroidEglRenderTarget : IGpuRenderTarget
{
    private readonly FrameLayout root;
    private readonly AndroidSkiaHostView host;
    private readonly Func<bool> isCurrent;
    private readonly TextureView view;
    private readonly SurfaceListener listener;
    private AndroidEglContext? egl;
    private SurfaceTexture? texture, boundTexture;
    private GpuTargetException? deferredFailure;
    private GpuTargetFrame? frame;
    private AndroidEglNative.Binding priorBinding;
    private long revision, frameRevision;
    private int saveCount;
    private bool disposed, surfaceRetry;

    internal SwapObservation? LastSwap { get; private set; }
    internal readonly record struct SwapObservation(int Width, int Height, TimeSpan? CpuTime);

    internal AndroidEglRenderTarget(FrameLayout root, AndroidSkiaHostView host, Func<bool> isCurrent)
    {
        if (!root.IsHardwareAccelerated)
            throw new GpuTargetException(GpuTargetFailure.UnsupportedConfiguration,
                "Android OpenGL ES requires a hardware-accelerated Activity window for TextureView.");
        this.root = root;
        this.host = host;
        this.isCurrent = isCurrent;
        view = new TextureView(root.Context!) {
            Focusable = false,
            Clickable = false,
            ImportantForAccessibility = ImportantForAccessibility.No
        };
        view.SetOpaque(false);
        listener = new(this);
        view.SurfaceTextureListener = listener;
        // A frame can request this target from inside the View's draw callback.
        // Change the native child hierarchy after that traversal has returned.
        root.Post(() => {
            if (!disposed && isCurrent())
                root.AddView(view, 0, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
        });
    }

    private bool CanPaint => !disposed && isCurrent() && host.HostState.CanRender;

    internal void ClearSwapObservation() => LastSwap = null;

    public GpuTargetFrame? BeginFrame()
    {
        if (!CanPaint || texture is null) return null;
        if (deferredFailure is { } failure) throw failure;
        if (frame is not null) throw new InvalidOperationException("The EGL drawable already has an active frame.");
        try
        {
            egl ??= new AndroidEglContext();
            if (boundTexture != texture)
            {
                egl.ReleaseWindow();
                egl.Attach(texture);
                boundTexture = texture;
            }
            priorBinding = egl.Bind();
            try
            {
                if (egl.GetFrame(host.Density) is not { } next)
                {
                    egl.Restore(priorBinding);
                    return null;
                }
                saveCount = next.Canvas.Save();
                next.Canvas.Clear(SKColors.Transparent);
                frameRevision = revision;
                frame = next;
                return next;
            }
            catch
            {
                egl.Restore(priorBinding);
                throw;
            }
        }
        catch (GpuTargetException error) when (error.Failure == GpuTargetFailure.SurfaceLost)
        {
            RetrySurface(error);
            return null;
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException)
        {
            throw new GpuTargetException(GpuTargetFailure.HardwareUnavailable, "Android EGL or OpenGL ES is unavailable.", error);
        }
    }

    public bool EndFrame(bool present)
    {
        if (frame is not { } rendered) throw new InvalidOperationException("The EGL drawable has no active frame.");
        frame = null;
        try
        {
            try
            {
                rendered.Canvas.RestoreToCount(saveCount);
                if (!present || !CanPaint || frameRevision != revision) return false;
                var cpu = egl!.Present(PlatformPerformanceDiagnostics.IsEnabled);
                LastSwap = new(rendered.ImageInfo.Width, rendered.ImageInfo.Height, cpu);
                surfaceRetry = false;
                return true;
            }
            finally
            {
                egl!.Restore(priorBinding);
                if (texture is null) ReleaseRetiredSurface();
            }
        }
        catch (GpuTargetException error) when (error.Failure == GpuTargetFailure.SurfaceLost)
        {
            RetrySurface(error);
            return false;
        }
    }

    private void RetrySurface(GpuTargetException error)
    {
        egl?.ReleaseWindow();
        boundTexture = null;
        if (surfaceRetry) throw error;
        surfaceRetry = true;
        host.RequestRender();
    }

    private void ReleaseRetiredSurface()
    {
        if (boundTexture is null || frame is not null) return;
        try { egl?.ReleaseWindow(); }
        catch (GpuTargetException error) { deferredFailure = error; }
        boundTexture = null;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        revision++;
        texture = boundTexture = null;
        view.SurfaceTextureListener = null;
        view.Visibility = ViewStates.Invisible;
        try { egl?.Dispose(); }
        finally
        {
            // Remove via the Activity looper even if the old hierarchy has already detached.
            using var handler = new global::Android.OS.Handler(global::Android.OS.Looper.MainLooper!);
            handler.Post(() => {
                if (view.Parent == root) root.RemoveView(view);
                view.Dispose();
                listener.Dispose();
            });
        }
    }

    private sealed class SurfaceListener(AndroidEglRenderTarget owner) : Java.Lang.Object, TextureView.ISurfaceTextureListener
    {
        public void OnSurfaceTextureAvailable(SurfaceTexture surface, int width, int height)
        {
            if (owner.disposed) return;
            owner.texture = surface;
            owner.revision++;
            owner.surfaceRetry = false;
            owner.host.RequestRender();
        }

        public void OnSurfaceTextureSizeChanged(SurfaceTexture surface, int width, int height)
        {
            if (owner.disposed) return;
            owner.revision++;
            owner.host.RequestRender();
        }

        public bool OnSurfaceTextureDestroyed(SurfaceTexture surface)
        {
            owner.texture = null;
            owner.revision++;
            owner.ReleaseRetiredSurface();
            return true;
        }

        public void OnSurfaceTextureUpdated(SurfaceTexture surface) { }
    }
}
