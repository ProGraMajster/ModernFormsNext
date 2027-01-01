using System.Drawing;
using ModernFormsNext.Accessibility;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class WorkspaceSelectorTests
{
    [Fact]
    public void SixAreasShrinkInvokeHiddenAndRestoreSelectionScrollAndOrder()
    {
        using var f = new Fixture();
        var s = f.Selector;
        var area = (ContentPage)s.Pages[5];
        var body = Assert.IsType<Panel>(area.Content);
        var selected = Assert.IsType<RadioButton>(body.Controls[0]);
        s.VisibleShortcutCount = 6;
        Assert.Equal(6, s.DisplayedShortcutCount);
        s.SelectedPage = area;
        selected.Checked = true;
        body.VerticalScrollProperties.Value = 96;
        Assert.Equal(96, body.VerticalScrollProperties.Value);
        s.SelectedIndex = 0;
        var log = new List<string>();
        s.VisibleShortcutCountChanged += (_, _) => log.Add("count");
        s.SelectedPageChanging += (_, _) => log.Add("changing");
        s.SelectedPageChanged += (_, _) => log.Add("changed");
        s.WorkspaceActivated += (_, _) => log.Add("activated");
        s.VisibleShortcutCount = 2;
        Assert.Equal(2, s.DisplayedShortcutCount);
        Assert.DoesNotContain(f.Peers(), p => p.Name == "Area 6");
        f.Tap("More workspaces");
        Assert.True(s.IsOverflowOpen);
        var hidden = f.Peer("Area 6");
        Assert.True(hidden.PerformAction(AccessibleActions.Select));
        Assert.False(s.IsOverflowOpen);
        Assert.False(hidden.PerformAction(AccessibleActions.Invoke));
        Assert.Null(hidden.Name);
        s.VisibleShortcutCount = 6;
        Assert.Equal(["count", "changing", "changed", "activated", "count"], log);
        Assert.Same(area, s.SelectedPage);
        Assert.True(area.IsPresented);
        Assert.True(selected.Checked);
        Assert.Equal(96, body.VerticalScrollProperties.Value);
        Assert.True(f.Peer("Area 6").State.HasFlag(AccessibleStates.Selected));
        Assert.True(s.ActivateWorkspace(area));
        Assert.Equal("activated", log[^1]);
        Assert.Equal(6, log.Count);
    }

    [Fact]
    public void RemovalWhileOpenInvalidatesOldPeerAndTransfersBodyWithoutDisposal()
    {
        using var f = new Fixture();
        var s = f.Selector;
        s.SelectedIndex = 3;
        var old = s.SelectedPage!;
        var next = s.Pages[5];
        s.Pages[4].Enabled = false;
        f.Surface.Resize(90, 280);
        f.Tap("More workspaces");
        var stale = f.Peer("Area 4");
        Assert.True(s.Pages.Remove(old));
        Assert.False(s.IsOverflowOpen);
        Assert.Same(next, s.SelectedPage);
        Assert.Null(stale.Name);
        Assert.Equal(AccessibleActions.None, stale.SupportedActions);
        Assert.False(stale.PerformAction(AccessibleActions.Select));
        using var other = new WorkspaceSelector();
        Assert.True(other.Pages.Add(old));
        Assert.Same(old, other.SelectedPage);
        next.Enabled = false;
        Assert.Same(s.Pages[2], s.SelectedPage);
        f.Tap("More workspaces");
        Assert.True(s.IsOverflowOpen);
        f.Tap("Area 1");
        Assert.Equal(0, s.SelectedIndex);
    }

    [Fact]
    public void GestureUsesOwningContactAndStopsOnResizeOrCancellation()
    {
        using var f = new Fixture();
        var s = f.Selector;
        s.VisibleShortcutCount = 2;
        int y = f.Peer("Resize workspace shortcuts").Bounds.Top + 8;
        void Input(int id, ControlSurfacePointerAction action, int offset) => f.Surface.ProcessPointer(id, action, 50, y + offset);
        Input(1, ControlSurfacePointerAction.Down, 0);
        Input(2, ControlSurfacePointerAction.Down, 0);
        Input(2, ControlSurfacePointerAction.Move, -90);
        Input(2, ControlSurfacePointerAction.Up, -90);
        Assert.Equal(2, s.VisibleShortcutCount);
        Input(1, ControlSurfacePointerAction.Move, -45);
        Assert.Equal(3, s.VisibleShortcutCount);
        f.Surface.Resize(160, 510);
        Assert.False(s.Capture);
        Input(1, ControlSurfacePointerAction.Move, -90);
        Input(1, ControlSurfacePointerAction.Up, -90);
        Assert.Equal(3, s.VisibleShortcutCount);
        y = f.Peer("Resize workspace shortcuts").Bounds.Top + 8;
        Input(3, ControlSurfacePointerAction.Down, 0);
        Input(3, ControlSurfacePointerAction.Cancel, 0);
        Assert.False(s.Capture);
        Assert.Equal(0, f.Surface.ActivePointerCount);
    }

    [Fact]
    public void KeyboardResizeMenuAndEscapeWorkWithZeroLargeShortcuts()
    {
        using var f = new Fixture();
        var s = f.Selector;
        s.VisibleShortcutCount = 0;
        f.ControlFor("Resize workspace shortcuts").Select();
        f.Key(Keys.Up);
        Assert.Equal(1, s.VisibleShortcutCount);
        f.Key(Keys.Control | Keys.Shift | Keys.Down);
        Assert.Equal(0, s.VisibleShortcutCount);
        f.Key(Keys.Alt | Keys.Down);
        Assert.True(s.IsOverflowOpen);
        f.Key(Keys.Escape);
        Assert.False(s.IsOverflowOpen);
        f.Surface.Resize(80, 100);
        f.Tap("More workspaces");
        Assert.True(s.IsOverflowOpen);
        f.Surface.Resize(0, 0);
        Assert.False(s.IsOverflowOpen);
        Assert.Equal(0, s.DisplayedShortcutCount);
        f.Surface.Resize(180, 500);
        s.ResetVisibleShortcutCount();
        Assert.Equal(4, s.DisplayedShortcutCount);
    }

    [Fact]
    public void ReentryAndThrowingObserversCannotReactivateOlderSelectionOrRetainRemovedPage()
    {
        using var f = new Fixture();
        var s = f.Selector;
        int activations = 0;
        s.WorkspaceActivated += (_, _) => activations++;
        s.SelectedPageChanged += (_, _) => { if (s.SelectedIndex == 1) s.SelectedIndex = 2; };
        Assert.False(s.ActivateWorkspace(s.Pages[1]));
        Assert.Equal(2, s.SelectedIndex);
        Assert.Equal(0, activations);
        var removed = s.Pages[0];
        s.ShowOverflow();
        s.PagesChanged += (_, _) => throw new InvalidOperationException("observer");
        Assert.Throws<InvalidOperationException>(() => s.Pages.Remove(removed));
        Assert.False(s.IsOverflowOpen);
        Assert.DoesNotContain(removed, s.Pages);
        using var destination = new PageHost { Page = removed };
        Assert.True(destination.Contains(removed));
    }

    [Fact]
    public void FilteringReorderingRtlAndThemeKeepStableKeysAndAccessibleCompactNames()
    {
        using var f = new Fixture();
        using var icon = new SKBitmap(12, 12);
        var s = f.Selector;
        var key = s.SelectedPage!;
        s.ConfigureShortcut(key, filtered: true);
        s.Pages.Move(0, 3);
        Assert.Same(key, s.SelectedPage);
        Assert.DoesNotContain(f.Peers(), x => x.Name == "Area 1");
        s.ConfigureShortcut(key, icon, "Boîte de réception", true);
        s.Pages.Move(3, 0);
        s.VisibleShortcutCount = 0;
        Assert.Equal(0, f.Peer("Boîte de réception").Bounds.X);
        s.FlowDirection = FlowDirection.RightToLeft;
        Assert.Equal(0, f.Peer("More workspaces").Bounds.X);
        Assert.Equal(136, f.Peer("Boîte de réception").Bounds.X);
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Dark, new ThemeApplyOptions { TextScale = 1.5 }).Success);
        using var canvas = SKSurface.Create(new SKImageInfo(180, 500));
        f.Surface.Render(canvas.Canvas);
        Assert.Same(key, s.SelectedPage);
        s.ConfigureShortcut(key);
    }

    [Fact]
    public void ProtectedAncestorRevokesAlreadyHeldMenuEntry()
    {
        using var f = new Fixture();
        f.Selector.ShowOverflow();
        var entry = f.Peer("Area 3");
        f.Root.Restricted = true;
        Assert.Null(entry.Name);
        Assert.True(entry.IsSensitive);
        Assert.Equal(Rectangle.Empty, entry.Bounds);
        Assert.False(entry.PerformAction(AccessibleActions.Select));
        Assert.DoesNotContain(f.Peers(), peer => peer.Name == "Area 3");
        Assert.Equal(0, f.Selector.SelectedIndex);
    }

    [Fact]
    public void GalleryActionsDriveConnectedListsAndResetOverrides()
    {
        using var host = ModernFormsTestHost.Create();
        using var gallery = new ControlGallery.Panels.WorkspaceSelectorPanel();
        using var surface = new SkiaControlSurface(gallery);
        surface.Resize(640, 620);
        var selector = Assert.IsType<WorkspaceSelector>(Assert.Single(gallery.Controls.OfType<PageHost>()).Page);
        Assert.Equal(6, selector.Pages.Count);
        var toolbar = Assert.Single(gallery.Controls.OfType<FlowLayoutPanel>());
        void Click(string text) => Assert.Single(toolbar.Controls.OfType<Button>(), x => x.Text == text).PerformClick();
        Click("Two large");
        Assert.Equal((2, 48), (selector.DisplayedShortcutCount, selector.ShortcutHeight));
        Click("More…");
        var archive = Assert.Single(Fixture.Walk(selector.AccessibilityObject), x => x.Name == "Archive folders");
        Assert.True(archive.PerformAction(AccessibleActions.Select));
        var body = Assert.IsType<Panel>(Assert.IsType<ContentPage>(selector.SelectedPage).Content);
        var list = Assert.Single(body.Controls.OfType<ListBox>());
        list.SelectedIndex = 12;
        Click("All six");
        Assert.Equal(6, selector.DisplayedShortcutCount);
        Assert.Contains("Archive item 13", Assert.Single(body.Controls.OfType<Label>()).Text);
        Click("Reset");
        Assert.Equal((4, 44, 5), (selector.VisibleShortcutCount, selector.ShortcutHeight, selector.SelectedIndex));
    }

    [Fact]
    public void FocusReturnsToRevealedShortcutAndMenuSkipsDisabledRows()
    {
        using var f = new Fixture();
        var selector = f.Selector;
        selector.VisibleShortcutCount = 6;
        var last = f.ControlFor("Area 6");
        last.Select();
        Assert.True(last.Selected);
        selector.VisibleShortcutCount = 1;
        Assert.True(f.ControlFor("More workspaces").Selected);
        selector.VisibleShortcutCount = 6;
        Assert.True(last.Selected);
        selector.Pages[1].Enabled = false;
        f.Key(Keys.Alt | Keys.Down);
        Assert.True(f.ControlFor("Area 1").Selected);
        f.Key(Keys.Down);
        Assert.True(f.ControlFor("Area 3").Selected);
        f.Key(Keys.Enter);
        Assert.Equal(2, selector.SelectedIndex);
        Assert.False(selector.IsOverflowOpen);
    }

    [Fact]
    public void MouseCaptureEndsOnDpiChangeAndNewDragUsesDeviceScale()
    {
        using var host = ModernFormsTestHost.Create();
        var selector = new WorkspaceSelector { VisibleShortcutCount = 2 };
        for (int i = 0; i < 5; i++) selector.Pages.Add(new ContentPage());
        using var root = new PageHost { Page = selector, Size = new(300, 480) };
        using var window = host.Show(root);
        var grip = (Control.ControlAccessibleObject)Assert.Single(Fixture.Walk(selector.AccessibilityObject),
            x => x.AutomationId == "WorkspaceGrip");
        Point Center() => new(72, (int)((grip.Bounds.Top - selector.AccessibilityObject.Bounds.Top) / selector.Scaling) + 10);
        var point = Center();
        window.Input.PointerDown(point);
        Assert.True(selector.Capture);
        window.SetRenderScale(2.25);
        Assert.False(selector.Capture);
        window.Input.PointerUp(point);
        Assert.Equal(2, selector.VisibleShortcutCount);
        point = Center();
        window.Input.PointerDown(point);
        point.Y -= 44;
        window.Input.Move(point);
        window.Input.PointerUp(point);
        Assert.Equal(3, selector.VisibleShortcutCount);
        Assert.False(selector.Capture);
    }

    [Fact]
    public void CustomHeaderAndTransferredBodySurviveRetirementWithBorrowedBitmap()
    {
        using var f = new Fixture();
        using var bitmap = new SKBitmap(12, 12);
        var area = (ContentPage)f.Selector.SelectedPage!;
        var body = area.Content;
        int paints = 0;
        f.Selector.ConfigureShortcut(area, bitmap, "Custom", paintHeader: (page, e, compact) =>
        {
            Assert.Same(area, page);
            Assert.False(compact);
            e.Canvas.DrawBitmap(bitmap, 2, 2, new SKSamplingOptions(SKFilterMode.Nearest));
            paints++;
        });
        using var canvas = SKSurface.Create(new SKImageInfo(180, 500));
        f.Surface.Render(canvas.Canvas);
        Assert.True(paints > 0);
        Assert.Equal("Custom", f.Peer("Custom").Name);
        using var destination = new ContentPage { Content = body };
        Assert.Null(area.Content);
        f.Selector.ShowOverflow();
        var held = f.Peer("Custom");
        area.Dispose();
        Assert.False(f.Selector.IsOverflowOpen);
        Assert.Null(held.Name);
        Assert.False(held.PerformAction(AccessibleActions.Invoke));
        Assert.Same(body, destination.Content);
        Assert.False(body!.IsDisposed);
        Assert.Equal(12, bitmap.Width);
    }

    [Fact]
    public void DisableWhileOpenFallsForwardThenBackAndMenuSizesWithoutDragging()
    {
        using var f = new Fixture();
        var s = f.Selector;
        s.VisibleShortcutCount = 2;
        s.SelectedIndex = 4;
        s.ShowOverflow();
        var old = f.Peer("Area 5");
        s.Pages[4].Enabled = false;
        Assert.False(s.IsOverflowOpen);
        Assert.Equal(5, s.SelectedIndex);
        Assert.False(old.PerformAction(AccessibleActions.Select));
        s.ShowOverflow();
        s.Pages[5].Enabled = false;
        Assert.Equal(3, s.SelectedIndex);
        Assert.False(s.IsOverflowOpen);
        s.ShowOverflow();
        Assert.True(f.Peer("Show more shortcuts").PerformAction(AccessibleActions.Invoke));
        Assert.Equal(3, s.VisibleShortcutCount);
        Assert.True(f.Peer("Show fewer shortcuts").PerformAction(AccessibleActions.Invoke));
        Assert.Equal(2, s.VisibleShortcutCount);
        s.CloseOverflow();
        s.SelectedPage = null;
        s.Pages[0].Title = "Renamed";
        Assert.Null(s.SelectedPage);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SensitiveOrUnavailableAncestorCannotDiscloseOrInvokeMenuEntry(bool throws)
    {
        using var f = new Fixture();
        f.Selector.ShowOverflow();
        var peer = f.Peer("Area 2");
        f.Root.Sensitive = true;
        f.Root.ThrowOnRead = throws;
        Assert.True(peer.IsSensitive);
        Assert.Null(peer.Name);
        Assert.Null(peer.Value);
        Assert.Null(peer.DefaultAction);
        Assert.Null(peer.Parent);
        Assert.Equal(AccessibilityView.Hidden, peer.View);
        Assert.Equal(AccessibleActions.None, peer.SupportedActions);
        Assert.False(peer.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(0, f.Selector.SelectedIndex);
        f.Root.ThrowOnRead = false;
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void ExplicitSemanticHidingRevokesHeldPeersWithoutHidingRetainedPages(bool popup, bool ancestor)
    {
        using var f = new Fixture();
        if (popup) f.Selector.ShowOverflow();
        var inactive = f.Peer("Area 2");
        var active = f.Peer("Area 1");
        Assert.False(f.Selector.Pages[1].Visible);
        Assert.Equal("Area 2", inactive.Name);
        Control subject = ancestor ? f.Root : f.Selector.Pages[0];
        subject.AccessibilityView = AccessibilityView.Hidden;
        Assert.True(subject.Visible);
        Assert.Null(active.Name);
        Assert.False(active.PerformAction(AccessibleActions.Invoke));
        if (!ancestor) f.Selector.Pages[1].AccessibilityView = AccessibilityView.Hidden;
        Assert.Null(inactive.Name);
        Assert.False(inactive.PerformAction(AccessibleActions.Select));
        Assert.Equal(0, f.Selector.SelectedIndex);
    }

    [Fact]
    public void SemanticReadRejectsReparentEvenWhenSameOwnerIsRestored()
    {
        using var f = new Fixture();
        var held = f.Peer("Area 2");
        var host = Assert.Single(f.Root.Controls);
        f.Root.Reading = () => { f.Root.Controls.Remove(host); f.Root.Controls.Add(host); };
        Assert.Null(held.Name);
        f.Selector.ShowOverflow();
        held = f.Peer("Area 2");
        f.Root.Reading = () => f.Selector.Pages[1].AccessibilityView = AccessibilityView.Hidden;
        Assert.False(held.PerformAction(AccessibleActions.Select));
        Assert.Equal(0, f.Selector.SelectedIndex);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OwningContactEndsEvenWhenForeignContactReleasesLast(bool cancel)
    {
        using var f = new Fixture();
        int y = f.Peer("Resize workspace shortcuts").Bounds.Top + 8;
        f.Surface.ProcessPointer(11, ControlSurfacePointerAction.Down, 60, y);
        f.Surface.ProcessPointer(12, ControlSurfacePointerAction.Down, 60, y);
        f.Surface.ProcessPointer(11, cancel ? ControlSurfacePointerAction.Cancel : ControlSurfacePointerAction.Up, 60, y);
        f.Surface.ProcessPointer(12, ControlSurfacePointerAction.Up, 60, y);
        Assert.False(f.Selector.Capture);
        Assert.Equal(0, f.Surface.ActivePointerCount);
    }

    [Fact]
    public void ThrowingResizeObserverReleasesDragAndFreshContactWorks()
    {
        using var f = new Fixture();
        var s = f.Selector;
        s.VisibleShortcutCount = 2;
        int y = f.Peer("Resize workspace shortcuts").Bounds.Top + 8;
        var failure = new InvalidOperationException("count");
        void Fail(object? sender, EventArgs e)
        {
            s.VisibleShortcutCountChanged -= Fail;
            f.Surface.Resize(150, 480);
            throw failure;
        }
        s.VisibleShortcutCountChanged += Fail;
        f.Surface.ProcessPointer(5, ControlSurfacePointerAction.Down, 60, y);
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() =>
            f.Surface.ProcessPointer(5, ControlSurfacePointerAction.Move, 60, y - 44)));
        Assert.False(s.Capture);
        y = f.Peer("Resize workspace shortcuts").Bounds.Top + 8;
        f.Surface.ProcessPointer(7, ControlSurfacePointerAction.Down, 60, y);
        f.Surface.ProcessPointer(7, ControlSurfacePointerAction.Move, 60, y + 44);
        f.Surface.ProcessPointer(7, ControlSurfacePointerAction.Up, 60, y + 44);
        Assert.Equal(2, s.VisibleShortcutCount);
        Assert.False(s.Capture);
    }

    [Fact]
    public void OverflowClosePreservesPrimaryAndCleanupFailuresAndRetiresOldRows()
    {
        using var f = new Fixture();
        f.Selector.ShowOverflow();
        var menu = f.ControlFor("Close").Parent!;
        var old = menu.Controls.ToArray();
        var first = new InvalidOperationException("primary");
        var cleanup = new InvalidOperationException("cleanup");
        void Hide(object? sender, EventArgs e) { menu.VisibleChanged -= Hide; throw first; }
        menu.VisibleChanged += Hide;
        menu.ControlRemoved += (_, _) => throw cleanup;
        var errors = Assert.Throws<AggregateException>(f.Selector.CloseOverflow);
        Assert.Same(first, errors.InnerExceptions[0]);
        Assert.Contains(cleanup, errors.InnerExceptions);
        Assert.All(old, item => Assert.True(item.IsDisposed));
        Assert.Empty(menu.Controls);
        Assert.False(f.Selector.IsOverflowOpen);
    }

    [Fact]
    public void OverflowTabResizeEscapeAndExplicitRedirectPreserveNewerFocus()
    {
        using var f = new Fixture();
        var previous = f.ControlFor("Area 1");
        previous.Select();
        f.Selector.ShowOverflow();
        f.Surface.Resize(100, 170);
        var menu = f.ControlFor("Close").Parent!;
        for (int i = 0; i < 12; i++)
        {
            f.Key(i < 6 ? Keys.Tab : Keys.Shift | Keys.Tab);
            Assert.True(menu.Contains(f.Surface.SelectedControl!));
            Assert.Equal(1, f.Selector.AccessibilityObject.GetChildCount());
        }
        f.Surface.Resize(180, 500);
        f.Key(Keys.Escape);
        Assert.True(previous.Selected);
        f.Selector.ShowOverflow();
        var other = f.Root.Controls.Add(new Button { Bounds = new(0, 0, 40, 30) });
        f.Surface.SelectedControl!.LostFocus += (_, _) => other.Select();
        f.Selector.CloseOverflow();
        Assert.True(other.Selected);
    }

    [Fact]
    public void ReentrantLayoutCanTransferPageAndFilterAndReorderRemainingRows()
    {
        using var f = new Fixture();
        using var icon = new SKBitmap(10, 10);
        var s = f.Selector;
        var page = s.Pages[2];
        var other = s.Pages[1];
        s.ConfigureShortcut(page, icon);
        var row = f.ControlFor("Area 3");
        var old = row.AccessibilityObject;
        using var destination = new PageHost();
        void Transfer(object? sender, EventArgs e)
        {
            row.Resize -= Transfer;
            Assert.True(s.Pages.Remove(page));
            destination.Page = page;
            s.ConfigureShortcut(other, filtered: true);
            s.Pages.Move(0, 3);
        }
        row.Resize += Transfer;
        f.Surface.Resize(150, 480);
        Assert.Same(page, destination.Page);
        Assert.True(row.IsDisposed);
        Assert.Null(old.Name);
        Assert.False(old.PerformAction(AccessibleActions.Select));
        Assert.DoesNotContain(f.Peers(), p => p.Name == "Area 2");
        Assert.Equal(10, icon.Width);
    }

    [Fact]
    public void CleanupCanReopenAndTransferOldButtonsWithoutStealingNewMenuFocus()
    {
        using var f = new Fixture();
        using var borrowed = new SKBitmap(12, 12);
        using var destination = new Panel();
        var s = f.Selector;
        s.ConfigureShortcut(s.Pages[2], borrowed);
        s.ShowOverflow();
        var menu = f.ControlFor("Close").Parent!;
        var moved = (Button)f.ControlFor("Area 3");
        var detached = f.ControlFor("Area 2");
        var old = moved.AccessibilityObject;
        void Replace(object? sender, EventArgs<Control> e)
        {
            menu.ControlRemoved -= Replace;
            menu.Controls.Remove(detached);
            destination.Controls.Add(moved);
            s.ShowOverflow();
        }
        menu.ControlRemoved += Replace;
        s.CloseOverflow();
        Assert.True(s.IsOverflowOpen);
        Assert.True(detached.IsDisposed);
        Assert.True(menu.Contains(f.Surface.SelectedControl!));
        Assert.Same(destination, moved.Parent);
        Assert.False(moved.IsDisposed);
        Assert.Null(moved.Image);
        Assert.Equal(12, borrowed.Width);
        Assert.Null(old.Name);
        Assert.False(old.PerformAction(AccessibleActions.Invoke));
        Assert.True(f.Peer("Area 3").PerformAction(AccessibleActions.Select));
        Assert.Equal(2, s.SelectedIndex);
        s.ConfigureShortcut(s.Pages[2]);
    }

    [Fact]
    public void FailedReopenPreservesAdmissionAndRetirementErrorsAndCanOpenAgain()
    {
        using var f = new Fixture();
        var s = f.Selector;
        s.ShowOverflow();
        var menu = f.ControlFor("Close").Parent!;
        s.CloseOverflow();
        var admission = new InvalidOperationException("open");
        var retirement = new InvalidOperationException("close");
        void Add(object? sender, EventArgs<Control> e) { menu.ControlAdded -= Add; throw admission; }
        void Remove(object? sender, EventArgs<Control> e) { menu.ControlRemoved -= Remove; throw retirement; }
        menu.ControlAdded += Add;
        menu.ControlRemoved += Remove;
        var errors = Assert.Throws<AggregateException>(s.ShowOverflow);
        Assert.Equal([admission, retirement], errors.InnerExceptions);
        Assert.Empty(menu.Controls);
        Assert.False(s.IsOverflowOpen);
        s.ShowOverflow();
        Assert.True(f.Peer("Area 6").PerformAction(AccessibleActions.Select));
        Assert.Equal(5, s.SelectedIndex);
    }

    private sealed class ProtectedRoot : Panel
    {
        internal bool Restricted, Sensitive, ThrowOnRead;
        internal Action? Reading;
        protected override AccessibleObject CreateAccessibilityInstance() => new Peer(this);
        private sealed class Peer(ProtectedRoot root) : ControlAccessibleObject(root)
        {
            public override bool IsSensitive
            {
                get
                {
                    var callback = root.Reading;
                    root.Reading = null;
                    callback?.Invoke();
                    return root.ThrowOnRead ? throw new InvalidOperationException("No privacy state") : root.Sensitive;
                }
            }
            public override AccessibleStates State => base.State | (root.Restricted ? AccessibleStates.Protected : AccessibleStates.None);
        }
    }

    private sealed class Fixture : IDisposable
    {
        private readonly ModernFormsTestHost host = ModernFormsTestHost.Create();
        internal readonly WorkspaceSelector Selector = new();
        internal readonly ProtectedRoot Root = new();
        internal readonly SkiaControlSurface Surface;
        internal Fixture()
        {
            Root.Controls.Add(new PageHost { Page = Selector, Dock = DockStyle.Fill });
            for (int i = 1; i <= 6; i++)
            {
                var panel = new Panel { AutoScroll = true };
                panel.Controls.Add(new RadioButton { Text = $"Pick {i}", Bounds = new(2, 4, 100, 32) });
                panel.Controls.Add(new Label { Text = $"Detail {i}", Bounds = new(0, 850, 110, 36) });
                Selector.Pages.Add(new ContentPage { Title = $"Area {i}", Content = panel });
            }
            Surface = new(Root);
            Surface.Resize(180, 500);
        }
        internal IEnumerable<AccessibleObject> Peers() =>
            Walk(Selector.AccessibilityObject.GetChild(Selector.IsOverflowOpen ? 0 : 1)!);
        internal static IEnumerable<AccessibleObject> Walk(AccessibleObject root)
        {
            yield return root;
            for (int i = 0; i < root.GetChildCount(); i++)
                foreach (var peer in Walk(root.GetChild(i)!)) yield return peer;
        }
        internal AccessibleObject Peer(string name) => Assert.Single(Peers(), peer => peer.Name == name);
        internal Control ControlFor(string name) => ((Control.ControlAccessibleObject)Peer(name)).Owner!;
        internal void Tap(string name)
        {
            var peer = Peer(name);
            var bounds = peer.Bounds;
            int x = bounds.Left + bounds.Width / 2, y = bounds.Top + bounds.Height / 2;
            Surface.ProcessPointer(7, ControlSurfacePointerAction.Down, x, y);
            Surface.ProcessPointer(7, ControlSurfacePointerAction.Up, x, y);
        }
        internal void Key(Keys key) { Surface.ProcessKeyDown(key); Surface.ProcessKeyUp(key); }
        public void Dispose() { Surface.Dispose(); Root.Dispose(); host.Dispose(); }
    }
}
