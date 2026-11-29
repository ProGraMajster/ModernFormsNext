using Stopwatch = System.Diagnostics.Stopwatch;
using System.Runtime.InteropServices;
using System.Text.Json;
using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Java.Interop;
using SkiaSharp;

namespace ModernFormsNext.GpuQualification;

[Activity(Name = "com.modernformsnext.gpuqualification.QualificationActivity", Exported = true)]
public sealed class QualificationActivity : Activity, ISurfaceHolderCallback, Choreographer.IFrameCallback
{
    private const string LogTag = "MfnGpuQualification";
    private const int Warmup = 60;
    private const int SampleCount = 100;
    private static int nextEpoch;
    private readonly List<FrameSample> samples = new(SampleCount);
    private ISurfaceHolder? holder;
    private AndroidTarget? target;
    private QualificationScene? scene;
    private bool resumed, callbackPending, surfaceAvailable, failed;
    private (int Width, int Height) size;
    private int steps, epoch;
    private double initMs, firstDrawMs;
    private ProcessSample start;
    private string mode = "";
    private string trial = "";
    private long? previousCallback;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        mode = Intent?.GetStringExtra("renderer") ?? "egl";
        trial = Intent?.GetStringExtra("trial") ?? "android";
        if (mode is not ("egl" or "software") || trial.Length > 40 ||
            trial.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-'))
        {
            Finish();
            return;
        }
        Window?.AddFlags(WindowManagerFlags.KeepScreenOn);
        var view = new SurfaceView(this);
        holder = view.Holder;
        holder?.SetFormat(Android.Graphics.Format.Rgba8888);
        holder?.AddCallback(this);
        SetContentView(view);
        Android.Util.Log.Info(LogTag, $"created {mode}");
    }

    protected override void OnResume()
    {
        base.OnResume();
        resumed = true;
        TryStart();
    }

    protected override void OnPause()
    {
        resumed = false;
        Retire("pause");
        base.OnPause();
    }

    protected override void OnDestroy()
    {
        holder?.RemoveCallback(this);
        Retire("destroy");
        base.OnDestroy();
    }

    public void SurfaceCreated(ISurfaceHolder holder)
    {
        surfaceAvailable = true;
        Android.Util.Log.Info(LogTag, "surface created");
    }

    public void SurfaceChanged(ISurfaceHolder holder, Android.Graphics.Format format, int width, int height)
    {
        if (size != (width, height)) Retire("geometry changed");
        size = (width, height);
        TryStart();
    }

    public void SurfaceDestroyed(ISurfaceHolder holder)
    {
        surfaceAvailable = false;
        size = default;
        Retire("surface destroyed");
    }

    private void TryStart()
    {
        if (!resumed || failed || !surfaceAvailable || target is not null ||
            size is not { Width: > 0, Height: > 0 } || holder?.Surface is not { IsValid: true }) return;

        try
        {
            epoch = ++nextEpoch;
            long began = Stopwatch.GetTimestamp();
            target = new(holder, size.Width, size.Height, mode == "egl");
            initMs = Stopwatch.GetElapsedTime(began).TotalMilliseconds;
            scene = new QualificationScene(340);
            steps = 0;
            samples.Clear();
            previousCallback = null;
            Android.Util.Log.Info(LogTag, $"target {epoch} {target.Renderer} {size.Width}x{size.Height} owner={System.Environment.CurrentManagedThreadId}");
            Schedule();
        }
        catch (Exception error)
        {
            Fail(error);
        }
    }

    private void Schedule()
    {
        if (callbackPending) return;
        callbackPending = true;
        Choreographer.Instance!.PostFrameCallback(this);
    }

    public void DoFrame(long frameTimeNanos)
    {
        callbackPending = false;
        if (target is not { } current || !resumed || !surfaceAvailable) return;

        try
        {
            if (steps == Warmup) start = ProcessSample.Capture();
            long began = Stopwatch.GetTimestamp();
            scene!.Draw(current.Surface.Canvas, size.Width, size.Height, steps);
            var drawMs = Stopwatch.GetElapsedTime(began).TotalMilliseconds;
            if (steps == 0) QualificationScene.VerifyTarget(current.Surface);
            began = Stopwatch.GetTimestamp();
            current.Submit();
            var submitMs = Stopwatch.GetElapsedTime(began).TotalMilliseconds;
            began = Stopwatch.GetTimestamp();
            current.Present();
            var presentMs = Stopwatch.GetElapsedTime(began).TotalMilliseconds;
            if (steps == 0) firstDrawMs = drawMs + submitMs + presentMs;
            if (steps >= Warmup)
                samples.Add(new(drawMs, submitMs, presentMs,
                    previousCallback is { } prior ? (frameTimeNanos - prior) / 1_000_000d : null));
            previousCallback = frameTimeNanos;
            if (++steps < Warmup + SampleCount) Schedule();
            else WriteResult(current);
        }
        catch (Exception error)
        {
            if (error is EglFailure { ContextLost: true }) current.Abandon();
            Fail(error);
        }
    }

    private void WriteResult(AndroidTarget current)
    {
        current.Finish();
        var end = ProcessSample.Capture();
        string directory = GetExternalFilesDir(null)!.AbsolutePath;
        string output = System.IO.Path.Combine(directory, $"{trial}-{mode}-{size.Width}x{size.Height}.json");
        File.WriteAllText(output + ".tmp", JsonSerializer.Serialize(new
        {
            mode, trial, epoch, size = new { size.Width, size.Height }, ownerThread = System.Environment.CurrentManagedThreadId,
            runtime = RuntimeInformation.FrameworkDescription, skiaNative = SkiaSharpVersion.Native.ToString(),
            apiLevel = (int)Build.VERSION.SdkInt, model = Build.Model, renderer = current.Renderer, version = current.Version,
            swapIntervalOneAccepted = current.SwapIntervalAccepted, displayHz = OperatingSystem.IsAndroidVersionAtLeast(30) ? Display?.RefreshRate : null,
            initMs, firstDrawMs, proof = "opaque marker from the target before native submission",
            warmup = Warmup, samples, cpuMs = end.CpuMs - start.CpuMs, wallMs = Stopwatch.GetElapsedTime(start.At, end.At).TotalMilliseconds,
            start, end, resourceCacheBytes = current.CacheBytes, vram = "unavailable",
            gpuExecution = "unavailable", compositorPresentation = "unobserved", physicalScanout = "unobserved"
        }, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
        File.Move(output + ".tmp", output, overwrite: true);
        Android.Util.Log.Info(LogTag, $"complete {trial} {mode} {epoch} {size.Width}x{size.Height}");
        if (Intent?.GetBooleanExtra("rotate", false) == true && size.Width < size.Height)
            RequestedOrientation = ScreenOrientation.Landscape;
    }

    private void Fail(Exception error)
    {
        failed = true;
        Android.Util.Log.Error(LogTag, error.ToString());
        Retire("failure");
    }

    private void Retire(string reason)
    {
        if (callbackPending)
        {
            Choreographer.Instance!.RemoveFrameCallback(this);
            callbackPending = false;
        }
        if (target is not null) Android.Util.Log.Info(LogTag, $"retire {epoch} {reason}");
        scene?.Dispose();
        target?.Dispose();
        scene = null;
        target = null;
    }

    private sealed record FrameSample(double DrawMs, double SubmitCpuMs, double PresentCallMs, double? CallbackIntervalMs);
    private readonly record struct ProcessSample(long At, double CpuMs, long WorkingSet, long ManagedBytes)
    {
        internal static ProcessSample Capture()
        {
            using var process = System.Diagnostics.Process.GetCurrentProcess();
            return new(Stopwatch.GetTimestamp(), process.TotalProcessorTime.TotalMilliseconds,
                process.WorkingSet64, GC.GetTotalAllocatedBytes(precise: true));
        }
    }
}

/// <summary>Owns the fixture presentation backing on the Android main Looper.</summary>
internal sealed class AndroidTarget : IDisposable
{
    private readonly ISurfaceHolder holder;
    private readonly int width, height;
    private readonly EglWindowContext? native;
    private readonly GlTarget? gpu;
    private readonly SKSurface? raster;
    private readonly SKBitmap? skBitmap;
    private readonly Android.Graphics.Bitmap? bitmap;
    private readonly int[]? pixels;
    private readonly nint window, egl, gles;
    private bool disposed;

    internal AndroidTarget(ISurfaceHolder holder, int width, int height, bool useGpu)
    {
        this.holder = holder;
        this.width = width;
        this.height = height;
        try
        {
            if (useGpu)
            {
                window = ANativeWindow_fromSurface(JniEnvironment.EnvironmentPointer, holder.Surface!.Handle);
                if (window == 0) throw new InvalidOperationException("The surface has no native window.");
                egl = NativeLibrary.Load("libEGL.so");
                gles = NativeLibrary.Load("libGLESv2.so");
                native = new(name => Export(egl, name), name => Export(gles, name), window, angle: false);
                gpu = new(native.Resolve, gles: true);
                gpu.Resize(width, height);
                SwapIntervalAccepted = native.SetSwapInterval(1);
                return;
            }

            skBitmap = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Opaque);
            raster = SKSurface.Create(skBitmap.Info, skBitmap.GetPixels(), skBitmap.RowBytes);
            bitmap = Android.Graphics.Bitmap.CreateBitmap(width, height, Android.Graphics.Bitmap.Config.Argb8888!);
            pixels = new int[width * height];
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal SKSurface Surface => gpu?.Surface ?? raster!;
    internal string Renderer => gpu?.Renderer ?? "Skia raster";
    internal string? Version => gpu?.Version;
    internal long? CacheBytes => gpu?.CacheBytes;
    internal bool SwapIntervalAccepted { get; }
    internal void Submit() { if (gpu is not null) gpu.Submit(); else Surface.Flush(); }
    internal void Finish() => gpu?.Finish();
    internal void Abandon() => gpu?.Abandon();

    internal void Present()
    {
        if (native is not null)
        {
            native.Present();
            return;
        }
        Marshal.Copy(skBitmap!.GetPixels(), pixels!, 0, pixels!.Length);
        bitmap!.SetPixels(pixels!, 0, width, 0, 0, width, height);
        var canvas = holder.LockCanvas() ?? throw new InvalidOperationException("The raster presentation surface is unavailable.");
        try { canvas.DrawBitmap(bitmap, 0f, 0f, null); }
        finally { holder.UnlockCanvasAndPost(canvas); }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        raster?.Dispose();
        skBitmap?.Dispose();
        bitmap?.Dispose();
        gpu?.Dispose();
        native?.Dispose();
        if (gles != 0) NativeLibrary.Free(gles);
        if (egl != 0) NativeLibrary.Free(egl);
        if (window != 0) ANativeWindow_release(window);
    }

    private static nint Export(nint lib, string name) => NativeLibrary.TryGetExport(lib, name, out nint addr) ? addr : 0;

    [DllImport("libandroid.so")] private static extern nint ANativeWindow_fromSurface(nint env, nint surface);
    [DllImport("libandroid.so")] private static extern void ANativeWindow_release(nint window);
}
