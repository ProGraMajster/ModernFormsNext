using System.ComponentModel;
using System.Globalization;

namespace ModernFormsNext;

/// <summary>Displays the current wall time in a selected time zone without editing it.</summary>
/// <remarks>Use on the UI thread. The clock samples UTC again at each local display boundary,
/// on attachment and on application resume. Detached and Designer instances initially show noon.</remarks>
/// <example><code>var clock = new ClockView { TimeZone = TimeZoneInfo.Utc, ShowSeconds = true };</code></example>
public sealed class ClockView : TimeDisplayView
{
    private TimeZoneInfo? zone;
    private bool use24Hour = true;
    private TimeSpan local = TimeSpan.FromHours(12);

    /// <summary>Creates a clock using the system time provider.</summary>
    public ClockView() : this(TimeProvider.System) { }

    /// <summary>Creates a clock with a borrowed time source.</summary>
    /// <param name="source">Supplies UTC and the default local zone.</param>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    public ClockView(TimeProvider source) : base(source) => UpdateDisplay();

    /// <summary>Gets or sets the zone. Null uses the provider's local zone.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public TimeZoneInfo? TimeZone
    {
        get => zone;
        set { if (!ReferenceEquals(zone, value)) { zone = value; UpdateDisplay(); } }
    }

    /// <summary>Gets or sets whether hours run from 00 through 23 (default) or 01 through 12 with a culture-specific designator.</summary>
    [DefaultValue(true)]
    public bool Use24Hour
    {
        get => use24Hour;
        set { if (use24Hour != value) { use24Hour = value; UpdateDisplay(); } }
    }

    internal override bool NeedsTime => true;

    internal override long Sample(long operation)
    {
        var utc = Source.GetUtcNow();
        if (!IsCurrent(operation)) return 0;
        var selected = zone ?? Source.LocalTimeZone;
        if (!IsCurrent(operation)) return 0;
        local = TimeZoneInfo.ConvertTime(utc, selected).TimeOfDay;
        return Precision - local.Ticks % Precision;
    }

    internal override string[] Format(CultureInfo culture)
    {
        int hours = use24Hour ? local.Hours : (local.Hours + 11) % 12 + 1;
        var text = FormatParts(culture, hours, local.Minutes, local.Seconds);
        if (use24Hour) return text;
        var format = culture.DateTimeFormat;
        string period = local.Hours < 12 ? format.AMDesignator : format.PMDesignator;
        if (period.Length == 0) return text;
        if (format.ShortTimePattern.StartsWith('t')) text[0] = period + " ";
        else text[^1] += " " + period;
        return text;
    }
}
