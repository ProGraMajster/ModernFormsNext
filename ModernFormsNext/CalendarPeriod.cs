namespace ModernFormsNext;

/// <summary>Determines how user actions change a calendar selection.</summary>
public enum CalendarSelectionMode
{
    /// <summary>Navigate without selecting.</summary>
    None,
    /// <summary>Replace the selection on each commit.</summary>
    Single,
    /// <summary>Toggle individual periods across pages.</summary>
    Multiple
}

/// <summary>A calendar result expressed as inclusive civil dates, without a time zone.</summary>
/// <param name="Unit">The committed unit.</param>
/// <param name="Start">First included date.</param>
/// <param name="End">Last included date, equal to Start for a day.</param>
public readonly record struct CalendarPeriod(CalendarUnit Unit, DateOnly Start, DateOnly End);

/// <summary>Immutable differences for one completed selection update.</summary>
public sealed class CalendarSelectionChangedEventArgs : EventArgs
{
    internal CalendarSelectionChangedEventArgs(CalendarPeriod[] added, CalendarPeriod[] removed)
    {
        Added = Array.AsReadOnly(added);
        Removed = Array.AsReadOnly(removed);
    }

    /// <summary>Gets the newly selected periods in chronological order.</summary>
    public IReadOnlyList<CalendarPeriod> Added { get; }

    /// <summary>Gets the periods no longer selected in chronological order.</summary>
    public IReadOnlyList<CalendarPeriod> Removed { get; }
}
