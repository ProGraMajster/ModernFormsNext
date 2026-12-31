namespace ModernFormsNext;

// The popup alone keeps the picker session. Its owner merges the selected day
// with the original time and retires that specific session.
internal sealed class DateTimePickerCalendar(DateTimePicker picker) : CalendarView(picker)
{
    internal DateTime Value
    {
        get => DisplayDate;
        set => SetSelection([DateOnly.FromDateTime(value)]);
    }
}
