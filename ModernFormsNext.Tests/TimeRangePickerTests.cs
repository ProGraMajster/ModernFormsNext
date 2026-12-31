using ModernFormsNext.DataBinding;
using Xunit;

namespace ModernFormsNext.Tests;

public sealed class TimeRangePickerTests
{
    private static readonly TimeRange Night = new(new(22, 0), new(6, 0));

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(0, 1, 1)]
    [InlineData(863999999999, 0, 1)]
    [InlineData(792000000000, 216000000000, 288000000000)]
    [InlineData(1, 0, 863999999999)]
    [InlineData(432000000000, 0, 432000000000)]
    public void ExactInclusiveLengthsAndAdjacentTicks(long start, long end, long expected)
    {
        using var picker = new TimeRangePicker();
        var range = new TimeRange(new(start), new(end));
        var length = TimeSpan.FromTicks(expected);
        picker.Rules = new() { MinimumLength = length, MaximumLength = length };
        picker.ApplyPreset(range);
        Assert.True(picker.Confirm());
        Assert.Equal(range, picker.Value);
        picker.Value = default;
        picker.Rules = new() { MinimumLength = length + TimeSpan.FromTicks(1) };
        Assert.Throws<ArgumentException>(() => picker.Value = range);
        if (expected == 0) return;
        picker.Rules = new() { MaximumLength = length - TimeSpan.FromTicks(1) };
        Assert.Throws<ArgumentException>(() => picker.Value = range);
        Assert.Equal(default, picker.Value);
    }

    [Fact]
    public void EqualOpenAndOvernightPoliciesAreIndependentAndAtomic()
    {
        using var picker = new TimeRangePicker();
        var equal = new TimeRange(TimeOnly.MinValue, TimeOnly.MinValue);
        picker.Rules = new() { EqualTimes = EqualTimeMeaning.FullDay, MinimumLength = TimeSpan.FromDays(1) };
        picker.Value = equal;
        Assert.Throws<ArgumentException>(() => picker.Rules = picker.Rules with { AllowOvernight = false });
        Assert.Equal(equal, picker.Value);
        picker.Value = default;
        picker.Rules = new() { AllowOpenEnds = false, AllowOvernight = false, EqualTimes = EqualTimeMeaning.Reject };
        foreach (var invalid in new[] { equal, Night, new(null, new(1, 0)), new(new(2, 0), null) })
        {
            picker.ApplyPreset(invalid);
            Assert.False(picker.Confirm());
            Assert.NotNull(picker.ValidationError);
            Assert.Equal(invalid, picker.PendingValue);
            picker.Cancel();
            Assert.Null(picker.ValidationError);
            Assert.Equal(default, picker.PendingValue);
        }
        picker.InvalidPolicy = InvalidTimeRangePolicy.Revert;
        picker.ApplyPreset(Night);
        Assert.False(picker.Confirm());
        Assert.Equal(default, picker.PendingValue);
        Assert.Equal("Overnight disabled", picker.ValidationError);
        picker.Rules = new();
        picker.Start = TimeOnly.MinValue;
        picker.Swap();
        Assert.True(picker.Confirm());
        Assert.Null(picker.Start);
        Assert.Equal(TimeOnly.MinValue, picker.End);
        picker.Clear();
        Assert.True(picker.Confirm());
        Assert.Equal(default, picker.Value);
    }

    [Fact]
    public void InvalidSettingsLeavePriorConfigurationIntact()
    {
        using var picker = new TimeRangePicker();
        foreach (int step in new[] { 1, 30, 60, 86400 })
        {
            picker.StepSeconds = step;
            foreach (int bad in new[] { -1, 0, 86401 })
                Assert.Throws<ArgumentOutOfRangeException>(() => picker.StepSeconds = bad);
            Assert.Equal(step, picker.StepSeconds);
        }
        Assert.Throws<ArgumentException>(() => picker.Rules = new() { MinimumLength = TimeSpan.FromTicks(-1) });
        Assert.Throws<ArgumentException>(() => picker.Rules = new() { MaximumLength = TimeSpan.FromDays(2) });
        Assert.Throws<ArgumentException>(() => picker.Rules = new() { MaximumLength = TimeSpan.Zero, MinimumLength = TimeSpan.FromTicks(1) });
        Assert.Throws<ArgumentException>(() => picker.Rules = new() { EqualTimes = (EqualTimeMeaning)42 });
        Assert.Throws<FormatException>(() => picker.Format = "yyyy-MM-dd");
        Assert.Null(picker.Format);
    }

    [Fact]
    public void ReentrantReplacementSupersedesOlderSubscribersAndDisposalStopsDelivery()
    {
        using var picker = new TimeRangePicker();
        List<TimeRange> observed = [];
        picker.ValueChanged += (_, _) => { if (picker.Value == Night) picker.Value = new(Night.End, Night.Start); };
        picker.ValueChanged += (_, _) => observed.Add(picker.Value);
        picker.Value = Night;
        Assert.Equal(new TimeRange(Night.End, Night.Start), Assert.Single(observed));
        picker.ValueChanged += (_, _) => picker.Dispose();
        picker.ValueChanged += (_, _) => Assert.Fail("Stale notification");
        picker.Value = default;
        Assert.True(picker.IsDisposed);
    }

    [Fact]
    public void TwoWayBindingReceivesOnlyTheFinalValidPair()
    {
        using var picker = new TimeRangePicker { Rules = new() { AllowOpenEnds = false } };
        var model = new Model();
        picker.BindingContext = new BindingContext();
        picker.CreateControl();
        var binding = picker.DataBindings.Add(nameof(picker.Value), model, nameof(model.Hours), true, DataSourceUpdateMode.OnPropertyChanged);
        Assert.True(binding.IsBinding);
        model.Writes.Clear();
        picker.ApplyPreset(new(Night.Start, null));
        Assert.False(picker.Confirm());
        picker.Cancel();
        picker.ApplyPreset(Night);
        Assert.Empty(model.Writes);
        Assert.True(picker.Confirm());
        Assert.True(picker.Confirm());
        Assert.Equal(Night, Assert.Single(model.Writes));
    }

    private sealed class Model
    {
        public List<TimeRange> Writes { get; } = [];
        public TimeRange Hours { get => Writes.LastOrDefault(); set => Writes.Add(value); }
    }
}
