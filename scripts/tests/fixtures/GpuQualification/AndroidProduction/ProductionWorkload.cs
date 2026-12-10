using Android.Views;
using Android.Widget;
using ModernFormsNext.WindowKit.Backend.Android;
using ModernFormsNext.WindowKit.Backend.Android.Rendering;
using ModernFormsNext.WindowKit.Platform;
using SkiaQualification;
using SkiaSharp;
using System.Drawing;

namespace ModernFormsNext.RenderingQualification;

internal sealed class WorkloadForm : Form
{
    internal CollectionView Items { get; }
    private readonly WorkloadArtwork artwork;

    private readonly Label? positionMarker;
    internal bool GeometryReuseVerified { get; private set; }

    internal WorkloadForm(bool verifyGeometry = false)
    {
        Items = Controls.Add(new CollectionView {
            Dock = DockStyle.Fill, ItemSize = new(280, 28), CacheItemCount = 2,
            ItemsSource = Enumerable.Range(0, 100_000).Select(i => $"Entry {i:D6}").ToArray()
        });
        artwork = Controls.Add(new WorkloadArtwork { Dock = DockStyle.Top, Height = 74 });
        Controls.Add(new Label {
            Dock = DockStyle.Top, Height = 116, Multiline = true, Font = new Font("sans-serif", 13),
            Text = string.Join("\n", TextCorpus.Cases.Take(8).Select(item => item.Text))
        });
        if (verifyGeometry)
        {
            var strip = Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 40 });
            positionMarker = strip.Controls.Add(new Label {
                Bounds = new(8, 8, 58, 24), BackColor = new(65, 49, 89), Text = "Move"
            });
        }
        var tree = Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 110 });
        for (int row = 0; row < 12; row++)
        {
            var band = tree.Controls.Add(new Panel { Bounds = new(0, 10 * row, 330, 16) });
            for (int column = 0; column < 16; column++)
                band.Controls.Add(new Label { Bounds = new(20 * column, 0, 19, 15), Text = (row + column).ToString() });
        }
    }

    internal void VerifyPositionOnlyMove()
    {
        if (GeometryReuseVerified || positionMarker is not { } marker)
            return;
        // The isolated app uses reflection to observe the framework's internal
        // bitmap state without extending the Android package's public API.
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic;
        var dirty = typeof(Control).GetProperty("NeedsPaint", flags)!;
        var getBuffer = typeof(Control).GetMethod("GetBackBuffer", flags)!;
        if ((bool)dirty.GetValue(marker)!)
            return;
        var bitmap = getBuffer.Invoke(marker, null);
        marker.Left += 96;
        if ((bool)dirty.GetValue(marker)! || !ReferenceEquals(bitmap, getBuffer.Invoke(marker, null)))
            throw new InvalidOperationException("The moved stock Label did not keep its clean bitmap.");
        GeometryReuseVerified = true;
    }

    internal void Step(int index)
    {
        Items.VerticalScrollProperties.Value += 56;
        artwork.Step = index;
        artwork.Invalidate();
    }
}

internal sealed class WorkloadArtwork : Control
{
    private readonly SKBitmap tile = new(24, 24);
    private readonly SKPaint paint;
    private readonly SKRoundRect clip = new(new(1, 1, 320, 72), 12);
    internal int Step { get; set; }

    internal WorkloadArtwork()
    {
        tile.Erase(new SKColor(213, 118, 46));
        using var shader = SKShader.CreateLinearGradient(new(0, 0), new(240, 62),
            [new SKColor(21, 84, 131), new SKColor(84, 190, 130)], null, SKShaderTileMode.Clamp);
        paint = new SKPaint { Shader = shader, IsAntialias = true };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var save = new SKAutoCanvasRestore(e.Canvas, true);
        e.Canvas.ClipRoundRect(clip, SKClipOperation.Intersect, true);
        e.Canvas.DrawRect(0, 0, 320, 72, paint);
        int offset = Step % 24;
        for (int index = 0; index < 12; index++)
            e.Canvas.DrawBitmap(tile, index * 25 + offset, 20, new SKSamplingOptions(SKFilterMode.Nearest));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { clip.Dispose(); paint.Dispose(); tile.Dispose(); }
        base.Dispose(disposing);
    }
}

internal sealed class InteractionForm : Form
{
    private readonly EditableFactory factory = new();
    private readonly NativeViewHost native;
    private readonly SKPaint marker = new() { Color = new SKColor(235, 98, 57) };

    internal InteractionForm()
    {
        Controls.Add(new WorkloadArtwork { Dock = DockStyle.Top, Height = 74 });
        Controls.Add(new TextBox { Bounds = new(12, 94, 210, 38), Text = "Framework input" });
        native = Controls.Add(new NativeViewHost { Bounds = new(12, 143, 210, 45), PeerFactory = factory });
    }

    internal bool Check(ProductionActivity activity, out object result)
    {
        var status = AndroidWindowKit.Current.GetWindowingDiagnostics().Windows.FirstOrDefault(w => w.Main);
        var view = factory.View;
        var site = factory.Site;
        var diagnostics = RenderingDiagnostics;
        bool ready = status is { PaintCount: > 0, Attached: true } && view?.IsAttachedToWindow == true &&
            site?.IsCurrent == true && diagnostics.ActiveMode.HasValue;
        var root = view?.Parent?.Parent as ViewGroup;
        int layer = -1, host = -1;
        if (root is not null)
            for (int index = 0; index < root.ChildCount; index++)
            {
                if (root.GetChildAt(index) is TextureView) layer = index;
                if (root.GetChildAt(index) is AndroidSkiaHostView) host = index;
            }
        result = new {
            diagnostics, status?.PaintCount, form = GetHashCode(), activity = activity.GetHashCode(),
            nativePeersCreated = factory.Created, width = ClientSize.Width, height = ClientSize.Height,
            nativeSize = new { view?.Width, view?.Height }, layer, host,
            clippedWidth = native.HostingDiagnostics.Placement.PixelClip.Width
        };
        return ready && host >= 0 && (diagnostics.ActiveMode == RenderingMode.Software ? layer == -1 : layer >= 0 && layer < host);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        // This marker is drawn directly into the platform frame, outside child control caches.
        e.Canvas.DrawRect(e.Info.Width - 144, 52, 100, 66, marker);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) marker.Dispose();
        base.Dispose(disposing);
    }

    private sealed class EditableFactory : INativeViewFactory
    {
        internal EditText? View { get; private set; }
        internal AndroidNativeViewSite? Site { get; private set; }
        internal int Created { get; private set; }
        public INativeViewPeer CreatePeer(INativeViewSite site)
        {
            Site = (AndroidNativeViewSite)site;
            View = new EditText(Site.Context) { Text = "Native input" };
            View.SetSingleLine(true);
            Created++;
            return new AndroidViewPeer(Site, View, ownsView: true);
        }
    }
}
