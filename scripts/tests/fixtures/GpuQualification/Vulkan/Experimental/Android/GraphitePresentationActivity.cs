using System.Runtime.InteropServices;
using System.Text.Json;
using Android.App;
using Android.OS;
using Android.Runtime;
using Android.Views;
using Android.Widget;
using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.KHR;

namespace ModernFormsNext.GpuQualification;

#if UNIFIED_VULKAN_QUALIFICATION
[Activity(Name = "com.modernformsnext.unifiedvulkan.VulkanPresentationActivity", Exported = true)]
#else
[Activity(Name = "com.modernformsnext.graphitepresentation.GraphitePresentationActivity", Exported = true)]
#endif
public sealed class GraphitePresentationActivity : Activity, ISurfaceHolderCallback
{
#if UNIFIED_VULKAN_QUALIFICATION
    private const string Tag = "MfnUnifiedPresent";
#else
    private const string Tag = "MfnGraphitePresent";
#endif
    private FrameLayout? root;
    private SurfaceView? view;
    private int generation;
    private int surfaceGeneration;
    private int lastWidth;
    private int lastHeight;
    private int instanceId;
    private bool resized;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        instanceId = Java.Lang.JavaSystem.IdentityHashCode(this);
        LogLifecycle("CREATE");
        // Keep only this fixture window awake so capture and resize can be driven independently.
        Window!.AddFlags(WindowManagerFlags.KeepScreenOn);
        root = new FrameLayout(this);
        view = new SurfaceView(this);
        root.AddView(view, new FrameLayout.LayoutParams(480, 400, GravityFlags.Center));
        view.Holder?.AddCallback(this);

        var actions = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        var resize = new Button(this) { Text = "Resize surface" };
        resize.Click += (_, _) => ResizeSurface();
        actions.AddView(resize);
        var finish = new Button(this) { Text = "Finish trial" };
        finish.Click += (_, _) => FinishTrial();
        actions.AddView(finish);
        root.AddView(actions, new FrameLayout.LayoutParams(-1, -2, GravityFlags.Top));
        SetContentView(root);
    }

    protected override void OnResume()
    {
        base.OnResume();
        LogLifecycle("RESUME");
    }

    protected override void OnPause()
    {
        LogLifecycle("PAUSE");
        base.OnPause();
    }

    protected override void OnStop()
    {
        LogLifecycle("STOP");
        base.OnStop();
    }

    protected override void OnDestroy()
    {
        LogLifecycle("DESTROY");
        view?.Holder?.RemoveCallback(this);
        base.OnDestroy();
    }

    public override void OnWindowFocusChanged(bool hasFocus)
    {
        base.OnWindowFocusChanged(hasFocus);
        LogLifecycle(hasFocus ? "FOCUS_GAINED" : "FOCUS_LOST");
    }

    public override bool OnKeyDown(Keycode keyCode, KeyEvent? e)
    {
        if (keyCode == Keycode.R) { ResizeSurface(); return true; }
        if (keyCode == Keycode.F) { FinishTrial(); return true; }
        return base.OnKeyDown(keyCode, e);
    }

    private void ResizeSurface()
    {
        if (resized || view?.Parent is null) return;
        resized = true;
        LogLifecycle("RESIZE_REQUESTED");
        view.LayoutParameters = new FrameLayout.LayoutParams(560, 440, GravityFlags.Center);
    }

    private void FinishTrial()
    {
        LogLifecycle("FINISH_REQUESTED");
        root?.RemoveView(view);
        Finish();
    }

    private void LogLifecycle(string name) =>
        Android.Util.Log.Info(Tag, $"{name} instance={instanceId} surface={surfaceGeneration} generation={generation}");

    void ISurfaceHolderCallback.SurfaceCreated(ISurfaceHolder holder)
    {
        surfaceGeneration++;
        lastWidth = lastHeight = 0;
        LogLifecycle("NATIVE_SURFACE_CREATED");
    }

    void ISurfaceHolderCallback.SurfaceDestroyed(ISurfaceHolder holder) => LogLifecycle("NATIVE_SURFACE_DESTROYED");

    unsafe void ISurfaceHolderCallback.SurfaceChanged(ISurfaceHolder holder, Android.Graphics.Format format, int width, int height)
    {
        if (width <= 0 || height <= 0 || holder.Surface is not { IsValid: true } surface) return;
        if (width == lastWidth && height == lastHeight) return;
        lastWidth = width;
        lastHeight = height;
        int epoch = generation++;
        LogLifecycle("NATIVE_SURFACE_CHANGED");
        nint window = ANativeWindow_fromSurface(JNIEnv.Handle, surface.Handle);
        if (window == 0) {
            Android.Util.Log.Error(Tag, "ANativeWindow_fromSurface returned null.");
            return;
        }
        try {
#if UNIFIED_VULKAN_QUALIFICATION
            bool ganesh = Intent?.GetStringExtra("renderer") != "graphite";
            object observation = ganesh
                ? VulkanProbe.RunGaneshPresentation("VK_KHR_android_surface", CreateSurface, epoch)
                : VulkanProbe.RunGraphitePresentation("VK_KHR_android_surface", CreateSurface, epoch);
#else
            var observation = VulkanProbe.RunGraphitePresentation("VK_KHR_android_surface", CreateSurface, epoch);
#endif
            var position = new int[2];
            view!.GetLocationOnScreen(position);
            Android.Util.Log.Info(Tag, JsonSerializer.Serialize(new { epoch, instanceId, surfaceGeneration, width, height, x = position[0], y = position[1], observation }));
        }
        catch (Exception error) { Android.Util.Log.Error(Tag, error.ToString()); }
        finally {
            ANativeWindow_release(window);
            LogLifecycle("NATIVE_WINDOW_RELEASED");
        }

        SurfaceKHR CreateSurface(Vk vk, Instance instance)
        {
            if (!vk.TryGetInstanceExtension(instance, out KhrAndroidSurface extension))
                throw new InvalidOperationException("VK_KHR_android_surface is unavailable.");
            using (extension) {
                var info = new AndroidSurfaceCreateInfoKHR {
                    SType = StructureType.AndroidSurfaceCreateInfoKhr, Window = (nint*)window
                };
                VulkanProbe.Check(extension.CreateAndroidSurface(instance, &info, null, out var result), "vkCreateAndroidSurfaceKHR");
                return result;
            }
        }
    }

    [DllImport("libandroid.so")] private static extern nint ANativeWindow_fromSurface(nint env, nint surface);
    [DllImport("libandroid.so")] private static extern void ANativeWindow_release(nint window);
}
