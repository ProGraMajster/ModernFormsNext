using System.Drawing;
using System.Reflection;
using ModernFormsNext.Accessibility;
using ModernFormsNext.WindowKit.Backend;
using ModernFormsNext.WindowKit.Input;
using ModernFormsNext.WindowKit.Threading;
using SkiaSharp;
using Xunit;
using PersistentSurface = ModernFormsNext.Testing.Tests.HighDpiRegressionTests.PersistentSurface;

namespace ModernFormsNext.Testing.Tests;

public sealed class MapViewLifetimeTests
{
    [Fact]
    public void SecondaryWindowButtonDoesNotEndPrimaryMapTap()
    {
        using var host = ModernFormsTestHost.Create();
        var map = new MapView();
        map.Markers.Add(new("a", default, "Pier"));
        var input = host.Show(map, 240, 200).Input;
        var point = new Point(120, 100);
        input.PointerDown(point);
        input.PointerDown(point, MouseButtons.Right);
        input.PointerUp(point, MouseButtons.Right);
        Assert.True(map.Capture);
        Assert.Null(map.SelectedMarkerId);
        input.PointerUp(point);
        Assert.False(map.Capture);
        Assert.Equal("a", map.SelectedMarkerId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WindowReleaseAfterRetirementCannotActivateSibling(bool hide)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var map = root.Controls.Add(new MapView { Size = new(240, 200) });
        map.Markers.Add(new("a", default, "Pier"));
        var sibling = root.Controls.Add(new Button { Bounds = new(260, 40, 100, 80) });
        int clicks = 0, releases = 0;
        sibling.Click += (_, _) => clicks++;
        sibling.MouseUp += (_, _) => releases++;
        var input = host.Show(root, 400, 300).Input;
        input.PointerDown(new(120, 100));
        Assert.True(map.Capture);
        if (hide) map.Visible = false;
        else map.Markers.Clear();
        Assert.False(map.Capture);
        input.PointerUp(new(310, 80));
        Assert.Equal((0, 0), (clicks, releases));
        input.Click(sibling);
        Assert.Equal((1, 1), (clicks, releases));
    }

    [Fact]
    public void DateLineAnchorAndExtremeWorldMultiplesRemainFinite()
    {
        using var host = ModernFormsTestHost.Create();
        using var map = new MapView { Size = new(512, 256), Center = new(0, 179), Zoom = 0 };
        // 32 logical pixels is 45 degrees at level zero, then 11.25 at level two.
        map.ZoomAt(2, new(288, 128));
        Assert.Equal(-147.25, map.Center.Longitude, 8);
        Assert.Equal(-136, map.FromClient(new(288, 128)).Longitude, 8);
        map.Zoom = double.MaxValue;
        Assert.Equal(22, map.Zoom);
        map.PanBy(double.MaxValue, -double.MaxValue);
        Assert.Equal(-147.25, map.Center.Longitude, 8);
        Assert.Equal(85.0511287798066, map.Center.Latitude, 10);
        map.Zoom = -double.MaxValue;
        Assert.Equal(0, map.Zoom);
        map.PanBy(-double.MaxValue, double.MaxValue);
        Assert.Equal(-147.25, map.Center.Longitude, 8);
        Assert.Equal(-85.0511287798066, map.Center.Latitude, 10);
    }

    [Fact]
    public void RetiredPeerDoesNotKeepBorrowedPinOrIconAlive()
    {
        using var host = ModernFormsTestHost.Create();
        var map = new MapView();
        host.Show(map, 300, 180);
        var (peer, pin, icon) = Remove(map);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(pin.IsAlive);
        Assert.False(icon.IsAlive);
        Assert.Null(peer.Name);
        GC.KeepAlive(map);

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static (AccessibleObject, WeakReference, WeakReference) Remove(MapView map)
        {
            using var image = new SKBitmap(16, 16);
            var item = new MapMarker("a", default, "Pier", icon: image);
            map.Markers.Add(item);
            var peer = map.AccessibilityObject.GetChild(0)!;
            map.Markers.Clear();
            Assert.NotEqual(IntPtr.Zero, image.Handle);
            return (peer, new WeakReference(item), new WeakReference(image));
        }
    }

    [Theory]
    [InlineData("hide")]
    [InlineData("disable")]
    [InlineData("move")]
    public void RetiredTouchCannotClickReplacementOrNewOwner(string operation)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var map = root.Controls.Add(new MapView { Size = new(240, 200) });
        map.Markers.Add(new("a", default, "Pier"));
        int clicks = 0;
        map.Click += (_, _) => clicks++;
        var input = host.Show(root, 400, 300).Input;
        var p = new Point(120, 100);
        input.Touch(1, ControlSurfacePointerAction.Down, p);
        Assert.True(map.Capture);
        switch (operation)
        {
            case "hide": map.Visible = false; map.Visible = true; break;
            case "disable": map.Enabled = false; map.Enabled = true; break;
            case "move": root.Controls.Remove(map); root.Controls.Add(map); break;
        }
        Assert.False(map.Capture);
        input.Touch(2, ControlSurfacePointerAction.Down, p);
        input.Touch(1, ControlSurfacePointerAction.Up, p);
        Assert.Equal(0, clicks);
        Assert.True(map.Capture);
        input.Touch(2, ControlSurfacePointerAction.Up, p);
        Assert.Equal("a", map.SelectedMarkerId);
        Assert.Equal(1, clicks);
    }

    [Theory]
    [InlineData("move")]
    [InlineData("up")]
    [InlineData("selection")]
    public void ThrowingObserverReleasesOnlyFailedContactAndPreservesException(string stage)
    {
        using var host = ModernFormsTestHost.Create();
        var map = new MapView { Dock = DockStyle.Fill };
        map.Markers.Add(new("a", default, "Pier"));
        var window = host.Show(map, 400, 300);
        var p = new Point(200, 150);
        var failure = new InvalidOperationException();
        bool first = true;
        void Fail(string name)
        {
            if (name != stage || !first) return;
            first = false;
            map.Markers.Clear();
            map.Markers.Add(new("a", default, "Replacement"));
            throw failure;
        }
        map.MouseMove += (_, _) => Fail("move");
        map.MouseUp += (_, _) => Fail("up");
        map.SelectionChanged += (_, _) => Fail("selection");
        window.Input.Touch(1, ControlSurfacePointerAction.Down, p);
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => window.Input.Touch(1,
            stage == "move" ? ControlSurfacePointerAction.Move : ControlSurfacePointerAction.Up, p)));
        Assert.False(map.Capture);
        Assert.Null(map.SelectedMarkerId);
        window.Input.Touch(2, ControlSurfacePointerAction.Down, p);
        window.Input.Touch(1, ControlSurfacePointerAction.Up, p);
        Assert.True(map.Capture);
        window.Input.Touch(2, ControlSurfacePointerAction.Up, p);
        Assert.Equal("a", map.SelectedMarkerId);
    }

    [Fact]
    public void SeparatePointerRouteSurvivesMarkerRetirementAndStaleRelease()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var map = root.Controls.Add(new MapView { Size = new(240, 200) });
        map.Markers.Add(new("a", default, "Pier"));
        var other = root.Controls.Add(new Button { Bounds = new(260, 40, 100, 80) });
        int clicks = 0;
        other.Click += (_, _) => clicks++;
        var input = host.Show(root, 400, 300).Input;
        input.Touch(1, ControlSurfacePointerAction.Down, new(120, 100));
        input.Touch(2, ControlSurfacePointerAction.Down, new(300, 80));
        Assert.True(map.Capture);
        Assert.True(other.Capture);
        map.Markers.Clear();
        Assert.False(map.Capture);
        Assert.True(other.Capture);
        input.Touch(1, ControlSurfacePointerAction.Up, new(300, 80));
        Assert.Equal(0, clicks);
        input.Touch(2, ControlSurfacePointerAction.Up, new(300, 80));
        Assert.Equal(1, clicks);
        Assert.False(other.Capture);
    }

    [Fact]
    public void ThrowingOverlayCannotLeakCanvasStateAndNextFrameRecovers()
    {
        using var host = ModernFormsTestHost.Create();
        var map = new MapView();
        host.Show(map, 240, 180);
        using var bitmap = new SKBitmap(240, 180);
        using var canvas = new SKCanvas(bitmap);
        int saves = canvas.SaveCount;
        var failure = new InvalidOperationException();
        map.PaintOverlay += Throw;
        void Paint() => map.RaisePaint(new PaintEventArgs(bitmap.Info, canvas, 1), true);
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(Paint));
        Assert.Equal(saves, canvas.SaveCount);
        map.PaintOverlay -= Throw;
        map.PaintOverlay += (_, e) => e.Canvas.DrawColor(SKColors.Navy);
        Paint();
        Assert.Equal(SKColors.Navy, bitmap.GetPixel(120, 90));
        Assert.Equal(saves, canvas.SaveCount);

        void Throw(object? sender, PaintEventArgs e)
        {
            e.Canvas.Save();
            e.Canvas.Translate(500, 500);
            throw failure;
        }
    }

    [Fact]
    public void LargeCreditAndMarkerUseSameClippedDeviceBounds()
    {
        using var host = ModernFormsTestHost.Create();
        var map = new MapView { Dock = DockStyle.Fill, Provider = new SchematicMapProvider() };
        var window = host.Show(map, new TestViewport(128, 240, 1.375));
        map.Style.FontSize = 26;
        map.PaintOverlay += (_, e) => e.Canvas.DrawColor(SKColors.Navy);
        using var surface = new PersistentSurface(window);
        surface.PaintFull();
        int edge = Enumerable.Range(0, surface.Bitmap.Height).Last(y => surface.Bitmap.GetPixel(8, y) == SKColors.Navy) + 1;
        Assert.InRange(edge, 80, surface.Bitmap.Height - 30);
        var point = map.FromClient(new(64, (float)(edge / 1.375)));
        map.Markers.Add(new("edge", point, "Pier"));
        var bounds = map.AccessibilityObject.GetChild(0)!.Bounds;
        Assert.Equal(map.PointToScreen(new(0, edge)).Y, bounds.Bottom);
        window.Input.Click(new Point(64, (int)(edge / 1.375) + 4));
        Assert.Null(map.SelectedMarkerId);
        window.Input.Click(new Point(64, (int)(edge / 1.375) - 4));
        Assert.Equal("edge", map.SelectedMarkerId);
    }

    [Fact]
    public void RetainedMarkersRedactAfterReplacementProtectionHideAndReattachment()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new SensitivePanel();
        var map = root.Controls.Add(new MapView { Dock = DockStyle.Fill });
        var dock = new MapMarker("dock", default, "Dock", "Ferry", "Board");
        map.Markers.Add(dock);
        host.Show(root, 400, 300);
        var peer = map.AccessibilityObject.GetChild(0)!;
        Assert.True(peer.PerformAction(AccessibleActions.Invoke));
        map.Markers.Insert(0, new("other", default, "Other"));
        Assert.Same(peer, map.AccessibilityObject.GetSelected());
        Assert.Same(peer, map.AccessibilityObject.GetChild(1));
        map.Markers[1] = new("dock", default, "New dock");
        Assert.Equal("New dock", map.AccessibilityObject.GetSelected()!.Name);
        Redacted(peer);
        peer = map.AccessibilityObject.GetChild(1)!;
        root.Protected = true;
        Redacted(peer);
        Assert.Null(map.AccessibilityObject.GetSelected());
        root.Protected = false;
        peer = map.AccessibilityObject.GetChild(1)!;
        map.Visible = false;
        Redacted(peer);
        map.Visible = true;
        Redacted(peer);
        peer = map.AccessibilityObject.GetChild(1)!;
        root.Controls.Remove(map);
        root.Controls.Add(map);
        Redacted(peer);
        Assert.True(map.AccessibilityObject.GetChild(1)!.PerformAction(AccessibleActions.Invoke));

        static void Redacted(AccessibleObject peer)
        {
            Assert.Equal(AccessibilityView.Hidden, peer.View);
            Assert.Null(peer.Parent);
            Assert.Null(peer.AutomationId);
            Assert.Null(peer.Name);
            Assert.Null(peer.Description);
            Assert.Null(peer.Help);
            Assert.True(peer.Bounds.IsEmpty);
            Assert.False(peer.PerformAction(AccessibleActions.Invoke));
        }
    }

    private sealed class SensitivePanel : Panel
    {
        internal bool Protected;
        protected override AccessibleObject CreateAccessibilityInstance() => new Peer(this);
        private sealed class Peer(SensitivePanel owner) : ControlAccessibleObject(owner)
        {
            public override AccessibleStates State => base.State | (owner.Protected ? AccessibleStates.Protected : AccessibleStates.None);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FirstContactOwnsMapInsideScrollablePanel(bool releaseCompetitorFirst)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel { AutoScroll = true };
        var map = root.Controls.Add(new MapView { Size = new(400, 300) });
        map.Markers.Add(new("a", default, "Pier"));
        root.Controls.Add(new Label { Top = 900, Text = "End" });
        var window = host.Show(root, 480, 360);
        var p = new Point(200, 150);
        void Touch(int id, ControlSurfacePointerAction action) => window.Input.Touch(id, action, p);
        Touch(1, ControlSurfacePointerAction.Down);
        Touch(2, ControlSurfacePointerAction.Down);
        if (releaseCompetitorFirst) Touch(2, ControlSurfacePointerAction.Up);
        Assert.True(map.Capture);
        Touch(1, ControlSurfacePointerAction.Up);
        Assert.Equal("a", map.SelectedMarkerId);
        if (!releaseCompetitorFirst) Touch(2, ControlSurfacePointerAction.Up);
        Assert.False(map.Capture);
        Touch(3, ControlSurfacePointerAction.Down);
        Touch(4, ControlSurfacePointerAction.Down);
        Touch(4, ControlSurfacePointerAction.Cancel);
        window.Input.Touch(3, ControlSurfacePointerAction.Move, new(232, 118));
        Assert.Equal(-11.25, map.Center.Longitude, 8);
        Touch(3, ControlSurfacePointerAction.Up);
        Assert.Equal(0, root.VerticalScrollProperties.Value);
        map.Center = default;
        Touch(5, ControlSurfacePointerAction.Down);
        map.Markers.Clear();
        Assert.False(map.Capture);
        map.Markers.Add(new("a", default, "New pier"));
        Touch(5, ControlSurfacePointerAction.Up);
        Assert.Null(map.SelectedMarkerId);
    }

    [Fact]
    public void NestedProviderChangeWinsAndDisposalCannotPublishObsoleteMetadata()
    {
        using var host = ModernFormsTestHost.Create();
        var map = new MapView();
        host.Show(map, 240, 180);
        var current = new SchematicMapProvider();
        map.Provider = new Source(() => map.Provider = current);
        Assert.Same(current, map.Provider);
        Assert.Equal("Synthetic map", map.Attribution);
        var failure = new InvalidOperationException();
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => map.Provider = new Source(() => throw failure)));
        Assert.Same(current, map.Provider);
        map.Provider = new Source(map.Dispose);
        Assert.Null(map.Provider);
    }

    [Fact]
    public void OverlayMutationCannotCombineAnOldTileWithTheNewCamera()
    {
        using var host = ModernFormsTestHost.Create();
        var map = new MapView { Zoom = 0, Provider = new Source(() => { }) };
        var window = host.Show(map, 240, 180);
        using var surface = new PersistentSurface(window);
        Assert.True(SpinWait.SpinUntil(() =>
        {
            host.Dispatcher.Drain();
            surface.PaintFull();
            return surface.Bitmap.GetPixel(60, 60) == SKColors.Red;
        }, 5000));
        window.Backend.ConsumePendingInvalidations();
        map.PaintOverlay += Swap;
        map.Invalidate();
        surface.Paint(window.Backend.PendingInvalidationRegion!.Value);
        Assert.NotEqual(SKColors.Red, surface.Bitmap.GetPixel(60, 60));
        var previous = surface.Bitmap.Bytes;
        map.Invalidate();
        surface.PaintFull();
        Assert.Equal(previous, surface.Bitmap.Bytes);

        void Swap(object? sender, PaintEventArgs e)
        {
            map.PaintOverlay -= Swap;
            map.Provider = null;
            map.Zoom = 2;
            map.Markers.Add(new("pier", default, "Pier"));
        }
    }

    [Fact]
    public void RejectedPostsReleaseWorkerSlotsAndEveryReturnedBitmap()
    {
        using var host = ModernFormsTestHost.Create();
        var source = new Source(() => { });
        var map = new MapView { Provider = source, Dock = DockStyle.Fill };
        var window = host.Show(map, 360, 260);
        using var surface = new PersistentSurface(window);
        var push = typeof(PlatformServiceRegistry).GetMethod("PushServiceForTesting", BindingFlags.NonPublic | BindingFlags.Static)!;
        using ((IDisposable)push.MakeGenericMethod(typeof(IPlatformDispatcher)).Invoke(null, [new Rejected()])!)
        {
            surface.PaintFull();
            Assert.True(SpinWait.SpinUntil(() => source.Images.Count == 4 && source.Images.All(i => i.Handle == IntPtr.Zero), 5000));
        }
        map.ReloadTiles();
        Assert.True(SpinWait.SpinUntil(() =>
        {
            host.Dispatcher.Drain();
            surface.PaintFull();
            return surface.Bitmap.GetPixel(60, 60) == SKColors.Red;
        }, 5000));
        map.Dispose();
        Assert.True(SpinWait.SpinUntil(() => source.Images.All(i => i.Handle == IntPtr.Zero), 5000));
    }

    private sealed class Rejected : IPlatformDispatcher
    {
        public bool CheckAccess() => false;
        public void Post(Action action) => throw new InvalidOperationException();
        public Task InvokeAsync(Action action, CancellationToken cancellationToken = default) => throw new InvalidOperationException();
        public Task<T> InvokeAsync<T>(Func<T> function, CancellationToken cancellationToken = default) => throw new InvalidOperationException();
    }

    private sealed class Source(Action reading) : IMapProvider
    {
        internal readonly System.Collections.Concurrent.ConcurrentQueue<SKBitmap> Images = new();
        public string Attribution { get { reading(); return "Offline"; } }
        public bool AllowMemoryCache => false;
        public MapCapabilities Capabilities => MapCapabilities.Offline;
        public ValueTask<SKBitmap?> LoadTileAsync(MapTile tile, CancellationToken cancellationToken)
        {
            var image = new SKBitmap(256, 256, SKColorType.Bgra8888, SKAlphaType.Premul);
            image.Erase(SKColors.Red);
            Images.Enqueue(image);
            return ValueTask.FromResult<SKBitmap?>(image);
        }
    }
}
