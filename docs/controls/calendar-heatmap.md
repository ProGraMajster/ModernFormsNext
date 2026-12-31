# CalendarHeatmap

Type `ModernFormsNext.CalendarHeatmap` in the `ModernFormsNext` assembly and package.
Inherits [Control](control.md). The application supplies daily totals. The grid has no calendar service, file or network dependency.

## Quick start

Run these three blocks in order on the UI thread with a [Form named form](control-fundamentals.md#example-setup).

```csharp
var map = form.Controls.Add(new CalendarHeatmap { Year = 2024, AccessibleName = "Visits" });
var leapDay = new DateOnly(2024, 2, 29);
map.SetDays([new(leapDay, 0), new(new DateOnly(2024, 3, 1), 7)]);
```

February 28 has no observation (slash). February 29 has a recorded zero (ring). Positive quantities use four levels from low to high, repeated in the legend. In high contrast the filled height encodes the level.

## Configuration example

```csharp
map.FirstDayOfWeek = DayOfWeek.Monday;
map.Culture = System.Globalization.CultureInfo.GetCultureInfo("en-GB");
map.SetRange(new DateOnly(2023, 7, 1), new DateOnly(2024, 6, 30));
map.SetScale([1, 4, 10], [SKColors.LightBlue, SKColors.SkyBlue, SKColors.SteelBlue, SKColors.Navy]);
```

## Interaction example

```csharp
map.DateActivated += (_, _) =>
{
    if (map.SelectedDate is DateOnly date) form.Text = map.DescribeDay(date);
};
map.SelectedDate = leapDay;
map.SetValue(leapDay, 2);
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Year` | int | Local current year | Sets a complete year in 1–9999. Reads the first year of a custom range. |
| `StartDate` | DateOnly | January 1 | Inclusive first day. |
| `EndDate` | DateOnly | December 31 | Inclusive last day. |
| `Culture` | CultureInfo | Current culture snapshot | Date, number and caption formatting. |
| `FirstDayOfWeek` | DayOfWeek? | null | Uses the culture setting unless overridden. |
| `NoDataText` | string | No data | Localize the absence label with the culture. Maximum 64 characters. |
| `CellSize` | int | 14 | Logical pixels, 10–64. Choose larger targets for touch. |
| `CellGap` | int | 2 | Logical pixels, 0–16. Gaps never select a day. |
| `Orientation` | Orientation | Horizontal | Weeks advance across columns or down rows. RTL mirrors columns. |
| `ShowMonths` | bool | true | Month captions where space permits. |
| `ShowWeekdays` | bool | true | Weekday captions where space permits. |
| `LegendText` | string | Absence label and 0 | Localized intervals and the automatic maximum, also available in the accessible description. |
| `ShowLegend` | bool | true | Absence, zero and positive levels where space permits. |
| `SelectedDate` | DateOnly? | null | Independent of source and format. An off-range selection remains stored. |
| `FocusedDate` | DateOnly | First day | Keyboard cursor. |
| `HoveredDate` | DateOnly? | null | Pointer day. |

## Methods and behavior

Choose a business time zone before grouping timestamps. Convert each instant with `TimeZoneInfo.ConvertTime`, take `DateOnly.FromDateTime(local.DateTime)` and aggregate by key. A 23-hour day and a 25-hour day each have one cell. Weekends and future days are ordinary dates. Omit unavailable totals. The grid never infers a zero.

`SetDays` copies unique, finite, nonnegative quantities. Invalid or duplicate entries reject the entire replacement. `SetValue(date, null)` removes one observation. `GetValue` reads even offscreen observations. `SetScale()` restores equal quarters of the maximum across all supplied days, including off-range dates. Custom cutoffs are positive, finite, strictly increasing and inclusive. Colors must be four distinct opaque entries. `GetLevel` returns null for missing, 0 for zero and 1–4 for positive values. Automatic levels split the positive range at one quarter, one half and three quarters of the maximum. The compact key uses fractions multiplied by the localized maximum. With no positive observation the automatic key shows only absence and zero. Custom intervals show their numeric bounds. Parentheses exclude the lower endpoint and square brackets include the upper one. When space is limited, the accessible description still includes the full key.

A changed automatic maximum repaints the grid. Otherwise a single update invalidates only its visible square.

## Events

A changed selection raises `SelectedDateChanged` synchronously. A click, tap, Enter, Space or accessible invocation then raises `DateActivated`, including when the day was already selected. A newer selection, layout or source change during invalidation cancels superseded notifications and activation. Hiding, detaching or disposing the control also cancels pending work. Exceptions propagate and already committed state remains available. If the input sequence itself commits another source change while `SetDays` is enumerating it, the nested change survives and the outer call throws `InvalidOperationException`. An exception from the iterator discards the pending batch. Activation never edits the source.

## Platform support

Windows supports hosted pointer, keyboard, tooltip and UI Automation routes. Experimental Android uses shared surface touch and semantic adapters. Desktop tooltip presentation requires a window. See the [Android matrix](../platforms/android.md).

## Designer support

Choose CalendarHeatmap in the toolbox. The bounded preview shows the empty grid. Use literal year, cell size, gap, caption switches, orientation and absence text. Assign the date range, observations, locale, palette and callbacks at runtime. Preview never invokes application data providers.

## Accessibility and practical considerations

Month captions follow Gregorian boundaries. A transition within a week labels that week with the incoming month when its days are visible. Captions use the culture’s Gregorian month names or ISO year-month if unavailable. Long day readouts use the chosen calendar and fall back to ISO outside its supported range.

Arrows move spatially. Home and End reveal range endpoints. Page Up and Page Down move by the visible week count. Focus and selection have independent markers. Narrow views follow focus and preserve the requested cell size. The grid exposes up to 104 weeks and seven weekdays at a time. A viewport smaller than one cell has no targets. Day peers expose date and quantity, grid coordinates, focus, selection and invocation. `GetDayBounds` and `HitTestDate` use client device pixels.

## Related guides and API

- [CalendarHeatmap API](<xref:ModernFormsNext.CalendarHeatmap>)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/develop/2.0.0/samples/ControlGallery/Panels/CalendarHeatmapPanel.cs)
- [Accessible grids](../accessibility/grids-and-calendars.md)
