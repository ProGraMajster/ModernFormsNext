using ModernFormsNext.Accessibility;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class DisabledReasonLifetimeTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DescriptionObserverCanRetargetOrDisposeDuringRemoval(bool dispose)
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        var first = form.Controls.Add(new Button { Enabled = false });
        var second = form.Controls.Add(new Button { Enabled = false, Top = 44 });
        var help = form.Controls.Add(new DisabledReasonPresenter { Target = first, Reason = "Why", Top = 90 });
        using var window = host.Show(form);
        help.PerformClick();
        var popup = Assert.Single(window.Popups, p => p.IsVisible);
        bool notified = false;
        first.AccessibilityObject.ClientNotification += (_, e) => {
            if (e.EventId != AccessibleEvents.DescriptionChange || notified) return;
            notified = true;
            if (dispose) help.Dispose();
            else help.Target = second;
        };
        first.Enabled = true;
        Assert.True(notified);
        Assert.False(popup.IsVisible);
        Assert.Null(first.AccessibilityObject.Description);
        Assert.Equal(dispose ? null : "Why", second.AccessibilityObject.Description);
        if (!dispose)
        {
            help.PerformClick();
            first.Enabled = false;
            Assert.Single(window.Popups, p => p.IsVisible);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VisibilityObserverRetiresTheOldActivation(bool dispose)
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        var first = form.Controls.Add(new Button { Enabled = false });
        var second = form.Controls.Add(new Button { Enabled = false, Top = 44 });
        int clicks = 0, commands = 0;
        var help = form.Controls.Add(new DisabledReasonPresenter {
            Target = first, Reason = "Why", Top = 90, Command = new DelegateCommand(() => commands++)
        });
        using var window = host.Show(form);
        help.VisibleChanged += (_, _) => {
            if (help.Visible) return;
            if (dispose) help.Dispose();
            else help.Target = second;
        };
        help.Click += (_, _) => { clicks++; first.Enabled = true; };
        help.PerformClick();
        Assert.Equal(1, clicks);
        Assert.Equal(0, commands);
        Assert.Null(first.AccessibilityObject.Description);
        Assert.Equal(dispose ? null : "Why", second.AccessibilityObject.Description);
        Assert.DoesNotContain(window.Popups, p => p.IsVisible);
        if (dispose)
        {
            help.PerformClick();
            Assert.Equal(1, clicks);
        }
    }

    [Fact]
    public void DetachedSubtreeReattachesWithoutAStalePopupOrTabStop()
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        var panel = form.Controls.Add(new Panel { Bounds = new(0, 0, 220, 160) });
        var action = panel.Controls.Add(new Button { Enabled = false });
        var help = panel.Controls.Add(new DisabledReasonPresenter { Target = action, Top = 60, Reason = "Why" });
        using var window = host.Show(form);
        window.Input.Click(help);
        var popup = Assert.Single(window.Popups, p => p.IsVisible);
        form.Controls.Remove(panel);
        Assert.False(help.CanSelect);
        Assert.Null(action.AccessibilityObject.Description);
        Assert.True(popup.IsClosed);
        form.Controls.Add(panel);
        Assert.True(help.CanSelect);
        Assert.Equal("Why", action.AccessibilityObject.Description);
        window.Input.Click(help);
        Assert.NotSame(popup, Assert.Single(window.Popups, p => p.IsVisible));
        form.Controls.Remove(panel);
        action.Dispose();
        form.Controls.Add(panel);
        Assert.Null(help.Target);
        Assert.False(help.CanSelect);
    }

    [Fact]
    public void DifferentWindowAndLateDisposalDoNotInvalidateNewTarget()
    {
        using var host = ModernFormsTestHost.Create();
        var first = new Form();
        var second = new Form();
        var action = first.Controls.Add(new Button { Enabled = false });
        var replacement = second.Controls.Add(new Button { Enabled = false });
        var help = second.Controls.Add(new DisabledReasonPresenter { Reason = "Why", Top = 50 });
        action.Disposed += (_, _) => help.Target = replacement;
        using var one = host.Show(first);
        using var two = host.Show(second);
        help.Target = action;
        Assert.False(help.CanSelect);
        Assert.Null(action.AccessibilityObject.Description);
        action.Dispose();
        Assert.Same(replacement, help.Target);
        Assert.True(help.CanSelect);
        Assert.Equal("Why", replacement.AccessibilityObject.Description);
    }

    [Fact]
    public void RetargetDuringFinalPredicateCannotDispatchTheStaleCommand()
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        var action = form.Controls.Add(new Button { Enabled = false });
        var other = form.Controls.Add(new Button { Top = 40, Enabled = false });
        var help = form.Controls.Add(new DisabledReasonPresenter { Top = 90, Reason = "Why", Target = action });
        using var window = host.Show(form);
        int clicks = 0, commands = 0;
        help.Click += (_, _) => clicks++;
        help.Command = new DelegateCommand(() => commands++, () => {
            if (clicks == 1) help.Target = other;
            return true;
        });
        help.PerformClick();
        Assert.Same(other, help.Target);
        Assert.Equal(0, commands);
        Assert.Null(action.AccessibilityObject.Description);
        Assert.DoesNotContain(window.Popups, p => p.IsVisible);
        help.PerformClick();
        Assert.Equal(1, commands);
    }

    [Fact]
    public void DisposalDuringExplicitDisconnectRemovesBothAssociations()
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        var action = form.Controls.Add(new Button { Enabled = false });
        var other = form.Controls.Add(new Button { Top = 40, Enabled = false });
        var help = form.Controls.Add(new DisabledReasonPresenter { Top = 90, Reason = "Why", Target = action });
        using var window = host.Show(form);
        help.PerformClick();
        var popup = Assert.Single(window.Popups, p => p.IsVisible);
        action.AccessibilityObject.ClientNotification += (_, e) => {
            if (e.EventId == AccessibleEvents.DescriptionChange) help.Dispose();
        };
        help.Target = other;
        Assert.True(help.IsDisposed);
        Assert.True(popup.IsClosed);
        Assert.Null(action.AccessibilityObject.Description);
        Assert.Null(other.AccessibilityObject.Description);
        Assert.Null(help.Target);
    }

    [Fact]
    public void VisibleDetachedTreeNeedsAnInputRootBeforeHelpIsAvailable()
    {
        using var host = ModernFormsTestHost.Create();
        using var tree = new VisiblePanel { Bounds = new(0, 0, 200, 140) };
        var action = tree.Controls.Add(new Button { Enabled = false });
        var help = tree.Controls.Add(new DisabledReasonPresenter { Target = action, Top = 60, Reason = "Why" });
        Assert.True(action.Visible);
        Assert.False(help.CanSelect);
        Assert.Null(action.AccessibilityObject.Description);
        using var surface = new SkiaControlSurface(tree);
        surface.Resize(200, 140);
        Assert.True(help.CanSelect);
        Assert.Equal("Why", action.AccessibilityObject.Description);
        surface.Dispose();
        Assert.False(help.CanSelect);
        Assert.Null(action.AccessibilityObject.Description);
    }

    private sealed class VisiblePanel : Panel
    {
        public override bool Visible { get => true; set { } }
    }
}
