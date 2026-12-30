# ClockView

Type `ModernFormsNext.ClockView` in the `ModernFormsNext` assembly and NuGet package.
Inherits `TimeDisplayView`, a read-only [Control](control.md).

The examples share a UI thread and a `Form form`. The **Time displays** page in
ControlGallery compares the local clock with a UTC flip clock and a countdown.

## Quick start

```csharp
var clock = form.Controls.Add(new ClockView { Bounds = new(16, 16, 360, 60) });
```

## Configuration example

```csharp
clock.TimeZone = TimeZoneInfo.Utc;
clock.Culture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
clock.Use24Hour = false;
clock.ShowSeconds = true;
clock.Presentation = TimePresentation.Flip;
clock.CardColor = SKColors.Navy;
clock.DigitColor = SKColors.White;
clock.DigitWidth = 26;
```

## Interaction example

```csharp
var local = form.Controls.Add(new Button { Text = "Local", Top = 90 });
local.Click += (_, _) => {
    clock.TimeZone = null;
    clock.Use24Hour = true;
    clock.Presentation = TimePresentation.Text;
};
```

## Properties

| Property | Behavior |
| --- | --- |
| `TimeZone` | Null uses the source's local zone. |
| `Culture` | Null follows the current culture. Determines separator and period designator. |
| `Use24Hour` | True by default. False shows 01–12 with the available AM or PM designator. |
| `ShowSeconds` | False by default. Sets the display and scheduling precision. |
| `Separator` | Null follows the culture. Empty removes the separator. |
| `HourLabel` | Literal suffix. Like MinuteLabel and SecondLabel, defaults to empty. |
| `Presentation` | Text by default. Flip draws folding cards. Segmented uses seven strokes. |
| `DigitWidth` | Logical pixels from 0 through 1024. Zero follows the font size. |
| `MotionEnabled` | True by default. Reduced motion and high contrast take priority. |
| `DigitColor` | Optional ink override. Flip defaults to inverted theme colors. |
| `CardColor` | Optional flip fill. High contrast ignores both overrides. |
| `DisplayText` | Current formatted value, independent of inherited Text. |

## Methods and behavior

Construct with a borrowed `TimeProvider` for deterministic time. The default is
`TimeProvider.System`. A new detached clock shows noon until mounted. Each boundary
samples UTC and converts that instant to the selected zone. The spring gap skips
an hour and the autumn fold can repeat an hour. A delayed dispatcher shows the
current time on its next callback. Call `RefreshTime()` after a known time correction
to avoid waiting until the next scheduled update. Changing a zone also refreshes.

The common display uses fixed bounds and centers numeric cells in chronological
order, including in RTL containers. Labels use the current font. Reserve width for
periods and translated labels. Digits within suffixes, separators and period
designators are shaped with the surrounding literal text. Each intervening literal
run is limited to 1,024 UTF-16 units for drawing, preserving surrogate pairs.
Narrow bounds clip without changing the complete accessible value.

## Events

`DisplayChanged` runs synchronously after the new formatted value is assigned.
Identical samples are quiet. Switching style alone leaves the value unchanged.
Use the UI thread for all changes and callbacks. A provider that changes the zone,
refreshes, reparents or disposes the clock during a read supersedes that sample.
If sampling or a display observer throws, scheduling stops for the failing
operation. Direct calls propagate the exception to the caller. A scheduled tick
uses the dispatcher operation's fault handling. A replacement run started by the
observer keeps its own schedule. Correct the cause and call `RefreshTime()` to resume. A later presentation
or format change also refreshes the display.

## Platform support

Windows and experimental Android share Skia drawing. The dispatcher stops on
hide, detachment, suspension and disposal. Resume samples again. High contrast
depends on host settings. Android text scale and palette must be applied by the
host. Managed surface tests do not establish physical-device or TalkBack behavior.

## Designer support

The static noon preview accepts ShowSeconds, Use24Hour, Separator, HourLabel,
MinuteLabel, SecondLabel, Presentation, DigitWidth and MotionEnabled. Set the
provider, zone, culture and color overrides in code. The form owns added controls.

## Accessibility and practical considerations

The peer exposes static text, a read-only value and no keyboard stop. Its default
name follows the display. An explicit AccessibleName supplies a separate label.
Windows clients can query the current value through a read-only ValuePattern.
Android hosts expose the value as node text with a distinct label as the content
description. Protected ancestry suppresses the payload. Ticks send no live announcements.
Use a separate button for commands.

## Related guides and API

[CountdownView](countdown-view.md) · [TimePicker](time-picker.md) · [Control](control.md)
