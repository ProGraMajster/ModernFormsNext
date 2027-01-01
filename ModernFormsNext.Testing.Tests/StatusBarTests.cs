using System.Drawing;
using System.Text.Json;
using ModernFormsNext.Accessibility;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class StatusBarTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2.25)]
    public void EmptyAndClearedCollectionsKeepLegacyPixelsAndSemantics(double scale)
    {
        using var host = ModernFormsTestHost.Create(new TestViewport(420, 100, scale));
        var panel = new Panel();
        var bar = panel.Controls.Add(new StatusBar { Text = "Legacy" });
        var window = host.Show(panel);
        Assert.Equal(25, bar.Height);
        Assert.Equal(DockStyle.Bottom, bar.Dock);
        Assert.Equal(new Padding(3), bar.Padding);
        Assert.Equal(AccessibleRole.StatusBar, bar.AccessibilityObject.Role);
        using var original = window.CaptureRenderedSnapshot();
        Assert.Empty(bar.Items);
        using var empty = window.CaptureRenderedSnapshot();
        Assert.Equal(original.CopyPixels(), empty.CopyPixels());
        var item = new StatusBarItem("state") { Text = "Ready", Progress = 10 };
        bar.Items.Add(item);
        using var active = window.CaptureRenderedSnapshot();
        Assert.NotEqual(original.CopyPixels(), active.CopyPixels());
        var layout = bar.Arrange();
        var peer = bar.AccessibilityObject.GetChild(0)!;
        Assert.Equal(AccessibleRole.ProgressBar, peer.Role);
        Assert.Equal(10, peer.RangeValue!.Value.Value);
        Assert.Equal(AccessibleActions.None, peer.SupportedActions);
        item.Text = "Connected";
        item.Progress = 75;
        Assert.Same(layout, bar.Arrange());
        Assert.Equal("Connected", peer.Name);
        Assert.Equal(75, peer.RangeValue!.Value.Value);
        using var changed = window.CaptureRenderedSnapshot();
        Assert.NotEqual(active.CopyPixels(), changed.CopyPixels());
        bar.Items.Clear();
        item.Dispose();
        using var cleared = window.CaptureRenderedSnapshot();
        Assert.Equal(original.CopyPixels(), cleared.CopyPixels());
        Assert.Null(peer.Parent);
    }

    [Fact]
    public void CollectionOwnershipAndDefinitionReplacementAreAtomic()
    {
        using var host = ModernFormsTestHost.Create();
        using var bar = new StatusBar();
        using var other = new StatusBar();
        var item = new StatusBarItem("stable") { Text = "A", Progress = 25, CommandParameter = "private" };
        bar.Items.Add(item);
        Assert.Throws<ArgumentException>(() => other.Items.Add(item));
        Assert.Throws<ArgumentException>(() => bar.Items.Add(new("stable")));
        Assert.Throws<JsonException>(() => bar.ItemDefinitions = """[{"Id":"a"},{"Id":"a"}]""");
        Assert.Throws<ArgumentException>(() => bar.ItemDefinitions = """[{"Id":"x","Progress":15},{"Id":"More"}]""");
        Assert.Throws<ArgumentOutOfRangeException>(() => bar.ItemDefinitions = """[{"Id":"a","Progress":101}]""");
        Assert.Throws<JsonException>(() => bar.ItemDefinitions = """[{"Id":"a","Command":"unsafe"}]""");
        Assert.Same(item, Assert.Single(bar.Items));
        Assert.Empty(other.Items);
        other.ItemDefinitions = bar.ItemDefinitions;
        Assert.DoesNotContain("private", bar.ItemDefinitions);
        Assert.Equal(bar.ItemDefinitions, other.ItemDefinitions);
        var replacement = new StatusBarItem("stable");
        bar.Items[0] = replacement;
        item.Dispose();
        Assert.Throws<ObjectDisposedException>(() => bar.Items.Add(item));
        replacement.Dispose();
        Assert.Empty(bar.Items);
        var reentrant = new StatusBarItem("remove");
        reentrant.Command = new DelegateCommand(() => Assert.Fail(), () => { bar.Items.Clear(); return true; });
        bar.Items.Add(reentrant);
        Assert.Empty(bar.Items);
        reentrant.Command = null;
        other.Items.Add(reentrant);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2.25)]
    public void RandomizedPrefixBudgetAndMirroredGroups(double scale)
    {
        using var host = ModernFormsTestHost.Create(new TestViewport(900, 100, scale));
        var root = new Panel();
        var bar = root.Controls.Add(new StatusBar { Dock = DockStyle.None });
        host.Show(root);
        var random = new Random(254);
        for (int trial = 0; trial < 150; trial++) {
            bar.Items.Clear();
            bar.Width = random.Next(0, 850);
            int count = random.Next(1, 35);
            for (int i = 0; i < count; ++i)
                bar.Items.Add(new($"index{i}") {
                    MinimumWidth = random.Next(2, 41) * 4, Width = random.Next(1, 80) * 4,
                    MaximumWidth = 320, Priority = random.Next(-2, 3), Stretch = random.Next(2) == 0,
                    Visible = random.Next(6) != 0, Alignment = (StatusBarAlignment)random.Next(3)
                });
            bar.RightToLeft = RightToLeft.No;
            var layout = bar.Arrange();
            var area = bar.PaddedClientRectangle;
            var candidates = bar.Items.Where(i => i.Visible).OrderByDescending(i => i.Priority).ToList();
            // Independent oracle: enumerate every prefix and include the overflow cost
            // only when some items remain. The layout uses incremental admission/eviction.
            int best = Enumerable.Range(0, candidates.Count + 1).Where(n =>
                (candidates.Take(n).Sum(i => i.MinimumWidth) + (n < candidates.Count ? 24 : 0)) * scale <= area.Width)
                .DefaultIfEmpty(0).Max();
            var retained = candidates.Take(best).ToHashSet();
            Assert.Equal(bar.Items.Where(retained.Contains).OrderBy(i => i.Alignment),
                layout.Slots.Where(s => !bar.IsMore(s.Item)).Select(s => s.Item));
            Assert.Equal(best != candidates.Count && area.Width > 0, layout.Slots.Any(s => bar.IsMore(s.Item)));
            // Check allocation independently through conservation and ordering properties.
            var admitted = layout.Slots.Where(s => !bar.IsMore(s.Item)).ToDictionary(s => s.Item, s => s.Bounds.Width);
            int allocated = layout.Slots.Sum(s => s.Bounds.Width);
            int requested = retained.Sum(i => (int)((i.Stretch ? i.MaximumWidth : Math.Clamp(i.Width, i.MinimumWidth, i.MaximumWidth)) * scale));
            int reservation = best < candidates.Count ? (int)(24 * scale) : 0;
            Assert.Equal(Math.Min(area.Width, reservation + requested), allocated);
            bool shortfall = false;
            var spare = new List<int>();
            foreach (var entry in candidates.Take(best)) {
                int actual = admitted[entry];
                int preferred = (int)(Math.Clamp(entry.Width, entry.MinimumWidth, entry.MaximumWidth) * scale);
                if (shortfall) Assert.Equal(entry.MinimumWidth * scale, actual);
                if (actual < preferred) shortfall = true;
                if (!entry.Stretch) Assert.True(actual <= preferred);
                else if (actual < entry.MaximumWidth * scale) spare.Add(Math.Max(0, actual - preferred));
            }
            if (spare.Count > 0) Assert.InRange(spare.Max() - spare.Min(), 0, 1);
            int right = area.Left;
            bar.RightToLeft = RightToLeft.Yes;
            var mirrored = bar.Arrange();
            Assert.Equal(layout.Slots.Length, mirrored.Slots.Length);
            for (int i = 0; i < layout.Slots.Length; ++i) {
                var (item, rect) = layout.Slots[i];
                Assert.True(area.Contains(rect));
                Assert.True(right <= rect.Left);
                right = rect.Right;
                if (!bar.IsMore(item)) Assert.InRange(rect.Width, item.MinimumWidth * scale, item.MaximumWidth * scale);
                Assert.Same(item, mirrored.Slots[i].Item);
                Assert.Equal(area.Left + area.Right - rect.Right, mirrored.Slots[i].Bounds.Left);
                Assert.Equal(rect.Width, mirrored.Slots[i].Bounds.Width);
            }
        }
    }

    [Fact]
    public void LargeCollectionRepaintsReuseLayoutAndReserveEdges()
    {
        using var host = ModernFormsTestHost.Create();
        using var bar = new StatusBar { Width = 606 };
        bar.Items.Add(new("start") { Width = 50 });
        bar.Items.Add(new("center") { Width = 100, Alignment = StatusBarAlignment.Center });
        bar.Items.Add(new("end") { Width = 70, Alignment = StatusBarAlignment.End });
        var slots = bar.Arrange().Slots;
        Assert.Equal(3, slots[0].Bounds.Left);
        Assert.Equal(253, slots[1].Bounds.Left);
        Assert.Equal(603, slots[2].Bounds.Right);
        for (int i = 0; i < 10000; ++i) bar.Items.Add(new($"detail{i}"));
        var window = host.Show(bar, 606, 25);
        using var before = window.CaptureRenderedSnapshot();
        var layout = bar.Arrange();
        Assert.InRange(layout.Slots.Length, 1, 20);
        for (int i = 0; i < 100; i++) {
            bar.Items[^1].Text = i.ToString();
            if (i % 10 == 0) {
                bar.Invalidate();
                using var after = window.CaptureRenderedSnapshot();
                Assert.Equal(before.CopyPixels(), after.CopyPixels());
            }
            Assert.Same(layout, bar.Arrange());
        }
        bar.Items[^1].Priority = int.MaxValue;
        Assert.Contains(bar.Arrange().Slots, s => s.Item == bar.Items[^1]);
    }

    [Fact]
    public void PointerKeyboardAndPeersUseTheSameGuardedAction()
    {
        using var host = ModernFormsTestHost.Create();
        var bar = new StatusBar();
        var read = new StatusBarItem("state") { Text = "Ready" };
        var zoom = new StatusBarItem("zoom") { Text = "100%" };
        int clicks = 0;
        zoom.Click += (_, _) => clicks++;
        var other = new StatusBarItem("other") { Text = "Reset", Command = new DelegateCommand(() => clicks += 10) };
        bar.Items.Add(read);
        bar.Items.Add(zoom);
        bar.Items.Add(other);
        host.Show(bar, 400, 50);
        var root = bar.AccessibilityObject;
        var peer = root.GetChild(1)!;
        Assert.False(root.GetChild(0)!.PerformAction(AccessibleActions.Invoke));
        host.Input.PointerDown(new Point(100, 12));
        host.Input.PointerUp(new Point(190, 12));
        Assert.Equal(0, clicks);
        host.Input.Click(new Point(100, 12));
        Assert.Equal(1, clicks);
        Assert.True(peer.PerformAction(AccessibleActions.Focus));
        Assert.Same(peer, root.GetFocused());
        host.Input.PressKey(Keys.Right);
        host.Input.PressKey(Keys.Enter);
        Assert.Equal(11, clicks);
        zoom.Enabled = false;
        Assert.False(peer.PerformAction(AccessibleActions.Invoke));
        zoom.Enabled = true;
        zoom.Command = new DelegateCommand(() => Assert.Fail("Detached command ran"));
        zoom.Click += (_, _) => { bar.Items.Remove(zoom); bar.Items.Add(zoom); };
        Assert.True(peer.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(12, clicks);
        Assert.Null(peer.Name);
        Assert.False(peer.PerformAction(AccessibleActions.Invoke));
        Assert.NotSame(peer, root.GetChild(2));
    }

    [Fact]
    public void OverflowRequeriesOriginalRouteAndReleasesOnlyOwnedPopup()
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new Panel();
        var bar = panel.Controls.Add(new StatusBar());
        using var borrowed = new ContextMenu();
        bar.ContextMenu = borrowed;
        var route = new RoutedCommand("zoom");
        bool allowed = true;
        int count = 0;
        panel.CommandBindings.Add(new(route, (_, e) => {
            Assert.Same(bar, e.Source);
            count++;
            e.Handled = true;
        }, (_, e) => e.CanExecute = allowed));
        bar.Items.Add(new("ready") { Text = "Ready", MinimumWidth = 60 });
        bar.Items.Add(new("zoom") { Text = "100%", MinimumWidth = 90, Command = route });
        host.Show(panel, 130, 100);
        var more = bar.AccessibilityObject.GetChild(1)!;
        Assert.True(more.PerformAction(AccessibleActions.Focus));
        host.Input.PressKey(Keys.Space);
        var menu = Assert.IsType<ContextMenu>(bar.OverflowMenu);
        Assert.True(menu.Visible);
        var proxy = Assert.Single(menu.Items);
        Assert.True(proxy.Enabled);
        allowed = false;
        route.RaiseCanExecuteChanged();
        Assert.False(proxy.Enabled);
        allowed = true;
        route.RaiseCanExecuteChanged();
        host.Input.PressKey(Keys.Down);
        host.Input.PressKey(Keys.Enter);
        Assert.Equal(1, count);
        Assert.True(bar.Focused);
        Assert.True(more.PerformAction(AccessibleActions.Invoke));
        Assert.True(menu.IsDisposed);
        var last = bar.OverflowMenu!;
        host.Resize(400, 100);
        Assert.True(last.IsDisposed);
        Assert.False(more.PerformAction(AccessibleActions.Invoke));
        Assert.False(borrowed.IsDisposed);
    }

    [Fact]
    public void ActualPopupPointerRechecksOwnerAfterClickMutation()
    {
        using var host = ModernFormsTestHost.Create();
        var bar = new StatusBar();
        int count = 0;
        var item = new StatusBarItem("command") { Text = "Run", MinimumWidth = 150,
            Command = new DelegateCommand(() => Assert.Fail("A removed item executed")) };
        item.Click += (_, _) => { count++; bar.Items.Clear(); };
        bar.Items.Add(item);
        var window = host.Show(bar, 100, 50);
        host.Input.Click(new Point(80, 12));
        var popup = Assert.IsType<TestPopupHost>(window.ActivePopup);
        popup.LayoutUntilStable();
        using var pixels = popup.CaptureRenderedSnapshot();
        popup.Input.Click(new Point(12, 10));
        Assert.Equal(1, count);
        Assert.Empty(bar.Items);
        Assert.Null(bar.OverflowMenu);
        item.Dispose();
    }

    [Fact]
    public void RequeryCannotRunAnActionRetiredDuringFinalCanExecute()
    {
        using var host = ModernFormsTestHost.Create();
        var bar = new StatusBar();
        var item = new StatusBarItem("save") { Text = "Save" };
        bar.Items.Add(item);
        host.Show(bar);
        bool retire = false;
        item.Click += (_, _) => retire = true;
        item.Command = new DelegateCommand(() => Assert.Fail("Stale action executed"), () => {
            if (retire) item.Visible = false;
            return true;
        });
        var peer = bar.AccessibilityObject.GetChild(0)!;
        Assert.True(peer.PerformAction(AccessibleActions.Invoke));
        Assert.Null(peer.Parent);
        Assert.Equal(0, bar.AccessibilityObject.GetChildCount());
    }

    [Fact]
    public void ProtectedAncestorRedactsExistingPeersAndSuppressesActions()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new SensitivePanel();
        var bar = root.Controls.Add(new StatusBar { Text = "Fallback" });
        bar.Items.Add(new("private") { Text = "Sensitive", Command = new DelegateCommand(() => Assert.Fail()) });
        host.Show(root);
        var peer = bar.AccessibilityObject.GetChild(0)!;
        Assert.Equal("Sensitive", peer.Name);
        Assert.NotEqual("Fallback", bar.AccessibilityObject.Name);
        root.Redact = true;
        Assert.Null(peer.Name);
        Assert.Null(peer.AutomationId);
        Assert.Null(peer.Parent);
        Assert.False(peer.PerformAction(AccessibleActions.Invoke));
    }

    private sealed class SensitivePanel : Panel
    {
        public bool Redact { get; set; }
        protected override AccessibleObject CreateAccessibilityInstance() => new SensitivePeer(this);

        private sealed class SensitivePeer(SensitivePanel panel) : ControlAccessibleObject(panel)
        {
            public override bool IsSensitive => panel.Redact;
        }
    }

    [Fact]
    public void OverflowPagesBoundWorkAndRetireStaleProxies()
    {
        using var host = ModernFormsTestHost.Create();
        var bar = new StatusBar();
        int executions = 0;
        for (int i = 0; i < 1000; ++i)
            bar.Items.Add(new($"section{i}") { Text = $"Section {i}", MinimumWidth = 100,
                Command = new DelegateCommand(() => executions++) });
        bar.OverflowText = "Więcej";
        bar.PreviousPageText = "Wstecz";
        bar.NextPageText = "Dalej";
        host.Show(bar, 90, 60);
        var more = bar.AccessibilityObject.GetChild(0)!;
        Assert.True(more.PerformAction(AccessibleActions.Focus));
        Assert.True(more.PerformAction(AccessibleActions.Invoke));
        var first = bar.OverflowMenu!;
        Assert.Equal("Więcej", more.Name);
        Assert.Equal("Dalej", first.Items[^1].Text);
        Assert.Equal(9, first.Items.Count);
        var stale = first.Items[0];
        host.Input.PressKey(Keys.Up);
        host.Input.PressKey(Keys.Enter);
        var second = bar.OverflowMenu!;
        Assert.NotSame(first, second);
        Assert.Equal(10, second.Items.Count);
        Assert.Equal("Wstecz", second.Items[0].Text);
        Assert.Equal("Section 8", second.Items[1].Text);
        stale.OnClick(new MouseEventArgs(MouseButtons.Left, 1, 0, 0, Point.Empty));
        Assert.Equal(0, executions);
        host.Input.PressKey(Keys.Escape);
        Assert.True(second.IsDisposed);
        bar.ShowOverflow = false;
        Assert.Empty(bar.Arrange().Slots);
        Assert.Null(more.Parent);
        bar.ShowOverflow = true;
        Assert.NotSame(more, bar.AccessibilityObject.GetChild(0));
    }
}
