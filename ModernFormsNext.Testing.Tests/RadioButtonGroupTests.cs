using ModernFormsNext.Accessibility;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class RadioButtonGroupTests
{
    [Fact]
    public void CheckedInitializerWinsBeforeParentChangedWithoutAnotherCheckedChanged()
    {
        using var group = new Panel();
        var first = group.Controls.Add(new RadioButton());
        first.Checked = true;
        var next = new RadioButton { Checked = true, AutoCheck = false };
        var events = new List<string>();
        first.CheckedChanged += (_, _) => events.Add($"first {first.Checked}");
        first.AccessibilityObject.ClientNotification += (_, e) => events.Add(e.EventId.ToString());
        next.CheckedChanged += (_, _) => events.Add("next");
        next.ParentChanged += (_, _) => events.Add($"parent {first.Checked}");

        group.Controls.Add(next);
        group.Controls.Add(new RadioButton());
        next.Parent = group;
        group.Controls.Add(next);

        Assert.False(first.Checked);
        Assert.True(next.Checked);
        Assert.Equal(["first False", "StateChange", "ValueChange", "parent False"], events);
    }

    [Fact]
    public void MovingCheckedRadioOnlyReplacesDestinationSelection()
    {
        using var source = new Panel();
        using var target = new Panel();
        var other = target.Controls.Add(new Panel()).Controls.Add(new RadioButton { Checked = true });
        var remaining = source.Controls.Add(new RadioButton());
        using var moving = source.Controls.Add(new RadioButton { Checked = true });
        var old = target.Controls.Add(new RadioButton { Checked = true, Enabled = false });
        int oldChanges = 0, movingChanges = 0;
        old.CheckedChanged += (_, _) => oldChanges++;
        moving.CheckedChanged += (_, _) => movingChanges++;

        moving.Parent = target;

        Assert.False(old.Checked);
        Assert.True(moving.Checked);
        Assert.False(remaining.Checked);
        Assert.True(other.Checked);
        moving.Parent = null;
        Assert.True(moving.Checked);
        Assert.False(old.Checked);
        Assert.Equal(1, oldChanges);
        Assert.Equal(0, movingChanges);
    }

    [Fact]
    public void LastCheckedChildWinsAcrossCollectionPaths()
    {
        using var group = new Panel();
        var first = new RadioButton { Checked = true };
        var second = new RadioButton { Checked = true };
        group.Controls.AddRange(first, second);
        Assert.False(first.Checked);
        Assert.True(second.Checked);

        var third = new RadioButton { Checked = true };
        group.Controls.Insert(0, third);
        Assert.False(second.Checked);
        Assert.True(third.Checked);

        var chrome = group.Controls.AddImplicitControl(new RadioButton { Checked = true });
        Assert.False(third.Checked);
        Assert.True(chrome.Checked);
        var dynamicChild = new RadioButton { Checked = true };
        group.Controls.AddDynamicImplicitControl(dynamicChild);
        Assert.False(chrome.Checked);
        Assert.True(dynamicChild.Checked);
        first.Checked = true;
        Assert.False(dynamicChild.Checked);
        Assert.True(first.Checked);
    }

    [Fact]
    public void DeselectionHandlerCanMoveItselfAndSelectAnotherSibling()
    {
        using var group = new Panel();
        using var other = new Panel();
        var first = group.Controls.Add(new RadioButton { Checked = true });
        var last = group.Controls.Add(new RadioButton());
        var joining = new RadioButton { Checked = true };
        var events = new List<string>();
        first.CheckedChanged += (_, _) => {
            events.Add("first");
            first.Parent = other;
            last.Checked = true;
        };
        joining.CheckedChanged += (_, _) => events.Add("joining");
        last.CheckedChanged += (_, _) => events.Add("last");

        group.Controls.Add(joining);

        Assert.Same(other, first.Parent);
        Assert.False(first.Checked);
        Assert.False(joining.Checked);
        Assert.True(last.Checked);
        Assert.Equal(["first", "joining", "last"], events);
    }

    [Fact]
    public void DeselectionHandlerCanRedirectArrivalAndRestoreOriginalSelection()
    {
        using var group = new Panel();
        using var destination = new Panel();
        var original = group.Controls.Add(new RadioButton { Checked = true });
        var displaced = destination.Controls.Add(new RadioButton { Checked = true });
        var joining = new RadioButton { Checked = true };
        var changes = new List<bool>();
        original.CheckedChanged += (_, _) => {
            changes.Add(original.Checked);
            if (!original.Checked) {
                joining.Parent = destination;
                original.Checked = true;
            }
        };

        group.Controls.Add(joining);

        Assert.Same(destination, joining.Parent);
        Assert.True(joining.Checked);
        Assert.False(displaced.Checked);
        Assert.True(original.Checked);
        Assert.Equal([false, true], changes);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void SelectionThroughAssignmentPointerKeyboardAndAccessibility(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var group = new Panel();
        var first = group.Controls.Add(new RadioButton { Text = "First", Checked = true });
        var window = host.Show(group, new TestViewport(300, 180, scale));
        using var before = window.CaptureRenderedSnapshot();
        var second = group.Controls.Add(new RadioButton { Text = "Second", Top = 40, Checked = true });
        using var after = window.CaptureRenderedSnapshot();
        int center = (int)(12 * scale);
        Assert.NotEqual(before.GetPixel(center, center), after.GetPixel(center, center));
        const AccessibleStates flags = AccessibleStates.Selected | AccessibleStates.Checked;
        Assert.Equal(AccessibleStates.None, first.AccessibilityObject.State & flags);
        Assert.Equal(flags, second.AccessibilityObject.State & flags);

        var events = new List<string>();
        first.CheckedChanged += (_, _) => events.Add($"first {first.Checked}");
        second.CheckedChanged += (_, _) => events.Add($"second {second.Checked}");
        first.Click += (_, _) => events.Add("click");
        first.Checked = true;
        first.Checked = true;
        Assert.Equal(["second False", "first True"], events);
        Assert.True(second.AccessibilityObject.PerformAction(AccessibleActions.Select));
        Assert.False(first.Checked);
        Assert.True(second.Checked);

        events.Clear();
        window.Input.Click(first);
        Assert.True(first.Selected);
        Assert.Equal(["second False", "first True", "click"], events);
        events.Clear();
        window.Input.PressKey(Keys.Space);
        Assert.Equal(["click"], events);
        second.Select();
        window.Input.PressKey(Keys.Enter);
        Assert.Equal(["click", "first False", "second True"], events);
        first.AutoCheck = false;
        window.Input.Click(first);
        Assert.False(first.Checked);
        Assert.True(second.Checked);
    }
}
