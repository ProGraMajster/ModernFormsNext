using System.ComponentModel;
using ModernFormsNext.Accessibility;
using System.Globalization;
using SkiaSharp;

namespace ModernFormsNext;

public partial class CalendarView
{
    private CultureInfo culture = CultureInfo.ReadOnly((CultureInfo)CultureInfo.CurrentCulture.Clone());
    private Calendar SystemCalendar => culture.DateTimeFormat.Calendar;
    private DateTime Lower => minDate > SystemCalendar.MinSupportedDateTime.Date ? minDate : SystemCalendar.MinSupportedDateTime.Date;
    private DateTime Upper => maxDate < SystemCalendar.MaxSupportedDateTime.Date ? maxDate : SystemCalendar.MaxSupportedDateTime.Date;
    private CalendarSelectionMode mode = CalendarSelectionMode.Single;
    private CalendarUnit unit;
    private DayOfWeek? firstDay;
    private bool showAdjacent = true, allowAdjacent = true, showLabels = true;
    private DateOnly[] excluded = [];
    private readonly Dictionary<DateOnly, SKColor> markers = [];
    private bool notifying;

    /// <summary>Gets or sets a snapshot of the formatting culture and its active date-time calendar.</summary>
    /// <remarks>Defaults to the current culture at construction. Changing it clears selection and clamps focus.
    /// Set DateTimeFormat.Calendar on a writable culture before assigning it.</remarks>
    /// <exception cref="ArgumentNullException">The culture is null.</exception>
    /// <exception cref="ArgumentException">The supported dates do not intersect the configured bounds.</exception>
    [Browsable(false)]
    public CultureInfo Culture
    {
        get => culture;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            EnsureMutable();
            var snapshot = CultureInfo.ReadOnly((CultureInfo)value.Clone());
            var calendar = snapshot.DateTimeFormat.Calendar;
            if (calendar.MinSupportedDateTime.Date > maxDate || calendar.MaxSupportedDateTime.Date < minDate)
                throw new ArgumentException("Calendar does not intersect the configured dates.", nameof(value));
            culture = snapshot;
            RefreshPolicy([]);
        }
    }

    /// <summary>Gets or sets the focused civil date, clamped to the effective bounds. Defaults to today.</summary>
    /// <remarks>Ignores time. Returns to the selection unit's page without selecting.</remarks>
    [Browsable(false)]
    public DateTime DisplayDate
    {
        get => focusedDate;
        set { EnsureMutable(); ShowPage(value, unit); }
    }

    /// <summary>Gets or sets the inclusive lower date, initially DateTime.MinValue. Time is ignored.</summary>
    /// <exception cref="ArgumentOutOfRangeException">No supported dates would remain.</exception>
    [Browsable(false)]
    public DateTime MinDate
    {
        get => minDate;
        set
        {
            EnsureMutable();
            if (value.Date > Upper) throw new ArgumentOutOfRangeException(nameof(value));
            minDate = value.Date;
            RefreshPolicy(SelectedPeriods.Where(Allowed));
        }
    }

    /// <summary>Gets or sets the inclusive upper date, initially DateTime.MaxValue.Date. Time is ignored.</summary>
    /// <exception cref="ArgumentOutOfRangeException">No supported dates would remain.</exception>
    [Browsable(false)]
    public DateTime MaxDate
    {
        get => maxDate;
        set
        {
            EnsureMutable();
            if (value.Date < Lower) throw new ArgumentOutOfRangeException(nameof(value));
            maxDate = value.Date;
            RefreshPolicy(SelectedPeriods.Where(Allowed));
        }
    }

    /// <summary>Gets or sets the selection mode. Single keeps the earliest item and None clears all items.</summary>
    [DefaultValue(CalendarSelectionMode.Single)]
    public CalendarSelectionMode SelectionMode
    {
        get => mode;
        set
        {
            EnsureMutable();
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            if (mode == value) return;
            mode = value;
            RefreshPolicy(SelectedPeriods.Take(value == CalendarSelectionMode.None ? 0 : value == CalendarSelectionMode.Single ? 1 : int.MaxValue));
        }
    }

    /// <summary>Gets or sets the commit unit. Changing it clears the selection and opens that page.</summary>
    [DefaultValue(CalendarUnit.Day)]
    public CalendarUnit SelectionUnit
    {
        get => unit;
        set
        {
            EnsureMutable();
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            if (unit == value) return;
            unit = value;
            RefreshPolicy([]);
        }
    }

    /// <summary>Gets or sets the first column's day. Null follows the assigned culture.</summary>
    [Browsable(false)]
    public DayOfWeek? FirstDayOfWeek
    {
        get => firstDay;
        set
        {
            EnsureMutable();
            if (value.HasValue && !Enum.IsDefined(value.Value)) throw new ArgumentOutOfRangeException(nameof(value));
            firstDay = value;
            PublishCalendarView();
        }
    }

    /// <summary>Gets or sets whether adjacent months appear in the six-week grid.</summary>
    [DefaultValue(true)]
    public bool ShowAdjacentDays
    {
        get => showAdjacent;
        set { EnsureMutable(); showAdjacent = value; PublishCalendarView(); }
    }

    /// <summary>Gets or sets whether visible adjacent days accept selection.</summary>
    [DefaultValue(true)]
    public bool AllowAdjacentDays
    {
        get => allowAdjacent;
        set { EnsureMutable(); allowAdjacent = value; PublishCalendarView(); }
    }

    /// <summary>Gets or sets whether weekday group labels are painted. Semantic headers remain available.</summary>
    [DefaultValue(true)]
    public bool ShowGroupLabels
    {
        get => showLabels;
        set { showLabels = value; Invalidate(); }
    }

    /// <summary>Gets a read-only, chronological snapshot. Initially empty.</summary>
    [Browsable(false)]
    public IReadOnlyList<CalendarPeriod> SelectedPeriods { get; private set; } = Array.Empty<CalendarPeriod>();

    /// <summary>Occurs once after a changed batch, including policy removals. Reentrant selection or policy changes throw.</summary>
    /// <remarks>The selection and focus are committed before invalidation, accessibility reorder and
    /// selection notifications, then this event. Each subscriber is attempted. A single observer
    /// error is rethrown after delivery, multiple errors produce an <see cref="AggregateException"/>.
    /// Observer failures do not roll back the batch.</remarks>
    public event EventHandler<CalendarSelectionChangedEventArgs>? SelectionChanged;

    /// <summary>Replaces all blackout dates and removes any intersecting selections in one update.</summary>
    /// <param name="dates">Civil dates, retained even outside the current bounds. Pass an empty sequence to clear.</param>
    /// <exception cref="ArgumentNullException">The sequence is null.</exception>
    /// <exception cref="InvalidOperationException">The calendar changed during enumeration or is notifying observers.</exception>
    /// <exception cref="ObjectDisposedException">The view was disposed before commit.</exception>
    /// <remarks>Enumeration finishes before this write. If it throws, disposes the control or
    /// publishes a new page or selection, the outer write is abandoned and nested changes persist.</remarks>
    public void SetBlackoutDates(IEnumerable<DateOnly> dates)
    {
        excluded = Snapshot(dates).Distinct().Order().ToArray();
        RefreshPolicy(SelectedPeriods.Where(Allowed));
    }

    /// <summary>Sets or removes a small decoration without changing availability.</summary>
    /// <param name="date">Civil day to decorate.</param>
    /// <param name="color">Marker color, or null to remove it.</param>
    public void SetDayMarker(DateOnly date, SKColor? color)
    {
        if (color.HasValue) markers[date] = color.Value;
        else markers.Remove(date);
        Invalidate();
    }

    internal SKColor? Marker(DateOnly date) => markers.TryGetValue(date, out var color) ? color : null;

    /// <summary>Atomically presets periods containing the supplied dates and displays the first. An empty preset resets selection.</summary>
    /// <param name="dates">Civil date anchors. Duplicate periods collapse.</param>
    /// <exception cref="ArgumentException">An unavailable period or too many selections for the mode.</exception>
    /// <exception cref="ArgumentNullException">The sequence is null.</exception>
    /// <exception cref="InvalidOperationException">The calendar changed during enumeration or is notifying observers.</exception>
    /// <exception cref="ObjectDisposedException">The view was disposed before commit.</exception>
    /// <remarks>Enumeration finishes before this write. If it throws, disposes the control or
    /// publishes a new page or selection, the outer write is abandoned and nested changes persist.</remarks>
    public void SetSelection(IEnumerable<DateOnly> dates)
    {
        var anchors = Snapshot(dates);
        var items = anchors.Select(date => Period(date, unit)).Distinct().OrderBy(p => p.Start).ToArray();
        if (items.Any(p => !Allowed(p)) || items.Length > (mode == CalendarSelectionMode.None ? 0 : mode == CalendarSelectionMode.Single ? 1 : int.MaxValue))
            throw new ArgumentException("Selection is unavailable in this mode or date range.", nameof(dates));
        if (anchors.Length > 0) focusedDate = anchors[0].ToDateTime(TimeOnly.MinValue);
        RefreshPolicy(items);
    }

    /// <summary>Formats the unit in the current culture, including the era for multi-era calendars.</summary>
    /// <param name="period">A result from this calendar.</param>
    /// <returns>A localized date, year-month or year label.</returns>
    public string FormatPeriod(CalendarPeriod period)
    {
        var date = period.Start.ToDateTime(TimeOnly.MinValue);
        string format = period.Unit switch { CalendarUnit.Day => "D", CalendarUnit.Month => "Y", _ => "yyyy" };
        if (!Supported(date)) return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string text = date.ToString(format, culture);
        return SystemCalendar.Eras.Length > 1 ? date.ToString("gg", culture) + " " + text : text;
    }

    // Enumeration (including Dispose and ICollection.CopyTo) can run arbitrary user
    // code. A nested edit owns its newer projection even if it restored equal values.
    private DateOnly[] Snapshot(IEnumerable<DateOnly> dates)
    {
        ArgumentNullException.ThrowIfNull(dates);
        EnsureMutable();
        long version = calendarViewVersion;
        var lifetime = new AccessibilityControlLifetime(this);
        var anchors = dates.ToArray();
        EnsureMutable();
        if (version != calendarViewVersion || !lifetime.IsCurrent)
            throw new InvalidOperationException("Calendar changed while reading dates.");
        return anchors;
    }

    private void EnsureMutable()
    {
        ObjectDisposedException.ThrowIf(IsDisposed || Disposing, this);
        if (notifying) throw new InvalidOperationException("Cannot change calendar selection during notification.");
    }

    private void RefreshPolicy(IEnumerable<CalendarPeriod> proposed)
    {
        var next = proposed.OrderBy(p => p.Start).ToArray();
        var previous = SelectedPeriods;
        bool changed = !previous.SequenceEqual(next);
        if (changed) SelectedPeriods = Array.AsReadOnly(next);
        focusedDate = ClampDate(focusedDate);
        viewMode = unit;
        PublishCalendarView(changed ? new(next.Except(previous).ToArray(), previous.Except(next).ToArray()) : null);
    }

    private void NotifyProjection(CalendarSelectionChangedEventArgs? delta)
    {
        // The snapshot, geometry, focus and peer generation are committed first.
        // A failing paint or accessibility observer must not swallow a selection delta.
        List<Exception>? failures = null;
        void Attempt(Action action)
        {
            try { action(); }
            catch (Exception error) { (failures ??= []).Add(error); }
        }
        notifying = true;
        try
        {
            Attempt(Invalidate);
            if (!IsDisposed && !Disposing) Attempt(() => NotifyAccessibilityClients(AccessibleEvents.Reorder));
            if (delta != null)
            {
                if (!IsDisposed && !Disposing)
                    Attempt(() => NotifyAccessibilityClients(mode == CalendarSelectionMode.Multiple
                        ? AccessibleEvents.SelectionWithin : AccessibleEvents.Selection));
                if (SelectionChanged is { } handlers)
                    foreach (EventHandler<CalendarSelectionChangedEventArgs> handler in handlers.GetInvocationList())
                        Attempt(() => handler(this, delta));
            }
        }
        finally { notifying = false; }
        if (failures is { Count: 1 }) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failures[0]).Throw();
        if (failures != null) throw new AggregateException("Calendar notification failed.", failures);
    }

    private bool Allowed(CalendarPeriod item)
    {
        if (item.Start < DateOnly.FromDateTime(Lower) || item.End > DateOnly.FromDateTime(Upper)) return false;
        int index = Array.BinarySearch(excluded, item.Start);
        return index < 0 && (~index == excluded.Length || excluded[~index] > item.End);
    }

    private bool Supported(DateTime date) => date >= SystemCalendar.MinSupportedDateTime.Date && date <= SystemCalendar.MaxSupportedDateTime.Date;

    // Date constructors and AddYears cannot represent every partial era or leap month.
    // Find the contiguous run with the same calendar identity in absolute day space.
    private CalendarPeriod Period(DateOnly anchor, CalendarUnit kind)
    {
        var date = anchor.ToDateTime(TimeOnly.MinValue);
        if (!Supported(date)) throw new ArgumentOutOfRangeException(nameof(anchor));
        if (kind == CalendarUnit.Day) return new(kind, anchor, anchor);
        var calendar = SystemCalendar;
        int era = calendar.GetEra(date), year = calendar.GetYear(date), month = calendar.GetMonth(date);
        DateOnly Edge(int direction)
        {
            int inside = anchor.DayNumber;
            int outside = direction < 0 ? DateOnly.FromDateTime(calendar.MinSupportedDateTime).DayNumber - 1
                : DateOnly.FromDateTime(calendar.MaxSupportedDateTime).DayNumber + 1;
            while (Math.Abs(outside - inside) > 1)
            {
                int mid = (inside + outside) / 2;
                var candidate = DateOnly.FromDayNumber(mid).ToDateTime(TimeOnly.MinValue);
                if (calendar.GetEra(candidate) == era && calendar.GetYear(candidate) == year
                    && (kind == CalendarUnit.Year || calendar.GetMonth(candidate) == month)) inside = mid;
                else outside = mid;
            }
            return DateOnly.FromDayNumber(inside);
        }
        return new(kind, Edge(-1), Edge(1));
    }
}
