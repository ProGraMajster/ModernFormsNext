using Xunit;

namespace ModernFormsNext.Tests;

public sealed class AttachedPropertyTests
{
    [Fact]
    public void KeysAndControlsHaveIndependentLocalValues()
    {
        using var first = new Control { Tag = "existing CLR metadata" };
        using var second = new Control();
        var row = new AttachedProperty<int>("Row", defaultValue: -1);
        var distinctRow = new AttachedProperty<int>("Row", defaultValue: 10);

        Assert.False(row.TryGetLocalValue(first, out _));
        row.SetValue(first, 3);

        Assert.True(row.TryGetLocalValue(first, out int local));
        Assert.Equal(3, local);
        Assert.Equal(-1, row.GetValue(second));
        Assert.Equal(10, distinctRow.GetValue(first));
        Assert.Equal("existing CLR metadata", first.Tag);
    }

    [Fact]
    public void NullAndDefaultCanBothBeExplicitLocalValues()
    {
        using var control = new Control();
        var property = new AttachedProperty<string?>("Caption", "Default");

        property.SetValue(control, null);
        Assert.True(property.TryGetLocalValue(control, out string? local));
        Assert.Null(local);
        Assert.Null(property.GetValue(control));

        property.SetValue(control, "Default");
        Assert.True(property.TryGetLocalValue(control, out local));
        Assert.Equal("Default", local);

        property.ClearValue(control);
        Assert.False(property.TryGetLocalValue(control, out _));
        Assert.Equal("Default", property.GetValue(control));
    }

    [Fact]
    public void ReadsAndCallbacksObserveCommittedChangesAndSuppressEqualValues()
    {
        using var control = new Control();
        var transitions = new List<(int Previous, int Current, int Observed)>();
        AttachedProperty<int>? property = null;
        property = new AttachedProperty<int>("Row", 0, (owner, previous, current) => {
            transitions.Add((previous, current, property!.GetValue(owner)));
            if (current == 1)
                property.SetValue(owner, 2);
        });

        property.SetValue(control, 0);
        property.SetValue(control, 1);
        property.SetValue(control, 2);
        property.ClearValue(control);
        property.ClearValue(control);

        Assert.Equal(new[] { (0, 1, 1), (1, 2, 2), (2, 0, 0) }, transitions);
    }

    [Fact]
    public void CallbackFailureLeavesAssignedAndClearedValuesCommitted()
    {
        using var control = new Control();
        var property = new AttachedProperty<int>("Row", 0, (_, _, _) => throw new InvalidOperationException("Notification failed."));

        Assert.Throws<InvalidOperationException>(() => property.SetValue(control, 2));
        Assert.Equal(2, property.GetValue(control));
        Assert.Throws<InvalidOperationException>(() => property.ClearValue(control));
        Assert.False(property.TryGetLocalValue(control, out _));
        Assert.Equal(0, property.GetValue(control));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReentrantEqualityDoesNotPublishAStaleValue(bool clear)
    {
        using var control = new Control();
        var fallback = new ReentrantValue();
        var first = new ReentrantValue();
        var replacement = new ReentrantValue();
        var observed = new List<ReentrantValue>();
        AttachedProperty<ReentrantValue>? property = null;
        property = new("Metadata", fallback, (owner, _, current) => {
            Assert.Same(current, property!.GetValue(owner));
            observed.Add(current);
        });
        property.SetValue(control, first);
        first.OnCompare = () => {
            first.OnCompare = null;
            property.SetValue(control, replacement);
        };

        Assert.Throws<InvalidOperationException>(() => {
            if (clear)
                property.ClearValue(control);
            else
                property.SetValue(control, new ReentrantValue());
        });

        Assert.Same(replacement, property.GetValue(control));
        Assert.Equal(new[] { first, replacement }, observed);
    }

    [Fact]
    public void ConcurrentRegistrationDoesNotAliasKeys()
    {
        using var control = new Control();
        var keys = new AttachedProperty<int>[128];
        Parallel.For(0, keys.Length, index => keys[index] = new AttachedProperty<int>("Marker", -1));

        for (int index = 0; index < keys.Length; index++)
            keys[index].SetValue(control, index);
        for (int index = 0; index < keys.Length; index++)
            Assert.Equal(index, keys[index].GetValue(control));
    }

    [Fact]
    public void SupportsWideEnumsAndDetachedChildValues()
    {
        using var parent = new Panel();
        using var child = new Control();
        parent.Controls.Add(child);
        var property = new AttachedProperty<Marker>("Marker", default);

        property.SetValue(parent, Marker.High);
        Assert.Equal(default, property.GetValue(child));
        property.SetValue(child, Marker.High);
        parent.Controls.Remove(child);

        Assert.Equal(Marker.High, property.GetValue(child));
    }

    private sealed class ReentrantValue : IEquatable<ReentrantValue>
    {
        public Action? OnCompare { get; set; }

        public bool Equals(ReentrantValue? other)
        {
            OnCompare?.Invoke();
            return ReferenceEquals(this, other);
        }
    }

    private enum Marker : ulong { High = 1UL << 63 }
}
