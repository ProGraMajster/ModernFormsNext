using System;
using System.Linq;
using ModernFormsNext;
using SkiaSharp;

namespace ControlGallery.Panels;

/// <summary>Demonstrates independent booking dates and a separate appointment time.</summary>
public sealed class CalendarViewPanel : Panel
{
    /// <summary>Builds the inline booking example beside a standard picker.</summary>
    public CalendarViewPanel()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        Controls.Add(new Label { Text = "Booking dates", Bounds = new(16, 12, 310, 26) });
        var calendar = Controls.Add(new CalendarView {
            AccessibleName = "Booking dates", Bounds = new(16, 44, 324, 310),
            SelectionMode = CalendarSelectionMode.Multiple
        });
        DateOnly[] closures = [today.AddDays(1), today.AddDays(4)];
        calendar.SetBlackoutDates(closures);
        foreach (var date in closures) calendar.SetDayMarker(date, SKColors.OrangeRed);
        Controls.Add(new Label { Text = "Orange dots mark closed days", Bounds = new(16, 362, 330, 30) });
        Controls.Add(new Label { Text = "Appointment", Bounds = new(360, 12, 240, 26) });
        Controls.Add(new DateTimePicker { AccessibleName = "Appointment", Bounds = new(360, 44, 260, 36),
            Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd HH:mm" });
        var reset = Controls.Add(new Button { Text = "Clear booking dates", Bounds = new(360, 100, 220, 36) });
        reset.Click += (_, _) => calendar.SetSelection([]);
        var status = Controls.Add(new Label { Text = "No dates selected", Bounds = new(360, 152, 264, 100) });
        calendar.SelectionChanged += (_, _) => status.Text = calendar.SelectedPeriods.Count == 0
            ? "No dates selected" : $"{calendar.SelectedPeriods.Count} selected. First day {calendar.FormatPeriod(calendar.SelectedPeriods.First())}";
    }
}
