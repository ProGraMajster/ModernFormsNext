using System.Diagnostics;
using System.Drawing;
using System.Text.Json;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Views.InputMethods;
using Android.Widget;
using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit.Backend.Android.Rendering;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;
using IOPath = System.IO.Path;

namespace ModernFormsNext.GpuQualification;

[Instrumentation(Name = HostQualificationIdentity.Package + ".Runner",
    TargetPackage = HostQualificationIdentity.Package, FunctionalTest = true)]
public sealed class GaneshInstrumentation : Instrumentation
{
    private readonly List<string> checks = [];
    private readonly Stopwatch time = new();
    private string? fault;
    private bool deny, closeHost, pictureStress, pictureSoak;
    private readonly List<PictureSample> pictureSamples = [];
    private sealed record PictureSample(string Phase, int Revisions, int Session, long Generation, long PssKiB, double ElapsedSeconds);
    private string renderer = HostQualificationIdentity.DefaultRenderer;
    private string tag = "local";
    private const string LogTag = "MfnGaneshHost";

    public GaneshInstrumentation() { }
    public GaneshInstrumentation(nint handle, global::Android.Runtime.JniHandleOwnership ownership)
        : base(handle, ownership) { }

    public override void OnCreate(Bundle? arguments)
    {
        base.OnCreate(arguments);
        fault = arguments?.GetString("fault");
        deny = arguments?.GetString("deny") == "true";
        closeHost = arguments?.GetString("close-host") == "true";
        pictureSoak = arguments?.GetString("picture-soak") == "true";
        pictureStress = pictureSoak || arguments?.GetString("picture-stress") == "true";
        renderer = arguments?.GetString("renderer") ?? HostQualificationIdentity.DefaultRenderer;
        tag = arguments?.GetString("trial") ?? "local";
        Start();
    }

    public override void OnStart()
    {
        base.OnStart();
        using var outputs = new Bundle();
        bool passed = false;
        string? failure = null;
        time.Start();
        try {
            Require(tag.Length is > 0 and <= 72 && tag.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'), "Invalid trial name.");
            using var launch = LaunchIntent();
            StartActivitySync(launch);
            Wait(() => Ui(() => GaneshActivity.Current is { Resumed: true } && GaneshActivity.Form is not null), "activity-and-form");
            if (closeHost) {
                ExerciseHostClose();
            } else if (GaneshActivity.Fault == AndroidVulkanFault.Initialize) {
                WaitForPolicy();
            } else {
                Wait(() => Ui(() => Main.ExperimentalRenderingDiagnostics is { ActiveEngine: var activeEngine,
                    ActiveTechnology: GpuTechnology.Vulkan } && activeEngine == GaneshActivity.Engine), "requested-vulkan-framework-active");
                WaitPixel(() => Main.PointToScreen(new(8, 8)), GaneshForm.First, "first-composed-form-marker");
                WaitPixel(() => Center(Main.Picture), GaneshForm.ImageColor, "picturebox-color");
                if (GaneshActivity.Fault == AndroidVulkanFault.None) {
                    ExerciseControls();
                    if (GaneshActivity.Engine == GpuRenderingEngine.Graphite) ExercisePictureRevision();
                    ExerciseOverlay();
                    ExerciseLifecycle();
                    if (pictureStress) {
                        Require(GaneshActivity.Engine == GpuRenderingEngine.Graphite, "Picture stress requires Graphite.");
                        ExercisePictureStress();
                    }
                } else {
                    ExerciseFault();
                }
            }

            var finalWindow = Ui(() => GaneshActivity.Current);
            if (!closeHost && GaneshActivity.Fault == AndroidVulkanFault.None) {
                Ui(() => { Main.CloseDuringNextPaint(); return true; });
                Wait(() => Ui(() => Main.ClosedInPaint && Evidence.Aborted > 0),
                    "close-during-paint-retired-graphics-without-presentation");
            }
            Ui(() => {
                if (!Main.ClosedInPaint) Main.Close();
                finalWindow?.Finish();
                return true;
            });
            Wait(() => Ui(() => GaneshActivity.Current is null &&
                GaneshActivity.Evidence.Sessions == GaneshActivity.Evidence.Retirements.Count), "activity-and-surface-retired");
            ValidateRetirement();
            passed = true;
        }
        catch (Exception error) {
            failure = error.ToString();
            global::Android.Util.Log.Error(LogTag, failure);
            try { Ui(() => { GaneshActivity.Current?.Finish(); return true; }); } catch { }
        }
        finally {
            var evidence = GaneshActivity.Evidence;
            var json = JsonSerializer.Serialize(new {
                Passed = passed, Failure = failure, Fault = fault ?? "None", DenyFallback = deny, Renderer = renderer, CloseHost = closeHost,
                Model = Build.Model, Android = Build.VERSION.Release, Architecture = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString(),
                evidence?.Device, evidence?.DriverVersion, evidence?.DeviceApiVersion, evidence?.MaintenanceExtension, evidence?.Injected,
                evidence?.Frames, evidence?.Sessions, evidence?.Retirements, evidence?.Aborted, evidence?.UnexpectedRetirement,
                PictureSamples = pictureSamples, GraphiteCaches = evidence?.GraphiteCaches, Checks = checks
            }, new JsonSerializerOptions { WriteIndented = true });
            string dest = IOPath.Combine(TargetContext!.GetExternalFilesDir(null)!.AbsolutePath, tag + ".json");
            File.WriteAllText(dest, json);
            outputs.PutString("RESULT", passed ? "PASS" : "FAIL");
            outputs.PutString("RECEIPT", dest);
            if (failure is not null) outputs.PutString("ERROR", failure);
            Finish(passed ? Result.Ok : Result.Canceled, outputs);
        }
    }

    private static GaneshForm Main => GaneshActivity.Form ?? throw new InvalidOperationException("The qualification Form is unavailable.");
    private static GaneshActivity Current => GaneshActivity.Current ?? throw new InvalidOperationException("The qualification Activity is unavailable.");
    private static AndroidVulkanEvidence Evidence => GaneshActivity.Evidence;

    private Intent LaunchIntent()
    {
        var launch = new Intent(TargetContext!, typeof(GaneshActivity));
        launch.AddFlags(ActivityFlags.NewTask | ActivityFlags.ReorderToFront);
        launch.PutExtra("fault", fault);
        launch.PutExtra("deny", deny);
        launch.PutExtra("renderer", renderer);
        launch.PutExtra("picture-soak", pictureSoak);
        return launch;
    }

    private void ExerciseHostClose()
    {
        Wait(() => Ui(() => renderer switch {
            "software" => Main.RenderingDiagnostics.ActiveMode == RenderingMode.Software,
            "gles" => Main.RenderingDiagnostics.ActiveHardwareBackend == HardwareRenderingBackend.OpenGLES,
            _ => Main.ExperimentalRenderingDiagnostics is { ActiveEngine: var activeEngine,
                ActiveTechnology: GpuTechnology.Vulkan } && activeEngine == GaneshActivity.Engine
        }), "requested-host-renderer-active");
        WaitPixel(() => Main.PointToScreen(new(8, 8)), GaneshForm.First, "host-close-preflight-pixels");
        Wait(() => Ui(() => Main.Factory.View is { IsAttachedToWindow: true }), "host-close-native-peer-attached");
        var handles = Ui(() => (peer: Main.Factory.View!, root: (FrameLayout)Host().Parent!,
            container: (FrameLayout)Host().Parent!.Parent!));
        Ui(() => {
            var owner = Current;
            Main.CloseDuringNextPaint(owner.DisposeHostDuringPaint);
            return true;
        });
        Wait(() => Ui(() => Main.ClosedInPaint && handles.peer.Handle == IntPtr.Zero
            && handles.root.Handle == IntPtr.Zero && handles.container.Handle == IntPtr.Zero),
            "repeated-host-dispose-retired-native-hierarchy");
        if (renderer is "vulkan" or "graphite")
            Check(Ui(() => Evidence.Aborted == 1), "host-close-discarded-the-borrowed-vulkan-image");
    }

    private void ExerciseControls()
    {
        ulong label = LabelRegion();
        Tap(() => Center(Main.UpdateButton));
        Wait(() => Ui(() => Main.Clicks == 1 && Main.Status.Text == "Updated after native tap"), "button-click-and-label-change");
        WaitPixel(() => Main.PointToScreen(new(8, 8)), GaneshForm.Second, "updated-composed-marker");
        Wait(() => LabelRegion() != label, "updated-label-pixels");

        Tap(() => Center(Main.Editor));
        Wait(() => Ui(() => Main.Editor.Focused && Host().HasFocus), "textbox-native-focus");
        Ui(() => {
            var view = Host();
            var imm = (InputMethodManager)Current.GetSystemService(Context.InputMethodService)!;
            imm.ShowSoftInput(view, ShowFlags.Implicit);
            return true;
        });
        Wait(() => Ui(() => Host().RootWindowInsets?.IsVisible(WindowInsets.Type.Ime()) == true), "real-soft-keyboard-visible");
        Check(Ui(() => {
            using var info = new EditorInfo();
            var connection = Host().OnCreateInputConnection(info)!;
            return connection.SetComposingText("vul", 1) && connection.CommitText("vulkan", 1) && Main.Editor.Text == "vulkan";
        }), "ime-composition-and-commit-via-canonical-connection");
        Ui(() => {
            var view = Host();
            var imm = (InputMethodManager)Current.GetSystemService(Context.InputMethodService)!;
            imm.HideSoftInputFromWindow(view.WindowToken, HideSoftInputFlags.None);
            return true;
        });
        Wait(() => Ui(() => Host().RootWindowInsets?.IsVisible(WindowInsets.Type.Ime()) != true), "keyboard-hidden");

        int initial = Ui(() => Main.Items.RealizedRange.StartIndex);
        Drag(() => Main.Items.PointToScreen(new(Main.Items.ScaledWidth / 2, Main.Items.ScaledHeight - 14)),
            () => Main.Items.PointToScreen(new(Main.Items.ScaledWidth / 2, 14)));
        Wait(() => Ui(() => Main.Items.RealizedRange.StartIndex > initial), "native-drag-scrolls-collection-viewport");
        Check(Ui(() => Main.Items.RealizedRange.Count < 1000), "virtualized-collection-stays-bounded");
        for (int step = 0; step < 3; step++) {
            Ui(() => { Main.Moving.Left += 34; return true; });
            WaitPixel(() => Center(Main.Moving), GaneshForm.Second, "panel-animation-step-" + step);
        }
    }

    private void ExercisePictureRevision()
    {
        Ui(() => { Main.UpdatePicture(GaneshForm.PopupColor); return true; });
        WaitPixel(() => Center(Main.Picture), GaneshForm.PopupColor, "picture-revision-refreshes-graphite-texture");
        Ui(() => { Main.UpdatePicture(GaneshForm.ImageColor); return true; });
        WaitPixel(() => Center(Main.Picture), GaneshForm.ImageColor, "original-picture-restored-after-graphite-revision");
    }

    private void ExercisePictureStress()
    {
        // Cross the provider's 256-entry bound on one generation, then repeat
        // image replacement on two successors without changing the recorder API.
        var picture = Ui(() => Main.Picture);
        var original = Ui(() => picture.Image);
        var container = Ui(() => (FrameLayout)Host().Parent!.Parent!);
        var originalLayout = Ui(() => container.LayoutParameters);
        SKBitmap? previous = null;
        int revisions = 0;
        var stressTime = Stopwatch.StartNew();

        int[] blocks = pictureSoak ? [288, 288, 288, 288, 288, 288, 288, 288] : [288, 96, 96];
        void Sample(string phase)
        {
            var frame = Ui(() => Evidence.Frames[^1]);
            pictureSamples.Add(new(phase, revisions, frame.Session, frame.Generation, global::Android.OS.Debug.Pss,
                stressTime.Elapsed.TotalSeconds));
        }

        Sample("before-revisions");
        try {
            foreach (int block in blocks) {
                var generation = Ui(() => Evidence.Frames[^1]);
                for (int step = 0; step < block; step++) {
                    int revision = revisions + 1;
                    var color = new SKColor((byte)revision, (byte)(revision >> 8), 211);
                    int edge = pictureSoak ? 96 : 32;
                    var next = new SKBitmap(edge, edge);
                    next.Erase(color);
                    var frameCount = Ui(() => {
                        int count = Evidence.Frames.Count;
                        picture.Image = next;
                        return count;
                    });
                    previous?.Dispose();
                    previous = next;
                    Wait(() => Ui(() => Evidence.Frames.Count > frameCount &&
                        Evidence.Frames[^1].Session == generation.Session &&
                        Evidence.Frames[^1].Generation == generation.Generation),
                        "picture-stress-present-" + revision, intervalMilliseconds: 12);
                    if (step % 32 == 31)
                        WaitPixel(() => Center(picture), color, "picture-stress-composed-" + revision);
                    revisions++;
                    if (step % 96 == 95) Sample("image-revisions");
                }

                bool restore = revisions == (pictureSoak ? 2304 : 480);
                Ui(() => {
                    container.LayoutParameters = restore ? originalLayout :
                        new FrameLayout.LayoutParams(container.Width - 16, container.Height - 24);
                    return true;
                });
                Wait(() => Ui(() => Evidence.Frames[^1].Generation > generation.Generation &&
                    Evidence.Frames[^1].Session == generation.Session), "picture-stress-successor-" + revisions);
                Sample("successor-generation");
            }
        }
        finally {
            Ui(() => {
                picture.Image = original;
                container.LayoutParameters = originalLayout;
                return true;
            });
            previous?.Dispose();
        }
        WaitPixel(() => Center(picture), GaneshForm.ImageColor, "picture-stress-original-restored");
        if (pictureSoak) {
            Sample("idle-start");
            for (int slice = 0; slice < 3; slice++) {
                Thread.Sleep(10_000);
                Sample("idle");
            }
            var completed = Ui(() => Evidence.GraphiteCaches.ToArray());
            Check(completed.Any(c => c.Evictions > 0) &&
                completed.All(c => c.PeakEntries <= 256 && c.EntriesAfterDispose == 0),
                "graphite-provider-eviction-and-recorder-release");
        }
    }

    private void ExerciseOverlay()
    {
        Wait(() => Ui(() => Main.Factory.View is { IsAttachedToWindow: true, Width: > 0 }), "native-peer-attached");
        Check(Ui(() => {
            var root = (ViewGroup)Host().Parent!;
            var nativeBand = Main.Factory.View!.Parent as View;
            return root.GetChildAt(0) is TextureView && root.IndexOfChild(Host()) > 0 && nativeBand is not null &&
                root.IndexOfChild(nativeBand) > root.IndexOfChild(Host());
        }), "native-view-stacked-above-the-framework-and-vulkan-drawable");
        Point sample = Ui(() => Main.NativeHost.PointToScreen(new(Main.NativeHost.ScaledWidth - 14, 14)));
        WaitPixel(() => sample, GaneshForm.NativeColor, "native-peer-composed-pixel");

        var originalClip = Ui(() => Main.NativeHost.HostingDiagnostics.Placement.PixelClip);
        Ui(() => { Main.NativePanel.VerticalScrollProperties.Value = 29; return true; });
        Wait(() => Ui(() => Main.NativeHost.HostingDiagnostics.Placement.PixelClip.Height < originalClip.Height &&
            Main.Factory.Site!.Container.ClipBounds is { } clip && clip.Height() < originalClip.Height),
            "native-view-logical-and-compositor-clip");
        Ui(() => { Main.NativePanel.VerticalScrollProperties.Value = 0; return true; });

        var popup = Ui(() => Main.OpenQualificationPopup());
        try {
            Wait(() => Ui(() => popup.Visible && popup.RenderingDiagnostics.ActiveMode == RenderingMode.Software), "framework-popup-presented");
            WaitPixel(() => popup.PointToScreen(new(16, 16)), GaneshForm.PopupColor, "framework-popup-composed-above-main");
        }
        finally { Ui(() => { popup.Close(); return true; }); }
        WaitPixel(() => Main.PointToScreen(new(8, 8)), GaneshForm.Second, "main-revealed-after-popup");
    }

    private void ExerciseLifecycle()
    {
        var oldHost = Ui(() => Current);
        var root = Ui(() => (FrameLayout)Host().Parent!);
        var container = Ui(() => (FrameLayout)root.Parent!);
        var originalLayout = Ui(() => container.LayoutParameters);
        int sessionBefore = Ui(() => Evidence.Sessions);
        var before = Ui(() => Evidence.Frames[^1]);
        Ui(() => { container.LayoutParameters = new FrameLayout.LayoutParams(container.Width - 32, container.Height - 40); return true; });
        Wait(() => Ui(() => Evidence.Frames[^1].Generation > before.Generation &&
            Evidence.Frames[^1].Width != before.Width && Evidence.Sessions == sessionBefore), "real-resize-reuses-vulkan-device");
        WaitPixel(() => Main.PointToScreen(new(8, 8)), GaneshForm.Second, "resized-form-pixels");

        Ui(() => {
            container.LayoutParameters = new FrameLayout.LayoutParams(0, 0);
            root.LayoutParameters = new FrameLayout.LayoutParams(0, 0);
            return true;
        });
        Wait(() => Ui(() => Host().Width == 0 || Host().Height == 0), "native-zero-area");
        int pausedAt = Ui(() => Evidence.Frames.Count);
        Thread.Sleep(180);
        Check(Ui(() => pausedAt == Evidence.Frames.Count), "zero-area-produced-no-presents");
        Ui(() => { container.LayoutParameters = originalLayout; Main.Invalidate(); return true; });
        Wait(() => Ui(() => Evidence.Frames.Count > pausedAt), "restored-positive-area");
        WaitPixel(() => Main.PointToScreen(new(8, 8)), GaneshForm.Second, "restored-form-pixels");

        Ui(() => { Current.RequestedOrientation = ScreenOrientation.Landscape; return true; });
        Wait(() => Ui(() => Current.Resources!.Configuration!.Orientation == global::Android.Content.Res.Orientation.Landscape &&
            Evidence.Frames[^1].Width > Evidence.Frames[^1].Height), "orientation-config-and-vulkan-extent");
        Ui(() => { Current.RequestedOrientation = ScreenOrientation.Portrait; return true; });
        Wait(() => Ui(() => Current.Resources!.Configuration!.Orientation == global::Android.Content.Res.Orientation.Portrait &&
            Evidence.Frames[^1].Height > Evidence.Frames[^1].Width), "portrait-config-and-vulkan-extent");

        using (var shell = UiAutomation!.ExecuteShellCommand("input keyevent KEYCODE_HOME")) { }
        Wait(() => Ui(() => !oldHost.Resumed), "native-home-paused-activity");
        int backgroundFrames = Ui(() => Evidence.Frames.Count);
        Thread.Sleep(180);
        Check(Ui(() => Evidence.Frames.Count == backgroundFrames), "no-vulkan-presents-in-background");
        using var launch = LaunchIntent();
        TargetContext!.StartActivity(launch);
        Wait(() => Ui(() => GaneshActivity.Current is { Resumed: true } && Evidence.Frames.Count > backgroundFrames), "foreground-reacquires-presentation");
        WaitPixel(() => Main.PointToScreen(new(8, 8)), GaneshForm.Second, "foreground-form-pixels");

        var sameForm = Ui(() => Main);
        oldHost = Ui(() => Current);
        int previousSessions = Ui(() => Evidence.Sessions);
        Ui(() => { oldHost.Recreate(); return true; });
        Wait(() => Ui(() => GaneshActivity.Current is { Resumed: true } next && !ReferenceEquals(next, oldHost) &&
            Evidence.Sessions > previousSessions && Evidence.Frames[^1].Session == Evidence.Sessions),
            "activity-recreation-reattaches-new-anativewindow");
        Check(Ui(() => ReferenceEquals(Main, sameForm) && Main.Editor.Text == "vulkan" &&
            Main.Clicks == 1 && Main.Factory.Creations >= 2), "recreation-preserves-form-data-and-rebinds-native-peer");
        WaitPixel(() => Main.PointToScreen(new(8, 8)), GaneshForm.Second, "recreated-form-pixels");
    }

    private void ExerciseFault()
    {
        Tap(() => Center(Main.UpdateButton));
        WaitPixel(() => Main.PointToScreen(new(8, 8)), GaneshForm.Second, "pre-fault-render");
        Tap(() => Center(Main.Editor));
        Wait(() => Ui(() => Main.Editor.Focused), "pre-fault-textbox-focused");
        Check(Ui(() => {
            using var info = new EditorInfo();
            return Host().OnCreateInputConnection(info)!.CommitText("preserved", 1) && Main.Editor.Text == "preserved";
        }), "pre-fault-text-value");
        Ui(() => {
            var view = Host();
            var imm = (InputMethodManager)Current.GetSystemService(Context.InputMethodService)!;
            imm.HideSoftInputFromWindow(view.WindowToken, HideSoftInputFlags.None);
            return true;
        });
        Wait(() => Ui(() => Host().RootWindowInsets?.IsVisible(WindowInsets.Type.Ime()) != true), "pre-fault-keyboard-hidden");
        Ui(() => {
            Evidence.Armed = true;
            if (GaneshActivity.Fault == AndroidVulkanFault.Recreate) {
                var container = (FrameLayout)Host().Parent!.Parent!;
                container.LayoutParameters = new FrameLayout.LayoutParams(container.Width - 32, container.Height - 40);
            }
            Main.Invalidate();
            return true;
        });
        WaitForPolicy();
        Check(Ui(() => Main.Clicks == 1 && Main.Editor.Text == "preserved" && Main.Editor.Focused),
            "renderer-transition-preserved-control-data-and-focus");
        if (!deny) {
            Tap(() => Center(Main.UpdateButton));
            Wait(() => Ui(() => Main.Clicks == 2), "software-preserved-native-input");
        }
    }

    private void WaitForPolicy()
    {
        int expected = GaneshActivity.Fault is AndroidVulkanFault.SurfaceLost or AndroidVulkanFault.DeviceLost ? 2 : 1;
        Wait(() => Ui(() => Evidence.Injected == expected &&
            Main.ExperimentalRenderingDiagnostics is { ActiveEngine: null, ActiveTechnology: null,
                FailureReason: not RenderingFailureReason.None } &&
            (deny ? Main.RenderingDiagnostics.ActiveMode is null : Main.RenderingDiagnostics.ActiveMode == RenderingMode.Software)),
            deny ? "fallback-denied" : "software-active");
        if (!deny) {
            WaitPixel(() => Main.PointToScreen(new(8, 8)), Ui(() => Main.Marker), "software-composed-marker");
            WaitPixel(() => Center(Main.Picture), GaneshForm.ImageColor, "software-composed-picturebox");
        }
    }

    private void ValidateRetirement()
    {
        Check(!Evidence.HasUnresolvedSession && Evidence.UnexpectedRetirement is null &&
            Evidence.Retirements.All(r => r.Created == r.Destroyed && r.ValidationErrors == 0 && !r.Unresolved),
            "all-vulkan-retirement-and-validation-checks");
        if (GaneshActivity.Engine == GpuRenderingEngine.Graphite) {
            Check(Evidence.Frames.All(f => f.Start is null && f.End is null), "graphite-engine-owns-mutable-image-state");
            if (!closeHost && GaneshActivity.Fault == AndroidVulkanFault.None)
                Check(Evidence.Sessions >= 2 && Evidence.Frames.Count > 10, "graphite-native-surface-generations");
            return;
        }

        Check(Evidence.Frames.All(f => f.Start is { } start &&
            f.End is { Layout: (uint)Silk.NET.Vulkan.ImageLayout.PresentSrcKhr } end &&
            start.QueueFamily == end.QueueFamily &&
            start.Layout is (uint)Silk.NET.Vulkan.ImageLayout.Undefined or (uint)Silk.NET.Vulkan.ImageLayout.PresentSrcKhr),
            "actual-image-layout-and-single-family");
        if (!closeHost && GaneshActivity.Fault == AndroidVulkanFault.None)
            Check(Evidence.Frames.Any(f => f.ExplicitState) && Evidence.Frames.Any(f => !f.ExplicitState) &&
                Evidence.Sessions >= 2, "both-ganesh-present-paths-and-native-surface-generations");
    }

    private void WaitPixel(Func<Point> point, SKColor color, string label)
    {
        var expected = new global::Android.Graphics.Color(color.Red, color.Green, color.Blue).ToArgb() & 0xFFFFFF;
        int actual = -1;
        Wait(() => {
            var pixel = Ui(point);
            using var bitmap = UiAutomation!.TakeScreenshot();
            if (bitmap is null || pixel.X < 0 || pixel.Y < 0 || pixel.X >= bitmap.Width || pixel.Y >= bitmap.Height) return false;
            actual = bitmap.GetPixel(pixel.X, pixel.Y) & 0xFFFFFF;
            return actual == expected;
        }, label, () => $"Expected #{expected:X6}, observed #{actual:X6}");
    }

    private ulong LabelRegion()
    {
        var geometry = Ui(() => (origin: Main.Status.PointToScreen(Point.Empty), width: Main.Status.ScaledWidth,
            height: Main.Status.ScaledHeight));
        var (origin, width, height) = geometry;
        using var bitmap = UiAutomation!.TakeScreenshot()!;
        ulong hash = 14695981039346656037;
        for (int y = 0; y < height; y += 3)
            for (int x = 0; x < width; x += 3)
                hash = unchecked((hash ^ (uint)bitmap.GetPixel(origin.X + x, origin.Y + y)) * 1099511628211);
        return hash;
    }

    private static Point Center(Control control) =>
        control.PointToScreen(new(control.ScaledWidth / 2, control.ScaledHeight / 2));

    private static AndroidSkiaHostView Host() =>
        FindHost((ViewGroup)Current.Window!.DecorView!) ?? throw new InvalidOperationException("The Android input host is unavailable.");

    private static AndroidSkiaHostView? FindHost(ViewGroup group)
    {
        for (int i = 0; i < group.ChildCount; i++) {
            var view = group.GetChildAt(i);
            if (view is AndroidSkiaHostView host) return host;
            if (view is ViewGroup children && FindHost(children) is { } found) return found;
        }
        return null;
    }

    private void Tap(Func<Point> resolve)
    {
        var point = Ui(resolve);
        long now = SystemClock.UptimeMillis();
        SendTouch(now, MotionEventActions.Down, point);
        SendTouch(now, MotionEventActions.Up, point);
    }

    private void Drag(Func<Point> from, Func<Point> to)
    {
        var first = Ui(from);
        var last = Ui(to);
        long now = SystemClock.UptimeMillis();
        SendTouch(now, MotionEventActions.Down, first);
        for (int step = 1; step <= 8; step++) {
            Thread.Sleep(20);
            SendTouch(now, MotionEventActions.Move, new(first.X, first.Y + (last.Y - first.Y) * step / 8));
        }
        SendTouch(now, MotionEventActions.Up, last);
    }

    private void SendTouch(long start, MotionEventActions action, Point point)
    {
        using var touch = MotionEvent.Obtain(start, SystemClock.UptimeMillis(), action, point.X, point.Y, 0)!;
        touch.SetSource(InputSourceType.Touchscreen);
        SendPointerSync(touch);
    }

    private T Ui<T>(Func<T> action)
    {
        T result = default!;
        Exception? error = null;
        RunOnMainSync(() => {
            try { result = action(); }
            catch (Exception failed) { error = failed; }
        });
        if (error is not null) throw new InvalidOperationException(error.Message, error);
        return result;
    }

    private void Wait(Func<bool> ready, string label, Func<string>? details = null, int intervalMilliseconds = 100)
    {
        var attempt = Stopwatch.StartNew();
        do {
            if (ready()) { checks.Add(label); return; }
            Thread.Sleep(intervalMilliseconds);
        } while (attempt.Elapsed < TimeSpan.FromSeconds(7) &&
            time.Elapsed < TimeSpan.FromSeconds(pictureSoak ? 280 : pictureStress ? 90 : 34));
        var diagnostic = Ui(() => GaneshActivity.Form?.ExperimentalRenderingDiagnostics);
        throw new TimeoutException($"{label}. {details?.Invoke()} {diagnostic}");
    }

    private void Check(bool success, string label)
    {
        Require(success, label);
        checks.Add(label);
    }

    private static void Require(bool success, string label)
    {
        if (!success) throw new InvalidOperationException(label);
    }
}
