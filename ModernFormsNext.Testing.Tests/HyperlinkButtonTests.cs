using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class HyperlinkButtonTests
{
    private const string Address = "https://example.org/help?q=1#intro";

    [Fact]
    public void InternalRouteUsesExplicitTargetAndParameterAndRejectsOtherWindows()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var target = root.Controls.Add(new Panel());
        var other = new Panel();
        var command = new RoutedCommand("Navigate");
        var link = root.Controls.Add(new HyperlinkButton { CommandTarget = target, Command = command, CommandParameter = "Help" });
        string page = "Home";
        target.CommandBindings.Add(new(command, (_, e) =>
        {
            Assert.Same(link, e.Source);
            Assert.Same(target, e.Target);
            Assert.False(link.LinkVisited);
            page = Assert.IsType<string>(e.Parameter);
            e.Handled = true;
        }, (_, e) => e.CanExecute = true));
        other.CommandBindings.Add(new(command, (_, _) => Assert.Fail("Cross-window dispatch"), (_, e) => e.CanExecute = true));
        host.Show(root);
        host.Show(other);
        link.PerformClick();
        Assert.Equal("Help", page);
        Assert.True(link.LinkVisited);
        link.LinkVisited = false;
        link.CommandTarget = other;
        Assert.False(link.Enabled);
        link.PerformClick();
        Assert.False(link.LinkVisited);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/docs")]
    [InlineData("https://")]
    [InlineData("https://invalid host")]
    [InlineData("https://example.org/%zz")]
    [InlineData("https://user:pass@example.org/")]
    [InlineData("http://example.org/")]
    [InlineData("file:///private")]
    [InlineData("javascript:alert(1)")]
    public void UnsafeAddressRejectsEntireAction(string address)
    {
        using var link = new HyperlinkButton
        {
            Text = Address, Destination = address, NavigationOpener = _ => throw new InvalidOperationException(),
            Command = new DelegateCommand(() => Assert.Fail("Command executed"))
        };
        link.Navigating += (_, _) => Assert.Fail("Unexpected navigation");
        link.PerformClick();
        Assert.False(link.LinkVisited);
    }

    [Fact]
    public void UriOnlyRequiresExplicitOpenerAndSuccessfulReturn()
    {
        int calls = 0;
        using var link = new HyperlinkButton { Text = Address };
        link.NavigationOpener = _ => { calls++; return false; };
        link.PerformClick();
        Assert.Equal(0, calls);
        link.Destination = Address;
        link.PerformClick();
        Assert.Equal(1, calls);
        Assert.False(link.LinkVisited);
        link.NavigationOpener = null;
        link.PerformClick();
        Assert.False(link.LinkVisited);
        link.NavigationOpener = _ => throw new InvalidOperationException("Failed");
        Assert.Throws<InvalidOperationException>(link.PerformClick);
        Assert.False(link.LinkVisited);
        link.NavigationOpener = uri => { calls++; return uri.AbsoluteUri == Address; };
        link.PerformClick();
        Assert.True(link.LinkVisited);
        Assert.Equal(2, calls);
        link.Destination = "https://example.org/other";
        Assert.False(link.LinkVisited);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CommandAtItsLimitRecordsSuccessButCannotStartAnotherOperation(bool combined)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        int remaining = 1, opens = 0;
        DelegateCommand? command = null;
        command = new DelegateCommand(() =>
        {
            remaining--;
            command!.RaiseCanExecuteChanged();
        }, () => remaining > 0);
        var link = root.Controls.Add(new HyperlinkButton
        {
            Command = command, Destination = combined ? Address : null,
            NavigationOpener = _ => { opens++; return true; }
        });
        host.Show(root);
        host.Input.Click(link);
        Assert.Equal(0, remaining);
        Assert.False(link.Enabled);
        Assert.Equal(0, opens);
        Assert.Equal(!combined, link.LinkVisited);
        Assert.Equal(!combined, link.AccessibilityObject.State.HasFlag(AccessibleStates.Traversed));
        link.PerformClick();
        Assert.Equal(0, remaining);
    }

    [Fact]
    public void SuccessfulOpenerThatDisablesItsSourceStillRecordsVisit()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var link = root.Controls.Add(new HyperlinkButton { Destination = Address });
        int calls = 0;
        link.NavigationOpener = _ =>
        {
            calls++;
            link.Enabled = false;
            return true;
        };
        host.Show(root);
        Assert.True(link.AccessibilityObject.PerformAction(AccessibleActions.Invoke));
        Assert.False(link.Enabled);
        Assert.True(link.LinkVisited);
        Assert.False(link.AccessibilityObject.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(1, calls);
    }

    [Fact]
    public void CombinedActionCanVetoRechecksAvailabilityAndIgnoresNestedActivation()
    {
        bool allow = false, veto = true;
        var log = new List<string>();
        var command = new DelegateCommand(() => log.Add("command"), () => allow);
        using var link = new HyperlinkButton { Command = command, Destination = Address };
        link.NavigationOpener = uri =>
        {
            Assert.False(link.LinkVisited);
            Assert.Equal(Address, uri.AbsoluteUri);
            log.Add("open");
            link.PerformClick();
            return true;
        };
        link.Click += (_, _) => { log.Add("click"); link.PerformClick(); };
        link.Navigating += (_, e) =>
        {
            Assert.Equal(Address, e.Destination.AbsoluteUri);
            log.Add("request");
            e.Cancel = veto;
        };
        link.PerformClick();
        Assert.Empty(log);
        allow = true;
        command.RaiseCanExecuteChanged();
        link.PerformClick();
        Assert.Equal(["click", "request"], log);
        Assert.False(link.LinkVisited);
        log.Clear();
        veto = false;
        link.PerformClick();
        Assert.Equal(["click", "request", "command", "open"], log);
        Assert.True(link.LinkVisited);
        log.Clear();
        link.Navigating += (_, _) => allow = false;
        link.PerformClick();
        Assert.Equal(["click", "request"], log);
        Assert.False(link.Enabled);
        Assert.True(link.LinkVisited);
    }

    [Theory]
    [InlineData("replace")]
    [InlineData("target")]
    [InlineData("parameter")]
    [InlineData("opener")]
    [InlineData("disable")]
    [InlineData("dispose")]
    [InlineData("reparent")]
    [InlineData("reattach")]
    [InlineData("predicate")]
    public void StaleCallbacksCannotDispatchOrVisit(string mutation)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var other = new Panel();
        var link = root.Controls.Add(new HyperlinkButton { Destination = Address, NavigationOpener = _ => throw new Exception() });
        bool armed = false;
        link.Command = new DelegateCommand(() => Assert.Fail("Stale command"), () =>
        {
            if (armed) { armed = false; other.Controls.Add(link); }
            return true;
        });
        host.Show(root);
        host.Show(other);
        link.Navigating += (_, _) =>
        {
            switch (mutation)
            {
                case "replace": link.Command = new DelegateCommand(() => Assert.Fail("Replacement ran")); break;
                case "target": link.CommandTarget = other; break;
                case "parameter": link.CommandParameter = this; break;
                case "opener": link.NavigationOpener = null; break;
                case "disable": link.Enabled = false; break;
                case "dispose": link.Dispose(); break;
                case "reparent": other.Controls.Add(link); break;
                case "reattach": root.Controls.Remove(link); root.Controls.Add(link); break;
                case "predicate": armed = true; break;
            }
        };
        link.PerformClick();
        Assert.False(link.LinkVisited);
    }

    [Fact]
    public void CommandAndOpenerCannotVisitAReplacementDestination()
    {
        using var link = new HyperlinkButton { Destination = Address, NavigationOpener = _ => throw new Exception() };
        link.Command = new DelegateCommand(() => link.Destination = "https://example.org/new");
        link.PerformClick();
        Assert.False(link.LinkVisited);
        link.Command = null;
        link.NavigationOpener = _ => { link.Destination = Address; return true; };
        link.PerformClick();
        Assert.False(link.LinkVisited);
    }

    [Fact]
    public void AsyncStartNotificationCannotDispatchInAnotherWindow()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var other = new Panel();
        int calls = 0;
        var command = new AsyncCommand(() => { calls++; return Task.CompletedTask; });
        var link = root.Controls.Add(new HyperlinkButton { Command = command });
        host.Show(root);
        host.Show(other);
        command.CanExecuteChanged += (_, _) => { if (command.IsExecuting) other.Controls.Add(link); };
        link.PerformClick();
        Assert.Same(other, link.Parent);
        Assert.Equal(0, calls);
        Assert.True(command.ExecutionTask!.IsCanceled);
        Assert.False(link.LinkVisited);
    }

    [Fact]
    public void RoutedCommandMovingTargetStopsRemainingHandlersAndNavigation()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var other = new Panel();
        var target = root.Controls.Add(new Panel());
        var command = new RoutedCommand("Help");
        int calls = 0;
        var link = root.Controls.Add(new HyperlinkButton
        {
            Command = command, CommandTarget = target, Destination = Address,
            NavigationOpener = _ => throw new InvalidOperationException()
        });
        target.CommandBindings.Add(new(command, (_, _) =>
        {
            calls++;
            other.Controls.Add(target);
        }, (_, e) => e.CanExecute = true));
        root.CommandBindings.Add(new(command, (_, _) => Assert.Fail("Stale ancestor"), (_, e) => e.CanExecute = true));
        host.Show(root);
        host.Show(other);
        link.PerformClick();
        Assert.Equal(1, calls);
        Assert.False(link.LinkVisited);
    }

    [Fact]
    public void FailedExecutionCannotNavigateAndClickCannotRedirect()
    {
        using var link = new HyperlinkButton
        {
            Command = new DelegateCommand(() => throw new InvalidOperationException("Command failed")),
            Destination = Address, NavigationOpener = _ => throw new Exception("Stale navigation")
        };
        Assert.Throws<InvalidOperationException>(link.PerformClick);
        Assert.False(link.LinkVisited);
        link.Click += (_, _) => link.Destination = "https://example.org/replacement";
        link.PerformClick();
        Assert.False(link.LinkVisited);
    }

    [Fact]
    public void UnderlineFocusAndVisitedColorAffectOnlyPresentation()
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        var link = form.Controls.Add(new HyperlinkButton
        {
            Text = "Documentation", Bounds = new(20, 20, 240, 56), VisitedLinkColor = SKColors.Magenta,
            Command = new DelegateCommand(() => { })
        });
        var window = host.Show(form, new TestViewport(360, 180, 1.5));
        link.Select();
        form.ShowFocusCues = true;
        using var baseline = window.CaptureRenderedSnapshot();
        var bounds = link.Bounds;
        Assert.Throws<ArgumentOutOfRangeException>(() => link.FocusInset = -1);
        link.FocusInset = 5;
        using var inset = window.CaptureRenderedSnapshot();
        Assert.False(baseline.CopyPixels().SequenceEqual(inset.CopyPixels()));
        link.LinkBehavior = (LinkBehavior)999;
        using var unknown = window.CaptureRenderedSnapshot();
        Assert.True(inset.CopyPixels().SequenceEqual(unknown.CopyPixels()));
        link.LinkBehavior = LinkBehavior.NeverUnderline;
        using var plain = window.CaptureRenderedSnapshot();
        Assert.False(plain.CopyPixels().SequenceEqual(inset.CopyPixels()));
        link.PerformClick();
        using var visited = window.CaptureRenderedSnapshot();
        Assert.False(plain.CopyPixels().SequenceEqual(visited.CopyPixels()));
        Assert.Equal(bounds, link.Bounds);
    }

    [Fact]
    public void AsyncNavigationWaitsForSuccessfulCompletion()
    {
        using var host = ModernFormsTestHost.Create();
        var pending = new TaskCompletionSource();
        int opened = 0;
        using var link = new HyperlinkButton
        {
            Command = new AsyncCommand(() => pending.Task), Destination = Address,
            NavigationOpener = _ => { opened++; return true; }
        };
        link.PerformClick();
        Assert.False(link.LinkVisited);
        Assert.Equal(0, opened);
        pending.SetResult();
        Assert.True(SpinWait.SpinUntil(() => { host.Dispatcher.Drain(); return link.LinkVisited; }, TimeSpan.FromSeconds(5)));
        Assert.Equal(1, opened);
        link.LinkVisited = false;
        link.Command = new AsyncCommand(() => Task.FromCanceled(new CancellationToken(true)));
        link.PerformClick();
        host.Dispatcher.Drain();
        Assert.False(link.LinkVisited);
        Assert.Equal(1, opened);
    }

    [Theory]
    [InlineData(1d)]
    [InlineData(1.5d)]
    [InlineData(2d)]
    public void EachGestureInvokesOnceWithScaledTextThemeAndHighContrast(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        int calls = 0;
        using var icon = new SKBitmap(12, 12);
        icon.Erase(SKColors.Lime);
        var link = root.Controls.Add(new HyperlinkButton { Text = "Read help", Image = icon,
            Bounds = new(20, 20, 230, 64), Command = new DelegateCommand(() => calls++) });
        var window = host.Show(root, new TestViewport(320, 160, scale));
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Dark, new ThemeApplyOptions { TextScale = 1.5 }).Success);
        window.Input.Click(link);
        Assert.Same(link, window.FocusedControl);
        Assert.Equal(1, calls);
        window.Input.PressKey(Keys.Enter);
        window.Input.PressKey(Keys.Space);
        Assert.Equal(3, calls);
        window.Input.Touch(7, ControlSurfacePointerAction.Down, new(80, 45));
        window.Input.Touch(7, ControlSurfacePointerAction.Up, new(80, 45));
        Assert.Equal(4, calls);
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Light).Success);
        link.Width = 210;
        host.Services.Settings.SetPreferences(new PlatformColorValues
        {
            ContrastPreference = ColorContrastPreference.High, BackgroundColor = Color.Black, ForegroundColor = Color.Yellow
        });
        var peer = link.AccessibilityObject;
        Assert.Equal(AccessibleRole.Link, peer.Role);
        Assert.Equal(AccessibleControlType.Hyperlink, peer.ControlType);
        Assert.Equal("Read help", peer.Name);
        Assert.True(peer.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(5, calls);
        Assert.True(peer.State.HasFlag(AccessibleStates.Traversed));
        using var image = window.CaptureRenderedSnapshot();
        var pixels = new HashSet<SKColor>();
        for (int y = (int)(22 * scale); y < 82 * scale; y++)
            for (int x = (int)(22 * scale); x < 228 * scale; x++)
                pixels.Add(image.GetPixel(x, y));
        Assert.Contains(SKColors.Lime, pixels);
        Assert.Contains(SKColors.Yellow, pixels);
        Assert.Contains(SKColors.Black, pixels);
        link.Enabled = false;
        Assert.False(peer.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(5, calls);
    }

    [Fact]
    public void LegacyRangesKeepHitTestingAndVisitedBeforeNotificationInHighContrast()
    {
        using var host = ModernFormsTestHost.Create();
        host.Services.Settings.SetPreferences(new PlatformColorValues
        {
            ContrastPreference = ColorContrastPreference.High, BackgroundColor = Color.Black, ForegroundColor = Color.White
        });
        var label = new LinkLabel { Text = "Docs or Help", TextAlign = ContentAlignment.TopLeft };
        label.Links.Clear();
        var docs = label.Links.Add(0, 4);
        var help = label.Links.Add(8, 4);
        var clicks = new List<LinkLabel.Link>();
        label.LinkClicked += (_, e) =>
        {
            Assert.True(e.Link!.Visited);
            clicks.Add(e.Link);
        };
        host.Show(label, 320, 140);
        var first = label.AccessibilityObject.GetChild(0)!;
        var second = label.AccessibilityObject.GetChild(1)!;
        Assert.False(first.Bounds.IsEmpty);
        Assert.False(second.Bounds.IsEmpty);
        var hit = docs.VisualBounds.First();
        host.Input.Click(new Point(hit.Left + hit.Width / 2, hit.Top + hit.Height / 2));
        Assert.Equal([docs], clicks);
        Assert.False(help.Visited);
        Assert.True(second.PerformAction(AccessibleActions.Invoke));
        Assert.Equal([docs, help], clicks);
        Assert.True(second.State.HasFlag(AccessibleStates.Traversed));
    }
}
