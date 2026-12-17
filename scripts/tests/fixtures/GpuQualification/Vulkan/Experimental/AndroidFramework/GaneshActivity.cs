using Android.App;
using Android.Content;
using Android.Content.Res;
using Android.OS;
using Android.Views;
using Android.Widget;
using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit.Backend.Android;
using ModernFormsNext.WindowKit.Backend.Android.Rendering;
using ModernFormsNext.WindowKit.Backend.Android.Windowing;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;
using Mfn = ModernFormsNext.Application;

namespace ModernFormsNext.GpuQualification;

internal static class HostQualificationIdentity
{
#if GRAPHITE_HOST_QUALIFICATION
    internal const string Package = "com.modernformsnext.graphitevulkanframework";
    internal const string DefaultRenderer = "graphite";
#else
    internal const string Package = "com.modernformsnext.ganeshvulkanframework";
    internal const string DefaultRenderer = "vulkan";
#endif
}

[Activity(Name = HostQualificationIdentity.Package + ".GaneshActivity", MainLauncher = true, Exported = true,
    Theme = "@android:style/Theme.Material.Light.NoActionBar",
    ConfigurationChanges = global::Android.Content.PM.ConfigChanges.Orientation |
        global::Android.Content.PM.ConfigChanges.ScreenSize | global::Android.Content.PM.ConfigChanges.Density)]
public sealed class GaneshActivity : Activity
{
    internal static GaneshActivity? Current { get; private set; }
    internal static AndroidVulkanEvidence Evidence { get; private set; } = null!;
    internal static AndroidVulkanFault Fault { get; private set; }
    internal static bool DenyFallback { get; private set; }
    internal static string Renderer { get; private set; } = HostQualificationIdentity.DefaultRenderer;
    internal static GpuRenderingEngine Engine => Renderer == "graphite" ? GpuRenderingEngine.Graphite : GpuRenderingEngine.Ganesh;
    internal static GaneshForm? Form { get; private set; }
    internal bool Resumed { get; private set; }
    private AndroidActivityHost? host;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        if (Evidence is null) {
            Fault = Enum.TryParse(Intent?.GetStringExtra("fault"), true, out AndroidVulkanFault fault) && Enum.IsDefined(fault)
                ? fault : AndroidVulkanFault.None;
            DenyFallback = Intent?.GetBooleanExtra("deny", false) == true;
            Renderer = Intent?.GetStringExtra("renderer") ?? HostQualificationIdentity.DefaultRenderer;
            Evidence = new(Fault) {
                CaptureGraphiteCache = Intent?.GetBooleanExtra("picture-soak", false) == true
            };
            AndroidWindowKit.Initialize(new AndroidWindowKitOptions(this));
        }
        Current = this;
        Window?.AddFlags(WindowManagerFlags.KeepScreenOn);
        host = new AndroidActivityHost(this, savedInstanceState,
            (root, view, isCurrent) => new AndroidVulkanDrawable(root, view, isCurrent, Evidence, Engine));

        if (!host.BeginStartup()) return;
        var selection = new ExperimentalGpuSelection(Engine, GpuTechnology.Vulkan,
            window => window.TryGetFeature(typeof(IGpuRenderTargetProvider)) as IGpuRenderTargetProvider);
        IRenderingBackend backend = Renderer switch {
            "software" => new SoftwareRenderingBackend(new RenderingSelection(RenderingMode.Software)),
            "gles" => new GpuRenderingBackend(new RenderingSelection(RenderingMode.Hardware, HardwareRenderingBackend.OpenGLES)),
            "vulkan" or "graphite" => new GpuRenderingBackend(new RenderingSelection(RenderingMode.Hardware,
                FallbackPolicy: DenyFallback ? RenderingFallbackPolicy.Disabled : RenderingFallbackPolicy.Software), selection),
            _ => throw new ArgumentException("Unknown qualification renderer.")
        };
        Form = new GaneshForm(backend);
        Mfn.Run(Form);
    }

    internal void DisposeHostDuringPaint()
    {
        var current = host ?? throw new InvalidOperationException("The qualification Activity has no host.");
        current.Dispose();
        current.Dispose();
        host = null;
    }

    protected override void OnStart() { base.OnStart(); host?.Start(); }
    protected override void OnResume() { base.OnResume(); host?.Resume(); Resumed = true; }
    protected override void OnPause() { Resumed = false; try { host?.Pause(); } finally { base.OnPause(); } }
    protected override void OnStop() { try { host?.Stop(); } finally { base.OnStop(); } }
    public override void OnWindowFocusChanged(bool hasFocus) { base.OnWindowFocusChanged(hasFocus); host?.WindowFocusChanged(hasFocus); }
    public override void OnConfigurationChanged(Configuration configuration) { base.OnConfigurationChanged(configuration); host?.ConfigurationChanged(); }
    public override void OnBackPressed() { if (host?.HandleBack() != true) Finish(); }

    protected override void OnDestroy()
    {
        var previous = host;
        host = null;
        if (ReferenceEquals(Current, this)) Current = null;
        try { previous?.Dispose(); } finally { base.OnDestroy(); }
    }
}

internal sealed class GaneshForm : Form
{
    internal static readonly SKColor First = new(238, 70, 32);
    internal static readonly SKColor Second = new(38, 208, 120);
    internal static readonly SKColor ImageColor = new(44, 104, 237);
    internal static readonly SKColor NativeColor = new(42, 196, 179);
    internal static readonly SKColor PopupColor = new(227, 87, 181);
    internal readonly Button UpdateButton;
    internal readonly Label Status;
    internal readonly TextBox Editor;
    internal readonly PictureBox Picture;
    internal readonly CollectionView Items;
    internal readonly Panel Moving;
    internal readonly Panel NativePanel;
    internal readonly NativeViewHost NativeHost;
    internal readonly ProbeNativeFactory Factory = new();
    internal int Clicks { get; private set; }
    internal SKColor Marker => Clicks == 0 ? First : Second;
    private readonly SKBitmap tile = new(16, 16);
    private readonly SKPaint marker = new();
    private bool closeInPaint;
    private Action? beforeCloseInPaint;
    internal bool ClosedInPaint { get; private set; }

    internal void CloseDuringNextPaint(Action? beforeClose = null)
    {
        beforeCloseInPaint = beforeClose;
        closeInPaint = true;
        Invalidate();
    }

    internal GaneshForm(IRenderingBackend backend) : base(backend)
    {
        Text = $"{GaneshActivity.Engine} Vulkan qualification";
        UseSystemDecorations = true;
        UpdateButton = Controls.Add(new Button { Bounds = new(10, 25, 110, 40), Text = "Update" });
        Editor = Controls.Add(new TextBox { Bounds = new(130, 25, 170, 40) });
        Status = Controls.Add(new Label { Bounds = new(10, 67, 200, 30), Text = "Ready", ForeColor = SKColors.Black });
        tile.Erase(ImageColor);
        Picture = Controls.Add(new PictureBox {
            Bounds = new(310, 27, 38, 38), Image = tile, SizeMode = PictureBoxSizeMode.StretchImage
        });
        Moving = Controls.Add(new Panel { Bounds = new(14, 105, 26, 22), BackColor = Second });
        NativePanel = Controls.Add(new Panel { Bounds = new(10, 146, 205, 64), BackColor = new(51, 65, 87), AutoScroll = true });
        NativeHost = NativePanel.Controls.Add(new NativeViewHost {
            Bounds = new(13, 16, 168, 45), PeerFactory = Factory
        });
        NativePanel.Controls.Add(new Control { Bounds = new(1, 150, 8, 8) });
        Items = Controls.Add(new CollectionView {
            Bounds = new(10, 232, 320, 104), ItemSize = new(300, 28),
            ItemsSource = Enumerable.Range(0, 1000).Select(i => $"Item {i:D4}").ToArray()
        });

        UpdateButton.Click += (_, _) => {
            Clicks++;
            Status.Text = "Updated after native tap";
            Invalidate();
        };
    }

    internal void UpdatePicture(SKColor color)
    {
        tile.Erase(color);
        Picture.Invalidate();
    }

    internal PopupWindow OpenQualificationPopup()
    {
        var popup = new QualificationPopup(this) { Size = new(88, 55), IsPassive = true };
        popup.HideOnParentDeactivation = false;
        popup.Show(PointToScreen(new(0, 0)));
        return popup;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        marker.Color = Marker;
        e.Canvas.DrawRect(e.LogicalToDeviceUnits(2), e.LogicalToDeviceUnits(2),
            e.LogicalToDeviceUnits(14), e.LogicalToDeviceUnits(14), marker);
        if (!closeInPaint) return;
        closeInPaint = false;
        ClosedInPaint = true;
        var beforeClose = beforeCloseInPaint;
        beforeCloseInPaint = null;
        beforeClose?.Invoke();
        Close();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) { marker.Dispose(); tile.Dispose(); }
    }

    private sealed class QualificationPopup(Form owner) : PopupWindow(owner)
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using var paint = new SKPaint { Color = PopupColor };
            e.Canvas.DrawRect(0, 0, e.Info.Width, e.Info.Height, paint);
        }
    }

    internal sealed class ProbeNativeFactory : INativeViewFactory
    {
        internal EditText? View { get; private set; }
        internal AndroidNativeViewSite? Site { get; private set; }
        internal int Creations { get; private set; }

        public INativeViewPeer CreatePeer(INativeViewSite site)
        {
            Site = (AndroidNativeViewSite)site;
            View = new EditText(Site.Context) { Text = "Native view" };
            View.SetSingleLine(true);
            View.SetBackgroundColor(new global::Android.Graphics.Color(NativeColor.Red, NativeColor.Green, NativeColor.Blue));
            Creations++;
            return new AndroidViewPeer(Site, View, ownsView: true);
        }
    }
}
