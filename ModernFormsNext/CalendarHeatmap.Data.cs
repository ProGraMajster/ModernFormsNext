using SkiaSharp;

namespace ModernFormsNext;

/// <summary>One application-aggregated Gregorian day and its recorded quantity.</summary>
/// <param name="Date">Business date after any application time-zone conversion.</param>
/// <param name="Value">Finite nonnegative quantity, validated when submitted.</param>
public readonly record struct CalendarHeatmapDay(DateOnly Date, double Value);

public sealed partial class CalendarHeatmap
{
    private Dictionary<DateOnly, double> values = [];
    private SortedSet<(double Value, DateOnly Date)> ordered = [];
    private double[]? thresholds;
    internal SKColor[]? Palette { get; private set; }
    private double Maximum => ordered.Max.Value;

    /// <summary>Replaces all observations atomically on the UI thread without changing selection.</summary>
    /// <param name="days">Unique dates including explicit zeroes. Missing dates have no data.</param>
    /// <exception cref="ArgumentNullException">The sequence is null.</exception>
    /// <exception cref="ArgumentException">A date occurs twice or a value is negative or nonfinite.</exception>
    /// <remarks>The control copies entries. Weekends, future dates and dates outside the view
    /// are ordinary observations. No conversion, querying or summation takes place.</remarks>
    public void SetDays(IEnumerable<CalendarHeatmapDay> days)
    {
        ArgumentNullException.ThrowIfNull(days);
        Dictionary<DateOnly, double> next = [];
        SortedSet<(double, DateOnly)> sorted = [];
        foreach (var day in days)
        {
            ValidateValue(day.Value);
            next.Add(day.Date, day.Value);
            sorted.Add((day.Value, day.Date));
        }
        values = next;
        ordered = sorted;
        RefreshData();
    }

    /// <summary>Updates a single observation in logarithmic time on the UI thread.</summary>
    /// <param name="date">Exact business date.</param>
    /// <param name="value">Quantity, or null to remove the observation.</param>
    /// <exception cref="ArgumentOutOfRangeException">The quantity is negative or nonfinite.</exception>
    public void SetValue(DateOnly date, double? value)
    {
        if (value is double number) ValidateValue(number);
        if (GetValue(date) == value) return;
        double previous = Maximum;
        if (values.Remove(date, out var old)) ordered.Remove((old, date));
        if (value is double current)
        {
            values.Add(date, current);
            ordered.Add((current, date));
        }
        if (thresholds is null && Maximum != previous) RefreshData();
        else
        {
            if (hovered == date) RefreshTip();
            InvalidateDay(date);
            NotifyAccessibilityClients(Accessibility.AccessibleEvents.ValueChange);
        }
    }

    private static void ValidateValue(double value)
    {
        if (!double.IsFinite(value) || value < 0) throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Reads one observation, including those outside the viewport.</summary>
    /// <param name="date">Exact business date.</param>
    /// <returns>The recorded quantity, or null for missing data.</returns>
    public double? GetValue(DateOnly date) => values.TryGetValue(date, out var value) ? value : null;

    /// <summary>Sets four positive intensity levels, copying both optional arrays before repainting.</summary>
    /// <param name="upperBounds">Three strictly increasing positive finite inclusive cutoffs or null
    /// for equal quarters of the maximum across all observations.</param>
    /// <param name="colors">Four distinct opaque colors from low to high, or null for theme colors.</param>
    /// <exception cref="ArgumentException">A supplied array violates the constraints above.</exception>
    public void SetScale(double[]? upperBounds = null, SKColor[]? colors = null)
    {
        if (upperBounds is not null && !(upperBounds.Length == 3 && 0 < upperBounds[0]
            && upperBounds[0] < upperBounds[1] && upperBounds[1] < upperBounds[2] && double.IsFinite(upperBounds[2])))
            throw new ArgumentException("Expected three increasing positive finite bounds.", nameof(upperBounds));
        if (colors is not null && (colors.Length != 4 || colors.Any(c => c.Alpha != 255) || colors.Distinct().Count() != 4))
            throw new ArgumentException("Expected four distinct opaque colors.", nameof(colors));
        thresholds = upperBounds?.ToArray();
        Palette = colors?.ToArray();
        Invalidate();
    }

    /// <summary>Resolves the same inclusive intervals as the legend.</summary>
    /// <param name="date">Business date.</param>
    /// <returns>Null for missing, zero for recorded zero, otherwise 1 through 4.</returns>
    public int? GetLevel(DateOnly date)
    {
        if (!values.TryGetValue(date, out double value)) return null;
        if (value == 0) return 0;
        for (int i = 0; i < 3; ++i)
            if (thresholds is null ? value / Maximum <= (i + 1) * .25 : value <= thresholds[i]) return i + 1;
        return 4;
    }

    private void RefreshData()
    {
        RefreshTip();
        Invalidate();
        NotifyAccessibilityClients(Accessibility.AccessibleEvents.ValueChange);
    }
}
