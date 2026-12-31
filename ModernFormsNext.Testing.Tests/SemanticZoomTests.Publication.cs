using ModernFormsNext.Accessibility;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed partial class SemanticZoomTests
{
    [Theory]
    [InlineData("lost")]
    [InlineData("hide")]
    [InlineData("show")]
    [InlineData("layout")]
    [InlineData("selection")]
    [InlineData("focus")]
    [InlineData("changed")]
    public void ThrowingObserverCompletesCommittedPresentationAndAllowsRecovery(string stage)
    {
        using var host = ModernFormsTestHost.Create();
        var zoom = new SemanticZoom();
        var window = host.Show(zoom, new TestViewport(340, 200, 2.25));
        zoom.Detail.ItemsSource = new[] { "old" };
        zoom.Overview.ItemsSource = new[] { "new" };
        window.LayoutUntilStable();
        var outgoing = zoom.Detail.GetItemContainer(0)!;
        var incoming = zoom.Overview.GetItemContainer(0)!;
        var peer = zoom.Detail.AccessibilityObject.GetChild(0)!;
        window.Input.PointerDown(new(16, 52));
        Assert.Same(outgoing, window.FocusedControl);
        Assert.True(outgoing.Capture);
        using var surface = new HighDpiRegressionTests.PersistentSurface(window);
        surface.PaintFull();
        var before = surface.Bitmap.Bytes;
        window.Backend.ConsumePendingInvalidations();
        var original = new InvalidOperationException(stage);
        bool thrown = false;
        int hidden = 0, shown = 0, selected = 0, gained = 0;
        void Fail(string point)
        {
            if (!thrown && stage == point) { thrown = true; throw original; }
        }
        outgoing.LostFocus += (_, _) => Fail("lost");
        zoom.Detail.VisibleChanged += (_, _) => { hidden++; Fail("hide"); };
        zoom.Overview.VisibleChanged += (_, _) => { shown++; Fail("show"); };
        zoom.Overview.Layout += (_, _) => { if (zoom.Overview.Visible) Fail("layout"); };
        zoom.Overview.SelectedIndexChanged += (_, _) => { selected++; Fail("selection"); };
        incoming.GotFocus += (_, _) => { gained++; Fail("focus"); };
        zoom.ViewChanged += (_, _) => Fail("changed");
        var change = zoom.ChangeViewAsync(SemanticZoomView.Overview);
        Assert.Same(original, change.Exception?.InnerException);
        Assert.False(outgoing.Capture);
        Assert.False(zoom.Detail.Capture);
        Assert.False(outgoing.Focused);
        Assert.False(peer.PerformAction(AccessibleActions.Invoke));
        Assert.Equal((1, 1, 1, 1), (hidden, shown, selected, gained));
        Assert.Same(incoming, window.FocusedControl);
        Assert.Equal(0, zoom.Overview.SelectedIndex);
        Assert.Same(zoom.Overview.AccessibilityObject, zoom.AccessibilityObject.GetChild(2));
        surface.Paint(Assert.IsType<WindowKit.Rect>(window.Backend.PendingInvalidationRegion));
        var retained = surface.Bitmap.Bytes;
        Assert.False(before.SequenceEqual(retained));
        zoom.Invalidate();
        zoom.Overview.Invalidate();
        incoming.Invalidate();
        surface.PaintFull();
        Assert.True(retained.SequenceEqual(surface.Bitmap.Bytes));
        window.Input.PointerUp(new(16, 52));
        Assert.True(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Detail)));
        Assert.Same(outgoing, window.FocusedControl);
    }

    [Theory]
    [InlineData("lost")]
    [InlineData("hide")]
    [InlineData("show")]
    [InlineData("selection")]
    [InlineData("focus")]
    public void ReentrantRoundTripDoesNotResumeOldPublication(string stage)
    {
        using var host = ModernFormsTestHost.Create();
        var zoom = new SemanticZoom();
        var window = host.Show(zoom, 340, 200);
        zoom.Detail.ItemsSource = new[] { "old" };
        zoom.Overview.ItemsSource = new[] { "new" };
        var row = zoom.Detail.GetItemContainer(0)!;
        window.Input.PointerDown(new(12, 52));
        Assert.True(row.Capture);
        bool nested = false;
        int shown = 0, selections = 0, changes = 0;
        void Again(string point)
        {
            if (nested || point != stage) return;
            nested = true;
            Assert.True(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Detail)));
            zoom.Overview.SelectedIndex = -1;
            Assert.True(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Overview)));
        }
        row.LostFocus += (_, _) => Again("lost");
        zoom.Detail.VisibleChanged += (_, _) => Again("hide");
        zoom.Overview.VisibleChanged += (_, _) => { if (zoom.Overview.Visible) { shown++; Again("show"); } };
        zoom.Overview.SelectedIndexChanged += (_, _) => { if (zoom.Overview.SelectedIndex >= 0) { selections++; Again("selection"); } };
        zoom.Overview.GetItemContainer(0)!.GotFocus += (_, _) => Again("focus");
        zoom.ViewChanged += (_, _) => changes++;
        Assert.True(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Overview)));
        Assert.True(nested);
        Assert.Equal(stage is "lost" or "hide" ? 1 : 2, shown);
        Assert.Equal(stage is "selection" or "focus" ? 2 : 1, selections);
        Assert.Equal(2, changes);
        Assert.False(row.Capture);
        Assert.Same(zoom.Overview.GetItemContainer(0), window.FocusedControl);
    }

    [Theory]
    [InlineData("hide")]
    [InlineData("dispose")]
    [InlineData("default")]
    public void ThrowingCancellationRetiresNoncooperativeMappingAndFade(string stage)
    {
        using var host = ModernFormsTestHost.Create();
        var parent = new Panel();
        var zoom = parent.Controls.Add(new SemanticZoom { Dock = DockStyle.Fill, TransitionDuration = 200 });
        var window = host.Show(parent, 340, 200);
        zoom.Detail.ItemsSource = new[] { "old" };
        zoom.Overview.ItemsSource = new[] { "new" };
        Assert.True(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Overview)));
        host.Clock.Advance(TimeSpan.FromMilliseconds(80));
        Assert.True(zoom.Overview.Opacity < 1);
        var error = new FormatException("cancel");
        var ready = new TaskCompletionSource<SemanticZoomTarget<int>?>();
        using var external = new CancellationTokenSource();
        zoom.SetMapping<int, int>(i => i, i => i, (_, _) => new(new SemanticZoomTarget<int>(0, 0)),
            (_, token) => { token.Register(() => throw error); return new(ready.Task); });
        var request = zoom.ChangeViewAsync(SemanticZoomView.Detail, external.Token);
        Assert.False(request.IsCompleted);
        var failure = Record.Exception(() =>
        {
            if (stage == "dispose") parent.Dispose();
            else if (stage == "hide") parent.Visible = false;
            else zoom.DefaultView = SemanticZoomView.Detail;
        });
        Assert.Same(error, failure);
        Assert.Equal(1, zoom.Overview.Opacity);
        Assert.Equal(0, host.GetDiagnostics().ActiveAnimationCount);
        if (stage == "dispose")
        {
            Assert.True(zoom.IsDisposed);
            Assert.True(zoom.Detail.IsDisposed);
            Assert.True(zoom.Overview.IsDisposed);
        }
        else if (stage == "default") Assert.Equal(SemanticZoomView.Detail, zoom.ActiveView);
        ready.SetResult(new(0, 0));
        Assert.True(SpinWait.SpinUntil(() => request.IsCompleted, 2000));
        host.Dispatcher.Drain();
        Assert.False(Immediate(request));
        Assert.False(zoom.Detail.Focused);
        Assert.NotSame(zoom.Detail, window.FocusedControl);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CachedPeerCannotInvokeThroughHiddenOrProtectedAncestor(bool sensitive)
    {
        using var host = ModernFormsTestHost.Create();
        var parent = new PrivacyPanel();
        var zoom = parent.Controls.Add(new SemanticZoom { Dock = DockStyle.Fill });
        host.Show(parent, 340, 200);
        zoom.Detail.ItemsSource = new[] { "old" };
        zoom.Overview.ItemsSource = new[] { "new" };
        Assert.True(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Overview)));
        var cached = zoom.Overview.AccessibilityObject.GetChild(0)!;
        var button = zoom.AccessibilityObject.GetChild(0)!;
        if (sensitive) parent.Protected = true;
        else parent.AccessibilityView = AccessibilityView.Hidden;
        Assert.Null(zoom.Overview.AccessibilityObject.GetSelected());
        Assert.Equal(0, zoom.Overview.AccessibilityObject.GetChildCount());
        Assert.False(cached.PerformAction(AccessibleActions.Invoke));
        Assert.False(button.PerformAction(AccessibleActions.Invoke));
        Assert.Null(cached.Name);
        Assert.Equal(SemanticZoomView.Overview, zoom.ActiveView);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RealizationFailureRestoresOnlyTheUnchangedDestinationAnchor(bool replace)
    {
        using var host = ModernFormsTestHost.Create();
        var zoom = new SemanticZoom();
        var window = host.Show(zoom, 340, 200);
        zoom.Detail.ItemsSource = new[] { 0 };
        zoom.Overview.ItemsSource = new IndexedSource();
        zoom.Overview.ScrollToItem(1200);
        zoom.Overview.SelectedIndex = 1200;
        int anchor = zoom.Overview.VerticalScrollProperties.Value;
        Assert.True(anchor > 0);
        var error = new InvalidOperationException("precommit");
        var newer = new[] { "new source" };
        bool called = false;
        zoom.Overview.Scroll += (_, _) =>
        {
            if (called) return;
            called = true;
            if (!replace) throw error;
            zoom.Overview.ItemsSource = newer;
            zoom.Overview.SelectedIndex = 0;
        };
        zoom.SetMapping<int, int>(i => i, i => i, (_, _) => new(new SemanticZoomTarget<int>(80000, 80000)),
            (_, _) => new((SemanticZoomTarget<int>?)null));
        var original = zoom.Detail.GetItemContainer(0)!;
        Assert.True(window.Input.Focus(original));
        var result = zoom.ChangeViewAsync(SemanticZoomView.Overview);
        Assert.True(called);
        if (replace)
        {
            Assert.False(Immediate(result));
            Assert.Same(newer, zoom.Overview.ItemsSource);
            Assert.Equal(0, zoom.Overview.VerticalScrollProperties.Value);
            Assert.Equal(0, zoom.Overview.SelectedIndex);
        }
        else
        {
            Assert.Same(error, result.Exception?.InnerException);
            Assert.Equal(anchor, zoom.Overview.VerticalScrollProperties.Value);
            Assert.Equal(1200, zoom.Overview.SelectedIndex);
            Assert.NotNull(zoom.Overview.GetItemContainer(1200));
        }
        Assert.Same(original, window.FocusedControl);
        Assert.Equal(SemanticZoomView.Detail, zoom.ActiveView);
    }

    [Fact]
    public void ReplacingSourceInsideRealizationPreservesNewerSelectionAndAnchor()
    {
        using var host = ModernFormsTestHost.Create();
        var zoom = new SemanticZoom();
        var window = host.Show(zoom, 340, 200);
        zoom.Detail.ItemsSource = new[] { "old" };
        var newer = new IndexedSource();
        bool replaced = false;
        int newerAnchor = 0;
        zoom.Overview.DataTemplate = DataTemplate.Create<string, Label>(() => new Label(), (row, item) =>
        {
            row.Text = item ?? string.Empty;
            if (item != "Row 80000" || replaced) return;
            replaced = true;
            zoom.Overview.ItemsSource = newer;
            zoom.Overview.SelectedIndex = 74;
            zoom.Overview.ScrollToItem(74);
            newerAnchor = zoom.Overview.VerticalScrollProperties.Value;
        });
        zoom.Overview.ItemsSource = new IndexedSource();
        zoom.Overview.ScrollToItem(1200);
        int oldAnchor = zoom.Overview.VerticalScrollProperties.Value;
        zoom.SetMapping<int, int>(i => i, i => i, (_, _) => new(new SemanticZoomTarget<int>(80000, 80000)),
            (_, _) => new((SemanticZoomTarget<int>?)null));
        Assert.False(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Overview)));
        window.LayoutUntilStable();
        Assert.True(replaced);
        Assert.Same(newer, zoom.Overview.ItemsSource);
        Assert.Equal(74, zoom.Overview.SelectedIndex);
        Assert.NotEqual(oldAnchor, newerAnchor);
        Assert.Equal(newerAnchor, zoom.Overview.VerticalScrollProperties.Value);
        Assert.Equal(SemanticZoomView.Detail, zoom.ActiveView);
        Assert.False(zoom.Overview.Visible);
    }

    [Fact]
    public void FirstFailureSurvivesLaterObserverErrorsDuringDefaultReset()
    {
        using var host = ModernFormsTestHost.Create();
        var zoom = new SemanticZoom();
        var window = host.Show(zoom, 340, 200);
        zoom.Detail.ItemsSource = new[] { "old" };
        zoom.Overview.ItemsSource = new[] { "new" };
        window.Input.PointerDown(new(12, 52));
        var row = zoom.Detail.GetItemContainer(0)!;
        Assert.True(row.Capture);
        var first = new InvalidOperationException("first");
        EventHandler lose = (_, _) => throw first;
        row.LostFocus += lose;
        bool hidden = false, shown = false;
        zoom.Detail.VisibleChanged += (_, _) =>
        {
            if (zoom.Detail.Visible) return;
            hidden = true;
            throw new InvalidOperationException("second");
        };
        zoom.Overview.VisibleChanged += (_, _) =>
        {
            if (!zoom.Overview.Visible) return;
            shown = true;
            throw new InvalidOperationException("third");
        };
        Assert.Same(first, Record.Exception(() => zoom.DefaultView = SemanticZoomView.Overview));
        row.LostFocus -= lose;
        Assert.True(hidden && shown);
        Assert.False(row.Capture);
        Assert.False(row.Focused);
        Assert.Equal(SemanticZoomView.Overview, zoom.ActiveView);
        window.Input.PointerUp(new(12, 52));
        Assert.Equal(-1, zoom.Overview.SelectedIndex);
        Assert.True(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Detail)));
    }

    private sealed class PrivacyPanel : Panel
    {
        internal bool Protected;
        protected override AccessibleObject CreateAccessibilityInstance() => new Peer(this);
        private sealed class Peer(PrivacyPanel panel) : ControlAccessibleObject(panel)
        {
            public override bool IsSensitive => Owner is PrivacyPanel { Protected: true };
        }
    }
}
