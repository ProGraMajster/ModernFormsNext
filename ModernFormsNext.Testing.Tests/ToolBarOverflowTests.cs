using System.Drawing;
using ModernFormsNext.WindowKit.Input;
using ModernFormsNext.Accessibility;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class ToolBarOverflowTests
{
    private static Point Center(MenuItem item) => new(item.Bounds.Left + item.Bounds.Width / 2, item.Bounds.Top + item.Bounds.Height / 2);

    private static ToolBar Create(Panel root)
    {
        var bar = root.Controls.Add(new ToolBar { AllowOverflow = true });
        for (int i = 0; i < 12; i++) bar.Items.Add($"Action {i}");
        return bar;
    }

    [Fact]
    public void GalleryResizeAndTouchInvokeSameCommandOnce()
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new ControlGallery.Panels.ToolBarPanel();
        var window = host.Show(panel, 1800, 600);
        var bar = panel.Controls.OfType<ToolBar>().Single(b => b.AllowOverflow);
        using var wide = window.CaptureRenderedSnapshot();
        var refresh = bar.Items.Last();
        Assert.NotNull(bar.Items[0].Image);
        Assert.True(bar.ClientRectangle.Contains(refresh.Bounds));
        window.Resize(320, 600);
        using var narrow = window.CaptureRenderedSnapshot();
        var button = Enumerable.Range(0, bar.ClientRectangle.Width)
            .Select(x => bar.GetItemAtLocation(new Point(x, 10))).Last(i => i != null)!;
        Assert.Equal("More", button.Text);
        Assert.Contains(refresh, button.Items);
        var parent = refresh.Parent;
        window.Input.Click(Center(button));
        var popup = Assert.IsType<TestPopupHost>(window.ActivePopup);
        using var rows = popup.CaptureRenderedSnapshot();
        Assert.Same(parent, refresh.Parent);
        Assert.Same(refresh, Assert.IsType<MenuDropDown>(popup.Window.Controls[0]).GetItemAtLocation(Center(refresh)));
        popup.Input.Touch(1, ControlSurfacePointerAction.Down, Center(refresh));
        popup.Input.Touch(1, ControlSurfacePointerAction.Up, Center(refresh));
        Assert.True(refresh.Checked);
        Assert.Equal("Refresh on", panel.Controls.OfType<Label>().Single().Text);
        Assert.Null(window.ActivePopup);
        window.Resize(1800, 600);
        using var restored = window.CaptureRenderedSnapshot();
        window.Input.Click(Center(refresh));
        Assert.False(refresh.Checked);
    }

    [Fact]
    public void TinyWidthKeyboardNestedPopupEscapeAndDisposal()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var bar = Create(root);
        int calls = 0;
        bar.Items[0].OverflowPriority = int.MaxValue;
        bar.Items[0].Items.Add("Nested", onClick: (_, _) => calls++);
        var window = host.Show(root, 24, 540);
        using var pixels = window.CaptureRenderedSnapshot();
        var button = Assert.IsType<MenuItem>(bar.GetItemAtLocation(new Point(5, 5)));
        Assert.Equal(12, button.Items.Count);
        Assert.True(window.Input.Focus(bar));
        window.Input.PressKey(Keys.End);
        window.Input.PressKey(Keys.Enter);
        Assert.NotNull(window.ActivePopup);
        window.Input.PressKey(Keys.Right);
        Assert.Equal(2, window.Popups.Count(p => p.IsVisible));
        window.Input.PressKey(Keys.Enter);
        Assert.Equal(1, calls);
        Assert.Null(window.ActivePopup);
        window.Input.PressKey(Keys.Enter);
        window.Input.PressKey(Keys.Escape);
        Assert.DoesNotContain(window.Popups, p => p.IsVisible);
        window.Input.Click(Center(button));
        Assert.NotNull(window.ActivePopup);
        bar.Dispose();
        Assert.Empty(window.Popups);
    }

    [Fact]
    public void ResizeDuringPressCancelsAndRepeatedReflowDoesNotStealFocus()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var bar = Create(root);
        var window = host.Show(root, 1600, 500);
        using var pixels = window.CaptureRenderedSnapshot();
        int calls = 0;
        bar.Items[0].Click += (_, _) => calls++;
        window.Input.PointerDown(new Point(10, 10));
        window.Resize(30, 500);
        window.Input.PointerUp(new Point(10, 10));
        Assert.Equal(0, calls);
        Assert.Null(window.ActivePopup);
        for (int i = 0; i < 20; i++) {
            window.Resize(30, 500);
            using var narrow = window.CaptureRenderedSnapshot();
            window.Input.Click(new Point(10, 10));
            Assert.NotNull(window.ActivePopup);
            window.Resize(1600, 500);
            using var wide = window.CaptureRenderedSnapshot();
            Assert.Null(window.ActivePopup);
            Assert.True(bar.Selected);
            Assert.Same(bar.Items[0], bar.GetItemAtLocation(new Point(10, 10)));
        }
    }

    [Fact]
    public void AccessibleProjectionPreservesCommandSourceAndLiveState()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var bar = Create(root);
        var window = host.Show(root, 50, 520);
        var command = new RoutedCommand("Save");
        var action = bar.Items[2];
        bool allowed = false;
        int calls = 0;
        bar.CommandBindings.Add(new(command, (_, e) => {
            Assert.Same(bar, e.Source);
            Assert.Equal("current", e.Parameter);
            calls++;
            e.Handled = true;
        }, (_, e) => e.CanExecute = allowed));
        action.CommandTarget = bar;
        action.Command = command;
        using var narrow = window.CaptureRenderedSnapshot();
        var tree = bar.AccessibilityObject;
        Assert.Equal(1, tree.GetChildCount());
        var button = tree.GetChild(0)!;
        Assert.Equal("More", button.Name);
        Assert.True(button.PerformAction(AccessibleActions.Expand));
        var peer = button.GetChild(2)!;
        Assert.Same(button, peer.Parent);
        Assert.False(peer.PerformAction(AccessibleActions.Invoke));
        allowed = true;
        command.RaiseCanExecuteChanged();
        action.Checked = true;
        action.CommandParameter = "current";
        Assert.True(peer.State.HasFlag(AccessibleStates.Checked));
        Assert.True(peer.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(1, calls);
        Assert.Null(window.ActivePopup);
        window.Resize(1600, 520);
        using var wide = window.CaptureRenderedSnapshot();
        Assert.Same(peer, tree.GetChild(2));
        Assert.Same(tree, peer.Parent);
    }

    [Theory]
    [InlineData(1d)]
    [InlineData(1.5d)]
    [InlineData(2d)]
    public void PriorityAndSeparatorsPreserveTwoIndependentGroups(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var bar = root.Controls.Add(new ToolBar { AllowOverflow = true, RightToLeft = RightToLeft.Yes });
        bar.Items.Add(new MenuSeparatorItem());
        var first = bar.Items.Add("A");
        var second = bar.Items.Add("B");
        var separator = bar.Items.Add(new MenuSeparatorItem());
        bar.Items.Add(new MenuSeparatorItem());
        var third = bar.Items.Add("C");
        var last = bar.Items.Add("D");
        bar.Items.Add(new MenuSeparatorItem());
        first.OverflowPriority = third.OverflowPriority = 10;
        // Long low priority labels force both groups to cross the boundary.
        second.Text = "Secondary export action";
        last.Text = "Secondary print action";
        var window = host.Show(root, new TestViewport(210, 480, scale));
        using var pixels = window.CaptureRenderedSnapshot();
        Assert.Equal(bar.ClientRectangle.Right, first.Bounds.Right);
        Assert.True(first.Bounds.Left >= separator.Bounds.Right);
        Assert.True(separator.Bounds.Left >= third.Bounds.Right);
        var button = bar.GetItemAtLocation(new Point(third.Bounds.Left - 1, 5))!;
        Assert.Equal("More", button.Text);
        Assert.Equal(3, button.Items.Count);
        Assert.Same(second, button.Items[0]);
        Assert.Same(last, button.Items[2]);
        Assert.IsType<MenuSeparatorItem>(button.Items[1]);
        var original = separator.Bounds;
        window.Input.Click(new Point((int)(Center(button).X / scale), 10));
        var popup = Assert.IsType<TestPopupHost>(window.ActivePopup);
        using var rows = popup.CaptureRenderedSnapshot();
        Assert.Equal(original, separator.Bounds);
        Assert.True(second.Bounds.Bottom <= button.Items[1].Bounds.Top);
        Assert.True(last.Bounds.Top >= button.Items[1].Bounds.Bottom);
        Assert.Same(separator, bar.GetItemAtLocation(Center(separator)));
        bar.Font = new Font(Theme.UIFont.FamilyName, 38);
        using var large = window.CaptureRenderedSnapshot();
        Assert.Null(window.ActivePopup);
        Assert.True(button.Items.Count > 3);
        bar.Items.Remove(second);
        bar.Items.Insert(0, second);
        second.OverflowPriority = int.MaxValue;
        second.Text = "X";
        using var reordered = window.CaptureRenderedSnapshot();
        Assert.Equal(bar.ClientRectangle.Right, second.Bounds.Right);
    }

    [Fact]
    public void PopupHoverTooltipShortcutAndReentrantRemovalUseOriginalAction()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var bar = Create(root);
        var action = bar.Items[0];
        action.ToolTipText = "Inspect this command";
        int calls = 0;
        var command = new DelegateCommand(() => calls++);
        action.Command = command;
        bar.InputBindings.Add(new KeyBinding(command, new KeyGesture(Keys.S, KeyModifiers.Control)));
        var window = host.Show(root, 50, 540);
        using var pixels = window.CaptureRenderedSnapshot();
        Assert.True(window.Input.Focus(bar));
        window.Input.PressKey(Keys.Control | Keys.S);
        Assert.Equal(1, calls);
        window.Input.Click(new Point(10, 10));
        var popup = Assert.IsType<TestPopupHost>(window.ActivePopup);
        using var rows = popup.CaptureRenderedSnapshot();
        Assert.True(action.Enabled);
        Assert.True(popup.Window.Controls[0].ClientRectangle.Contains(action.Bounds));
        popup.Input.Move(Center(action));
        Assert.True(action.Hovered);
        host.Clock.Advance(TimeSpan.FromMilliseconds(ToolTip.DefaultDelay + 100));
        Assert.True(action.Hovered);
        Assert.Equal(2, window.Popups.Count(p => p.IsVisible));
        action.Click += (_, _) => bar.Items.Remove(action);
        popup.Input.Click(Center(action));
        Assert.Null(action.Parent);
        Assert.Equal(1, calls);
        Assert.DoesNotContain(window.Popups, p => p.IsVisible);
        bar.Items.Add(action);
        window.Resize(1600, 540);
        using var restored = window.CaptureRenderedSnapshot();
        Assert.Same(action, bar.GetItemAtLocation(Center(action)));
    }

    [Fact]
    public void OptOutRetainsOriginalHorizontalLayoutAndEarlierTiesStayVisible()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var bar = root.Controls.Add(new ToolBar());
        for (int i = 0; i < 12; i++) bar.Items.Add("Item");
        var window = host.Show(root, 320, 520);
        using var initial = window.CaptureRenderedSnapshot();
        var old = bar.Items.Select(i => i.Bounds).ToArray();
        Assert.False(bar.AllowOverflow);
        Assert.True(old[^1].Right > bar.ClientRectangle.Right);
        bar.AllowOverflow = true;
        var more = bar.AccessibilityObject.GetChild(bar.AccessibilityObject.GetChildCount() - 1)!;
        int visible = 12 - more.GetChildCount();
        Assert.InRange(visible, 1, 11);
        Assert.All(bar.Items.Take(visible), i => Assert.False(i.Bounds.IsEmpty));
        Assert.All(bar.Items.Skip(visible), i => Assert.True(i.Bounds.IsEmpty));
        Assert.True(more.PerformAction(AccessibleActions.Expand));
        bar.AllowOverflow = false;
        Assert.Empty(window.Popups);
        Assert.Equal(old, bar.Items.Select(i => i.Bounds));
        Assert.Equal(12, bar.AccessibilityObject.GetChildCount());
    }

    [Fact]
    public void EveryCommandCanBeInvokedFromTheNarrowPopupAndAResizeCancelsItsPress()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var bar = Create(root);
        var calls = new List<MenuItem>();
        foreach (var action in bar.Items)
            action.Click += (_, _) => calls.Add(action);
        var window = host.Show(root, 70, 600);
        using var image = window.CaptureRenderedSnapshot();
        foreach (var action in bar.Items) {
            window.Input.Click(new Point(10, 10));
            var popup = Assert.IsType<TestPopupHost>(window.ActivePopup);
            using var rows = popup.CaptureRenderedSnapshot();
            popup.Input.Click(Center(action));
            Assert.Null(window.ActivePopup);
        }
        Assert.Equal(bar.Items.ToArray(), calls.ToArray());
        window.Input.Click(new Point(10, 10));
        var open = Assert.IsType<TestPopupHost>(window.ActivePopup);
        using var snapshot = open.CaptureRenderedSnapshot();
        var point = Center(bar.Items[1]);
        open.Input.PointerDown(point);
        window.Resize(1800, 600);
        open.Input.PointerUp(point);
        Assert.False(open.IsVisible);
        Assert.Equal(12, calls.Count);
    }

    [Fact]
    public void HighContrastPaletteAndRelocalizationRefreshVisibleInkAndGeometry()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var bar = Create(root);
        var window = host.Show(root, 320, 540);
        var background = Theme.BackgroundColor;
        var foreground = Theme.ForegroundColor;
        try {
            Theme.BackgroundColor = SkiaSharp.SKColors.Black;
            Theme.ForegroundColor = SkiaSharp.SKColors.White;
            using var pixels = window.CaptureRenderedSnapshot();
            var first = bar.Items[0];
            Assert.False(first.Bounds.IsEmpty);
            Assert.Equal(SkiaSharp.SKColors.Black, pixels.GetPixel(1, 1));
            bool ink = false;
            for (int y = 1; y < first.Bounds.Bottom; y++)
                for (int x = 1; x < first.Bounds.Right; x++)
                    ink |= pixels.GetPixel(x, y).Red > 150;
            Assert.True(ink);
            first.Text = new string('W', 90);
            using var localized = window.CaptureRenderedSnapshot();
            Assert.True(first.Bounds.IsEmpty);
            Assert.Equal("More", bar.GetItemAtLocation(new Point(10, 10))!.Text);
        } finally {
            Theme.BackgroundColor = background;
            Theme.ForegroundColor = foreground;
        }
    }

    [Theory]
    [InlineData("toggle")]
    [InlineData("hide")]
    [InlineData("close")]
    [InlineData("focus")]
    public void DismissalReleasesSelectionAndAllowsNestedPointerReopen(string dismissal)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var bar = Create(root);
        var other = root.Controls.Add(new Button { Top = 70 });
        int calls = 0;
        var branch = bar.Items[0];
        var child = branch.Items.Add("Edit", onClick: (_, _) => calls++);
        var window = host.Show(root, 120, 600);
        using var pixels = window.CaptureRenderedSnapshot();
        var point = new Point(12, 12);
        window.Input.Click(point);
        var initial = Assert.IsType<TestPopupHost>(window.ActivePopup);
        switch (dismissal) {
            case "toggle": window.Input.Click(point); break;
            case "hide": initial.Hide(); break;
            case "close": initial.Close(); break;
            case "focus": Assert.True(window.Input.Focus(other)); break;
        }
        Assert.Null(window.ActivePopup);
        Assert.False(bar.IsActivated);
        Assert.Null(bar.SelectedItem);
        Assert.True(branch.Bounds.IsEmpty);
        window.Input.Click(point);
        var reopened = Assert.IsType<TestPopupHost>(window.ActivePopup);
        using var rows = reopened.CaptureRenderedSnapshot();
        reopened.Input.Move(Center(branch));
        var nested = Assert.IsType<TestPopupHost>(window.ActivePopup);
        Assert.NotSame(reopened, nested);
        using var submenu = nested.CaptureRenderedSnapshot();
        nested.Input.Click(Center(child));
        Assert.Equal(1, calls);
        Assert.DoesNotContain(window.Popups, p => p.IsVisible);
        Assert.True(child.Bounds.IsEmpty);
    }

    [Fact]
    public void ClosingOwnerWithAMenuOpenRetiresThePopupWithoutRepaintingTheClosedWindow()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var bar = Create(root);
        var window = host.Show(root, 120, 600);
        using var pixels = window.CaptureRenderedSnapshot();
        window.Input.Click(new Point(12, 12));
        var popup = Assert.IsType<TestPopupHost>(window.ActivePopup);
        window.Dispose();
        Assert.True(popup.IsClosed);
        Assert.False(bar.IsActivated);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConstrainedPopupPagesEveryCommandAndNestedGroupAtDoubleTextSize(bool keyboard)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var bar = root.Controls.Add(new ToolBar {
            AllowOverflow = true, OverflowText = "More commands", Font = new Font(Theme.UIFont.FamilyName, 28)
        });
        var calls = new List<MenuItem>();
        MenuItem[] AddGroup(MenuItemCollection items, string prefix)
        {
            var actions = new List<MenuItem>();
            for (int i = 0; i < 12; i++) {
                if (i == 5 || i == 9) items.Add(new MenuSeparatorItem());
                var action = items.Add($"{prefix} command {i:00}");
                action.Click += (_, _) => calls.Add(action);
                actions.Add(action);
            }
            actions[0].Margin = new Padding(500, 0, 500, 0);
            return actions.ToArray();
        }
        var direct = AddGroup(bar.Items, "Primary");
        var branch = bar.Items.Add("Submenu");
        var nested = AddGroup(branch.Items, "Nested");
        var window = host.Show(root, 320, 240);
        using var pixels = window.CaptureRenderedSnapshot();
        Assert.True(bar.Height > 34);
        var button = Assert.IsType<MenuItem>(bar.GetItemAtLocation(new Point(12, 12)));
        Assert.Equal("More commands", button.Text);
        Assert.True(window.Input.Focus(bar));
        int contact = 0;
        void Tap(TestPopupHost popup, Point location)
        {
            Assert.InRange(location.X, 0, popup.Viewport.Width - 1);
            Assert.InRange(location.Y, 0, popup.Viewport.Height - 1);
            popup.Input.Touch(++contact, ControlSurfacePointerAction.Down, location);
            popup.Input.Touch(contact, ControlSurfacePointerAction.Up, location);
        }
        void Choose(MenuItem item, int index)
        {
            var popup = Assert.IsType<TestPopupHost>(window.ActivePopup);
            using var initial = popup.CaptureRenderedSnapshot();
            Assert.InRange(popup.Viewport.Height, 1, 240);
            var menu = Assert.IsType<MenuDropDown>(popup.Window.Controls[0]);
            if (keyboard) {
                window.Input.PressKey(Keys.Home);
                for (int step = 0; step < index; step++) window.Input.PressKey(Keys.Down);
                Assert.Equal(item.Text, bar.AccessibilityObject.GetSelected()!.Name);
            } else {
                for (int page = 0; item.Bounds.IsEmpty && page < 12; page++)
                    Tap(popup, new Point(popup.Viewport.Width / 2, popup.Viewport.Height - 8));
            }
            using var visible = popup.CaptureRenderedSnapshot();
            Assert.True(item.Bounds.Width > 0 && item.Bounds.Height > 0, item.Text);
            var viewport = new Rectangle(0, 0, visible.PixelWidth, visible.PixelHeight);
            foreach (var row in menu.Items.Where(i => !i.Bounds.IsEmpty)) {
                Assert.True(viewport.Contains(row.Bounds));
                Assert.Same(row, menu.GetItemAtLocation(Center(row)));
            }
            Assert.True(menu.ClientRectangle.Contains(item.Bounds));
            Assert.Same(item, menu.GetItemAtLocation(Center(item)));
            if (keyboard) window.Input.PressKey(Keys.Enter);
            else Tap(popup, Center(item));
        }
        foreach (var item in direct.Concat(nested)) {
            if (keyboard) {
                window.Input.PressKey(Keys.End);
                window.Input.PressKey(Keys.Enter);
            } else window.Input.Click(Center(button));
            if (nested.Contains(item)) {
                Choose(branch, 12);
                Choose(item, Array.IndexOf(nested, item));
            } else Choose(item, Array.IndexOf(direct, item));
            Assert.Null(window.ActivePopup);
            Assert.True(item.Bounds.IsEmpty);
        }
        Assert.Equal(direct.Concat(nested), calls);
    }

    [Fact]
    public void AccessibleScrollAndLocalizedLabelFollowTheVisiblePage()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var bar = Create(root);
        var window = host.Show(root, 320, 160);
        using var pixels = window.CaptureRenderedSnapshot();
        var tree = bar.AccessibilityObject;
        int previousCount = tree.GetChildCount();
        bar.OverflowText = "Additional available commands";
        Assert.True(tree.GetChildCount() < previousCount);
        var more = tree.GetChild(tree.GetChildCount() - 1)!;
        Assert.Equal(bar.OverflowText, more.Name);
        Assert.True(more.PerformAction(AccessibleActions.Expand));
        var popup = Assert.IsType<TestPopupHost>(window.ActivePopup);
        using var first = popup.CaptureRenderedSnapshot();
        var menu = Assert.IsType<MenuDropDown>(popup.Window.Controls[0]);
        var peer = more.GetChild(more.GetChildCount() - 1)!;
        Assert.True(peer.State.HasFlag(AccessibleStates.Offscreen));
        Assert.True(peer.PerformAction(AccessibleActions.ScrollIntoView));
        Assert.False(peer.State.HasFlag(AccessibleStates.Offscreen));
        Assert.True(menu.ClientRectangle.Contains(bar.Items.Last().Bounds));
        popup.Input.Wheel(new Point(12, 60), new Point(0, 1));
        Assert.True(peer.State.HasFlag(AccessibleStates.Offscreen));
        popup.Hide();
        Assert.Throws<NotSupportedException>(() => menu.Items.Clear());
        Assert.Equal(12, bar.Items.Count);
        bar.OverflowText = "Więcej";
        Assert.Equal("Więcej", more.Name);
        Assert.True(tree.GetChildCount() > 1);
        Assert.Equal("Więcej", bar.GetItemAtLocation(new Point(
            bar.Items.Last(i => !i.Bounds.IsEmpty).Bounds.Right + 2, 10))!.ToolTipText);
        bar.OverflowText = " ";
        Assert.Equal("More", more.Name);
        bar.OverflowText = null;
        Assert.Equal("More", bar.OverflowText);
        bar.Height = 65;
        bar.Font = new Font(Theme.UIFont.FamilyName, 42);
        Assert.Equal(65, bar.Height);
    }
}
