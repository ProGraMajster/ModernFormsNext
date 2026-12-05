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

[Activity(Name = "com.modernformsnext.graphitepresentation.GraphitePresentationActivity", Exported = true)]
public sealed class GraphitePresentationActivity : Activity, ISurfaceHolderCallback
{
    private const string Tag = "MfnGraphitePresent";
    private FrameLayout? root;
    private SurfaceView? view;
    private int generation;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        root = new FrameLayout(this);
        view = new SurfaceView(this);
        root.AddView(view, new FrameLayout.LayoutParams(480, 400, GravityFlags.Center));
        view.Holder?.AddCallback(this);
        SetContentView(root);
    }

    protected override void OnDestroy()
    {
        view?.Holder?.RemoveCallback(this);
        base.OnDestroy();
    }

    void ISurfaceHolderCallback.SurfaceCreated(ISurfaceHolder holder) { }
    void ISurfaceHolderCallback.SurfaceDestroyed(ISurfaceHolder holder) =>
        Android.Util.Log.Info(Tag, $"NATIVE_SURFACE_DESTROYED generation={generation}");

    unsafe void ISurfaceHolderCallback.SurfaceChanged(ISurfaceHolder holder, Android.Graphics.Format format, int width, int height)
    {
        if (generation >= 2 || width <= 0 || height <= 0 || holder.Surface is not { IsValid: true } surface) return;
        int epoch = generation++;
        nint window = ANativeWindow_fromSurface(JNIEnv.Handle, surface.Handle);
        if (window == 0) {
            Android.Util.Log.Error(Tag, "ANativeWindow_fromSurface returned null.");
            return;
        }
        try {
            var observation = VulkanProbe.RunGraphitePresentation("VK_KHR_android_surface", CreateSurface, epoch);
            var position = new int[2];
            view!.GetLocationOnScreen(position);
            Android.Util.Log.Info(Tag, JsonSerializer.Serialize(new { epoch, width, height, x = position[0], y = position[1], observation }));
            if (epoch == 0)
                view.PostDelayed(() => { if (!IsDestroyed) view.LayoutParameters = new FrameLayout.LayoutParams(560, 440, GravityFlags.Center); }, 8000);
            else
                view.PostDelayed(() => { if (!IsDestroyed) root!.RemoveView(view); }, 6000);
        }
        catch (Exception error) { Android.Util.Log.Error(Tag, error.ToString()); }
        finally { ANativeWindow_release(window); }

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
