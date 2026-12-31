using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Renderers;

namespace ModernFormsNext;

/// <summary>Displays application-provided daily quantities in a week-aligned grid.</summary>
/// <remarks>Use on the UI thread. The viewport follows keyboard focus without allocating
/// controls for individual dates. Selection and observations are independent.</remarks>
/// <example><code>
/// var map = new CalendarHeatmap { Year = 2024 };
/// map.SetDays([new(new DateOnly(2024, 2, 29), 7)]);
/// form.Controls.Add(map);
/// </code></example>
[Category("Data"), DefaultEvent(nameof(DateActivated))]
public sealed partial class CalendarHeatmap : Control
{
    private DateOnly start, end, cursor;
    private DateOnly? selected, hovered;
    private int cellSize = 14, gap = 2;
    private Orientation orientation;
    private DayOfWeek? firstDay;
    private CultureInfo culture = CultureInfo.ReadOnly((CultureInfo)CultureInfo.CurrentCulture.Clone());
    private string missing = "No data";
    private bool months = true, weekdays = true, legend = true;
    private long revision, hoverRevision;
    private DateTimeFormatInfo? monthFormat;
    private ToolTip? tip;

    /// <summary>Creates an empty grid for the current local year, using the current culture.</summary>
    public CalendarHeatmap()
    {
        SetControlBehavior(ControlBehaviors.Selectable | ControlBehaviors.Hoverable, true);
        TabStop = true;
        Year = DateTime.Today.Year;
    }

    /// <inheritdoc/>
    protected override Size DefaultSize => new(920, 184);

    /// <summary>Gets the starting year or shows a complete Gregorian year.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Outside 1 through 9999.</exception>
    public int Year
    {
        get => start.Year;
        set => SetRange(new(value, 1, 1), new(value, 12, 31));
    }

    /// <summary>Gets the first included date.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public DateOnly StartDate => start;
    /// <summary>Gets the last included date.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public DateOnly EndDate => end;

    /// <summary>Replaces the inclusive range and moves focus to the selection or first day.
    /// A selection outside the new range is retained.</summary>
    /// <param name="first">First day.</param>
    /// <param name="last">Last day.</param>
    /// <exception cref="ArgumentException">The range is reversed.</exception>
    public void SetRange(DateOnly first, DateOnly last)
    {
        if (last < first) throw new ArgumentException("Range is reversed.", nameof(last));
        start = first;
        end = last;
        cursor = selected is { } date && ContainsDate(date) ? date : first;
        LayoutChanged();
    }

    /// <summary>Gets or sets a read-only snapshot used for dates, numbers and week starts.</summary>
    /// <remarks>Month captions use a Gregorian calendar in this culture, falling back to ISO year-month.
    /// Full day descriptions use the original calendar where its date range permits.</remarks>
    /// <exception cref="ArgumentNullException">The supplied culture is null.</exception>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public CultureInfo Culture
    {
        get => culture;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            culture = CultureInfo.ReadOnly((CultureInfo)value.Clone());
            monthFormat = null;
            LayoutChanged();
        }
    }

    /// <summary>Gets or sets the localized absence label. Defaults to “No data”.</summary>
    /// <exception cref="ArgumentException">The label is blank or longer than 64 characters.</exception>
    [DefaultValue("No data")]
    public string NoDataText
    {
        get => missing;
        set
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            if (value.Length > 64) throw new ArgumentException("Label exceeds 64 characters.", nameof(value));
            missing = value;
            RefreshData();
        }
    }

    /// <summary>Overrides the first weekday. Null uses the culture default.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The weekday is undefined.</exception>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DayOfWeek? FirstDayOfWeek
    {
        get => firstDay;
        set
        {
            if (value is { } day && !Enum.IsDefined(day)) throw new ArgumentOutOfRangeException(nameof(value));
            firstDay = value;
            LayoutChanged();
        }
    }

    /// <summary>Gets or sets the week progression axis. Horizontal by default.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Unknown orientation.</exception>
    [DefaultValue(Orientation.Horizontal)]
    public Orientation Orientation
    {
        get => orientation;
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            orientation = value;
            LayoutChanged();
        }
    }

    /// <summary>Gets or sets the square side in logical pixels, 10–64. Default 14.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Outside the supported range.</exception>
    [DefaultValue(14)]
    public int CellSize
    {
        get => cellSize;
        set
        {
            if (value is < 10 or > 64) throw new ArgumentOutOfRangeException(nameof(value));
            cellSize = value;
            LayoutChanged();
        }
    }

    /// <summary>Gets or sets the gap in logical pixels, 0–16. Default 2.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Outside the supported range.</exception>
    [DefaultValue(2)]
    public int CellGap
    {
        get => gap;
        set
        {
            if (value is < 0 or > 16) throw new ArgumentOutOfRangeException(nameof(value));
            gap = value;
            LayoutChanged();
        }
    }

    /// <summary>Shows month captions where space permits. Defaults to true.</summary>
    [DefaultValue(true)] public bool ShowMonths { get => months; set { months = value; LayoutChanged(); } }
    /// <summary>Shows weekday captions where space permits. Defaults to true.</summary>
    [DefaultValue(true)] public bool ShowWeekdays { get => weekdays; set { weekdays = value; LayoutChanged(); } }
    /// <summary>Shows the absence, zero and intensity key where space permits. Defaults to true.</summary>
    [DefaultValue(true)] public bool ShowLegend { get => legend; set { legend = value; LayoutChanged(); } }

    /// <summary>Gets the keyboard cursor, independent of selection.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public DateOnly FocusedDate => cursor;
    /// <summary>Gets the hovered date or null outside day cells.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public DateOnly? HoveredDate => hovered;
    /// <summary>Gets or selects a business date, or null to clear. An in-range date also moves focus.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DateOnly? SelectedDate
    {
        get => selected;
        set
        {
            if (selected == value) return;
            var update = BeginUpdateGuard();
            selected = value;
            if (value is { } day && ContainsDate(day)) cursor = day;
            if (hovered != value) ClearHover();
            if (!update.Current) return;
            Invalidate();
            if (!update.Current) return;
            SelectedDateChanged?.Invoke(this, EventArgs.Empty);
            if (update.Current) NotifyAccessibilityClients(AccessibleEvents.Selection);
        }
    }

    /// <summary>Raised synchronously after a changed selection, before any activation.</summary>
    public event EventHandler? SelectedDateChanged;
    /// <summary>Raised on click, tap, Enter, Space or semantic invocation, including repeated activation.
    /// A newer data, selection or layout commit, loss of focus, hiding, detachment or disposal
    /// during callbacks cancels stale activation. Handler failures propagate after storing state.</summary>
    public event EventHandler? DateActivated;

    /// <summary>Formats the localized screen-reader and tooltip text.</summary>
    /// <param name="date">Exact business date.</param>
    /// <returns>Long date (ISO outside the culture calendar), followed by the quantity or absence label.</returns>
    public string DescribeDay(DateOnly date)
    {
        string label;
        var calendar = culture.DateTimeFormat.Calendar;
        if (date < DateOnly.FromDateTime(calendar.MinSupportedDateTime) || date > DateOnly.FromDateTime(calendar.MaxSupportedDateTime))
            label = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        else label = date.ToString("D", culture);
        return label + " — " + (GetValue(date)?.ToString("G", culture) ?? missing);
    }

    // Culture controls weekday order and the full localized readout. Month columns always
    // represent Gregorian boundaries, even when the default calendar is lunar.
    internal string MonthName(DateOnly day)
    {
        if (monthFormat is null)
        {
            var format = (DateTimeFormatInfo)culture.DateTimeFormat.Clone();
            if (format.Calendar is not GregorianCalendar)
            {
                var gregorian = culture.OptionalCalendars.OfType<GregorianCalendar>().FirstOrDefault();
                if (gregorian is null) return day.ToString("yyyy-MM", CultureInfo.InvariantCulture);
                format.Calendar = gregorian;
            }
            monthFormat = format;
        }
        return monthFormat.GetAbbreviatedMonthName(day.Month);
    }

    // Invalidated, tooltip retirement and accessibility delivery are synchronous application
    // boundaries. Never publish the rest of a superseded change to a different owner.
    private readonly record struct UpdateGuard(CalendarHeatmap Map, long Token, AccessibilityControlLifetime Lifetime)
    {
        internal bool Current => Map.revision == Token && Lifetime.IsCurrent;
    }

    private UpdateGuard BeginUpdateGuard() => new(this, ++revision, new(this));

    private bool ContainsDate(DateOnly d) => d >= start && d <= end;
    private bool Interactive => Enabled && Visible && !IsDisposed && !Disposing;
    private void LayoutChanged()
    {
        var update = BeginUpdateGuard();
        firstWeek = firstRow = 0;
        ClearHover();
        if (!update.Current) return;
        Invalidate();
        if (update.Current) NotifyAccessibilityClients(AccessibleEvents.Reorder);
    }

    private bool Activate(DateOnly date, bool invoke)
    {
        if (!Interactive || !ContainsDate(date)) return false;
        var lifetime = new AccessibilityControlLifetime(this);
        long token = ++revision;
        Select();
        if (revision != token || !lifetime.IsCurrent || !Interactive || !Focused) return false;
        cursor = date;
        if (selected != date) { ++token; SelectedDate = date; }
        else Invalidate();
        if (revision != token || !lifetime.IsCurrent || !Interactive || !Focused || selected != date) return false;
        if (invoke) DateActivated?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private void MoveCursor(int number)
    {
        var previous = Grid;
        var update = BeginUpdateGuard();
        cursor = DateOnly.FromDayNumber(Math.Clamp(number, start.DayNumber, end.DayNumber));
        ClearHover();
        if (!update.Current) return;
        Invalidate();
        if (update.Current && previous != Grid) NotifyAccessibilityClients(AccessibleEvents.Reorder);
        if (update.Current && Interactive && Focused) NotifyAccessibilityClients(AccessibleEvents.Focus);
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        var lifetime = new AccessibilityControlLifetime(this);
        long token = revision;
        base.OnKeyDown(e);
        if (token != revision || !lifetime.IsCurrent || !Interactive || e.Handled || e.Modifiers != Keys.None) return;
        int horizontal = (orientation == Orientation.Horizontal ? 7 : 1) * (RightToLeft == RightToLeft.Yes ? -1 : 1);
        int vertical = orientation == Orientation.Horizontal ? 1 : 7;
        int day = cursor.DayNumber;
        int? next = e.KeyCode switch
        {
            Keys.Home => start.DayNumber, Keys.End => end.DayNumber,
            Keys.Left => day - horizontal, Keys.Right => day + horizontal,
            Keys.Up => day - vertical, Keys.Down => day + vertical,
            Keys.PageUp => day - 7 * Grid.Weeks, Keys.PageDown => day + 7 * Grid.Weeks,
            _ => null
        };
        if (next.HasValue) { e.Handled = true; MoveCursor(next.Value); }
        else if (e.KeyCode is Keys.Return or Keys.Space) { e.Handled = true; Activate(cursor, true); }
    }

    /// <inheritdoc/>
    protected override void OnClick(MouseEventArgs e)
    {
        var lifetime = new AccessibilityControlLifetime(this);
        long token = revision;
        var day = HitTestDate(e.Location);
        base.OnClick(e);
        if (e.Button == MouseButtons.Left && day.HasValue && token == revision && lifetime.IsCurrent
            && HitTestDate(e.Location) == day) Activate(day.Value, true);
    }

    /// <inheritdoc/>
    protected override void OnMouseMove(MouseEventArgs e)
    {
        // Attach before raising MouseMove so the framework schedules even the first stationary hover.
        if (!Interactive) return;
        if (Hover(HitTestDate(e.Location))) base.OnMouseMove(e);
    }

    /// <inheritdoc/>
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (!IsDisposed) Hover(null);
    }

    private bool Hover(DateOnly? date)
    {
        if (hovered == date) return true;
        long token = ++hoverRevision;
        var update = new UpdateGuard(this, revision, new(this));
        var old = hovered;
        hovered = date;
        try
        {
            RefreshTip();
            if (old.HasValue && update.Current && token == hoverRevision) InvalidateDay(old.Value);
            if (date.HasValue && update.Current && token == hoverRevision) InvalidateDay(date.Value);
            return update.Current && token == hoverRevision && Interactive;
        }
        catch
        {
            if (token == hoverRevision) ClearHover();
            throw;
        }
    }

    private void ClearHover()
    {
        ++hoverRevision;
        hovered = null;
        tip?.SetToolTip(this, null);
    }

    private void RefreshTip()
    {
        if (IsDisposed || Disposing || FindWindow() is null) return;
        tip?.SetToolTip(this, null);
        if (Interactive && hovered is { } date) (tip ??= new ToolTip()).SetToolTip(this, DescribeDay(date));
    }

    private void RetireInteraction()
    {
        ++revision;
        ClearHover();
    }

    /// <inheritdoc/>
    protected override void OnParentChanged(EventArgs e)
    {
        RetireInteraction();
        base.OnParentChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e)
    {
        RetireInteraction();
        base.OnVisibleChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnEnabledChanged(EventArgs e)
    {
        RetireInteraction();
        base.OnEnabledChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnRightToLeftChanged(EventArgs e)
    {
        RetireInteraction();
        base.OnRightToLeftChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnResize(EventArgs e)
    {
        RetireInteraction();
        base.OnResize(e);
    }

    private void InvalidateDay(DateOnly date)
    {
        var bounds = GetDayBounds(date);
        if (!bounds.IsEmpty) Invalidate(bounds);
    }

    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (!IsDisposed) RenderManager.Render(this, e);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing) { ++revision; ++hoverRevision; hovered = null; tip?.Dispose(); tip = null; }
        base.Dispose(disposing);
    }
}
