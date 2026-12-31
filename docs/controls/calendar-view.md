# CalendarView

Use an inline calendar to select booking days or reporting periods. The
[DateTimePicker](date-time-picker.md) popup uses the same grid with single-day
selection and keeps ownership of its time, formatting and popup session.

Type `ModernFormsNext.CalendarView` in the `ModernFormsNext` assembly and NuGet package.
Inherits [Control](control.md). The examples continue in one UI-thread method
with an existing Form. See [example setup](control-fundamentals.md#example-setup).

## Quick start

```csharp
var booking = form.Controls.Add(new CalendarView {
    AccessibleName = "Booking dates", Bounds = new Rectangle(16, 44, 324, 310),
    SelectionMode = CalendarSelectionMode.Multiple,
    Culture = System.Globalization.CultureInfo.GetCultureInfo("en-US"),
    DisplayDate = new DateTime(2024, 2, 1)
});
```

## Configuration example

```csharp
var closed = new DateOnly(2024, 2, 12);
booking.SetBlackoutDates([closed]);
booking.SetDayMarker(closed, SKColors.OrangeRed);
booking.SetSelection([new DateOnly(2024, 2, 29), new DateOnly(2024, 3, 1)]);
```

## Interaction example

```csharp
booking.SelectionChanged += (_, change) =>
    Console.WriteLine($"Added {change.Added.Count}, removed {change.Removed.Count}");
booking.SelectionUnit = CalendarUnit.Month;
booking.SetSelection([new DateOnly(2024, 3, 15)]);
CalendarPeriod march = booking.SelectedPeriods.Single();
Console.WriteLine($"{booking.FormatPeriod(march)} ends on {march.End}");
booking.SetSelection([]);
```

The March anchor yields March 1 through March 31 inclusive. A February
preset here throws because February 12 is closed. The old selection survives
a rejected preset. Choosing a month in day mode just opens the day grid.

## Properties

| Property | Behavior |
| --- | --- |
| `DisplayDate` | Focus date, initially today. Assigning it clamps to the effective range and opens the commit page. |
| `DisplayUnit` | Current navigation page. Moving to a coarser page leaves the selection unit unchanged. |
| `MinDate` | Inclusive lower date. Defaults to the earliest DateTime date. |
| `MaxDate` | Inclusive upper date. Defaults to the latest DateTime date. |
| `Culture` | Read-only snapshot of current culture at construction or the last assignment. Reassign to follow a culture change. |
| `FirstDayOfWeek` | Null follows the assigned culture. |
| `ShowGroupLabels` | Shows weekday labels by default. Semantic headers remain present. |
| `ShowAdjacentDays` | Shows adjacent days by default. Hidden cells have no date name or action. |
| `AllowAdjacentDays` | Enables visible adjacent day commits by default. |
| `SelectionMode` | Single replaces, Multiple toggles and None clears and permits browsing. Switching to Single keeps the earliest result. |
| `SelectionUnit` | Day by default. Month and Year commit whole periods. Changing units clears selection. |
| `SelectedPeriods` | Immutable chronological snapshot, initially empty. Each item carries its unit and inclusive DateOnly endpoints. |

## Methods and behavior

Use `SetSelection` with one civil date inside each desired period. The first
anchor gets focus. Duplicates collapse and an empty sequence clears selection.
`SetBlackoutDates` replaces exclusions, including those outside the visible
month. `SetDayMarker` accepts a color or null to remove the decoration. The
marker has no effect on eligibility. `GoToToday` moves focus without a commit.

Assign a writable culture's DateTimeFormat.Calendar before passing the
culture to the control. .NET rejects calendars outside that culture's optional
calendars. The control intersects the calendar's supported civil dates with
the supplied bounds, ignoring times and time zones. An empty intersection
throws before changing state. Changing culture clears selections. Bounds and
blackout changes prune invalid results. Presets outside the supported
calendar range throw. Inline cells beyond that range are blank and inert.
The picker preserves its ISO labels for unavailable adjacent dates.

Periods run from the first through the last supported day with the same
era and year, and for months the same month number. A new era therefore
starts a new period even in midyear. The supported calendar endpoints also
end periods. A user bound excluding even one of those days, or a single
blackout inside the period, disables the whole commit. Navigation to a
partly available period remains possible in finer units. A leap year with
thirteen months gets a fourth grid row. The day grid always uses six weeks.

## Events

`SelectionChanged` delivers one sorted added/removed delta after each
effective change on the UI thread. Focus moves and unchanged selections are
silent. Read the committed snapshot in the handler. Selection, bounds, mode,
unit, blackout and culture mutations during notification throw
InvalidOperationException. The page and snapshot are
committed before invalidation. Accessibility receives Reorder and then
SelectionWithin for multiple selection or Selection otherwise. The control
then calls each SelectionChanged handler. Failures are propagated after
delivery, aggregated when necessary, and leave the new snapshot in place.

Both batch methods copy the caller's sequence before applying it. A throwing
iterator aborts the outer write. A nested selection, policy or page change
during enumeration wins and causes the outer call to throw
InvalidOperationException. Disposal aborts it with ObjectDisposedException.

## Platform support

Windows is primary. The experimental Android host routes touch and
accessibility through the same cells. The inline calendar needs no popup.
Managed tests do not establish physical screen-reader or device behavior.

## Designer support

The scalar selection mode, selection unit and Boolean display options are
designable. Configure dates, culture, markers and presets in application
code. Runtime results and accessibility peers stay out of the document.

## Accessibility and practical considerations

Use the arrows for focus, Home and End for page boundaries, Page Up and
Page Down to change pages, and Ctrl+Up to browse a coarser unit. Enter and
Space activate the focused cell. Escape leaves a navigation page without
committing. The picker handles Escape from its day grid. Right-to-left
layout mirrors columns and horizontal keys. Each date or period has a
localized name. Accessible Select replaces the selection. In Multiple mode,
Invoke toggles a cell and explicit AddSelection and RemoveSelection flags
change only that cell. Repeating Add or Remove is safe. A focus handler
that changes the page cancels the pending click. A second contact, capture
loss or geometry change also cancels a pending inline choice. The picker
retains its existing mouse-down commit. Browsing years preserves the month
number and day when possible, clamping to the target calendar period.

Windows UI Automation selection queries include off-page results. The
control realizes those selection peers on demand and gives them no grid
coordinates. The visual grid stays bounded. Protected ancestors suppress
selection payloads and prevent retained inline peers from changing dates.

Below 100 logical pixels wide or 144 high the inline control suspends its
grid and hit targets. The default 226 by 264 suits short labels at normal
text sizes. Give the control enough logical width for long month and
era names, especially at larger text sizes. The renderer clips to cells.

## Related guides and API

See [DateTimePicker](date-time-picker.md) and [Control](control.md).
Run ControlGallery and select CalendarView to try the booking sample
beside an independent appointment picker.
