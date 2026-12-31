using System.Drawing;
using ModernFormsNext.Accessibility;

namespace ModernFormsNext;

public partial class CalendarView
{
    private readonly List<CalendarPeriod?> cells = new(42);
    private long calendarViewVersion;
    private int firstDayNumber;
    private DateTime focusedDate = DateTime.Today;
    private CalendarPeriod page;
    internal int FocusedCell { get; private set; }
    internal int CellCount => cells.Count;
    internal string MonthLabel => focusedDate.ToString("MMMM", culture);
    internal string YearLabel => FormatPeriod(new(CalendarUnit.Year, DateOnly.FromDateTime(focusedDate), DateOnly.FromDateTime(focusedDate)));

    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e)
    {
        ++calendarViewVersion;
        press = null;
        try { if ((!Visible || FindWindow()?.Visible == false) && owner?.IsCurrentCalendar(this) == true) owner.CloseDropDown(); }
        finally { base.OnVisibleChanged(e); }
    }

    private bool CanInteract => !IsDisposed && !Disposing && Enabled && Visible
        && (owner is null ? FindWindow()?.InputBindingsClosed != true :
            !owner.IsDisposed && !owner.Disposing && owner.Enabled && owner.Visible && owner.Checked
            && owner.IsCurrentCalendar(this) && FindWindow() is { Visible: true, InputBindingsClosed: false });

    private Rectangle ScaleCalendarRectangle(Rectangle rectangle)
        => GetScaledBounds(rectangle, ScaleFactor, BoundsSpecified.All);

    private DateTime ClampDate(DateTime date) => date.Date < Lower ? Lower : date.Date > Upper ? Upper : date.Date;

    private void ShowPage(DateTime date, CalendarUnit mode)
    {
        focusedDate = ClampDate(date);
        viewMode = mode;
        PublishCalendarView();
    }

    private void ShowCalendarView(CalendarUnit mode) => ShowPage(focusedDate, mode);

    private void PublishCalendarView()
    {
        ++calendarViewVersion;
        press = null;
        hoveredRect = Rectangle.Empty;
        var anchor = DateOnly.FromDateTime(focusedDate);
        cells.Clear();
        if (viewMode == CalendarUnit.Day)
        {
            page = Period(anchor, CalendarUnit.Month);
            firstDayNumber = page.Start.DayNumber - ((int)page.Start.DayOfWeek - (int)WeekStart + 7) % 7;
            for (int i = 0; i < 42; i++)
            {
                int number = firstDayNumber + i;
                if (number < 0 || number > DateOnly.MaxValue.DayNumber
                    || (!showAdjacent && (number < page.Start.DayNumber || number > page.End.DayNumber)))
                    cells.Add(null);
                else
                {
                    var day = DateOnly.FromDayNumber(number);
                    cells.Add(new(CalendarUnit.Day, day, day));
                }
            }
        }
        else
        {
            var year = Period(anchor, CalendarUnit.Year);
            var start = year.Start;
            var limit = viewMode == CalendarUnit.Month ? year.End : DateOnly.FromDateTime(SystemCalendar.MaxSupportedDateTime);
            for (int i = 0; i < (viewMode == CalendarUnit.Month ? 13 : 12); i++)
            {
                var item = Period(start, viewMode);
                cells.Add(item);
                if (item.End >= limit) break;
                start = item.End.AddDays(1);
            }
            page = new(CalendarUnit.Year, year.Start, cells[^1]!.Value.End);
        }
        FocusedCell = cells.FindIndex(p => p is { } item && item.Start <= anchor && item.End >= anchor);
        UpdateLayoutRects();
        Invalidate();
        NotifyAccessibilityClients(AccessibleEvents.Reorder);
    }

    private bool CanNavigate(int direction) => direction < 0 ? page.Start > DateOnly.FromDateTime(Lower)
        : page.End < DateOnly.FromDateTime(Upper);

    private bool NavigateCalendar(int direction)
    {
        if (!CanInteract || !CanNavigate(direction)) return false;
        var next = direction < 0 ? page.Start.AddDays(-1) : page.End.AddDays(1);
        if (viewMode == CalendarUnit.Year && direction < 0)
        {
            for (int i = 0; i < 11; i++)
            {
                var first = Period(next, CalendarUnit.Year).Start;
                if (first <= DateOnly.FromDateTime(Lower)) break;
                next = first.AddDays(-1);
            }
        }
        var target = Period(next, page.Unit);
        int offset = viewMode == CalendarUnit.Day ? SystemCalendar.GetDayOfMonth(focusedDate) - 1 : 0;
        ShowPage(target.Start.AddDays(Math.Min(offset, target.End.DayNumber - target.Start.DayNumber)).ToDateTime(TimeOnly.MinValue), viewMode);
        return true;
    }

    internal bool IsCurrentMonth(int index) => cells[index] is { } day && page.Start <= day.Start && page.End >= day.End;
    internal bool IsSelected(int index)
    {
        // Use the sorted snapshot even on month and year pages. Painting a fixed grid
        // should not scan every selection on every frame.
        if (Cell(index) is not { } item) return false;
        int low = 0, high = SelectedPeriods.Count;
        while (low < high)
        {
            int mid = low + (high - low) / 2;
            if (SelectedPeriods[mid].Start < item.Start) low = mid + 1;
            else high = mid;
        }
        return low < SelectedPeriods.Count && SelectedPeriods[low].End <= item.End;
    }

    internal CalendarPeriod? Cell(int index) => index >= 0 && index < cells.Count ? cells[index] : null;
    internal bool IsCalendarCellEnabled(int index) => CanActivateCell(index);

    private bool CanActivateCell(int index)
    {
        if (Cell(index) is not { } item) return false;
        if (item.Unit != unit) return item.Start <= DateOnly.FromDateTime(Upper) && item.End >= DateOnly.FromDateTime(Lower);
        return mode != CalendarSelectionMode.None && Allowed(item)
            && (item.Unit != CalendarUnit.Day || allowAdjacent || IsCurrentMonth(index));
    }

    private void FocusCell(int index)
    {
        if (Cell(index) is not { } item) return;
        FocusedCell = index;
        focusedDate = ClampDate(item.Start.ToDateTime(TimeOnly.MinValue));
        Invalidate();
    }

    private bool ActivateCell(int index, AccessibleSelection operation = AccessibleSelection.None)
    {
        if (notifying || !CanInteract || !CanActivateCell(index) || Cell(index) is not { } item) return false;
        if (item.Unit != unit)
        {
            int offset = viewMode == CalendarUnit.Month ? SystemCalendar.GetDayOfMonth(focusedDate) - 1 : 0;
            var target = item.Start.AddDays(Math.Min(offset, item.End.DayNumber - item.Start.DayNumber));
            ShowPage(target.ToDateTime(TimeOnly.MinValue), viewMode == CalendarUnit.Year ? CalendarUnit.Month : CalendarUnit.Day);
        }
        else if (owner is not null) owner.ApplyDropDownValue(item.Start.ToDateTime(TimeOnly.MinValue));
        else
        {
            bool selected = IsSelected(index);
            if ((operation == AccessibleSelection.AddSelection && selected)
                || (operation == AccessibleSelection.RemoveSelection && !selected)) return true;
            focusedDate = item.Start.ToDateTime(TimeOnly.MinValue);
            if (mode == CalendarSelectionMode.Single || operation == AccessibleSelection.TakeSelection) RefreshPolicy([item]);
            else RefreshPolicy(selected ? SelectedPeriods.Except([item]) : SelectedPeriods.Append(item));
        }
        return true;
    }

    /// <summary>Focuses today or the nearest allowed boundary without changing selection.</summary>
    public void GoToToday() => DisplayDate = DateTime.Today;

    private void HandleCalendarPointer(MouseEventArgs e)
    {
        if (!CanInteract || e.Button != MouseButtons.Left) return;
        if (prevButtonRect.Contains(e.Location)) { NavigateCalendar(-1); return; }
        if (nextButtonRect.Contains(e.Location)) { NavigateCalendar(1); return; }
        if (viewMode == CalendarUnit.Day && monthTitleRect.Contains(e.Location)) { ShowCalendarView(CalendarUnit.Month); return; }
        if (viewMode != CalendarUnit.Year && yearTitleRect.Contains(e.Location)) { ShowCalendarView(CalendarUnit.Year); return; }
        if (viewMode == CalendarUnit.Day && todayButtonRect.Contains(e.Location)) { GoToToday(); return; }
        var rectangles = viewMode == CalendarUnit.Day ? dayCellRects : viewMode == CalendarUnit.Month ? monthCellRects : yearCellRects;
        for (int i = 0; i < cells.Count; ++i)
            if (rectangles[i].Contains(e.Location)) { ActivateCell(i); return; }
    }

    private void HandleCalendarKey(KeyEventArgs e)
    {
        if (e.Handled || !CanInteract) return;
        if (e.KeyCode == Keys.Escape)
        {
            if (viewMode == CalendarUnit.Day && owner is not null) owner.CloseDropDown();
            else ShowCalendarView(unit);
        }
        else if (e.KeyCode is Keys.Return or Keys.Space) ActivateCell(FocusedCell);
        else if (e.KeyCode is Keys.PageUp or Keys.PageDown) NavigateCalendar(e.KeyCode == Keys.PageUp ? -1 : 1);
        else if (e.Control && e.KeyCode == Keys.Up && viewMode != CalendarUnit.Year)
            ShowCalendarView(viewMode == CalendarUnit.Day ? CalendarUnit.Month : CalendarUnit.Year);
        else
        {
            int columns = viewMode == CalendarUnit.Day ? 7 : 4;
            int delta = e.KeyCode switch
            {
                Keys.Left => mirrored ? 1 : -1, Keys.Right => mirrored ? -1 : 1,
                Keys.Up => -columns, Keys.Down => columns, _ => 0
            };
            if (delta == 0 && e.KeyCode is not (Keys.Home or Keys.End)) return;
            if (viewMode == CalendarUnit.Day)
            {
                int number = e.KeyCode == Keys.Home ? page.Start.DayNumber : e.KeyCode == Keys.End
                    ? page.End.DayNumber : DateOnly.FromDateTime(focusedDate).DayNumber + delta;
                number = Math.Clamp(number, DateOnly.FromDateTime(Lower).DayNumber, DateOnly.FromDateTime(Upper).DayNumber);
                if (number < page.Start.DayNumber || number > page.End.DayNumber)
                    DisplayDate = DateOnly.FromDayNumber(number).ToDateTime(TimeOnly.MinValue);
                else FocusCell(number - firstDayNumber);
            }
            else
            {
                int first = cells.FindIndex(p => p?.End >= DateOnly.FromDateTime(Lower));
                int last = cells.FindLastIndex(p => p?.Start <= DateOnly.FromDateTime(Upper));
                FocusCell(e.KeyCode == Keys.Home ? first : e.KeyCode == Keys.End ? last : Math.Clamp(FocusedCell + delta, first, last));
            }
            AccessibilityObject.GetFocused()?.NotifyClients(AccessibleEvents.Focus);
        }
        e.Handled = true;
    }
}
