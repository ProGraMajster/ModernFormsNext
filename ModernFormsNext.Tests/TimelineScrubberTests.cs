using System.Diagnostics;
using System.Drawing;
using ModernFormsNext.Accessibility;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;

namespace ModernFormsNext.Tests;

public sealed class TimelineScrubberTests(ITestOutputHelper output)
{
    [Fact]
    public void SignedDomainMapsBothLimitsAndPreservesAdjacentTicks()
    {
        using var c = new TimelineScrubber();
        c.SetDomain(TimeSpan.MinValue, TimeSpan.MaxValue);
        Assert.Equal(long.MinValue, c.Geometry.Time(18));
        Assert.Equal(0, c.Geometry.Time(200));
        Assert.Equal(long.MaxValue, c.Geometry.Time(382));
        Assert.Equal(200, c.Geometry.Pixel(0));
        c.SetViewport(new(long.MaxValue - 2), TimeSpan.MaxValue);
        Assert.Equal(long.MaxValue - 1, c.Geometry.Time(200));
        c.Position = TimeSpan.MinValue;
        c.SetSelection(TimeSpan.MinValue, TimeSpan.Zero);
        c.SetDomain(TimeSpan.MaxValue, TimeSpan.MaxValue);
        Assert.Equal(TimeSpan.MaxValue, c.Position);
        Assert.Equal(c.Position, c.SelectionStart);
        Assert.Equal(c.Position, c.SelectionEnd);
        Assert.Equal(long.MaxValue, c.Geometry.Time(int.MinValue));
        Assert.Throws<ArgumentException>(() => c.SetDomain(TimeSpan.MaxValue, TimeSpan.Zero));
        Assert.Throws<ArgumentException>(() => c.SetSelection(TimeSpan.MaxValue, TimeSpan.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => c.SnapInterval = new(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => c.SetViewport(TimeSpan.Zero, TimeSpan.MaxValue));
    }

    [Fact]
    public void MarkerSnapshotIsAtomicAndUnrelatedPointerUpKeepsOwner()
    {
        using var c = new TimelineScrubber { Markers = [new("first", TimeSpan.Zero)] };
        using var surface = new SkiaControlSurface(c);
        Assert.Throws<ArgumentException>(() => c.Markers = [new("same", new(1)), new("same", new(2))]);
        Assert.Equal("first", Assert.Single(c.Markers).Id);
        MouseEventArgs Contact(int id) => new(MouseButtons.Left, 1, 200, 50, Point.Empty, null, null, Keys.None, id, PointerDeviceKind.Touch);
        c.RaiseMouseDown(Contact(12));
        c.RaiseMouseUp(Contact(17));
        Assert.True(c.Capture);
        Assert.Equal(TimeSpan.Zero, c.Position);
        c.RaiseMouseUp(Contact(12));
        Assert.False(c.Capture);
        Assert.Equal(TimeSpan.FromSeconds(30), c.Position);
    }

    [Fact]
    public void SnapGridIncludesIrregularEndpointAndNearestMarker()
    {
        using var c = new TimelineScrubber { Maximum = new(101), SnapInterval = new(10), SnapToMarkers = true, Markers = [new("middle", new(51))] };
        using var surface = new SkiaControlSurface(c);
        void Click(int x)
        {
            surface.ProcessPointer(ControlSurfacePointerAction.Down, x, 50);
            surface.ProcessPointer(ControlSurfacePointerAction.Up, x, 50);
        }
        Click(200);
        Assert.Equal(51, c.Position.Ticks);
        Click(382);
        Assert.Equal(101, c.Position.Ticks);
        c.RaiseKeyDown(new(Keys.Left));
        Assert.Equal(100, c.Position.Ticks);
        c.RaiseKeyDown(new(Keys.Right));
        Assert.Equal(101, c.Position.Ticks);
        Click(110);
        Assert.Equal(30, c.Position.Ticks);
    }

    [Fact]
    public void SemanticActionsExposeExactTimeAndRetireHeldHandles()
    {
        using var panel = new PrivacyPanel();
        var c = panel.Controls.Add(new TimelineScrubber { SelectionEnabled = true });
        using var surface = new SkiaControlSurface(panel);
        c.SetDomain(new(long.MaxValue - 10), TimeSpan.MaxValue);
        var peer = c.AccessibilityObject;
        Assert.Equal(AccessibleRole.Slider, peer.Role);
        Assert.Equal(10, peer.RangeValue!.Value.Maximum);
        Assert.True(peer.PerformAction(AccessibleActions.SetValue, 9d));
        Assert.Equal(long.MaxValue - 1, c.Position.Ticks);
        Assert.Equal("10675199.02:48:05.4775806", peer.Value);
        Assert.False(peer.PerformAction(AccessibleActions.SetValue, double.NaN));
        var handle = peer.GetChild(0)!;
        Assert.True(handle.PerformAction(AccessibleActions.Increment));
        Assert.Equal(long.MaxValue - 9, c.SelectionStart.Ticks);
        c.SelectionEnabled = false;
        c.SelectionEnabled = true;
        Assert.Null(handle.RangeValue);
        Assert.False(handle.PerformAction(AccessibleActions.Increment));
        handle = peer.GetChild(1)!;
        panel.Protected = true;
        Assert.Null(peer.RangeValue);
        Assert.Null(peer.Value);
        Assert.Null(handle.Value);
        Assert.Equal(0, peer.GetChildCount());
        Assert.False(handle.PerformAction(AccessibleActions.Decrement));
        Assert.False(peer.PerformAction(AccessibleActions.SetValue, 1d));
        panel.Protected = false;
        panel.Sensitive = true;
        Assert.True(peer.IsSensitive);
        Assert.Null(peer.Description);
        c.Dispose();
        Assert.Null(peer.Value);
    }

    private sealed class PrivacyPanel : Panel
    {
        public bool Protected, Sensitive;
        protected override AccessibleObject CreateAccessibilityInstance() => new PrivacyPeer(this);
        private sealed class PrivacyPeer(PrivacyPanel panel) : ControlAccessibleObject(panel)
        {
            public override bool IsSensitive => ((PrivacyPanel)Owner!).Sensitive;
            public override AccessibleStates State => ((PrivacyPanel)Owner!).Protected ? AccessibleStates.Protected : base.State;
        }
    }

    [Fact]
    public void ReentrantCommitCannotOverwriteReplacementOrRequestObsoleteSeek()
    {
        using var c = new TimelineScrubber();
        using var surface = new SkiaControlSurface(c);
        int seeks = 0;
        c.PositionChanged += (_, _) => c.Position = new(123);
        c.SeekRequested += (_, _) => seeks++;
        c.RaiseKeyDown(new(Keys.End));
        Assert.Equal(123, c.Position.Ticks);
        Assert.Equal(0, seeks);
    }

    [Theory]
    [InlineData(1000)]
    [InlineData(100000)]
    public void DenseMarkersRenderBoundedGeometryAndSurviveFormatterReplacement(int count)
    {
        using var c = new TimelineScrubber { Maximum = new(count), Markers = Enumerable.Range(0, count)
            .Select(i => new TimelineMarker(i.ToString(), new(i / 2))).ToArray() };
        using var surface = new SkiaControlSurface(c);
        surface.Resize(400, 104);
        using var bitmap = new SKBitmap(400, 104);
        using var canvas = new SKCanvas(bitmap);
        int calls = 0;
        c.TickFormatter = time => { calls++; return time.Ticks.ToString(); };
        surface.Render(canvas);
        calls = 0;
        var watch = Stopwatch.StartNew();
        for (int frame = 0; frame < 30; frame++)
        {
            c.Position = new(frame + 1);
            surface.Render(canvas);
        }
        watch.Stop();
        output.WriteLine($"{count} points, 30 frames: {watch.Elapsed.TotalMilliseconds:F2} ms");
        Assert.InRange(calls, 30, 150);
        Assert.Empty(c.Controls);
        Assert.NotEqual(bitmap.GetPixel(18, 30), bitmap.GetPixel(330, 30));
        calls = 0;
        c.TickFormatter = _ => { calls++; c.Markers = []; return "old"; };
        surface.Render(canvas);
        Assert.Equal(1, calls);
        Assert.Empty(c.Markers);
    }

    [Fact]
    public void ReentrantObserverFailureDoesNotRetireReplacementGesture()
    {
        using var c = new TimelineScrubber();
        using var surface = new SkiaControlSurface(c);
        MouseEventArgs Contact(int id) => new(MouseButtons.Left, 1, 200, 50, Point.Empty, null, null, Keys.None, id, PointerDeviceKind.Touch);
        var failure = new InvalidOperationException("old listener");
        bool once = false;
        c.PositionChanging += (_, _) =>
        {
            if (once) return;
            once = true;
            c.Position = new(1);
            c.RaiseMouseDown(Contact(77));
            throw failure;
        };
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => { c.RaiseMouseDown(Contact(33)); }));
        Assert.True(c.Capture);
        c.RaiseMouseUp(Contact(77));
        Assert.Equal(TimeSpan.FromSeconds(30), c.Position);
        Assert.False(c.Capture);
    }

    [Fact]
    public void ClockAndPreviewDoNotFloodRangeNotifications()
    {
        using var c = new TimelineScrubber();
        using var surface = new SkiaControlSurface(c);
        int count = 0;
        c.AccessibilityObject.ClientNotification += (_, e) =>
        {
            if (e.EventId == AccessibleEvents.RangeValueChanged) count++;
        };
        for (int i = 1; i < 60; i++) c.Position = TimeSpan.FromMilliseconds(i * 16);
        Assert.Equal(0, count);
        surface.ProcessPointer(1, ControlSurfacePointerAction.Down, 30, 50);
        for (int i = 31; i < 150; i++) surface.ProcessPointer(1, ControlSurfacePointerAction.Move, i, 50);
        Assert.Equal(0, count);
        surface.ProcessPointer(1, ControlSurfacePointerAction.Up, 150, 50);
        Assert.Equal(1, count);
    }

    [Fact]
    public void MarkerTapAndSemanticNavigationRespectStableIdentity()
    {
        using var c = new TimelineScrubber { Markers = [new("b", TimeSpan.FromSeconds(30), "Second"),
            new("a", TimeSpan.FromSeconds(30), "First")] };
        using var surface = new SkiaControlSurface(c);
        surface.ProcessPointer(ControlSurfacePointerAction.Down, 200, 30);
        surface.ProcessPointer(ControlSurfacePointerAction.Up, 200, 30);
        Assert.Equal("a", c.SelectedMarker?.Id);
        var peer = c.AccessibilityObject;
        Assert.Contains("First", peer.Description);
        var next = peer.GetChild(1)!;
        Assert.True(next.PerformAction(AccessibleActions.Invoke));
        Assert.Equal("b", c.SelectedMarker?.Id);
        Assert.Contains("Second", peer.Description);
        c.Markers = [new("c", new(1))];
        Assert.False(next.PerformAction(AccessibleActions.Invoke));
        Assert.Null(next.Name);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReplacementInsideRetirementKeepsItsOwnCaptureAndTerminal(bool cancel, bool fail)
    {
        using var c = new TimelineScrubber();
        using var surface = new SkiaControlSurface(c);
        MouseEventArgs Contact(int id) => new(MouseButtons.Left, 1, 200, 50, Point.Empty, null, null, Keys.None, id, PointerDeviceKind.Touch);
        var error = new InvalidOperationException("old callback");
        int ends = 0;
        c.DragEnded += (_, _) => ends++;
        c.RaiseMouseDown(Contact(1));
        bool replaced = false;
        c.Invalidated += (_, _) =>
        {
            if (replaced || c.Capture) return;
            replaced = true;
            c.RaiseMouseDown(Contact(2));
            if (fail) throw error;
        };
        void Retire()
        {
            if (cancel) c.CancelPointerInteraction(1);
            else c.RaiseMouseUp(Contact(1));
        }
        if (fail) Assert.Same(error, Assert.Throws<InvalidOperationException>(Retire));
        else Retire();
        Assert.True(replaced && c.Capture);
        Assert.Equal(0, ends);
        c.RaiseMouseUp(Contact(2));
        Assert.False(c.Capture);
        Assert.Equal(1, ends);
    }

    [Fact]
    public void MarkerCommandsReflectActualNeighborsAndNeverOwnTheRulerHitRegion()
    {
        using var c = new TimelineScrubber { SelectionEnabled = true, Markers = [new("A", new(2)), new("B", new(3))],
            SelectionStartAccessibleName = "Loop in", SelectionEndAccessibleName = "Loop out",
            PreviousMarkerAccessibleName = "Earlier", NextMarkerAccessibleName = "Later" };
        using var surface = new SkiaControlSurface(c);
        var root = c.AccessibilityObject;
        var previous = root.GetChild(2)!;
        var next = root.GetChild(3)!;
        Assert.Equal("Loop in", root.GetChild(0)!.Name);
        Assert.Equal("Loop out", root.GetChild(1)!.Name);
        Assert.Equal("Earlier", previous.Name);
        Assert.Equal("Later", next.Name);
        Assert.Equal(Rectangle.Empty, previous.Bounds);
        Assert.Equal(Rectangle.Empty, next.Bounds);
        Assert.Same(root, root.HitTest(root.Bounds.Left + 200, root.Bounds.Top + 30));
        Assert.Equal(AccessibleActions.None, previous.SupportedActions);
        Assert.False(previous.PerformAction(AccessibleActions.Invoke));
        Assert.True(next.PerformAction(AccessibleActions.Invoke));
        Assert.True(next.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(AccessibleActions.None, next.SupportedActions);
        Assert.False(next.PerformAction(AccessibleActions.Invoke));
        Assert.True(previous.PerformAction(AccessibleActions.Invoke));
        c.Visible = false;
        Assert.Equal(AccessibilityView.Hidden, previous.View);
        c.Visible = true;
        Assert.Null(previous.Name);
        Assert.False(previous.PerformAction(AccessibleActions.Invoke));
    }

    [Fact]
    public void ExtremeViewportKeepsSignedAnchorsAndExactSemanticInteger()
    {
        using var c = new TimelineScrubber();
        using var surface = new SkiaControlSurface(c);
        c.SetDomain(TimeSpan.MinValue, TimeSpan.MaxValue);
        c.Position = c.Minimum;
        c.RaiseKeyDown(new(Keys.Up));
        Assert.Equal(TimeSpan.MinValue, c.VisibleStart);
        Assert.Equal(-1, c.VisibleEnd.Ticks);
        c.RaiseKeyDown(new(Keys.Shift | Keys.Right));
        Assert.Equal(-7378697629483820647L, c.VisibleStart.Ticks);
        Assert.Equal(1844674407370955160L, c.VisibleEnd.Ticks);
        c.RaiseKeyDown(new(Keys.End));
        Assert.Equal(TimeSpan.MaxValue, c.Position);
        Assert.Equal(TimeSpan.MaxValue, c.VisibleEnd);
        Assert.Equal(TimeSpan.Zero, c.VisibleStart);
        c.RaiseKeyDown(new(Keys.Down));
        c.RaiseKeyDown(new(Keys.Down));
        Assert.Equal(TimeSpan.MinValue, c.VisibleStart);
        Assert.Equal(TimeSpan.MaxValue, c.VisibleEnd);
        c.SetDomain(TimeSpan.Zero, TimeSpan.MaxValue);
        Assert.True(c.AccessibilityObject.PerformAction(AccessibleActions.SetValue, 9007199254740993L));
        Assert.Equal(9007199254740993L, c.Position.Ticks);
        c.RightToLeft = RightToLeft.Yes;
        surface.Resize(1, 1);
        using var bitmap = new SKBitmap(1, 1);
        using var canvas = new SKCanvas(bitmap);
        surface.Render(canvas);
        Assert.Equal(long.MaxValue, c.Geometry.Time(int.MinValue));
        Assert.Equal(0, c.Geometry.Time(int.MaxValue));
    }

    [Fact]
    public void PendingMarkerSurvivesUnrelatedReleaseAndRetiresAfterDetach()
    {
        using var panel = new Panel { Size = new(400, 104) };
        using var c = panel.Controls.Add(new TimelineScrubber { Markers = [new("cue", TimeSpan.FromSeconds(30))] });
        using var surface = new SkiaControlSurface(panel);
        MouseEventArgs Contact(int id) => new(MouseButtons.Left, 1, 200, 30, Point.Empty, null, null, Keys.None, id, PointerDeviceKind.Touch);
        int seeks = 0;
        c.SeekRequested += (_, _) => seeks++;
        var next = c.AccessibilityObject.GetChild(1)!;
        c.RaiseMouseDown(Contact(7));
        c.RaiseMouseUp(Contact(8));
        Assert.True(c.Capture);
        Assert.Equal(0, seeks);
        c.RaiseMouseUp(Contact(7));
        Assert.Equal(1, seeks);
        Assert.Equal("cue", c.SelectedMarker?.Id);
        panel.Controls.Remove(c);
        panel.Controls.Add(c);
        Assert.Null(next.Name);
        Assert.False(next.PerformAction(AccessibleActions.Invoke));
    }
}
