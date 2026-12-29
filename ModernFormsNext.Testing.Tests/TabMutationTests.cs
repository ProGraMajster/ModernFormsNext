using System.Drawing;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class TabMutationTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EmptyStripDetachesAndCanSelectTheSameItemAgain(bool clear)
    {
        using var strip = new TabStrip();
        var item = strip.Tabs.Add("A");
        var changes = new List<TabStripItem?>();
        strip.SelectedTabChanged += (_, _) => changes.Add(strip.SelectedTab);

        if (clear) strip.Tabs.Clear();
        else strip.Tabs.RemoveAt(0);

        Assert.Null(strip.SelectedTab);
        Assert.Equal(-1, strip.SelectedIndex);
        Assert.Null(item.Parent);
        Assert.False(item.Selected);
        Assert.Equal(-1, strip.Tabs.FocusedIndex);
        strip.Tabs.Clear();
        strip.Tabs.Add(item);
        Assert.Equal(new TabStripItem?[] { null, item }, changes);
        Assert.Same(strip, item.Parent);
    }

    [Fact]
    public void StripTracksIdentityAndNotifiesEvenWhenTheSlotIsUnchanged()
    {
        using var strip = new TabStrip();
        IList<TabStripItem> items = strip.Tabs;
        var a = strip.Tabs.Add("A");
        var b = strip.Tabs.Add("B");
        var c = strip.Tabs.Add("C");
        strip.SelectedTab = b;
        var changes = new List<TabStripItem?>();
        strip.SelectedTabChanged += (_, _) => {
            Assert.Equal(strip.SelectedIndex, strip.Tabs.FocusedIndex);
            changes.Add(strip.SelectedTab);
        };
        items.Insert(1, new TabStripItem("Before"));
        Assert.Same(b, strip.SelectedTab);
        Assert.Equal(2, strip.Tabs.FocusedIndex);
        items.RemoveAt(1);
        Assert.Same(b, strip.SelectedTab);
        items[2] = new TabStripItem("After");
        Assert.Null(c.Parent);
        items[1] = b;
        Assert.Empty(changes);
        var replacement = new TabStripItem("Replacement");
        items[1] = replacement;
        Assert.Null(b.Parent);
        Assert.Same(replacement, strip.SelectedTab);
        items.RemoveAt(1);
        Assert.Same(a, strip.SelectedTab);
        items.RemoveAt(0);
        Assert.Equal(new[] { replacement, a, items[0] }, changes);
        strip.SelectedIndex = -1;
        items.Add(b);
        items.RemoveAt(0);
        Assert.Null(strip.SelectedTab);
        Assert.Equal(4, changes.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => strip.SelectedIndex = items.Count);
    }

    [Fact]
    public void InvalidOwnershipCannotCorruptEitherCollection()
    {
        using var strip = new TabStrip();
        using var other = new TabStrip();
        var a = strip.Tabs.Add("A");
        var b = other.Tabs.Add("B");
        Assert.Throws<ArgumentException>(() => strip.Tabs.Add(a));
        Assert.Throws<ArgumentException>(() => strip.Tabs[0] = b);
        Assert.Throws<ArgumentNullException>(() => strip.Tabs[0] = null!);
        Assert.Same(strip, a.Parent);
        Assert.Same(other, b.Parent);
        Assert.Single(strip.Tabs);

        using var tabs = new TabControl();
        using var second = new TabControl();
        var page = tabs.AddTab("Page");
        var foreign = second.AddTab("Foreign");
        Assert.Throws<ArgumentException>(() => tabs.TabPages.Add(page));
        Assert.Throws<ArgumentException>(() => tabs.TabPages[0] = foreign);
        Assert.Throws<ArgumentNullException>(() => tabs.TabPages[0] = null!);
        Assert.Same(page, tabs.SelectedTabPage);
        Assert.Same(second, foreign.Parent);
    }

    [Fact]
    public void PageVisibilityAndNotificationsFollowReplacementClearAndClose()
    {
        using var host = ModernFormsTestHost.Create();
        var tabs = new TabControl();
        var window = host.Show(tabs, 520, 200);
        using var first = tabs.AddTab("A");
        using var second = tabs.AddTab("B");
        using var replacement = new TabPage("C") { Closable = true };
        var changes = new List<TabPage?>();
        tabs.SelectedIndexChanged += (_, _) => {
            Assert.Equal(tabs.TabPages.Count, tabs.Controls.OfType<TabPage>().Count());
            Assert.Same(tabs.SelectedTabPage, tabs.TabPages.SingleOrDefault(p => p.Visible));
            changes.Add(tabs.SelectedTabPage);
        };
        tabs.Controls.SetChildIndex(second, 0);
        tabs.TabPages.Remove(first);
        Assert.Null(first.Parent);
        Assert.Same(second, tabs.SelectedTabPage);
        tabs.TabPages.Insert(0, first);
        tabs.TabPages[1] = second;
        Assert.Empty(changes);
        tabs.TabPages[1] = replacement;
        Assert.Null(second.Parent);
        Assert.Null(second.TabStripItem.Parent);
        Assert.True(tabs.CloseTab(replacement));
        Assert.Same(first, tabs.SelectedTabPage);
        tabs.TabPages.Add(second);
        tabs.TabPages.Clear();
        Assert.Null(first.Parent);
        Assert.Null(second.TabStripItem.Parent);
        Assert.Equal(-1, tabs.SelectedIndex);
        tabs.TabPages.Clear();
        tabs.TabPages.Add(replacement);
        Assert.True(tabs.CloseTab(replacement));
        Assert.Equal(new TabPage?[] { replacement, first, null, replacement, null }, changes);
        using var frame = window.CaptureRenderedSnapshot();
    }

    [Fact]
    public void SelectionHandlerCanRepopulateAfterClear()
    {
        using var host = ModernFormsTestHost.Create();
        var tabs = new TabControl();
        host.Show(tabs, 520, 200);
        using var page = tabs.AddTab("A");
        int calls = 0;
        tabs.SelectedIndexChanged += (_, _) => {
            calls++;
            if (tabs.SelectedTabPage is null) {
                Assert.Null(page.Parent);
                Assert.Null(page.TabStripItem.Parent);
                tabs.TabPages.Add(page);
            }
        };
        tabs.TabPages.Clear();
        Assert.Equal(2, calls);
        Assert.Same(page, tabs.SelectedTabPage);
        Assert.True(page.Visible);
    }

    [Fact]
    public void PointerAndKeyboardUseCurrentHeadersAfterMutation()
    {
        using var host = ModernFormsTestHost.Create();
        var strip = new TabStrip { ShowCloseButtons = true };
        var a = strip.Tabs.Add("A");
        var b = strip.Tabs.Add(new TabStripItem("B") { Closable = true });
        var window = host.Show(strip, 480, 60);
        using var frame = window.CaptureRenderedSnapshot();
        window.Input.Click(new Point(b.Bounds.Left + 4, b.Bounds.Top + 8));
        Assert.Same(b, strip.SelectedTab);
        using var selected = window.CaptureRenderedSnapshot();
        Assert.False(b.CloseButtonBounds.IsEmpty);
        var close = new Point(b.CloseButtonBounds.Left + 2, b.CloseButtonBounds.Top + 2);
        window.Input.Move(close);
        Assert.True(b.Hovered && b.CloseButtonHovered);
        strip.Tabs.RemoveAt(0);
        Assert.False(b.Hovered || b.CloseButtonHovered);
        Assert.Equal(0, strip.Tabs.FocusedIndex);
        strip.Tabs.Clear();
        strip.Tabs.Add(a);
        strip.Tabs.Add(b);
        Assert.False(b.Hovered || b.CloseButtonHovered);
        Assert.Same(strip, window.FocusedControl);
        window.Input.PressKey(Keys.Right);
        Assert.Same(b, strip.SelectedTab);
        int closes = 0;
        strip.TabCloseButtonClicked += (_, args) => {
            closes++;
            strip.Tabs.Remove(args.Item);
        };
        using var restored = window.CaptureRenderedSnapshot();
        window.Input.Click(close);
        Assert.Equal(1, closes);
        Assert.Same(a, strip.SelectedTab);
        Assert.False(b.Hovered || b.CloseButtonHovered);
        Assert.Equal(-1, strip.Tabs.CloseButtonHoveredIndex);
    }

    [Fact]
    public void ReentrantStripEditsPreserveNestedSelectionAndRetireOldCallbacks()
    {
        using var host = ModernFormsTestHost.Create();
        var strip = new TabStrip();
        var window = host.Show(strip, 480, 60);
        var original = strip.Tabs.Add("A");
        var replacement = new TabStripItem("B");
        var seen = new List<TabStripItem?>();
        strip.SelectedTabChanged += (_, _) => {
            seen.Add(strip.SelectedTab);
            if (strip.SelectedTab == replacement)
                strip.Tabs.Clear();
            else if (strip.SelectedTab is null)
                strip.Tabs.Add(original);
        };
        strip.Tabs[0] = replacement;
        Assert.Equal(new TabStripItem?[] { replacement, null, original }, seen);
        Assert.Same(original, strip.SelectedTab);
        using var frame = window.CaptureRenderedSnapshot();
        int invalidations = 0;
        strip.Invalidated += (_, _) => invalidations++;
        replacement.Text = "Detached";
        Assert.Equal(0, invalidations);
        original.Text = "Attached";
        Assert.True(invalidations > 0);
    }

    [Fact]
    public void ImplicitCloseUsesTheCurrentPageAndHonorsCancellation()
    {
        using var host = ModernFormsTestHost.Create();
        var tabs = new TabControl { ShowCloseButtons = true };
        using var first = tabs.AddTab("A");
        using var second = tabs.AddClosableTab("B");
        var window = host.Show(tabs, 520, 200);
        Assert.False(first.Visible);
        Assert.True(second.Visible);
        tabs.TabPages.Remove(first);
        tabs.TabPages.Insert(0, first);
        var order = new List<string>();
        tabs.TabClosing += (_, e) => {
            order.Add("closing");
            e.Cancel = order.Count == 1;
        };
        tabs.SelectedIndexChanged += (_, _) => order.Add("selection");
        tabs.TabClosed += (_, _) => order.Add("closed");
        using var frame = window.CaptureRenderedSnapshot();
        var bounds = second.TabStripItem.CloseButtonBounds;
        Assert.False(bounds.IsEmpty);
        var close = new Point(bounds.Left + 5, bounds.Top + 5);
        window.Input.Click(close);
        Assert.Same(second, tabs.SelectedTabPage);
        window.Input.Click(close);
        Assert.Equal(new[] { "closing", "closing", "selection", "closed" }, order);
        Assert.Same(first, tabs.SelectedTabPage);
        Assert.True(first.Visible);
        Assert.Null(second.TabStripItem.Parent);
        Assert.False(second.TabStripItem.CloseButtonHovered);
    }

    [Fact]
    public void ClosingHandlerCanClearPagesWithoutAnotherCloseOrStaleIndex()
    {
        using var tabs = new TabControl();
        using var first = tabs.AddClosableTab("A");
        using var second = tabs.AddClosableTab("B");
        using var third = tabs.AddClosableTab("C");
        int closed = 0;
        tabs.TabClosed += (_, _) => closed++;
        tabs.TabClosing += (_, _) => tabs.TabPages.Clear();
        tabs.CloseAllTabsExcept(first);
        Assert.Empty(tabs.TabPages);
        Assert.Null(tabs.SelectedTabPage);
        Assert.Equal(0, closed);
    }

    [Fact]
    public void RemovingAndReaddingAPageDuringParentChangeKeepsItVisible()
    {
        using var host = ModernFormsTestHost.Create();
        var tabs = new TabControl();
        host.Show(tabs, 520, 200);
        using var page = tabs.AddTab("A");
        int changes = 0;
        tabs.SelectedIndexChanged += (_, _) => changes++;
        tabs.ControlRemoved += Reattach;
        void Reattach(object? sender, EventArgs<Control> args)
        {
            tabs.ControlRemoved -= Reattach;
            tabs.TabPages.Add(page);
        }
        tabs.TabPages.RemoveAt(0);
        Assert.Same(page, tabs.SelectedTabPage);
        Assert.True(page.Visible);
        Assert.Equal(0, changes);
    }
}
