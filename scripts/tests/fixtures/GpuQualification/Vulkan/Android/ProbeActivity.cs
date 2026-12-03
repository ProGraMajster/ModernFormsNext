using System.Runtime.InteropServices;
using System.Text.Json;
using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Runtime;
using Android.Views;
using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.KHR;

namespace ModernFormsNext.GpuQualification;

/// <summary>Samples Android WSI on each native SurfaceView generation on the main looper.</summary>
[Activity(Name = "com.modernformsnext.vulkanqualification.ProbeActivity", Exported = true)]
public sealed class ProbeActivity : Activity, ISurfaceHolderCallback
{
    private string LogTag => IsGraphiteProbe ? "MfnGraphiteProbe" : "MfnVulkanProbe";
    private bool IsGraphiteProbe => Intent?.GetBooleanExtra("graphite", false) == true;
    private ISurfaceHolder? holder;
    private static int nextGeneration;
    private int generation;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        if (Intent?.GetBooleanExtra("landscape", false) == true)
            RequestedOrientation = ScreenOrientation.Landscape;
        var view = new SurfaceView(this);
        holder = view.Holder;
        holder?.AddCallback(this);
        SetContentView(view);
        if (savedInstanceState is null && Intent?.GetBooleanExtra("recreate", false) == true)
            view.PostDelayed(() => { if (!IsFinishing && !IsDestroyed) Recreate(); }, 1200);
    }

    protected override void OnDestroy()
    {
        holder?.RemoveCallback(this);
        base.OnDestroy();
    }

    void ISurfaceHolderCallback.SurfaceCreated(ISurfaceHolder holder) =>
        Android.Util.Log.Info(LogTag, "Android surface created.");

    void ISurfaceHolderCallback.SurfaceDestroyed(ISurfaceHolder holder) =>
        Android.Util.Log.Info(LogTag, $"Android surface destroyed at generation {generation}.");

    unsafe void ISurfaceHolderCallback.SurfaceChanged(ISurfaceHolder holder, Android.Graphics.Format format, int width, int height)
    {
        if (width <= 0 || height <= 0 || holder.Surface is not { IsValid: true } surface) return;
        int epoch = generation = Interlocked.Increment(ref nextGeneration);
        nint window = ANativeWindow_fromSurface(JNIEnv.Handle, surface.Handle);
        if (window == 0) {
            Android.Util.Log.Error(LogTag, "ANativeWindow_fromSurface returned null.");
            return;
        }
        try {
            var evidence = VulkanProbe.Run("VK_KHR_android_surface", CreateSurface, png => {
                using var output = File.Create(Path.Combine(CacheDir!.AbsolutePath, $"ganesh-{epoch}.png"));
                png.SaveTo(output);
            }, validation: Intent?.GetBooleanExtra("validation", false) == true,
                saveGraphite: IsGraphiteProbe ? (name, png) => {
                    using var output = File.Create(Path.Combine(CacheDir!.AbsolutePath, $"{name}-{epoch}.png"));
                    png.SaveTo(output);
                } : null);
            Android.Util.Log.Info(LogTag, JsonSerializer.Serialize(new { epoch, width, height, evidence }));
        }
        catch (Exception error) { Android.Util.Log.Error(LogTag, error.ToString()); }
        finally { ANativeWindow_release(window); }

        SurfaceKHR CreateSurface(Vk vk, Instance instance)
        {
            if (!vk.TryGetInstanceExtension(instance, out KhrAndroidSurface extension))
                throw new InvalidOperationException("VK_KHR_android_surface could not be loaded.");
            using (extension) {
                var info = new AndroidSurfaceCreateInfoKHR { SType = StructureType.AndroidSurfaceCreateInfoKhr, Window = (nint*)window };
                VulkanProbe.Check(extension.CreateAndroidSurface(instance, &info, null, out var handle), "vkCreateAndroidSurfaceKHR");
                return handle;
            }
        }
    }

    [DllImport("libandroid.so")] private static extern nint ANativeWindow_fromSurface(nint env, nint surface);
    [DllImport("libandroid.so")] private static extern void ANativeWindow_release(nint window);
}
