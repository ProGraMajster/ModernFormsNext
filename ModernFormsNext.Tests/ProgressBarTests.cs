using ModernFormsNext.Accessibility;
using Xunit;

namespace ModernFormsNext.Tests;

[Collection(AccessibilitySemanticCollection.Name)]
public sealed class ProgressBarTests
{
    [Fact]
    public void IncrementClampsBeforeNarrowingAndNotifiesOnce()
    {
        using var bar = new ProgressBar { Maximum = int.MaxValue, Value = int.MaxValue - 1 };
        bar.CreateControl();
        var changes = new List<(string Event, int Value)>();
        bar.Invalidated += (_, _) => changes.Add((nameof(bar.Invalidated), bar.Value));
        bar.AccessibilityObject.ClientNotification += (_, e) => changes.Add((e.EventId.ToString(), bar.Value));

        bar.Increment(10);

        Assert.Equal(int.MaxValue, bar.Value);
        Assert.Equal([("Invalidated", int.MaxValue), ("ValueChange", int.MaxValue)], changes);
        changes.Clear();

        bar.Increment(int.MaxValue);
        Assert.Equal(int.MaxValue, bar.Value);
        Assert.Empty(changes);
    }

    [Theory]
    [InlineData(12, 10, 20)]
    [InlineData(12, int.MaxValue, 20)]
    [InlineData(12, int.MinValue, 5)]
    [InlineData(12, -3, 9)]
    [InlineData(5, -1, 5)]
    [InlineData(20, 1, 20)]
    [InlineData(12, 0, 12)]
    public void IncrementRespectsConfiguredBounds(int initial, int delta, int expected)
    {
        using var bar = new ProgressBar { Minimum = 5, Maximum = 20, Value = initial };
        var events = new List<AccessibleEvents>();
        bar.AccessibilityObject.ClientNotification += (_, e) => events.Add(e.EventId);

        bar.Increment(delta);

        Assert.Equal(expected, bar.Value);
        if (initial == expected)
            Assert.Empty(events);
        else
            Assert.Equal(AccessibleEvents.ValueChange, Assert.Single(events));
    }

    [Fact]
    public void IncrementUsesStepForOmittedOrNullDelta()
    {
        using var bar = new ProgressBar { Maximum = int.MaxValue };
        bar.Increment();
        Assert.Equal(10, bar.Value);

        bar.Value = int.MaxValue - 1;
        bar.Increment();
        Assert.Equal(int.MaxValue, bar.Value);

        bar.Step = -7;
        bar.Increment(null);
        Assert.Equal(int.MaxValue - 7, bar.Value);
        bar.Increment();
        Assert.Equal(int.MaxValue - 14, bar.Value);
    }

    [Fact]
    public void InvalidAssignmentsPreserveRangeAndValueWithoutNotification()
    {
        using var bar = new ProgressBar { Minimum = 5, Maximum = 20, Value = 12 };
        var events = new List<AccessibleEvents>();
        bar.AccessibilityObject.ClientNotification += (_, e) => events.Add(e.EventId);

        Assert.Throws<ArgumentOutOfRangeException>("Value", () => bar.Value = 4);
        Assert.Throws<ArgumentOutOfRangeException>("Value", () => bar.Value = 21);
        Assert.Throws<ArgumentOutOfRangeException>("Minimum", () => bar.Minimum = -1);
        Assert.Throws<ArgumentOutOfRangeException>("Maximum", () => bar.Maximum = -1);

        Assert.Equal((5, 20, 12), (bar.Minimum, bar.Maximum, bar.Value));
        Assert.Empty(events);
    }
}
