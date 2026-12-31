using System.Drawing;
using System.Runtime.CompilerServices;
using ModernFormsNext.Accessibility;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class PieMenuLifetimeTests
{
    private static readonly Point Center = new(140, 140);
    private static readonly Point East = new(210, 140);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReentrantSessionWinsOverEarlierInvalidate(bool opening)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var origin = root.Controls.Add(new Button { Left = 300 });
        var menu = root.Controls.Add(new PieMenu());
        menu.Items.Add("Brush");
        host.Show(root, 420, 340);
        host.Input.Focus(origin);
        menu.Open(Center);
        int callbacks = 0;
        menu.Invalidated += (_, _) =>
        {
            if (++callbacks != 1) return;
            if (opening) menu.Close();
            else menu.Open(East);
        };
        if (opening) menu.Open(East);
        else menu.Close();
        Assert.True(callbacks > 0);
        Assert.Equal(!opening, menu.Visible);
        Assert.Same(opening ? (Control)origin : menu, host.FocusedControl);
        menu.Close();
        Assert.Same(origin, host.FocusedControl);
    }

    [Theory]
    [InlineData("command")]
    [InlineData("text")]
    [InlineData("weight")]
    [InlineData("insert")]
    public void MutationCannotDispatchFromSynchronousInvalidation(string mutation)
    {
        using var host = ModernFormsTestHost.Create();
        var menu = new PieMenu { GapAngle = 0 };
        int calls = 0;
        var item = menu.Items.Add(new PieMenuItem { Text = "Ink", Command = new DelegateCommand(_ => calls++) });
        host.Show(menu, 280, 320);
        host.Input.PointerDown(East);
        var stale = menu.AccessibilityObject.GetChild(0)!;
        bool callback = false, accepted = false;
        menu.Invalidated += (_, _) =>
        {
            if (callback) return;
            callback = true;
            accepted = menu.AccessibilityObject.GetChild(0)?.PerformAction(AccessibleActions.Invoke) == true;
            menu.Open(Center);
        };
        switch (mutation)
        {
            case "command": item.Command = new DelegateCommand(_ => calls += 2); break;
            case "text": item.Text = "Brush"; break;
            case "weight": item.Weight = 2; break;
            case "insert": menu.Items.Add("Other"); break;
        }
        host.Input.PointerUp(East);
        Assert.True(callback);
        Assert.False(accepted);
        Assert.False(stale.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(0, calls);
        Assert.False(menu.Capture);
        Assert.True(menu.Visible);
        Assert.True(menu.AccessibilityObject.GetChild(0)!.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(mutation == "command" ? 2 : 1, calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PagingRetiresEntriesAndNotifiesBeforeSelection(bool touch)
    {
        using var host = ModernFormsTestHost.Create();
        var menu = new PieMenu { ListMode = true };
        for (int i = 0; i < 256; ++i) menu.Items.Add(i.ToString());
        host.Show(menu, 160, 120);
        menu.Open(Center);
        var root = menu.AccessibilityObject;
        var original = root.GetChild(0)!;
        host.Input.PressKey(Keys.Home);
        host.Input.PressKey(Keys.Down);
        Assert.Same(original, root.GetChild(0));
        var events = new List<AccessibleEvents>();
        root.ClientNotification += (_, e) => events.Add(e.EventId);
        void Forward()
        {
            if (!touch) { host.Input.PressKey(Keys.Down); return; }
            host.Input.Touch(42, ControlSurfacePointerAction.Down, new(100, 100));
            host.Input.Touch(42, ControlSurfacePointerAction.Up, new(100, 100));
        }
        Forward();
        Assert.Equal(touch ? "2" : "1", root.GetChild(0)!.Name);
        Assert.True(events.IndexOf(AccessibleEvents.Reorder) >= 0);
        Assert.True(events.IndexOf(AccessibleEvents.Reorder) < events.IndexOf(AccessibleEvents.Selection));
        Assert.False(original.PerformAction(AccessibleActions.Invoke));
        // The debugger can root the GetChild result inspected above for this entire
        // method. Begin the weak-reference sample on a fresh, unobserved page.
        Forward();
        var weak = Walk(root, Forward);
        host.Input.PressKey(Keys.Home);
        Assert.Equal("0", root.GetChild(0)!.Name);
        Assert.NotSame(original, root.GetChild(0));
        Assert.False(original.PerformAction(AccessibleActions.Invoke));
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.All(weak, peer => Assert.False(peer.IsAlive));
        GC.KeepAlive(root);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference[] Walk(AccessibleObject root, Action forward)
    {
        var weak = new WeakReference[100];
        for (int i = 0; i < weak.Length; ++i)
        {
            weak[i] = new WeakReference(root.GetChild(0)!);
            forward();
        }
        return weak;
    }

    [Fact]
    public void OwnershipIsValidatedBeforeAnyCollectionOrSelectionChange()
    {
        using var first = new PieMenu();
        using var other = new PieMenu();
        var branch = first.Items.Add("Branch");
        var leaf = branch.Items.Add("Leaf");
        Assert.Throws<InvalidOperationException>(() => first.Items.Add(branch));
        Assert.Throws<InvalidOperationException>(() => other.Items.Add(leaf));
        Assert.Throws<InvalidOperationException>(() => first.Items[0] = leaf);
        Assert.Same(branch, Assert.Single(first.Items));
        Assert.Same(leaf, Assert.Single(branch.Items));
        Assert.Empty(other.Items);
    }

    [Fact]
    public void DetachedTreesTransferOnlyAfterRemovalAndRejectCyclesAndForeignDescendants()
    {
        using var one = new PieMenu();
        using var two = new PieMenu();
        using var ordinary = new Menu();
        var branch = new MenuItem("Group");
        var leaf = branch.Items.Add("Leaf");
        Assert.Throws<InvalidOperationException>(() => leaf.Items.Add(branch));
        Assert.Throws<InvalidOperationException>(() => branch.Items.Add(branch));
        one.Items.Add(branch);
        Assert.Throws<InvalidOperationException>(() => ordinary.Items.Add(leaf));
        Assert.Throws<InvalidOperationException>(() => new MenuDropDown(branch));
        Assert.Throws<InvalidOperationException>(() => leaf.Items.Add(branch));
        Assert.True(one.Items.Remove(branch));
        two.Items.Add(branch);
        one.Dispose();
        Assert.Same(leaf, Assert.Single(two.Items[0].Items));
        Assert.True(leaf.Enabled);

        using var duplicate = new MenuItem("Detached");
        var repeated = duplicate.Items.Add("Repeated");
        duplicate.Items.Add(repeated);
        Assert.Throws<InvalidOperationException>(() => two.Items.Add(duplicate));
        // An ordinary collection can contain the same instance twice. Removing
        // only one occurrence clears Parent but leaves the other reference live.
        duplicate.Items.RemoveAt(0);
        Assert.Throws<InvalidOperationException>(() => two.Items.Add(repeated));
        var owned = ordinary.Items.Add("Existing");
        Assert.Throws<InvalidOperationException>(() => two.Items.Add(owned));
        using var disposed = new MenuItem("Retired");
        disposed.Dispose();
        Assert.Throws<InvalidOperationException>(() => two.Items.Add(disposed));
        Assert.Same(branch, Assert.Single(two.Items));
    }

    [Theory]
    [InlineData("insert")]
    [InlineData("clear")]
    [InlineData("replace")]
    public void ThrowingReorderObserversLeaveOneCoherentTreeAndReleaseTheDispatchGuard(string operation)
    {
        using var host = ModernFormsTestHost.Create();
        var menu = new PieMenu { GapAngle = 0 };
        var root = new Panel();
        root.Controls.Add(menu);
        int calls = 0;
        using var old = menu.Items.Add("Old", onClick: (_, _) => calls++);
        using var fresh = new MenuItem("New", onClick: (_, _) => calls++);
        host.Show(root, 280, 320);
        host.Input.PointerDown(East);
        var peer = menu.AccessibilityObject;
        bool accepted = false;
        void Throw(object? sender, AccessibleObjectNotificationEventArgs e)
        {
            if (e.EventId != AccessibleEvents.Reorder) return;
            accepted = peer.GetChild(0)?.PerformAction(AccessibleActions.Invoke) == true;
            throw new InvalidOperationException("observer");
        }
        peer.ClientNotification += Throw;
        var error = Assert.Throws<InvalidOperationException>(() =>
        {
            if (operation == "insert") menu.Items.Insert(0, fresh);
            if (operation == "clear") menu.Items.Clear();
            if (operation == "replace") menu.Items[0] = fresh;
        });
        peer.ClientNotification -= Throw;
        Assert.Equal("observer", error.Message);
        Assert.False(accepted);
        Assert.False(menu.Capture);
        host.Input.PointerUp(East);
        Assert.Equal(0, calls);
        if (operation != "insert") Assert.Null(old.Parent);
        if (operation == "clear") { Assert.Empty(menu.Items); menu.Items.Add(fresh); }
        Assert.Same(fresh, menu.Items[0]);
        Assert.NotNull(fresh.Parent);
        Assert.True(peer.GetChild(0)!.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(1, calls);
    }

    [Fact]
    public void StationaryLogicalPointSurvivesDpiAndFontChange()
    {
        using var host = ModernFormsTestHost.Create();
        var menu = new PieMenu { StartAngle = 0, GapAngle = 0 };
        var calls = new List<int>();
        for (int i = 0; i < 4; i++)
        {
            int id = i;
            menu.Items.Add(i.ToString(), onClick: (_, _) => calls.Add(id));
        }
        var window = host.Show(menu, 280, 320);
        var point = new Point(180, 180);
        host.Input.PointerDown(point);
        Assert.Same(menu.Items[0], menu.PreviewItem);
        window.SetRenderScale(2.25);
        menu.Style.FontSize = 36;
        host.Input.Move(point);
        Assert.Same(menu.Items[0], menu.PreviewItem);
        host.Input.PointerUp(point);
        Assert.Equal([0], calls);
    }

    [Theory]
    [InlineData(RightToLeft.Yes)]
    [InlineData(RightToLeft.No)]
    public void OddForcedListFooterBoundsAgreeWithEveryHitPixel(RightToLeft rtl)
    {
        using var host = ModernFormsTestHost.Create();
        var menu = new PieMenu { RightToLeft = rtl, InnerRadius = 100 };
        for (int i = 0; i < 5; i++) menu.Items.Add(i.ToString());
        host.Show(menu, 101, 71);
        var root = menu.AccessibilityObject;
        Assert.Equal(5, root.GetChildCount());
        for (int i = 1; i < 5; i++)
        {
            var peer = root.GetChild(i)!;
            var bounds = peer.Bounds;
            Assert.True(bounds.Width > 0);
            for (int x = bounds.Left; x < bounds.Right; x++)
                Assert.Same(peer, root.HitTest(x, bounds.Top));
        }
    }

    private sealed class ThrowOnRemoval : System.Windows.Input.ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove => throw new InvalidOperationException("unsubscribe");
        }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => throw new InvalidOperationException();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ThrowingUnsubscribeCannotSplitOwnership(bool clear)
    {
        using var host = ModernFormsTestHost.Create();
        var menu = new PieMenu();
        host.Show(menu, 280, 320);
        using var old = menu.Items.Add(new MenuItem("Old") { Command = new ThrowOnRemoval() });
        using var second = menu.Items.Add("Second");
        using var replacement = new MenuItem("New");
        var error = Assert.Throws<InvalidOperationException>(() =>
        {
            if (clear) menu.Items.Clear();
            else menu.Items[0] = replacement;
        });
        Assert.Equal("unsubscribe", error.Message);
        Assert.Null(old.Parent);
        Assert.DoesNotContain(old, menu.Items);
        if (clear)
        {
            Assert.Empty(menu.Items);
            Assert.Null(second.Parent);
        }
        else
        {
            Assert.Same(replacement, menu.Items[0]);
            Assert.Same(second.Parent, replacement.Parent);
            Assert.NotNull(replacement.Parent);
        }
    }

    [Fact]
    public void ReopeningDuringAcceptedCloseKeepsTheNewSessionAndDispatchesOnlyOnce()
    {
        using var host = ModernFormsTestHost.Create();
        var menu = new PieMenu { GapAngle = 0 };
        int calls = 0;
        bool reopened = false;
        menu.Items.Add("Ink").Command = new DelegateCommand(_ =>
        {
            calls++;
            menu.Invalidated += (_, _) =>
            {
                if (reopened) return;
                reopened = true;
                menu.Open(Center);
            };
        });
        host.Show(menu, 280, 320);
        menu.Open(Center);
        host.Input.PointerDown(East);
        host.Input.PointerUp(East);
        Assert.True(reopened);
        Assert.True(menu.Visible);
        Assert.True(menu.Focused);
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ForcedListPreservesPreferenceUntilTheRingFits(bool preferList)
    {
        using var host = ModernFormsTestHost.Create();
        var menu = new PieMenu { ListMode = preferList, Size = new Size(101, 71) };
        var item = menu.Items.Add(new PieMenuItem { Text = "Ink" });
        host.Show(new Panel { Controls = { menu } }, 400, 400);
        menu.Open(Center);
        host.Input.PressKey(Keys.Home);
        var peer = menu.AccessibilityObject;
        var toggle = peer.GetChild(1)!;
        Assert.Equal("List only", toggle.Name);
        AssertInactiveFooter(host, menu, toggle, item);
        host.Input.PressKey(Keys.F2);
        Assert.Same(item, menu.PreviewItem);
        Assert.Equal(preferList, menu.ListMode);
        menu.Size = new Size(280, 320);
        Assert.Equal(preferList ? "Ring" : "List", peer.GetChild(1)!.Name);
        Assert.True(peer.GetChild(1)!.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(!preferList, menu.ListMode);
        if (menu.ListMode) host.Input.PressKey(Keys.F2);
        Assert.False(menu.ListMode);
        Assert.Equal(3, peer.GetChildCount());
        item.Weight = 0;
        Assert.Equal("List only", peer.GetChild(1)!.Name);
        Assert.False(peer.GetChild(1)!.PerformAction(AccessibleActions.Invoke));
        for (int i = 0; i < 64; i++) menu.Items.Add(i.ToString());
        var crowded = peer.GetChild(peer.GetChildCount() - 4)!;
        Assert.Equal("List only", crowded.Name);
        Assert.Equal(AccessibleActions.None, crowded.SupportedActions);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EndpointFootersPreserveTheSelectedRow(bool last)
    {
        using var host = ModernFormsTestHost.Create();
        var menu = new PieMenu { ListMode = true };
        for (int i = 0; i < 6; i++) menu.Items.Add(i.ToString());
        host.Show(menu, 160, 120);
        menu.Open(Center);
        host.Input.PressKey(last ? Keys.End : Keys.Home);
        if (!last) host.Input.PressKey(Keys.Down);
        var peer = menu.AccessibilityObject;
        var endpoint = peer.GetChild(last ? 4 : 3)!;
        Assert.Equal(last ? "Next" : "Prev", endpoint.Name);
        AssertInactiveFooter(host, menu, endpoint, menu.Items[last ? 5 : 1]);
        Assert.True(peer.GetChild(last ? 3 : 4)!.PerformAction(AccessibleActions.Invoke));
        Assert.Same(menu.Items[2], menu.PreviewItem);
    }

    private static void AssertInactiveFooter(ModernFormsTestHost host, PieMenu menu, AccessibleObject button, MenuItem selected)
    {
        Assert.Same(selected, menu.PreviewItem);
        Assert.False(button.PerformAction(AccessibleActions.Invoke));
        Assert.Same(selected, menu.PreviewItem);
        Assert.Equal(AccessibleActions.None, button.SupportedActions);
        Assert.True(button.State.HasFlag(AccessibleStates.Unavailable));
        var bounds = button.Bounds;
        var center = new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
        Assert.Same(button, menu.AccessibilityObject.HitTest(center.X, center.Y));
        host.Input.Touch(41, ControlSurfacePointerAction.Down, center);
        Assert.Same(selected, menu.PreviewItem);
        host.Input.Touch(41, ControlSurfacePointerAction.Up, center);
        Assert.Same(selected, menu.PreviewItem);
        Assert.False(menu.Capture);
    }
}
