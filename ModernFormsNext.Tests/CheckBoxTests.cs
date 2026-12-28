using System.Drawing;
using Xunit;

namespace ModernFormsNext.Tests;

public sealed class CheckBoxTests
{
    [Fact]
    public void AssignmentsNotifyOnlyChangedPropertiesInOrder()
    {
        using var box = new CheckBox { ThreeState = true, Checked = true };
        var events = Observe(box);

        box.CheckState = CheckState.Indeterminate;
        Assert.True(box.Checked);
        Assert.Equal(["State:Indeterminate"], events);

        events.Clear();
        box.CheckState = CheckState.Indeterminate;
        box.Checked = true;
        box.Checked = true;
        Assert.Equal(["State:Checked"], events);

        events.Clear();
        box.Checked = false;
        box.Checked = false;
        box.CheckState = CheckState.Indeterminate;
        Assert.Equal(["Checked:False", "State:Unchecked", "Checked:True", "State:Indeterminate"], events);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClickCycleReportsChangesBeforeClick(bool threeState)
    {
        using var box = new CheckBox { ThreeState = threeState };
        var events = Observe(box);
        void Click() => box.RaiseClick(new MouseEventArgs(MouseButtons.Left, 1, 5, 5, Point.Empty));

        Click();
        Assert.Equal(["Checked:True", "State:Checked", "Click:Checked"], events);
        if (threeState)
        {
            events.Clear();
            Click();
            Assert.True(box.Checked);
            Assert.Equal(["State:Indeterminate", "Click:Indeterminate"], events);
        }

        events.Clear();
        Click();
        Assert.Equal(["Checked:False", "State:Unchecked", "Click:Unchecked"], events);

        events.Clear();
        box.AutoCheck = false;
        Click();
        Assert.Equal(["Click:Unchecked"], events);
    }

    [Theory]
    [InlineData(Keys.Space)]
    [InlineData(Keys.Enter)]
    public void KeyboardActivationReportsMixedStateWithoutBooleanChange(Keys key)
    {
        using var box = new CheckBox { ThreeState = true, Checked = true };
        var events = Observe(box);
        var args = new KeyEventArgs(key);

        box.RaiseKeyUp(args);

        Assert.True(args.Handled);
        Assert.Equal(["State:Indeterminate", "Click:Indeterminate"], events);
    }

    private static List<string> Observe(CheckBox box)
    {
        var events = new List<string>();
        box.CheckedChanged += (_, _) => events.Add($"Checked:{box.Checked}");
        box.CheckStateChanged += (_, _) => events.Add($"State:{box.CheckState}");
        box.Click += (_, _) => events.Add($"Click:{box.CheckState}");
        return events;
    }
}
