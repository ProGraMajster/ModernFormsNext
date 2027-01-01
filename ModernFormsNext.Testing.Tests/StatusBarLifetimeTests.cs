using System.Drawing;
using ModernFormsNext.Accessibility;
using SkiaSharp;
using Point = System.Drawing.Point;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class StatusBarLifetimeTests
{
    [Fact]
    public void TouchOwnershipAndCancellationDoNotConsumeTheNewerContact()
    {
        using var host = ModernFormsTestHost.Create();
        var bar = new StatusBar();
        int calls = 0;
        var entry = new StatusBarItem("run") { Text = "Run", Command = new DelegateCommand(() => calls++) };
        bar.Items.Add(entry);
        host.Show(bar, 300, 50);
        void Touch(int id, ControlSurfacePointerAction action) => host.Input.Touch(id, action, new Point(14, 12));
        Touch(1, ControlSurfacePointerAction.Down);
        Touch(2, ControlSurfacePointerAction.Down);
        Touch(1, ControlSurfacePointerAction.Up);
        Assert.Equal(0, calls);
        Touch(2, ControlSurfacePointerAction.Up);
        Assert.Equal(1, calls);
        Touch(3, ControlSurfacePointerAction.Down);
        Touch(3, ControlSurfacePointerAction.Cancel);
        Touch(3, ControlSurfacePointerAction.Up);
        Assert.Equal(1, calls);
        host.Input.PointerDown(new Point(14, 12));
        host.Input.LoseCapture();
        host.Input.PointerUp(new Point(14, 12));
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData("resize")]
    [InlineData("rerank")]
    [InlineData("disable")]
    [InlineData("hide")]
    [InlineData("rtl")]
    [InlineData("dpi")]
    [InlineData("click")]
    [InlineData("down")]
    public void ChangedPressGeometryNeverCommitsAnOldGesture(string operation)
    {
        using var host = ModernFormsTestHost.Create();
        var bar = new StatusBar();
        int calls = 0;
        var item = new StatusBarItem("run") { Width = 600, Command = new DelegateCommand(() => calls++) };
        bar.Items.Add(item);
        var window = host.Show(bar, 300, 50);
        var point = new Point(14, 12);
        if (operation == "down") bar.MouseDown += (_, _) => item.Width--;
        if (operation == "click") bar.Click += (_, _) => item.Width--;
        host.Input.PointerDown(point);
        switch (operation) {
            case "resize": window.Resize(260, 50); break;
            case "rerank": item.Priority++; break;
            case "disable": bar.Enabled = false; bar.Enabled = true; break;
            case "hide": bar.Visible = false; bar.Visible = true; break;
            case "rtl": bar.RightToLeft = RightToLeft.Yes; break;
            case "dpi": window.SetRenderScale(2.25); break;
        }
        host.Input.PointerUp(point);
        Assert.Equal(0, calls);
    }

    [Fact]
    public void ClickStartingReplacementContactCommitsOnlyTheNewPress()
    {
        using var host = ModernFormsTestHost.Create();
        var bar = new StatusBar();
        int calls = 0;
        bar.Items.Add(new("run") { Command = new DelegateCommand(() => calls++) });
        host.Show(bar, 300, 50);
        var point = new Point(14, 12);
        bar.Click += (_, e) => {
            if (e.PointerId == 1) host.Input.Touch(2, ControlSurfacePointerAction.Down, point);
        };
        host.Input.Touch(1, ControlSurfacePointerAction.Down, point);
        host.Input.Touch(1, ControlSurfacePointerAction.Up, point);
        Assert.Equal(0, calls);
        host.Input.Touch(2, ControlSurfacePointerAction.Up, point);
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData("protected")]
    [InlineData("hidden")]
    [InlineData("sensitive")]
    [InlineData("throws")]
    public void PrivateAncestorRetiresExistingMenuAndBarPeers(string privacy)
    {
        using var host = ModernFormsTestHost.Create();
        using var image = new SKBitmap(10, 10);
        var root = new PrivacyPanel();
        var bar = root.Controls.Add(new StatusBar());
        bar.Items.Add(new("state") { Text = "Ready" });
        bar.Items.Add(new("detail") { MinimumWidth = 200, Text = "Private detail", ToolTipText = "Help",
            Image = image, Command = new DelegateCommand(() => Assert.Fail()) });
        host.Show(root, 120, 100);
        var status = bar.AccessibilityObject.GetChild(0)!;
        var more = bar.AccessibilityObject.GetChild(1)!;
        Assert.True(more.PerformAction(AccessibleActions.Invoke));
        var menu = bar.OverflowMenu!;
        var proxy = Assert.Single(menu.Items);
        var peer = menu.AccessibilityObject.GetChild(0)!;
        Assert.Equal("Private detail", peer.Name);
        root.Mode = privacy;
        Assert.True(string.IsNullOrEmpty(proxy.Text));
        Assert.True(string.IsNullOrEmpty(proxy.ToolTipText));
        Assert.Null(proxy.Image);
        Assert.True(string.IsNullOrEmpty(peer.Name));
        Assert.Equal(AccessibleActions.None, peer.SupportedActions);
        Assert.False(peer.PerformAction(AccessibleActions.Invoke));
        Assert.Null(status.Name);
        Assert.Equal(0, bar.AccessibilityObject.GetChildCount());
        Assert.False(more.PerformAction(AccessibleActions.Invoke));
        root.Mode = "";
        Assert.True(string.IsNullOrEmpty(peer.Name));
    }

    [Fact]
    public void RetainedPeerDoesNotFollowReparentedBar()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var left = root.Controls.Add(new Panel { Width = 300 });
        var right = root.Controls.Add(new Panel { Width = 300 });
        var bar = left.Controls.Add(new StatusBar());
        bar.Items.Add(new("run") { Text = "Run", Command = new DelegateCommand(() => Assert.Fail()) });
        host.Show(root, 700, 300);
        var previous = bar.AccessibilityObject.GetChild(0)!;
        left.Controls.Remove(bar);
        right.Controls.Add(bar);
        Assert.Null(previous.Name);
        Assert.False(previous.PerformAction(AccessibleActions.Invoke));
        Assert.NotSame(previous, bar.AccessibilityObject.GetChild(0));
    }

    [Fact]
    public void NestedMouseDownDoesNotLetTheOuterHandlerClearANewerPress()
    {
        using var host = ModernFormsTestHost.Create();
        var bar = new StatusBar();
        int calls = 0;
        bar.Items.Add(new("action") { Command = new DelegateCommand(() => calls++) });
        host.Show(bar, 300, 50);
        var point = new Point(14, 12);
        bar.MouseDown += (_, e) => {
            if (e.PointerId != 1) return;
            host.Input.Touch(2, ControlSurfacePointerAction.Down, point);
            e.Handled = true;
        };
        host.Input.Touch(1, ControlSurfacePointerAction.Down, point);
        host.Input.Touch(1, ControlSurfacePointerAction.Cancel, point);
        host.Input.Touch(2, ControlSurfacePointerAction.Up, point);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void TooltipRedactsRetainedTextAndPeerOnPrivacyChange()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new PrivacyPanel();
        var bar = root.Controls.Add(new StatusBar());
        bar.Items.Add(new("state") { Text = "Ready", ToolTipText = "Private tooltip" });
        var window = host.Show(root, 320, 100);
        host.Input.Move(new Point(12, 85));
        host.Clock.Advance(TimeSpan.FromMilliseconds(ToolTip.DefaultDelay + 50));
        host.ProcessPendingWork();
        var popup = Assert.Single(window.Popups);
        var content = Assert.Single(popup.Window.Controls.OfType<ToolTipPopupControl>());
        var peer = content.AccessibilityObject;
        Assert.Equal("Private tooltip", peer.Name);
        root.Mode = "sensitive";
        Assert.Null(peer.Name);
        Assert.Empty(content.TextToDisplay);
        root.NotifyAccessibilityClients(AccessibleEvents.StateChange);
        Assert.False(popup.IsVisible);
    }

    [Fact]
    public void DisposalRunsRemainingCleanupWhenMenuObserverThrows()
    {
        using var host = ModernFormsTestHost.Create();
        var bar = new StatusBar();
        var item = new StatusBarItem("details") { Text = "Details", MinimumWidth = 200, Progress = 22,
            Command = new DelegateCommand(() => Assert.Fail()) };
        bar.Items.Add(item);
        host.Show(bar, 120, 100);
        Assert.True(bar.AccessibilityObject.GetChild(0)!.PerformAction(AccessibleActions.Invoke));
        var menu = bar.OverflowMenu!;
        var indicator = item.Indicator!;
        var failure = new InvalidOperationException("Popup disposal observer");
        menu.Disposed += (_, _) => throw failure;
        Assert.Same(failure, Record.Exception(bar.Dispose));
        Assert.True(indicator.IsDisposed);
        Assert.True(item.Disposed);
        Assert.Null(item.Command);
        Assert.Empty(bar.Items);
        Assert.True(bar.IsDisposed);
        Assert.Null(bar.OverflowMenu);
    }

    [Fact]
    public void PredicateAndInvalidationFailuresKeepCommittedOwnershipAndBothErrors()
    {
        using var host = ModernFormsTestHost.Create();
        var bar = new StatusBar();
        host.Show(bar, 300, 50);
        var first = new InvalidOperationException("predicate");
        var second = new InvalidOperationException("observer");
        var item = new StatusBarItem("action") {
            Command = new DelegateCommand(() => Assert.Fail(), () => throw first)
        };
        bool reject = true;
        bar.Invalidated += (_, _) => { if (reject) throw second; };
        var error = Record.Exception(() => bar.Items.Add(item));
        reject = false;
        Assert.Same(item, Assert.Single(bar.Items));
        var failures = Assert.IsType<AggregateException>(error).Flatten().InnerExceptions;
        Assert.Same(first, failures[0]);
        Assert.Contains(second, failures);
        bar.Items.Remove(item);
        item.Dispose();
    }

    [Fact]
    public void ZeroAndLargeWidthsHiddenEntriesAndLimitsPreserveLayout()
    {
        using var host = ModernFormsTestHost.Create();
        var bar = new StatusBar { Dock = DockStyle.None, Width = 300 };
        var root = new Panel();
        root.Controls.Add(bar);
        host.Show(root, 500, 200);
        var detail = new StatusBarItem("detail") { Stretch = true };
        bar.Items.Add(detail);
        Assert.Throws<ArgumentOutOfRangeException>(() => detail.MinimumWidth = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => detail.MaximumWidth = int.MaxValue);
        Assert.Equal((32, 4096), (detail.MinimumWidth, detail.MaximumWidth));
        detail.MinimumWidth = 65535;
        Assert.Equal(65535, detail.MaximumWidth);
        bar.Width = 1000000;
        Assert.Equal(65535, Assert.Single(bar.Arrange().Slots).Bounds.Width);
        detail.MaximumWidth = 45;
        Assert.Equal(45, detail.MinimumWidth);
        detail.Visible = false;
        Assert.Empty(bar.Arrange().Slots);
        Assert.Equal(0, bar.AccessibilityObject.GetChildCount());
        detail.Visible = true;
        bar.Width = 0;
        Assert.Empty(bar.Arrange().Slots);
    }

    [Fact]
    public void DisposedMenuObserverCanOpenANewPopupWithoutLosingIt()
    {
        using var host = ModernFormsTestHost.Create();
        var bar = new StatusBar();
        bar.Items.Add(new("detail") { MinimumWidth = 300, Text = "Detail" });
        host.Show(bar, 120, 50);
        var more = bar.AccessibilityObject.GetChild(0)!;
        Assert.True(more.PerformAction(AccessibleActions.Invoke));
        var old = bar.OverflowMenu!;
        old.Disposed += (_, _) => Assert.True(more.PerformAction(AccessibleActions.Invoke));
        bar.NextPageText = "Continue";
        var replacement = bar.OverflowMenu!;
        Assert.NotSame(old, replacement);
        Assert.Same(replacement, Application.ActiveMenu);
        Assert.True(replacement.Visible);
        replacement.Deactivate();
        using var borrowed = new ContextMenu();
        borrowed.Items.Add(new MenuItem("Other"));
        borrowed.Show(bar, bar.PointToScreen(Point.Empty));
        host.Clock.Advance(TimeSpan.FromMilliseconds(200));
        host.ProcessPendingWork();
        Assert.Null(bar.OverflowMenu);
        Assert.Same(borrowed, Application.ActiveMenu);
        Assert.True(borrowed.Visible);
        borrowed.Deactivate();
    }

    [Fact]
    public void PrivatePeerDoesNotPreventDirectPointerAction()
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new PrivacyPanel { Mode = "throws" };
        var bar = panel.Controls.Add(new StatusBar());
        int calls = 0;
        bar.Items.Add(new("action") { Text = "Act", Command = new DelegateCommand(() => calls++) });
        host.Show(panel, 300, 50);
        host.Input.PointerDown(new Point(15, 40));
        host.Input.PointerUp(new Point(15, 40));
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OrdinaryProgressFillStillUsesTheOriginalPaddedRange(bool enabled)
    {
        using var host = ModernFormsTestHost.Create();
        var progress = new ProgressBar { Enabled = enabled };
        var window = host.Show(progress, 104, 25);
        Assert.Equal(new Rectangle(2, 2, 100, 21), progress.PaddedClientRectangle);
        var fill = enabled ? Theme.AccentColor2 : Theme.ForegroundDisabledColor;
        foreach (int value in new[] { 0, 50, 100 }) {
            progress.Value = value;
            using var frame = window.CaptureRenderedSnapshot();
            for (int x = 0; x < 100; ++x)
                Assert.Equal(x < value, frame.GetPixel(2 + x, 12) == fill);
        }
        progress.Minimum = 100;
        using var equal = window.CaptureRenderedSnapshot();
        Assert.NotEqual(fill, equal.GetPixel(2, 12));
    }

    private sealed class PrivacyPanel : Panel
    {
        internal string Mode = "";
        protected override AccessibleObject CreateAccessibilityInstance() => new Peer(this);
        private sealed class Peer(PrivacyPanel panel) : ControlAccessibleObject(panel)
        {
            public override bool IsSensitive => panel.Mode == "throws" ? throw new InvalidOperationException() : panel.Mode == "sensitive";
            public override AccessibilityView View => panel.Mode == "hidden" ? AccessibilityView.Hidden : base.View;
            public override AccessibleStates State => panel.Mode == "protected" ? AccessibleStates.Protected : base.State;
        }
    }
}
