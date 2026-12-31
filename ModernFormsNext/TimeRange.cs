namespace ModernFormsNext;

/// <summary>A pair of local clock readings with no date, time zone or daylight-saving conversion.</summary>
/// <param name="Start">Inclusive starting reading, or null for no start.</param>
/// <param name="End">Ending reading, or null for no end.</param>
/// <remarks>Both null means cleared. Equality compares every tick, including hidden fractions.</remarks>
public readonly record struct TimeRange(TimeOnly? Start, TimeOnly? End);

/// <summary>Defines the meaning of matching non-null readings.</summary>
public enum EqualTimeMeaning
{
    /// <summary>The range lasts zero ticks.</summary>
    Zero,
    /// <summary>The range ends at the same reading the next day.</summary>
    FullDay,
    /// <summary>Matching readings are invalid.</summary>
    Reject
}

/// <summary>Determines what a failed interactive confirmation does.</summary>
public enum InvalidTimeRangePolicy
{
    /// <summary>Leave the draft visible for correction.</summary>
    KeepEditing,
    /// <summary>Restore the committed pair and dismiss any popup.</summary>
    Revert
}

/// <summary>Immutable validation options for local clock ranges, with inclusive tick-precise bounds.</summary>
/// <remarks>Assign the complete policy to <see cref="TimeRangePicker.Rules"/> on the UI thread.
/// Clearing is always allowed. Length limits apply only when both readings are present.</remarks>
public sealed record TimeRangeRules
{
    /// <summary>Allows one missing endpoint by default.</summary>
    public bool AllowOpenEnds { get; init; } = true;
    /// <summary>Allows next-day endings by default, including explicit full days.</summary>
    public bool AllowOvernight { get; init; } = true;
    /// <summary>Gets the equal-reading rule. Defaults to zero length.</summary>
    public EqualTimeMeaning EqualTimes { get; init; }
    /// <summary>Gets the shortest allowed length. Defaults to zero.</summary>
    public TimeSpan MinimumLength { get; init; }
    /// <summary>Gets the longest allowed length. Defaults to one day.</summary>
    public TimeSpan MaximumLength { get; init; } = TimeSpan.FromDays(1);

    internal void Check()
    {
        if (!Enum.IsDefined(EqualTimes) || MinimumLength < TimeSpan.Zero ||
            MinimumLength > MaximumLength || MaximumLength.Ticks > TimeSpan.TicksPerDay)
            throw new ArgumentException("Use a defined equality rule and ordered limits from zero through one day.");
    }

    internal string? Evaluate(TimeRange pair, out bool nextDay)
    {
        nextDay = false;
        if (pair.Start is not { } start || pair.End is not { } end)
            return pair == default || AllowOpenEnds ? null : "Both times required";
        long ticks = end.Ticks - start.Ticks;
        if (ticks == 0 && EqualTimes == EqualTimeMeaning.Reject) return "Times must differ";
        nextDay = ticks < 0 || (ticks == 0 && EqualTimes == EqualTimeMeaning.FullDay);
        if (nextDay && !AllowOvernight) return "Overnight disabled";
        if (nextDay) ticks += TimeSpan.TicksPerDay;
        if (ticks < MinimumLength.Ticks) return "Range too short";
        return ticks > MaximumLength.Ticks ? "Range too long" : null;
    }
}
