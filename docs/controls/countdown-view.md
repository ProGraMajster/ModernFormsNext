# CountdownView

Type `ModernFormsNext.CountdownView` in the `ModernFormsNext` assembly and NuGet package.
Inherits `TimeDisplayView`, the read-only base shared with [ClockView](clock-view.md).

Use the following blocks together on the UI thread with an existing `Form form`.
ControlGallery's **Time displays** page lets you compare an interval with a deadline.

## Quick start

```csharp
var timer = form.Controls.Add(new CountdownView { Bounds = new(16, 16, 420, 60) });
timer.Start(TimeSpan.FromMinutes(5));
```

## Configuration example

```csharp
timer.ShowDays = true;
timer.ShowSeconds = true;
timer.Separator = " ";
timer.DayLabel = "d";
timer.HourLabel = "h";
timer.MinuteLabel = "m";
timer.SecondLabel = "s";
timer.Presentation = TimePresentation.Segmented;
timer.DigitWidth = 22;
```

## Interaction example

```csharp
var deadline = form.Controls.Add(new Button { Text = "Until", Top = 90 });
deadline.Click += (_, _) => timer.StartUntil(DateTimeOffset.UtcNow.AddMinutes(2));
timer.Completed += (_, _) => deadline.Text = "Done";
```

## Properties

| Property | Behavior |
| --- | --- |
| `Remaining` | Exact last sample, clamped to zero. Reading it does not poll. |
| `IsRunning` | True for an advancing run, including while hidden. |
| `IsPaused` | True while explicitly frozen. Initially false. |
| `ShowDays` | False shows total hours. True prefixes days and wraps hours at 24. |
| `DayLabel` | Literal day suffix, empty by default. |
| `ShowSeconds` | False uses minutes. Positive fractions always round up. |
| `AnnounceCompletion` | False by default. Enables one terminal value notification. |
| `DisplayText` | The shared text, flip and segmented value. |

See [ClockView properties](clock-view.md#properties) for shared styling,
separator, culture and suffix defaults. The countdown always uses elapsed hours.

## Methods and behavior

A new instance is idle at zero. The default source is `TimeProvider.System`.
An injected provider remains caller-owned. Use its monotonic timestamp for
`Start(interval)` and its UTC clock for `StartUntil(target)`. Negative intervals
throw. Starting replaces any pending run. A zero interval or past deadline may
complete synchronously when mounted. Zero holds until another command.

`Pause()` samples before freezing. `Resume()` excludes paused time from an
interval. An absolute deadline stays fixed, so resuming after that instant
finishes immediately. Moving the wall clock backwards can extend a deadline.
An interval advances during sleep only when the provider timestamp does.
Use a deadline when sleep must always count.

`Stop()` cancels and resets to zero without completion. `Restart()` runs the
original duration again or keeps the same deadline, even after Stop. Before the
first start it runs zero. `RefreshTime()` resamples a presented run. A blocked
dispatcher skips missed values. One tick of positive time still displays one
unit, including just before a minute or day boundary.

## Events

The UI thread commits zero and stops scheduling before `DisplayChanged` (only
for a changed string), then raises `Completed` once. Cancelling, replacing or
disposing in DisplayChanged suppresses the old completion. Detaching postpones
it until presentation. A Completed handler can stop or start another run.
An opted-in notification follows only if the run remains current and visible.
Provider reads that synchronously start, pause or cancel a run discard the obsolete
sample. A failed initial timestamp read in Start or Resume preserves the prior
state. A failed refresh releases its timer unless the callback already replaced the
run. Direct refreshes propagate exceptions. Scheduled callbacks follow dispatcher
operation fault handling.
After fixing the cause, call `RefreshTime()` to resample. If DisplayChanged threw
at zero, this delivers the pending completion once. A throwing Completed handler
does not cause another completion.
Avoid unconditionally restarting a past deadline in Completed.

## Platform support

Windows and experimental Android use the same dispatcher and motion policy.
Hidden, detached or suspended displays release scheduled work. A run that
elapsed while absent completes once on return. Disposal cancels pending work.
Managed density and host-applied font tests leave device sleep and screen
reader behavior for device qualification.

## Designer support

The idle preview shows zero. Edit ShowDays, DayLabel, ShowSeconds, Separator,
HourLabel, MinuteLabel, SecondLabel, Presentation, DigitWidth, MotionEnabled
and AnnounceCompletion. Supply the source, culture, colors and commands in code.

## Accessibility and practical considerations

The nonfocusable text peer exposes the displayed value without announcing
each tick. A custom AccessibleName stays separate from the Windows read-only
ValuePattern and Android node text. Literal labels use the same 1,024-unit visual
limit as ClockView, without truncating the accessible value. Use accessible buttons for pause and resume. Size fixed bounds for
the largest expected day count. Overlong labels clip. Reduced motion and high
contrast bypass flips.

## Related guides and API

[ClockView](clock-view.md) · [TimePicker](time-picker.md) · [Control](control.md)
