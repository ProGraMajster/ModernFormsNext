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
    private long sourceVersion;
    internal SKColor[]? Palette { get; private set; }
    // Resolve once per source mutation, never once per painted day.
    private double Maximum { get; set; }

    /// <summary>Replaces all observations atomically on the UI thread without changing selection.</summary>
    /// <param name="days">Unique dates including explicit zeroes. Missing dates have no data.</param>
    /// <exception cref="ArgumentNullException">The sequence is null.</exception>
    /// <exception cref="ArgumentException">A date occurs twice or a value is negative or nonfinite.</exception>
    /// <exception cref="InvalidOperationException">Enumeration reentered a source change, detached
    /// the control or disposed it. The newer state wins and the pending replacement is discarded.</exception>
    /// <remarks>The control copies entries. Weekends, future dates and dates outside the view
    /// are ordinary observations. No conversion, querying or summation takes place.</remarks>
    public void SetDays(IEnumerable<CalendarHeatmapDay> days)
    {
        ArgumentNullException.ThrowIfNull(days);
        long version = sourceVersion;
        var lifetime = new Accessibility.AccessibilityControlLifetime(this);
        Dictionary<DateOnly, double> next = [];
        SortedSet<(double, DateOnly)> sorted = [];
        foreach (var day in days)
        {
            ValidateValue(day.Value);
            next.Add(day.Date, day.Value);
            sorted.Add((day.Value, day.Date));
        }
        // GetEnumerator, MoveNext, Current and Dispose may all call application code.
        if (version != sourceVersion || !lifetime.IsCurrent)
            throw new InvalidOperationException("Source or ownership changed while enumerating heatmap days.");
        ++sourceVersion;
        values = next;
        ordered = sorted;
        Maximum = ordered.Max.Value;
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
        ++sourceVersion;
        double previous = Maximum;
        if (values.Remove(date, out var old)) ordered.Remove((old, date));
        if (value is double current)
        {
            values.Add(date, current);
            ordered.Add((current, date));
        }
        Maximum = ordered.Max.Value;
        RefreshData(thresholds is null && Maximum != previous ? null : date);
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
        RefreshData();
    }

    /// <summary>Resolves the same inclusive intervals as the legend.</summary>
    /// <param name="date">Business date.</param>
    /// <returns>Null for missing, zero for recorded zero, otherwise 1 through 4.</returns>
    public int? GetLevel(DateOnly date)
    {
        if (!values.TryGetValue(date, out double value)) return null;
        if (value == 0) return 0;
        if (thresholds is not null)
            return value <= thresholds[0] ? 1 : value <= thresholds[1] ? 2 : value <= thresholds[2] ? 3 : 4;

        // Normalize before quartering to keep subnormal and near-MaxValue boundaries.
        // Fused subtraction compares against the exact third quarter without rounding it first.
        double maximum = Maximum;
        int exponent = -Math.ILogB(maximum);
        double quarter = Math.ScaleB(maximum, exponent - 2);
        double scaled = Math.ScaleB(value, exponent);
        return scaled <= quarter ? 1 : scaled <= 2 * quarter ? 2
            : Math.FusedMultiplyAdd(3, quarter, -scaled) >= 0 ? 3 : 4;
    }

    /// <summary>Gets the localized absence, zero and positive intervals exposed to assistive technology.</summary>
    /// <value>Automatic mode gives fractions of the current maximum. With no positive observations
    /// it reports missing or zero only. Custom bounds use round-trip precision.</value>
    [System.ComponentModel.Browsable(false)]
    public string LegendText => missing + "   0" + (IntervalText is { Length: > 0 } scale ? "   " + scale : "");

    internal string IntervalText
    {
        get
        {
            string Number(double value) => value.ToString("R", culture);
            if (thresholds is { } bounds)
            {
                string a = Number(bounds[0]), b = Number(bounds[1]), c = Number(bounds[2]);
                return $"(0; {a}]  ({a}; {b}]  ({b}; {c}]  > {c}";
            }
            return Maximum == 0 ? "" : $"(0; ¼]  (¼; ½]  (½; ¾]  (¾; 1]  × {Number(Maximum)}";
        }
    }

    private void RefreshData(DateOnly? changed = null)
    {
        var update = BeginUpdateGuard();
        if (!changed.HasValue || changed == hovered) RefreshTip();
        if (!update.Current) return;
        if (changed is { } date) InvalidateDay(date);
        else Invalidate();
        if (update.Current) NotifyAccessibilityClients(Accessibility.AccessibleEvents.ValueChange);
    }
}
