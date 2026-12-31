using System.Collections;
using System.Collections.ObjectModel;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Animations;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed partial class SemanticZoomTests
{
    [Fact]
    public void LocalizedCaptionsUpdateRenderedButtonsAndCachedNamesWithoutChangingNavigation()
    {
        using var host = ModernFormsTestHost.Create();
        var zoom = new SemanticZoom();
        zoom.Detail.ItemsSource = new[] { "Ada" };
        zoom.Overview.ItemsSource = new[] { "A" };
        var window = host.Show(zoom, new TestViewport(400, 260, 2.25));
        window.LayoutUntilStable();
        var detail = zoom.AccessibilityObject.GetChild(0)!;
        var overview = zoom.AccessibilityObject.GetChild(1)!;
        Assert.Equal("Detail", detail.Name);
        Assert.Equal("Overview", overview.Name);
        var buttons = zoom.Controls.GetAllControls(true).OfType<Button>();
        var left = buttons.Single(b => b.Text == "Detail");
        var right = buttons.Single(b => b.Text == "Overview");
        left.TextChanged += (_, _) => Assert.Equal("Szczegóły", detail.Name);
        right.TextChanged += (_, _) => Assert.Equal("Przegląd", overview.Name);
        using var before = window.CaptureRenderedSnapshot();
        Assert.Throws<ArgumentNullException>(() => zoom.DetailButtonText = null!);
        Assert.Throws<ArgumentException>(() => zoom.OverviewButtonText = "");
        Assert.Throws<ArgumentException>(() => zoom.DetailButtonText = "  ");
        Assert.Equal("Detail", zoom.DetailButtonText);
        Assert.Equal("Overview", zoom.OverviewButtonText);
        zoom.DetailButtonText = "Szczegóły";
        zoom.OverviewButtonText = "Przegląd";
        window.LayoutUntilStable();
        using var after = window.CaptureRenderedSnapshot();
        Assert.False(before.CopyPixels().SequenceEqual(after.CopyPixels()));
        Assert.Equal("Szczegóły", left.Text);
        Assert.Equal("Przegląd", right.Text);
        Assert.Equal(left.Text, detail.Name);
        Assert.Equal(right.Text, overview.Name);
        Assert.True(overview.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(SemanticZoomView.Overview, zoom.ActiveView);
        Assert.True(window.Input.PressKey(Keys.Control | Keys.PageDown));
        Assert.Equal(SemanticZoomView.Detail, zoom.ActiveView);
        Assert.True(window.Input.PressKey(Keys.Control | Keys.PageUp));
        Assert.Equal(SemanticZoomView.Overview, zoom.ActiveView);
        window.Input.Click(left);
        Assert.Equal(SemanticZoomView.Detail, zoom.ActiveView);
        Assert.Empty(host.Dispatcher.UnhandledExceptions);
    }

    [Theory]
    [InlineData(1d)]
    [InlineData(2.25d)]
    public void MountedLargeSourcesSwitchByKeyboardPointerAndAutomationWithOneFocusedRow(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var zoom = new SemanticZoom { TransitionDuration = 160 };
        var window = host.Show(zoom, new TestViewport(400, 260, scale));
        AnimationScheduler.Default.Policy.ReducedMotion = true;
        var records = new IndexedSource();
        var groups = new IndexedSource();
        zoom.Detail.ItemsSource = records;
        zoom.Overview.ItemsSource = groups;
        zoom.Detail.SelectedIndex = 7;
        zoom.SetMapping<int, int>(i => i, i => i,
            (item, _) => new(new SemanticZoomTarget<int>(91234, 91234)),
            (group, _) => new(new SemanticZoomTarget<int>(7, 7)));
        window.LayoutUntilStable();
        var root = zoom.AccessibilityObject;
        Assert.Equal(3, root.GetChildCount());
        var cached = zoom.Detail.AccessibilityObject.GetChild(7)!;
        var start = zoom.Detail.GetItemContainer(0)!;
        Assert.True(window.Input.Focus(start));
        int focused = 0;
        zoom.Overview.SelectedIndexChanged += (_, _) =>
        {
            Assert.Equal(SemanticZoomView.Overview, zoom.ActiveView);
            Assert.Same(zoom.Overview.AccessibilityObject, root.GetChild(2));
            Assert.False(zoom.Detail.Visible);
            zoom.Overview.GetItemContainer(91234)!.GotFocus += (_, _) => focused++;
        };
        using var before = window.CaptureRenderedSnapshot();
        Assert.True(window.Input.PressKey(Keys.Control | Keys.PageUp));
        window.LayoutUntilStable();
        Assert.Equal(SemanticZoomView.Overview, zoom.ActiveView);
        Assert.Equal(91234, zoom.Overview.SelectedIndex);
        var row = zoom.Overview.GetItemContainer(91234)!;
        Assert.True(row.Bounds.IntersectsWith(zoom.Overview.ClientRectangle));
        Assert.Same(row, window.FocusedControl);
        Assert.Equal(1, focused);
        Assert.Equal(1f, zoom.Overview.Opacity);
        Assert.Null(cached.Parent);
        Assert.Throws<InvalidOperationException>(() => zoom.Detail.Visible = true);
        Assert.False(zoom.Detail.Visible);
        Assert.False(cached.PerformAction(AccessibleActions.Select));
        Assert.Equal(0, zoom.Detail.AccessibilityObject.GetChildCount());
        Assert.Equal(7, zoom.Detail.SelectedIndex);
        using var after = window.CaptureRenderedSnapshot();
        Assert.False(before.CopyPixels().SequenceEqual(after.CopyPixels()));
        window.Input.Tab();
        Assert.DoesNotContain(zoom.Detail.Controls, c => c.Focused);
        Assert.True(root.GetChild(0)!.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(SemanticZoomView.Detail, zoom.ActiveView);
        Assert.Same(zoom.Detail.GetItemContainer(7), window.FocusedControl);
        Assert.Equal(91234, zoom.Overview.SelectedIndex);
        window.Input.Click(new System.Drawing.Point(310, 18));
        Assert.Equal(SemanticZoomView.Overview, zoom.ActiveView);
        window.Input.Click(zoom.Overview.GetItemContainer(91234)!);
        Assert.Equal(SemanticZoomView.Detail, zoom.ActiveView);
        window.Resize(320, 180);
        window.LayoutUntilStable();
        foreach (var view in new[] { zoom.Detail, zoom.Overview })
            Assert.InRange(view.GetVirtualizationSnapshot().CreatedContainerCount, 1, 48);
        Assert.InRange(records.Reads + groups.Reads, 1, 5000);
        Assert.Empty(host.Dispatcher.UnhandledExceptions);
    }

    [Theory]
    [InlineData("reverse")]
    [InlineData("replace")]
    [InlineData("filter")]
    [InlineData("hide")]
    [InlineData("disable")]
    [InlineData("detach")]
    [InlineData("dispose")]
    [InlineData("cancel")]
    [InlineData("edit")]
    public void LateResolverCannotPublishAfterRetirement(string reason)
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        var panel = form.Controls.Add(new Panel { Dock = DockStyle.Fill });
        var zoom = panel.Controls.Add(new SemanticZoom { Dock = DockStyle.Fill });
        host.Show(form, 380, 220);
        zoom.Detail.ItemsSource = new[] { "A" };
        var groups = new ObservableCollection<string> { "Letter A" };
        zoom.Overview.ItemsSource = groups;
        using var cancel = new CancellationTokenSource();
        var ready = new TaskCompletionSource<SemanticZoomTarget<int>?>();
        CancellationToken received = default;
        zoom.SetMapping<string, int>(i => "A", i => 1, (_, token) =>
        {
            received = token;
            return new(ready.Task);
        }, (_, _) => new(new SemanticZoomTarget<string>(0, "A")));
        int changes = 0;
        zoom.ViewChanged += (_, _) => changes++;
        var pending = zoom.ChangeViewAsync(SemanticZoomView.Overview, cancel.Token);
        Assert.False(pending.IsCompleted);
        switch (reason)
        {
            case "reverse": Assert.False(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Detail))); break;
            case "replace": zoom.Detail.ItemsSource = new[] { "B" }; break;
            case "filter": zoom.InvalidateMapping(); break;
            case "hide": panel.Visible = false; panel.Visible = true; break;
            case "disable": zoom.Enabled = false; zoom.Enabled = true; break;
            case "detach": panel.Controls.Remove(zoom); form.Controls.Add(zoom); break;
            case "dispose": panel.Dispose(); break;
            case "cancel": cancel.Cancel(); break;
            case "edit": groups[0] = "B"; break;
        }
        Assert.True(received.IsCancellationRequested);
        ready.SetResult(new(0, 1));
        Assert.True(SpinWait.SpinUntil(() => pending.IsCompleted, 2000));
        host.Dispatcher.Drain();
        Assert.False(Immediate(pending));
        Assert.Equal(0, changes);
        Assert.Equal(SemanticZoomView.Detail, zoom.ActiveView);
        Assert.Empty(host.Dispatcher.UnhandledExceptions);
    }

    [Fact]
    public void EmptyMissingWrongKeyAndVetoKeepBothSelectionsThenReadyMappingCommits()
    {
        using var host = ModernFormsTestHost.Create();
        var zoom = new SemanticZoom();
        var window = host.Show(zoom, 380, 220);
        Assert.False(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Overview)));
        zoom.Detail.ItemsSource = new[] { "Ada" };
        zoom.Overview.ItemsSource = new[] { "A", "B" };
        zoom.Detail.SelectedIndex = 0;
        zoom.Overview.SelectedIndex = 1;
        int calls = 0;
        var ready = new TaskCompletionSource<SemanticZoomTarget<char>?>();
        zoom.SetMapping<string, char>(i => "Ada", i => "AB"[i], (name, _) =>
        {
            Assert.Equal("Ada", name);
            return ++calls switch
            {
                1 => new((SemanticZoomTarget<char>?)null),
                2 => new(new SemanticZoomTarget<char>(0, 'X')),
                3 => new(new SemanticZoomTarget<char>(99, 'A')),
                4 => throw new FormatException("mapping failed"),
                _ => new(ready.Task)
            };
        }, (_, _) => new((SemanticZoomTarget<string>?)null));
        EventHandler<SemanticZoomChangingEventArgs> veto = (_, args) => args.Cancel = true;
        zoom.ViewChanging += veto;
        Assert.False(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Overview)));
        zoom.ViewChanging -= veto;
        Assert.Equal(0, calls);
        for (int i = 0; i < 3; i++) Assert.False(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Overview)));
        Assert.IsType<FormatException>(zoom.ChangeViewAsync(SemanticZoomView.Overview).Exception!.InnerException);
        var pending = zoom.ChangeViewAsync(SemanticZoomView.Overview);
        Assert.Equal(1, zoom.Overview.SelectedIndex);
        Assert.True(zoom.Detail.Visible);
        ready.SetResult(new(0, 'A'));
        Assert.True(SpinWait.SpinUntil(() => { host.Dispatcher.Drain(); return pending.IsCompleted; }, 3000));
        Assert.True(Immediate(pending));
        Assert.Equal(0, zoom.Overview.SelectedIndex);
        Assert.Same(zoom.Overview.GetItemContainer(0), window.FocusedControl);
        Assert.False(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Detail)));
        Assert.True(zoom.Overview.Visible);
    }

    [Fact]
    public void ReentrantChangingAndSelectionCallbacksOwnTheNewerPresentation()
    {
        using var host = ModernFormsTestHost.Create();
        var zoom = new SemanticZoom();
        var window = host.Show(zoom, 360, 200);
        zoom.Detail.ItemsSource = new[] { "Ada" };
        zoom.Overview.ItemsSource = new[] { "A" };
        void Reverse(object? sender, SemanticZoomChangingEventArgs args) =>
            Assert.False(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Detail)));
        zoom.ViewChanging += Reverse;
        Assert.False(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Overview)));
        zoom.ViewChanging -= Reverse;
        zoom.Overview.SelectedIndexChanged += (_, _) => Assert.True(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Detail)));
        Assert.True(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Overview)));
        Assert.True(zoom.Detail.Visible);
        Assert.False(zoom.Overview.Visible);
        Assert.Same(zoom.Detail.GetItemContainer(0), window.FocusedControl);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AsynchronousInitialSourceLoadsOnDispatcherUnlessSuperseded(bool superseded)
    {
        using var host = ModernFormsTestHost.Create();
        var zoom = new SemanticZoom();
        var window = host.Show(zoom, 400, 260);
        zoom.Detail.ItemsSource = new[] { "Ada" };
        var ready = new TaskCompletionSource<SemanticZoomTarget<char>?>(TaskCreationOptions.RunContinuationsAsynchronously);
        int ui = Environment.CurrentManagedThreadId;
        zoom.SetMapping<string, char>(i => "Ada", i =>
        {
            Assert.Equal(ui, Environment.CurrentManagedThreadId);
            return (char)zoom.Overview.ItemsSource![i]!;
        }, (_, _) => new(ready.Task), (_, _) => new((SemanticZoomTarget<string>?)null));
        var pending = zoom.ChangeViewAsync(SemanticZoomView.Overview);
        var replacement = new[] { 'X' };
        if (superseded) zoom.Overview.ItemsSource = replacement;
        var letters = new[] { 'A', 'B' };
        ready.SetResult(new(0, 'A') { InitialSource = letters });
        Assert.True(SpinWait.SpinUntil(() => { host.Dispatcher.Drain(); return pending.IsCompleted; }, 3000));
        Assert.Equal(!superseded, Immediate(pending));
        Assert.Same(superseded ? replacement : letters, zoom.Overview.ItemsSource);
        Assert.Equal(superseded ? -1 : 0, zoom.Overview.SelectedIndex);
        if (!superseded) Assert.Same(zoom.Overview.GetItemContainer(0), window.FocusedControl);
    }

    [Fact]
    public void ReenteredCancellationAndSelectionRedirectCannotStealNewerFocus()
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        var zoom = form.Controls.Add(new SemanticZoom { Dock = DockStyle.Fill });
        var other = form.Controls.Add(new Button { Dock = DockStyle.Bottom });
        var window = host.Show(form, 400, 260);
        zoom.Detail.ItemsSource = new[] { 0 };
        zoom.Overview.ItemsSource = new[] { 0 };
        var ready = new TaskCompletionSource<SemanticZoomTarget<int>?>();
        int calls = 0;
        zoom.SetMapping<int, int>(i => i, i => i, (_, token) =>
        {
            if (++calls > 1) return new(new SemanticZoomTarget<int>(0, 0));
            token.Register(() => Assert.True(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Overview))));
            return new(ready.Task);
        }, (_, _) => new(new SemanticZoomTarget<int>(0, 0)));
        zoom.Overview.SelectedIndexChanged += (_, _) => other.Select();
        var old = zoom.ChangeViewAsync(SemanticZoomView.Overview);
        Assert.False(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Detail)));
        ready.SetResult(new(0, 0));
        Assert.True(SpinWait.SpinUntil(() => old.IsCompleted, 2000));
        Assert.False(Immediate(old));
        Assert.Equal(SemanticZoomView.Overview, zoom.ActiveView);
        Assert.Same(other, window.FocusedControl);
    }

    [Fact]
    public void ScrollAnchorsStayWithTheirOwnSurfaceAndMissingGroupsDoNotMoveThem()
    {
        using var host = ModernFormsTestHost.Create();
        var zoom = new SemanticZoom();
        host.Show(zoom, 400, 260);
        zoom.Detail.ItemsSource = new IndexedSource();
        zoom.Overview.ItemsSource = new IndexedSource();
        zoom.Detail.ScrollToItem(90000);
        zoom.Detail.SelectedIndex = 90000;
        int anchor = zoom.Detail.VerticalScrollProperties.Value;
        Assert.True(anchor > 0);
        Assert.True(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Overview)));
        Assert.Equal(anchor, zoom.Detail.VerticalScrollProperties.Value);
        zoom.Overview.ScrollToItem(31337);
        int groupAnchor = zoom.Overview.VerticalScrollProperties.Value;
        Assert.True(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Detail)));
        Assert.Equal(anchor, zoom.Detail.VerticalScrollProperties.Value);
        zoom.SetMapping<int, int>(i => i, i => i, (_, _) => new((SemanticZoomTarget<int>?)null),
            (_, _) => new((SemanticZoomTarget<int>?)null));
        Assert.False(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Overview)));
        Assert.Equal(groupAnchor, zoom.Overview.VerticalScrollProperties.Value);
    }

    [Fact]
    public void FadeUsesSharedClockAndRapidReverseRestoresBothEndpoints()
    {
        using var host = ModernFormsTestHost.Create();
        var zoom = new SemanticZoom { TransitionDuration = 200 };
        host.Show(zoom, 400, 260);
        zoom.Detail.ItemsSource = new[] { 1 };
        zoom.Overview.ItemsSource = new[] { 1 };
        Assert.True(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Overview)));
        host.Clock.Advance(TimeSpan.FromMilliseconds(100));
        Assert.InRange(zoom.Overview.Opacity, 0.66f, 0.99f);
        Assert.True(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Detail)));
        Assert.Equal(1f, zoom.Overview.Opacity);
        host.Clock.Advance(TimeSpan.FromMilliseconds(250));
        Assert.Equal(1f, zoom.Detail.Opacity);
        Assert.Equal(1f, zoom.Overview.Opacity);
        Assert.Equal(0, host.GetDiagnostics().ActiveAnimationCount);
    }

    [Fact]
    public void SourceReplacementInsideTargetKeyReaderDoesNotActivateOrStealFocus()
    {
        using var host = ModernFormsTestHost.Create();
        var zoom = new SemanticZoom();
        var window = host.Show(zoom, 400, 260);
        zoom.Detail.ItemsSource = new[] { 1 };
        zoom.Overview.ItemsSource = new[] { 2 };
        var start = zoom.Detail.GetItemContainer(0)!;
        Assert.True(window.Input.Focus(start));
        zoom.SetMapping<int, int>(i => 1, i =>
        {
            zoom.Overview.ItemsSource = new[] { 3 };
            return 2;
        }, (_, _) => new(new SemanticZoomTarget<int>(0, 2)), (_, _) => new((SemanticZoomTarget<int>?)null));
        Assert.False(Immediate(zoom.ChangeViewAsync(SemanticZoomView.Overview)));
        Assert.Equal(-1, zoom.Overview.SelectedIndex);
        Assert.Same(start, window.FocusedControl);
        Assert.True(zoom.Detail.Visible);
    }

    private static bool Immediate(Task<bool> task)
    {
        Assert.True(task.IsCompletedSuccessfully, task.Exception?.ToString());
        return task.GetAwaiter().GetResult();
    }

    private sealed class IndexedSource : IList
    {
        public int Reads;
        public int Count => 100_000;
        public object? this[int index] { get { Reads++; return $"Row {index}"; } set => throw new NotSupportedException(); }
        public bool IsReadOnly => true;
        public bool IsFixedSize => true;
        public bool IsSynchronized => false;
        public object SyncRoot => this;
        public int Add(object? value) => throw new NotSupportedException();
        public void Clear() => throw new NotSupportedException();
        public bool Contains(object? value) => throw new NotSupportedException();
        public int IndexOf(object? value) => throw new NotSupportedException();
        public void Insert(int index, object? value) => throw new NotSupportedException();
        public void Remove(object? value) => throw new NotSupportedException();
        public void RemoveAt(int index) => throw new NotSupportedException();
        public void CopyTo(Array array, int index) => throw new NotSupportedException();
        public IEnumerator GetEnumerator() => throw new NotSupportedException();
    }
}
