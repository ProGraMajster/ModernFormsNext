using System.Drawing;
using ModernFormsNext.Accessibility;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class DropDownButtonTests
{
    [Fact]
    public void ReusedContextMenuCreatesPopupAndRoutesOnlyInSecondForm()
    {
        using var host = ModernFormsTestHost.Create();
        using var menu = new ContextMenu();
        var command = new RoutedCommand();
        int oldCalls = 0, newCalls = 0;
        var first = new Button();
        var second = new DropDownButton { DropDownMenu = menu };
        first.CommandBindings.Add(new(command, (_, e) => { oldCalls++; e.Handled = true; }, (_, e) => e.CanExecute = true));
        second.CommandBindings.Add(new(command, (_, e) => { newCalls++; e.Handled = true; }, (_, e) => e.CanExecute = true));
        menu.Items.Add(new MenuItem("Send") { Command = command });
        var oldWindow = host.Show(first, 240, 150);
        menu.Show(first, Point.Empty);
        var original = Assert.IsType<TestPopupHost>(oldWindow.ActivePopup);
        menu.Hide();
        var newWindow = host.Show(second, 240, 150);
        Assert.True(second.ShowDropDown());
        var current = Assert.IsType<TestPopupHost>(newWindow.ActivePopup);
        Assert.True(original.IsClosed);
        current.LayoutUntilStable();
        current.Input.Click(new Point(12, 12));
        Assert.Equal(0, oldCalls);
        Assert.Equal(1, newCalls);
    }

    [Theory]
    [InlineData(1, 25)]
    [InlineData(1.5, 205)]
    [InlineData(2, 25)]
    [InlineData(2, 205)]
    public void WholeButtonOpensOneMenuAndOnlyTheChosenItemRuns(double scale, int x)
    {
        using var host = ModernFormsTestHost.Create();
        using var menu = new ContextMenu();
        var button = new DropDownButton { Text = "Send", DropDownMenu = menu };
        var order = new List<string>();
        button.DropDownOpening += (_, _) => order.Add("opening");
        button.DropDownOpened += (_, _) => order.Add("opened");
        button.DropDownClosed += (_, e) => order.Add(e.Reason.ToString());
        menu.Items.Add(new MenuItem("Email") { Command = new DelegateCommand(() => order.Add("email")) });
        menu.Items.Add(new MenuItem("Chat") { Command = new DelegateCommand(() => order.Add("chat")) });
        var form = new Form { UseSystemDecorations = true };
        form.Controls.Add(button);
        button.Bounds = new(10, 10, 210, 42);
        var window = host.Show(form, new TestViewport(360, 240, scale));
        window.Input.Click(new Point(x, 30));
        var popup = Assert.IsType<TestPopupHost>(window.ActivePopup);
        Assert.True(button.IsDropDownOpen);
        Assert.Equal(new[] { "opening", "opened" }, order);
        popup.LayoutUntilStable();
        popup.Input.Click(new Point(12, 12));
        Assert.False(button.IsDropDownOpen);
        Assert.Same(button, window.FocusedControl);
        Assert.Equal(new[] { "opening", "opened", "ItemClicked", "email" }, order);
    }

    [Theory]
    [InlineData(Keys.Space)]
    [InlineData(Keys.Enter)]
    [InlineData(Keys.Alt | Keys.Down)]
    public void KeyboardCanDismissReopenAndChooseOnce(Keys key)
    {
        using var host = ModernFormsTestHost.Create();
        using var menu = new ContextMenu();
        int calls = 0;
        menu.Items.Add("Unavailable").Enabled = false;
        menu.Items.Add("Send", onClick: (_, _) => calls++);
        var button = new DropDownButton { DropDownMenu = menu };
        var window = host.Show(button, 240, 150);
        var reasons = new List<DropDownCloseReason>();
        button.DropDownClosed += (_, e) => reasons.Add(e.Reason);
        Assert.True(window.Input.Focus(button));
        window.Input.PressKey(key);
        Assert.True(button.IsDropDownOpen);
        window.Input.PressKey(Keys.Escape);
        Assert.Equal(DropDownCloseReason.Escape, Assert.Single(reasons));
        Assert.Same(button, window.FocusedControl);
        window.Input.PressKey(key);
        window.Input.PressKey(Keys.Down);
        window.Input.PressKey(Keys.Enter);
        Assert.Equal(1, calls);
        Assert.Equal(DropDownCloseReason.ItemClicked, reasons[1]);
        Assert.Single(window.Popups);
    }

    [Fact]
    public void EmptyCancellationAndReentrantCallbacksDoNotLeavePopupState()
    {
        using var host = ModernFormsTestHost.Create();
        using var menu = new ContextMenu();
        var button = new DropDownButton();
        var window = host.Show(button, 320, 200);
        int attempts = 0, closed = 0;
        button.DropDownOpening += (_, e) =>
        {
            attempts++;
            Assert.False(button.ShowDropDown());
            e.Cancel = attempts == 1;
        };
        Assert.False(button.ShowDropDown());
        button.DropDownMenu = menu;
        Assert.False(button.ShowDropDown());
        Assert.Equal(0, attempts);
        menu.Items.Add("Send");
        Assert.False(button.AccessibilityObject.PerformAction(AccessibleActions.Expand));
        Assert.Equal(1, attempts);
        Assert.Empty(window.Popups);
        button.DropDownClosed += (_, _) => { closed++; Assert.False(button.ShowDropDown()); };
        button.DropDownOpened += (_, _) => { button.HideDropDown(); button.HideDropDown(); };
        for (int i = 0; i < 10; i++) Assert.False(button.ShowDropDown());
        Assert.Equal(10, closed);
        Assert.Null(window.ActivePopup);
        Assert.Single(window.Popups);
    }

    [Fact]
    public void OutsideDismissalLeavesFocusOnNewTarget()
    {
        using var host = ModernFormsTestHost.Create();
        using var menu = new ContextMenu();
        menu.Items.Add("Send");
        var root = new Panel();
        var button = root.Controls.Add(new DropDownButton { DropDownMenu = menu });
        var other = root.Controls.Add(new Button { Top = 80 });
        var window = host.Show(root, 360, 220);
        DropDownCloseReason? reason = null;
        button.DropDownClosed += (_, e) => reason = e.Reason;
        Assert.True(button.ShowDropDown());
        window.Input.Click(other);
        Assert.Equal(DropDownCloseReason.Dismissed, reason);
        Assert.False(button.IsDropDownOpen);
        Assert.Same(other, window.FocusedControl);
    }

    [Fact]
    public void ContainerMoveMenuReplacementAndDisposalKeepBorrowedItemsUsable()
    {
        using var host = ModernFormsTestHost.Create();
        using var menu = new ContextMenu();
        using var replacement = new ContextMenu();
        using var icon = new SKBitmap(16, 16);
        int calls = 0;
        menu.Items.Add("Send", onClick: (_, _) => calls++);
        replacement.Items.Add("Other");
        var root = new Panel();
        var container = root.Controls.Add(new Panel { Dock = DockStyle.Fill });
        var button = container.Controls.Add(new DropDownButton { DropDownMenu = menu, Image = icon });
        var old = host.Show(root, 360, 200);
        var reasons = new List<DropDownCloseReason>();
        button.DropDownClosed += (_, e) => reasons.Add(e.Reason);
        Assert.True(button.ShowDropDown());
        root.Controls.Remove(container);
        Assert.Null(old.ActivePopup);
        Assert.False(button.ShowDropDown());
        var next = host.Show(container, 360, 200);
        Assert.True(button.ShowDropDown());
        Assert.NotNull(next.ActivePopup);
        button.DropDownMenu = replacement;
        Assert.False(button.IsDropDownOpen);
        Assert.True(button.ShowDropDown());
        replacement.Dispose();
        Assert.Null(next.ActivePopup);
        button.DropDownMenu = menu;
        Assert.True(button.ShowDropDown());
        button.Dispose();
        Assert.Null(next.ActivePopup);
        Assert.Equal(new[] { DropDownCloseReason.AnchorUnavailable, DropDownCloseReason.MenuChanged,
            DropDownCloseReason.MenuChanged, DropDownCloseReason.AnchorUnavailable }, reasons);
        Assert.Equal(16, icon.Width);
        var another = container.Controls.Add(new DropDownButton { DropDownMenu = menu });
        Assert.True(another.ShowDropDown());
        next.ActivePopup!.Input.Click(new Point(10, 10));
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1.5)]
    [InlineData(2)]
    public void EdgeFlipOffsetWidthAndMirroredAlignmentUseDeviceCoordinatesOnce(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        using var menu = new ContextMenu();
        menu.Items.Add("A");
        var form = new Form { UseSystemDecorations = true, StartPosition = FormStartPosition.Manual };
        var button = form.Controls.Add(new DropDownButton { Bounds = new(198, 155, 200, 40), DropDownMenu = menu });
        var window = host.Show(form, new TestViewport(400, 200, scale));
        Assert.True(button.ShowDropDown());
        var popup = window.ActivePopup!.Window;
        Assert.Equal(200, popup.Size.Width);
        Assert.InRange(popup.Location.Y + (int)(popup.Size.Height * scale), (int)(155 * scale) - 1, (int)(155 * scale) + 1);
        Assert.True(popup.Location.X + 200 * scale <= 400 * scale);
        button.HideDropDown();
        button.Bounds = new(40, 60, 220, 40);
        button.RightToLeft = RightToLeft.Yes;
        button.MatchButtonWidth = false;
        button.DropDownOffset = new(4, 6);
        Assert.True(button.ShowDropDown());
        Assert.True(popup.Size.Width < 220);
        Assert.InRange(popup.Location.X + (int)(popup.Size.Width * scale), (int)(264 * scale) - 1, (int)(264 * scale) + 1);
        Assert.Equal((int)(106 * scale), popup.Location.Y);
        button.HideDropDown();
        button.OpenAbove = true;
        Assert.True(button.ShowDropDown());
        Assert.InRange(popup.Location.Y + (int)(popup.Size.Height * scale), (int)(66 * scale) - 1, (int)(66 * scale) + 1);
    }

    [Theory]
    [InlineData(false, "Wyślij")]
    [InlineData(true, "Senden über")]
    public void LocalizedButtonExposesOnlyExpansionAndItemInvocation(bool iconOnly, string name)
    {
        using var host = ModernFormsTestHost.Create();
        using var menu = new ContextMenu();
        using var image = new SKBitmap(16, 16);
        int calls = 0;
        menu.Items.Add("Email", onClick: (_, _) => calls++);
        var button = new DropDownButton { DropDownMenu = menu };
        if (iconOnly) { button.Image = image; button.AccessibleName = name; }
        else button.Text = name;
        var peer = button.AccessibilityObject;
        Assert.False(peer.PerformAction(AccessibleActions.Expand));
        host.Show(button, 300, 180);
        Assert.Equal(name, peer.Name);
        Assert.Equal(AccessibleControlType.Button, peer.ControlType);
        Assert.False(peer.PerformAction(AccessibleActions.Invoke));
        Assert.True(peer.PerformAction(AccessibleActions.Expand));
        Assert.True(peer.State.HasFlag(AccessibleStates.Expanded));
        Assert.False(peer.PerformAction(AccessibleActions.Expand));
        Assert.True(peer.PerformAction(AccessibleActions.Collapse));
        Assert.Equal(0, calls);
        peer.DoDefaultAction();
        Assert.True(menu.AccessibilityObject.GetChild(0)!.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(1, calls);
        Assert.True(peer.State.HasFlag(AccessibleStates.Collapsed));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1.75)]
    [InlineData(2)]
    public void OpenStyleAndIconMoveWithDirectionThemeAndResize(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        using var menu = new ContextMenu();
        using var image = new SKBitmap(16, 16);
        image.Erase(SKColors.Magenta);
        menu.Items.Add("Email");
        var form = new Form { UseSystemDecorations = true };
        var button = form.Controls.Add(new DropDownButton {
            Bounds = new(0, 0, 200, 56), DropDownMenu = menu, Image = image, Text = "Send",
            ContentAlignment = ContentAlignment.MiddleLeft });
        button.Style.FontSize = 22;
        button.StyleOpen.BackgroundColor = SKColors.Navy;
        button.StyleOpen.FontSize = 22;
        var window = host.Show(form, new TestViewport(320, 220, scale));
        Theme.SetBuiltInTheme(BuiltInTheme.Light);
        using var before = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Magenta, before.GetPixel((int)(12 * scale), (int)(28 * scale)));
        Assert.NotEqual(SKColors.Navy, before.GetPixel((int)(115 * scale), (int)(30 * scale)));
        Assert.True(button.ShowDropDown());
        Theme.SetBuiltInTheme(BuiltInTheme.Dark);
        using var open = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Navy, open.GetPixel((int)(115 * scale), (int)(30 * scale)));
        using var popup = window.ActivePopup!.CaptureRenderedSnapshot();
        Assert.True(popup.PixelWidth >= 200 * scale);
        button.HideDropDown();
        button.Width = 260;
        button.ContentAlignment = ContentAlignment.MiddleRight;
        button.RightToLeft = RightToLeft.Yes;
        using var mirrored = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Magenta, mirrored.GetPixel((int)(248 * scale), (int)(28 * scale)));
        Assert.NotEqual(SKColors.Magenta, mirrored.GetPixel((int)(12 * scale), (int)(28 * scale)));
        button.ChevronAtStart = true;
        using var leading = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Magenta, leading.GetPixel((int)(230 * scale), (int)(28 * scale)));
        Assert.NotEqual(SKColors.Magenta, leading.GetPixel((int)(248 * scale), (int)(28 * scale)));
        button.ShowChevron = false;
        using var hidden = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Magenta, hidden.GetPixel((int)(248 * scale), (int)(28 * scale)));
        Assert.True(button.ShowDropDown());
        Assert.Equal(260, window.ActivePopup!.Window.Size.Width);
    }

    [Theory]
    [InlineData("disable")]
    [InlineData("dispose")]
    [InlineData("hide")]
    [InlineData("replace")]
    [InlineData("empty")]
    [InlineData("detach")]
    public void InvalidatedOpeningCannotResumeOnAStaleAnchor(string change)
    {
        using var host = ModernFormsTestHost.Create();
        using var menu = new ContextMenu();
        menu.Items.Add("Send");
        var root = new Panel();
        using var button = root.Controls.Add(new DropDownButton { DropDownMenu = menu });
        var window = host.Show(root, 240, 150);
        button.DropDownOpening += (_, _) =>
        {
            switch (change)
            {
                case "disable": button.Enabled = false; break;
                case "dispose": button.Dispose(); break;
                case "hide": button.Visible = false; break;
                case "replace": button.DropDownMenu = null; break;
                case "empty": menu.Items.Clear(); break;
                case "detach": root.Controls.Remove(button); root.Controls.Add(button); break;
            }
        };
        button.DropDownOpened += (_, _) => Assert.Fail("Obsolete attempt opened.");
        button.DropDownClosed += (_, _) => Assert.Fail("Unopened request reported a dismissal.");
        Assert.False(button.ShowDropDown());
        Assert.Null(window.ActivePopup);
    }

    [Fact]
    public void MovingDuringDismissalCannotRunACommandInEitherForm()
    {
        using var host = ModernFormsTestHost.Create();
        using var menu = new ContextMenu();
        var first = new Panel();
        var second = new Panel();
        var button = first.Controls.Add(new DropDownButton { DropDownMenu = menu });
        var command = new RoutedCommand();
        int calls = 0;
        foreach (var panel in new[] { first, second })
            panel.CommandBindings.Add(new(command, (_, e) => { calls++; e.Handled = true; }, (_, e) => e.CanExecute = true));
        menu.Items.Add(new MenuItem("Email") { Command = command });
        var window = host.Show(first, 320, 200);
        var other = host.Show(second, 320, 200);
        button.DropDownClosed += (_, _) =>
        {
            first.Controls.Remove(button);
            second.Controls.Add(button);
        };
        Assert.True(button.ShowDropDown());
        window.ActivePopup!.Input.Click(new Point(14, 12));
        Assert.Equal(0, calls);
        Assert.Null(window.ActivePopup);
        Assert.Null(other.ActivePopup);
        Assert.NotSame(button, window.FocusedControl);
    }

    [Fact]
    public void SelectionDoesNotDismissAnotherButtonOpenedByCloseObserver()
    {
        using var host = ModernFormsTestHost.Create();
        using var first = new ContextMenu();
        using var second = new ContextMenu();
        int calls = 0;
        first.Items.Add("Send", onClick: (_, _) => calls++);
        second.Items.Add("Reply");
        var panel = new Panel();
        var send = panel.Controls.Add(new DropDownButton { DropDownMenu = first });
        var reply = panel.Controls.Add(new DropDownButton { Left = 160, DropDownMenu = second });
        var window = host.Show(panel, 400, 200);
        send.DropDownClosed += (_, _) => Assert.True(reply.ShowDropDown());
        Assert.True(send.ShowDropDown());
        window.ActivePopup!.Input.Click(new Point(12, 12));
        Assert.True(reply.IsDropDownOpen);
        Assert.True(second.Visible);
        Assert.Same(reply, window.FocusedControl);
        Assert.Equal(1, calls);
        window.Input.Tab();
        Assert.False(reply.IsDropDownOpen);
    }

    [Fact]
    public void PopupCloseOnOwnerDestructionDoesNotDisposeBorrowedMenu()
    {
        using var host = ModernFormsTestHost.Create();
        using var menu = new ContextMenu();
        menu.Items.Add("Send");
        var button = new DropDownButton { DropDownMenu = menu };
        var first = host.Show(button, 320, 150);
        Assert.True(button.ShowDropDown());
        first.Close();
        Assert.False(button.IsDropDownOpen);
        var other = new DropDownButton { DropDownMenu = menu };
        var next = host.Show(other, 300, 160);
        Assert.True(other.ShowDropDown());
        Assert.NotNull(next.ActivePopup);
    }

    [Fact]
    public void ThrowingAvailabilityDuringPresentationLeavesMenuReusable()
    {
        using var host = ModernFormsTestHost.Create();
        using var menu = new ContextMenu();
        bool fail = true;
        menu.Items.Add(new MenuItem("Email") {
            Command = new DelegateCommand(() => { }, () => fail ? throw new InvalidOperationException("predicate") : true) });
        var button = new DropDownButton { DropDownMenu = menu };
        var window = host.Show(button, 320, 150);
        Assert.Throws<InvalidOperationException>(() => button.ShowDropDown());
        Assert.False(button.IsDropDownOpen);
        Assert.Null(window.ActivePopup);
        fail = false;
        Assert.True(button.ShowDropDown());
        Assert.True(menu.Items[0].Enabled);
    }
}
