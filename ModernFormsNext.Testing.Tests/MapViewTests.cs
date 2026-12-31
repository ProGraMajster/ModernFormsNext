using System.Collections.Concurrent;
using System.Drawing;
using ControlGallery.Panels;
using ModernFormsNext.Accessibility;
using ModernFormsNext.WindowKit.Input;
using SkiaSharp;
using Xunit;
using PersistentSurface = ModernFormsNext.Testing.Tests.HighDpiRegressionTests.PersistentSurface;

namespace ModernFormsNext.Testing.Tests;

public sealed class MapViewTests
{
    [Fact]
    public void MercatorWorldEdgesQuarterWorldAndDateLineFit()
    {
        using var host = ModernFormsTestHost.Create();
        using var map = new MapView { Size = new(256, 256), Zoom = 0 };
        Assert.Null(map.Provider);
        Assert.Equal(new PointF(0, 0), map.ToClient(new(85.0511287798066, 180)));
        Assert.Equal(new PointF(128, 256), map.ToClient(new(-85.0511287798066, 0)));
        Assert.Equal(new PointF(192, 64), map.ToClient(new(66.51326044311186, 90)));
        Assert.Equal(-180, map.FromClient(new(256, 128)).Longitude);
        Assert.Equal(85.0511287798066, map.FromClient(new(128, -1)).Latitude, 10);
        Assert.False(map.FitToMarkers());
        Assert.False(map.FitBounds([default], 128));
        Assert.True(map.FitBounds([new(0, 179), new(0, -179)], 0));
        Assert.Equal(180, Math.Abs(map.Center.Longitude), 8);
        Assert.Equal(Math.Log2(180), map.Zoom, 8);
        Assert.Equal(0, map.ToClient(new(0, 179)).X, 3);
        Assert.Equal(256, map.ToClient(new(0, -179)).X, 3);
        map.MaximumZoom = 8;
        Assert.True(map.FitBounds([new(10, 20), new(10, 20)]));
        Assert.Equal(8, map.Zoom);
        map.PanLatitudeLimit = 5;
        Assert.Equal(5, map.Center.Latitude);
        map.PanBy(0, 1e6);
        Assert.Equal(-5, map.Center.Latitude);
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapPoint(90, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapPoint(0, -181));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapPoint(double.NaN, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => map.Zoom = double.PositiveInfinity);
        Assert.Throws<ArgumentOutOfRangeException>(() => map.MinimumZoom = 9);
        Assert.Throws<ArgumentOutOfRangeException>(() => map.FromClient(new(float.NaN, 1)));
        Assert.Equal("MapPoint", new MapPoint(12.3456, -70).ToString());
        Assert.Equal("MapTile", new MapTile(12, 1234, 456, MapStyle.Dark).ToString());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1.375)]
    [InlineData(2.25)]
    public void AnchoredZoomSelectionCancellationAndRetainedPixels(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var map = new MapView { Zoom = 1, Dock = DockStyle.Fill };
        var window = host.Show(map, new TestViewport(400, 300, scale));
        map.ZoomAt(2, new(264, 150));
        Assert.Equal(22.5, map.Center.Longitude, 9);
        Assert.Equal(45, map.FromClient(new(264, 150)).Longitude, 9);
        map.Markers.Add(new("a", new(0, 22.5), "Pier", "Board here", "Ferry"));
        map.Markers.Add(new("b", new(0, 45), "Quay"));
        Assert.Throws<ArgumentException>(() => map.Markers.Add(new("a", default, "Duplicate")));
        var peer = map.AccessibilityObject.GetChild(0)!;
        Assert.Equal("Board here", peer.Description);
        Assert.Equal("Pier", peer.Name);
        var p = new Point(200, 150);
        window.Input.Touch(1, ControlSurfacePointerAction.Down, p);
        window.Input.Touch(1, ControlSurfacePointerAction.Cancel, p);
        window.Input.Touch(1, ControlSurfacePointerAction.Up, p);
        Assert.Null(map.SelectedMarkerId);
        window.Input.Click(p);
        Assert.Equal("a", map.SelectedMarkerId);
        Assert.True(map.Focused);
        Assert.True(window.Input.PressKey(Keys.PageDown));
        Assert.Equal("b", map.SelectedMarkerId);
        int overlays = 0;
        map.PaintOverlay += (_, e) => { overlays++; e.Canvas.DrawColor(SKColors.Navy); };
        using var surface = new PersistentSurface(window);
        surface.PaintFull();
        Assert.Equal(SKColors.Navy, surface.Bitmap.GetPixel((int)(10 * scale), (int)(10 * scale)));
        var first = surface.Bitmap.Bytes;
        window.Backend.ConsumePendingInvalidations();
        Assert.True(peer.PerformAction(AccessibleActions.Invoke));
        Assert.Same(peer, map.AccessibilityObject.GetSelected());
        surface.Paint(window.Backend.PendingInvalidationRegion!.Value);
        byte[] retained = surface.Bitmap.Bytes;
        Assert.False(first.SequenceEqual(retained));
        map.Invalidate();
        surface.PaintFull();
        Assert.Equal(retained, surface.Bitmap.Bytes);
        Assert.True(overlays >= 3);
        map.Enabled = false;
        Assert.False(peer.PerformAction(AccessibleActions.Invoke));
        map.Enabled = true;
        var old = map.Markers["a"];
        map.Markers.Remove("a");
        map.Markers.Add(old);
        Assert.Null(map.SelectedMarkerId);
        Assert.False(peer.PerformAction(AccessibleActions.Invoke));
        Assert.NotSame(peer, map.AccessibilityObject.GetChild(1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AncestorDetachRetiresQueuedImageAndMarkerBeforeReattachment(bool queued)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var container = root.Controls.Add(new Panel { Dock = DockStyle.Fill });
        var source = new PendingSource();
        var map = container.Controls.Add(new MapView { Dock = DockStyle.Fill, Provider = source, Zoom = 0 });
        map.Markers.Add(new("a", default, "Pier"));
        var window = host.Show(root, 240, 200);
        using var surface = new PersistentSurface(window);
        surface.PaintFull();
        var peer = map.AccessibilityObject.GetChild(0)!;
        Assert.True(SpinWait.SpinUntil(() => source.Requests.Count == 1, 5000));
        host.Dispatcher.Drain();
        var request = source.Requests.Single();
        var image = queued ? request.Return(SKColors.Red) : null;
        if (queued) Assert.True(SpinWait.SpinUntil(() => host.Dispatcher.PendingWorkCount > 0, 5000));
        root.Controls.Remove(container);
        if (queued) Assert.Equal(IntPtr.Zero, image!.Handle);
        else Assert.True(request.Token.IsCancellationRequested);
        map.Provider = null;
        root.Controls.Add(container);
        image ??= request.Return(SKColors.Red);
        Assert.True(SpinWait.SpinUntil(() => image.Handle == IntPtr.Zero, 5000));
        host.Dispatcher.Drain();
        Assert.False(peer.PerformAction(AccessibleActions.Invoke));
        Assert.True(map.AccessibilityObject.GetChild(0)!.PerformAction(AccessibleActions.Invoke));
        Assert.Equal("a", map.SelectedMarkerId);
        surface.PaintFull();
        Assert.NotEqual(SKColors.Red, surface.Bitmap.GetPixel(60, 60));
    }

    [Fact]
    public void KeyboardAndWheelUseLogicalStepsAndReentrantRemovalCancelsTap()
    {
        using var host = ModernFormsTestHost.Create();
        var map = new MapView { Dock = DockStyle.Fill, Zoom = 1 };
        var window = host.Show(map, new TestViewport(400, 300, 2.25));
        var marker = new MapMarker("a", default, "Pier");
        map.Markers.Add(marker);
        map.MouseUp += (_, _) => { map.Markers.Clear(); map.Markers.Add(marker); };
        window.Input.Click(new Point(200, 150));
        Assert.Null(map.SelectedMarkerId);
        window.Input.Wheel(new Point(264, 150), new Point(0, 120));
        Assert.Equal(2, map.Zoom);
        Assert.Equal(22.5, map.Center.Longitude, 6);
        window.Input.PressKey(Keys.Right);
        Assert.Equal(39.375, map.Center.Longitude, 6);
        window.Input.PressKey(Keys.Subtract);
        Assert.Equal(1, map.Zoom);
        window.Input.PressKey(Keys.PageUp);
        Assert.Equal("a", map.SelectedMarkerId);
        window.Input.PressKey(Keys.Escape);
        Assert.Null(map.SelectedMarkerId);
    }

    [Fact]
    public void MountedGalleryFitsBothPinsAndChangesPalette()
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new MapViewPanel();
        var window = host.Show(panel, 600, 420);
        window.LayoutUntilStable();
        var map = panel.Controls.OfType<MapView>().Single();
        var bar = panel.Controls.OfType<Panel>().Single();
        Assert.True(map.Top >= bar.Bottom);
        Assert.True(map.Width > 300 && map.Height > 150);
        Assert.Equal("dock", map.SelectedMarkerId);
        window.Input.Click(bar.Controls.OfType<Button>().Single(b => b.Text == "Fit pins"));
        Assert.Equal(180, Math.Abs(map.Center.Longitude), 8);
        Assert.Equal(map.Width - 48, map.ToClient(new(0, -179)).X, 2);
        window.Input.Click(bar.Controls.OfType<Button>().Single(b => b.Text == "Palette"));
        Assert.Equal(MapStyle.Dark, map.MapStyle);
        Assert.Equal(MapCapabilities.Offline, map.Provider!.Capabilities);
        using var frame = window.CaptureRenderedSnapshot();
        Assert.Equal("Synthetic map", map.Attribution);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CacheRespectsSourcePolicyAndEvictsBeforeExceedingBudget(bool cache)
    {
        using var host = ModernFormsTestHost.Create();
        var source = new PendingSource { AllowMemoryCache = cache };
        var map = new MapView { Provider = source, Dock = DockStyle.Fill, Zoom = 8 };
        var window = host.Show(map, 200, 180);
        using var surface = new PersistentSurface(window);
        var images = new List<SKBitmap>();
        // At each integer tile boundary this viewport straddles four distinct tiles.
        for (int i = 0; i < 17; i++)
        {
            surface.PaintFull();
            Assert.True(SpinWait.SpinUntil(() =>
            {
                host.Dispatcher.Drain();
                return source.Requests.Count == (i + 1) * 4;
            }, 5000));
            foreach (var request in source.Requests.TakeLast(4))
                images.Add(request.Return(SKColors.Green));
            Assert.True(SpinWait.SpinUntil(() =>
            {
                host.Dispatcher.Drain();
                surface.PaintFull();
                return surface.Bitmap.GetPixel(30, 30) == SKColors.Green
                    && surface.Bitmap.GetPixel(150, 30) == SKColors.Green
                    && surface.Bitmap.GetPixel(30, 120) == SKColors.Green
                    && surface.Bitmap.GetPixel(150, 120) == SKColors.Green;
            }, 5000));
            int retained = images.Count(image => image.Handle != IntPtr.Zero);
            Assert.InRange(retained, 4, cache ? 64 : 4);
            map.PanBy(512, 0);
            if (!cache) Assert.All(images, image => Assert.Equal(IntPtr.Zero, image.Handle));
        }
        map.Provider = null;
        Assert.All(images, image => Assert.Equal(IntPtr.Zero, image.Handle));
    }

    [Fact]
    public void NonCooperativeWorkIsBoundedAndLateImagesCannotReplaceNewSource()
    {
        using var host = ModernFormsTestHost.Create();
        var slow = new PendingSource();
        var map = new MapView { Provider = slow, Dock = DockStyle.Fill };
        var window = host.Show(map, 400, 300);
        using var surface = new PersistentSurface(window);
        surface.PaintFull();
        Wait(() => slow.Requests.Count == 4);
        var next = new PendingSource();
        for (int i = 0; i < 50; i++)
        {
            map.PanBy(30, 0);
            map.Provider = i % 2 == 0 ? slow : next;
            surface.PaintFull();
        }
        Assert.Equal(4, slow.Requests.Count);
        Assert.Empty(next.Requests);
        Assert.All(slow.Requests, r => Assert.True(r.Token.IsCancellationRequested));
        map.Center = default;
        map.Zoom = 0;
        surface.PaintFull();
        var stale = slow.Requests.Select(r => r.Return(SKColors.Red)).ToArray();
        Wait(() => stale.All(b => b.Handle == IntPtr.Zero) && next.Requests.Count == 1);
        var accepted = next.Requests.Single().Return(SKColors.Green);
        Wait(() => { surface.PaintFull(); return surface.Bitmap.GetPixel(200, 150) == SKColors.Green; });
        map.Visible = false;
        Assert.Equal(IntPtr.Zero, accepted.Handle);
        map.Visible = true;
        surface.PaintFull();
        Wait(() => next.Requests.Count == 2);
        next.Requests.Last().Task.SetException(new IOException("synthetic-secret"));
        Wait(() => host.Dispatcher.PendingWorkCount > 0, drain: false);
        host.Dispatcher.Drain();
        map.ReloadTiles();
        surface.PaintFull();
        Wait(() => next.Requests.Count == 3);
        var invalid = next.Requests.Last().Return(SKColors.Red, 257);
        Wait(() => invalid.Handle == IntPtr.Zero);
        map.ReloadTiles();
        surface.PaintFull();
        Wait(() => next.Requests.Count == 4);
        map.Dispose();
        var late = next.Requests.Last().Return(SKColors.Red);
        Wait(() => late.Handle == IntPtr.Zero, drain: false);
        host.Dispatcher.Drain();
        Assert.Empty(host.Dispatcher.UnhandledExceptions);

        void Wait(Func<bool> condition, bool drain = true)
            => Assert.True(SpinWait.SpinUntil(() =>
            {
                if (drain) host.Dispatcher.Drain();
                return condition();
            }, TimeSpan.FromSeconds(5)));
    }

    private sealed class PendingSource : IMapProvider
    {
        public string Attribution => "Offline";
        public bool AllowMemoryCache { get; init; } = true;
        public MapCapabilities Capabilities => MapCapabilities.Offline;
        internal readonly ConcurrentQueue<Pending> Requests = new();
        public ValueTask<SKBitmap?> LoadTileAsync(MapTile tile, CancellationToken cancellationToken)
        {
            var request = new Pending(cancellationToken);
            Requests.Enqueue(request);
            return new(request.Task.Task);
        }
    }

    private sealed class Pending(CancellationToken token)
    {
        internal CancellationToken Token => token;
        internal readonly TaskCompletionSource<SKBitmap?> Task = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal SKBitmap Return(SKColor color, int size = 256)
        {
            var image = new SKBitmap(size, size, SKColorType.Bgra8888, SKAlphaType.Premul);
            image.Erase(color);
            Task.SetResult(image);
            return image;
        }
    }
}
