using System.Runtime.InteropServices;
using Android.Graphics;
using Android.Runtime;
using Android.Views;
using Android.Widget;
using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit.Backend.Android.Rendering;
using ModernFormsNext.WindowKit.Platform;
using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.KHR;
using SkiaSharp;
using VkResult = Silk.NET.Vulkan.Result;

namespace ModernFormsNext.GpuQualification;

// Use the ordinary Android composition band beneath AndroidSkiaHostView and native
// children. TextureView owns the consumer, while this target owns the Vulkan producer.
internal sealed unsafe class AndroidVulkanDrawable : IAndroidGpuDrawable
{
    private readonly FrameLayout root;
    private readonly AndroidSkiaHostView host;
    private readonly Func<bool> isCurrent;
    private readonly AndroidVulkanEvidence evidence;
    private readonly GpuRenderingEngine engine;
    private readonly TextureView view;
    private readonly Listener listener;
    private SurfaceTexture? texture, boundTexture;
    private Surface? producer;
    private nint nativeWindow;
    private VulkanProbe.PresentationSession? session;
    private VulkanProbe.PresentationSession.Frame? frame;
    private int width, height, saveCount;
    private int textureWidth, textureHeight;
    private long revision, frameRevision, generation;
    private bool disposed, ownsTextureRelease, needsSwapchain = true, attemptedOutOfDateRecovery, explicitState;
    private bool quarantined;

    public AndroidGpuSwapObservation? LastSwap { get; private set; }
    public void ClearSwapObservation() => LastSwap = null;

    internal AndroidVulkanDrawable(FrameLayout root, AndroidSkiaHostView host, Func<bool> isCurrent,
        AndroidVulkanEvidence evidence, GpuRenderingEngine engine)
    {
        if (!root.IsHardwareAccelerated || evidence.HasUnresolvedSession)
            throw new GpuTargetException(GpuTargetFailure.UnsupportedConfiguration,
                "The Android Vulkan drawable requires hardware composition and no unresolved prior WSI session.");
        this.root = root;
        this.host = host;
        this.isCurrent = isCurrent;
        this.evidence = evidence;
        this.engine = engine;
        view = new TextureView(root.Context!) {
            Focusable = false, Clickable = false, ImportantForAccessibility = ImportantForAccessibility.No
        };
        // The qualification host selects Vulkan only for the opaque main Form.
        view.SetOpaque(true);
        listener = new(this);
        view.SurfaceTextureListener = listener;
        root.Post(() => {
            if (!disposed && isCurrent())
                root.AddView(view, 0, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
        });
    }

    private bool CanRender => !disposed && !quarantined && isCurrent() && host.HostState.CanRender &&
        texture is not null && textureWidth > 0 && textureHeight > 0;

    public GpuTargetFrame? BeginFrame()
    {
        if (!CanRender) return null;
        if (frame is not null) throw new InvalidOperationException("An Android Vulkan frame is already borrowed.");
        bool initializing = session is null;
        try {
            if (!ReferenceEquals(boundTexture, texture)) {
                RetireSurface();
                AttachSurface();
            }

            var owned = session!;
            if (needsSwapchain || width != textureWidth || height != textureHeight) {
                owned.ReplaceSwapchain(new Extent2D((uint)textureWidth, (uint)textureHeight));
                (width, height) = (checked((int)owned.Extent.Width), checked((int)owned.Extent.Height));
                generation++;
                needsSwapchain = false;
            }

            // A size callback and the View's geometry confirmation can be delivered
            // separately. Wait for fresh geometry before passing a canvas to WindowBase.
            if (width != host.Width || height != host.Height) return null;
            frame = owned.AcquireFrame();
            frameRevision = revision;
            var canvas = frame.Target.Canvas;
            saveCount = canvas.Save();
            canvas.Clear(SKColors.Transparent);
            var colorType = owned.ImageFormat == Silk.NET.Vulkan.Format.B8G8R8A8Unorm ? SKColorType.Bgra8888 : SKColorType.Rgba8888;
            return new(canvas, new SKImageInfo(width, height, colorType, SKAlphaType.Opaque),
                generation, owned.DeviceName, null, $"0x{owned.DriverVersion:X8}");
        }
        catch (VulkanProbe.PresentationException error) when (error.Result == VkResult.ErrorOutOfDateKhr &&
            session is not null && !attemptedOutOfDateRecovery) {
            attemptedOutOfDateRecovery = needsSwapchain = true;
            host.RequestRender();
            return null;
        }
        catch (Exception error) when (error is InvalidOperationException or DllNotFoundException or EntryPointNotFoundException) {
            throw MapFailure(error, initializing);
        }
    }

    public bool EndFrame(bool present)
    {
        var owned = session!;
        try {
            using var lease = frame ?? throw new InvalidOperationException("The Android Vulkan drawable has no active frame.");
            frame = null;
            lease.Target.Canvas.RestoreToCount(saveCount);
            if (!present || !CanRender || frameRevision != revision || width != host.Width || height != host.Height) {
                // Both the stale acquisition and pending drawing belong to the old
                // generation. Complete graphics and discard it without WSI presentation.
                lease.SubmitAndRetireWithoutPresent();
                needsSwapchain = true;
                evidence.Aborted++;
                return false;
            }

            uint image = lease.SubmitAndPresent(explicitState);
            if (lease.Suboptimal) needsSwapchain = true;
            attemptedOutOfDateRecovery = false;
            LastSwap = new(width, height, null);
            evidence.Observe(generation, width, height, image, owned, lease.StartState, lease.EndState, explicitState);
            explicitState = !explicitState;
            return true;
        }
        catch (InvalidOperationException error) {
            if (!present) {
                // A close can invalidate the frame while it is borrowed. Record an
                // unresolved retirement without propagating it through the closed Form.
                if (owned.HasUnresolvedRetirement) RetireSurface();
                else evidence.UnexpectedRetirement = error.Message;
                return false;
            }
            throw MapFailure(error, initializing: false);
        }
        finally {
            if (boundTexture is not null && !ReferenceEquals(texture, boundTexture))
                RetireSurface();
        }
    }

    private void AttachSurface()
    {
        evidence.BeforeInitialize();
        boundTexture = texture!;
        producer = new Surface(boundTexture);
        nativeWindow = ANativeWindow_fromSurface(JNIEnv.Handle, producer.Handle);
        if (nativeWindow == 0) throw new InvalidOperationException("ANativeWindow_fromSurface did not return a reference.");
        session = new("VK_KHR_android_surface", CreateSurface,
            device => engine == GpuRenderingEngine.Graphite
                ? VulkanProbe.CreateGraphitePresenter(device, evidence.BeforeSubmit,
                    evidence.CaptureGraphiteCache ? evidence.GraphiteCaches.Add : null)
                : VulkanProbe.CreateGaneshPresenter(device, evidence.BeforeSubmit),
            evidence.BeforeOperation, retainUnprovenRetirement: true);
        evidence.BeginSession();
        needsSwapchain = true;
    }

    private SurfaceKHR CreateSurface(Vk vk, Instance instance)
    {
        if (!vk.TryGetInstanceExtension(instance, out KhrAndroidSurface android))
            throw new InvalidOperationException("VK_KHR_android_surface is unavailable.");
        using (android) {
            var info = new AndroidSurfaceCreateInfoKHR {
                SType = StructureType.AndroidSurfaceCreateInfoKhr, Window = (nint*)nativeWindow
            };
            VulkanProbe.PresentationException.Check(android.CreateAndroidSurface(instance, &info, null, out var surface),
                "vkCreateAndroidSurfaceKHR");
            return surface;
        }
    }

    private void RetireSurface()
    {
        if (frame is not null) return;
        if (session?.HasUnresolvedRetirement == true) {
            // Only the main Form may own this experiment. Keep exactly one unresolved
            // session rooted with its ANativeWindow and disable further Vulkan attempts.
            quarantined = true;
            evidence.RetainUnresolved(this);
            return;
        }

        if (session is { } owned) {
            owned.Dispose();
            evidence.Retired(owned);
            session = null;
        }
        if (nativeWindow != 0) {
            ANativeWindow_release(nativeWindow);
            nativeWindow = 0;
        }
        producer?.Release();
        producer?.Dispose();
        producer = null;
        if (ownsTextureRelease) boundTexture?.Release();
        ownsTextureRelease = false;
        boundTexture = null;
    }

    private static GpuTargetException MapFailure(Exception error, bool initializing)
    {
        if (error is GpuTargetException existing) return existing;
        if (error is VulkanProbe.PresentationException native) {
            if (native.Result == VkResult.ErrorDeviceLost) return new(GpuTargetFailure.ContextLost, error.Message, error);
            if (native.Result is VkResult.ErrorSurfaceLostKhr or VkResult.ErrorOutOfDateKhr)
                return new(GpuTargetFailure.SurfaceLost, error.Message, error, retryTarget: true);
        }
        return new(initializing ? GpuTargetFailure.HardwareUnavailable : GpuTargetFailure.PresentationFailed, error.Message, error);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        revision++;
        view.Visibility = ViewStates.Invisible;
        // A detached Activity may no longer post through the View. The main looper
        // removes this child only after the current native traversal has returned.
        RetireSurface();
        using var handler = new global::Android.OS.Handler(global::Android.OS.Looper.MainLooper!);
        handler.Post(() => {
            if (view.Parent == root) root.RemoveView(view);
            if (quarantined) return;
            view.SurfaceTextureListener = null;
            view.Dispose();
            listener.Dispose();
        });
    }

    private sealed class Listener(AndroidVulkanDrawable owner) : Java.Lang.Object, TextureView.ISurfaceTextureListener
    {
        public void OnSurfaceTextureAvailable(SurfaceTexture surface, int width, int height)
        {
            if (owner.disposed) return;
            owner.texture = surface;
            OnSurfaceTextureSizeChanged(surface, width, height);
        }

        public void OnSurfaceTextureSizeChanged(SurfaceTexture surface, int width, int height)
        {
            if (owner.disposed || !ReferenceEquals(owner.texture, surface)) return;
            (owner.textureWidth, owner.textureHeight) = (width, height);
            owner.revision++;
            owner.needsSwapchain = true;
            owner.host.RequestRender();
        }

        public bool OnSurfaceTextureDestroyed(SurfaceTexture surface)
        {
            if (ReferenceEquals(owner.texture, surface)) {
                owner.texture = null;
                owner.revision++;
            }
            if (!ReferenceEquals(owner.boundTexture, surface)) return true;

            // Returning false transfers responsibility to this target. It releases
            // the consumer only after the Vulkan surface and ANativeWindow reference.
            owner.ownsTextureRelease = true;
            owner.RetireSurface();
            return false;
        }

        public void OnSurfaceTextureUpdated(SurfaceTexture surface) { }
    }

    [DllImport("libandroid.so")] private static extern nint ANativeWindow_fromSurface(nint environment, nint surface);
    [DllImport("libandroid.so")] private static extern void ANativeWindow_release(nint window);
}
