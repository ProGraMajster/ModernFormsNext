using System.Runtime.InteropServices;
using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Runtime;
using Android.Views;

namespace ModernFormsNext.GpuQualification;

/// <summary>Hosts the isolated WSI experiment on a single native SurfaceView.</summary>
[Activity(Name = "com.modernformsnext.vulkanwsiprobe.WsiActivity", Exported = true, LaunchMode = LaunchMode.SingleTask,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout,
    Theme = "@android:style/Theme.Material.NoActionBar.Fullscreen")]
public sealed class WsiActivity : Activity, ISurfaceHolderCallback
{
    // One retained session per isolated process. A lifecycle callback never
    // creates a new Vulkan owner after the present proof becomes unavailable.
    private static (AndroidWsiProbe Probe, nint Window)? quarantine;
    private static int activityCount;
    private Handler? handler;
    private Java.Lang.Runnable? tick;
    private ISurfaceHolder? holder;
    private AndroidWsiProbe? probe;
    private nint window;
    private int width, height, activityNumber;
    private bool maintenance, paused = true, resized, recreated, finishing, resize;
    private bool doRecreate, keepOpen, rotate;

    protected override void OnCreate(Bundle? state)
    {
        base.OnCreate(state);
        Window?.AddFlags(WindowManagerFlags.KeepScreenOn);
        activityNumber = ++activityCount;
        maintenance = Intent?.GetBooleanExtra("maintenance", false) == true;
        rotate = Intent?.GetBooleanExtra("rotate", false) == true;
        resize = rotate || Intent?.GetBooleanExtra("resize", false) == true;
        doRecreate = Intent?.GetBooleanExtra("recreate", false) == true;
        keepOpen = Intent?.GetBooleanExtra("keepOpen", false) == true;
        recreated = state?.GetBoolean("recreated") == true;
        handler = new Handler(Looper.MainLooper!);
        tick = new Java.Lang.Runnable(Pump);
        AndroidWsiProbe.Log("activity", new { Number = activityNumber, Build.Model, Build.Manufacturer,
            Build.Fingerprint, Sdk = (int)Build.VERSION.SdkInt, Maintenance = maintenance, Recreated = recreated });
        var display = new SurfaceView(this);
        holder = display.Holder!;
        holder.AddCallback(this);
        SetContentView(display);
    }

    protected override void OnSaveInstanceState(Bundle outState)
    {
        outState.PutBoolean("recreated", recreated);
        base.OnSaveInstanceState(outState);
    }

    protected override void OnResume()
    {
        base.OnResume();
        paused = false;
        AndroidWsiProbe.Log("resume", new { Number = activityNumber, Quarantined = quarantine.HasValue });
        Schedule();
    }

    protected override void OnPause()
    {
        paused = true;
        handler?.RemoveCallbacks(tick!);
        AndroidWsiProbe.Log("pause", new { Number = activityNumber });
        base.OnPause();
    }

    protected override void OnDestroy()
    {
        holder?.RemoveCallback(this);
        Retire();
        tick?.Dispose();
        handler?.Dispose();
        handler = null;
        base.OnDestroy();
    }

    void ISurfaceHolderCallback.SurfaceCreated(ISurfaceHolder holder) =>
        AndroidWsiProbe.Log("surface-created", new { Number = activityNumber });

    void ISurfaceHolderCallback.SurfaceChanged(ISurfaceHolder holder, Android.Graphics.Format format, int newWidth, int newHeight)
    {
        width = newWidth;
        height = newHeight;
        AndroidWsiProbe.Log("surface-changed", new { Number = activityNumber, width, height });
        if (width <= 0 || height <= 0 || quarantine.HasValue || holder.Surface is not { IsValid: true } surface) return;
        try {
            if (probe is null) {
                window = ANativeWindowFromSurface(JNIEnv.Handle, surface.Handle);
                if (window == 0) throw new InvalidOperationException("The Android surface has no native window.");
                probe = new AndroidWsiProbe(window, maintenance);
            }
            Schedule();
        }
        catch (Exception error) { StopOnFailure(error); }
    }

    void ISurfaceHolderCallback.SurfaceDestroyed(ISurfaceHolder holder)
    {
        Retire();
        AndroidWsiProbe.Log("surface-destroyed", new { Number = activityNumber, Quarantined = quarantine.HasValue });
    }

    private void Schedule()
    {
        if (handler is null || paused || finishing || probe is null) return;
        handler.RemoveCallbacks(tick!);
        handler.PostDelayed(tick!, 12);
    }

    private void Pump()
    {
        if (paused || finishing || probe is not { } current) return;
        try {
            current.Step(width, height);
            if (resize && !resized && current.Presents >= 12) {
                resized = true;
                if (rotate) RequestedOrientation = width < height ? ScreenOrientation.Landscape : ScreenOrientation.Portrait;
                else holder!.SetFixedSize(width * 3 / 4, height * 3 / 4);
                AndroidWsiProbe.Log("resize-request", new { Number = activityNumber, current.Presents, Rotate = rotate });
            }
            bool reachedTarget = current.Presents >= 30 && (!resize || current.RecreatedAndRetired > 0);
            if (resize && current.Presents >= 100 && current.RecreatedAndRetired == 0)
                throw new InvalidOperationException("The attempted native resize did not retire an old generation.");
            if (reachedTarget && current.IsSettled) {
                if (doRecreate && !recreated) {
                    recreated = true;
                    finishing = true;
                    Recreate();
                    return;
                }
                if (!keepOpen) {
                    finishing = true;
                    Finish();
                    return;
                }
            }
            Schedule();
        }
        catch (Exception error) { StopOnFailure(error); }
    }

    private void StopOnFailure(Exception error)
    {
        Android.Util.Log.Error("MfnWsiProbe", error.ToString());
        Retire();
        finishing = true;
        Finish();
    }

    private void Retire()
    {
        handler?.RemoveCallbacks(tick!);
        if (probe is { } current && !current.Close()) quarantine = (current, window);
        else if (window != 0) ANativeWindowRelease(window);
        probe = null;
        window = 0;
    }

    [DllImport("libandroid.so", EntryPoint = "ANativeWindow_fromSurface")]
    private static extern nint ANativeWindowFromSurface(nint environment, nint surface);

    [DllImport("libandroid.so", EntryPoint = "ANativeWindow_release")]
    private static extern void ANativeWindowRelease(nint nativeWindow);
}
