# TimeRangePicker

Edit local quiet hours as a pair. A start of 22:00 and an end of 06:00 span
eight clock hours even on a day with a daylight-saving change. There is no
date, zone, elapsed-time or scheduling conversion.

Type `ModernFormsNext.TimeRangePicker` in the `ModernFormsNext` assembly and NuGet package.
Inherits [Control](control.md). Run these snippets in order on the UI thread with a
`Form form` as in [example setup](control-fundamentals.md#example-setup).

## Quick start

```csharp
var hours = form.Controls.Add(new TimeRangePicker {
    AccessibleName = "Quiet hours",
    Value = new TimeRange(new TimeOnly(22, 0), new TimeOnly(6, 0))
});
```

## Configuration example

```csharp
hours.Rules = new TimeRangeRules {
    AllowOpenEnds = false,
    EqualTimes = EqualTimeMeaning.Reject,
    MaximumLength = TimeSpan.FromHours(12)
};
hours.CultureName = "en-GB";
hours.Format = "HH:mm:ss";
hours.StepSeconds = 30;
hours.StartPrompt = "Mute";
hours.EndPrompt = "Resume";
```

## Interaction example

```csharp
hours.ValueChanged += (_, _) => form.Text = $"Quiet hours {hours.Start:HH:mm} – {hours.End:HH:mm}";
hours.ApplyPreset(new TimeRange(new TimeOnly(6, 0), new TimeOnly(22, 0)));
if (!hours.Confirm()) {
    form.Text = hours.ValidationError ?? "Invalid range";
    hours.Cancel();
}
```

The preset lasts sixteen hours, so confirmation fails. The committed pair
remains 22:00 to 06:00 and cancellation restores both fields.

## Properties

| Property | Initial value | Meaning |
| --- | --- | --- |
| `Value` | default | Immutable pair of nullable `TimeOnly` readings. Both null is always valid. |
| `Start`, `End` | null | Committed readings. Each setter validates the resulting pair. |
| `PendingValue` | default | Current draft, including incomplete or invalid input. |
| `Rules` | new TimeRangeRules() | One open end and overnight allowed, equal means zero, inclusive limits zero through one day. |
| `InvalidPolicy` | KeepEditing | Revert restores the committed values on failure and closes the popup. |
| `ValidationError` | null | Current error, including the last reverted error until the next edit or reset. |
| `Format`, `CultureName` | null | Culture short time and current culture. Use `hh:mm tt` for explicit 12-hour time. |
| `StepSeconds` | 60 | Whole seconds from 1 to 86400. Each spinner clamps at its own day boundaries. |
| `StartPrompt`, `EndPrompt`, `Separator` | Start, End, – | Nonblank labels and separator. |
| `PopupMode` | false | Use a compact opener and an owned popup instead of inline editing. |

## Methods and behavior

Use `Value` for simultaneous changes. Invalid assignments throw before replacing
the pair. Assigning `default` resets it immediately. Assigning the existing value
also cancels a draft. `Clear()`, `Swap()` and `ApplyPreset(pair)` only stage changes.
An earlier end adds exactly one day. `EqualTimeMeaning.FullDay` adds a day for
matching readings and therefore requires overnight permission. `Reject` disallows
equal readings. The limits apply only to closed pairs and compare all 100 ns
ticks. Neither display precision nor the increment rounds stored readings.
Changing rules rejects inconsistent bounds and policies that invalidate the
committed value. It rechecks a pending edit immediately.

## Events

Bind to `Value` with `ValueChanged`. Editing updates the draft and its feedback.
Successful confirmation installs both readings, dismisses the popup, restores
opener focus when available, refreshes feedback and raises one event if changed.
A newer committed change or disposal in a handler stops the older delivery.
A reentrant edit replaces older work before the next field or status update.
If a close observer throws after commitment, the picker still refreshes the
surviving editor and notifies bindings. It propagates one original exception
or an aggregate of multiple failures.
Failed confirmation and cancellation never write to the binding. Escape, outside
popup dismissal, disabling, hiding, reparenting and switching modes cancel the
draft. Within one draft, toggling a field off and on retains its reading.
After cancellation or confirmation, enabling a missing endpoint starts at midnight.
The picker owns its spinners and each popup tree. Disposal retires them.

## Platform support

Windows is the primary host. Run `RealHwndTimeRangeExposesDraftAndCommitsOnce`
for external UI Automation at 96 and 216 DPI. Android is experimental. The
managed Android window test covers touch and accessibility mapping with theme,
text scale and density changes. Physical device rendering, TalkBack and native
mobile popup behavior require separate device checks.

## Designer support

Author `Start` and `End` as local time values, plus the format, culture, step,
prompts, separator and popup flag. Reset removes local overrides. The pair,
rules, pending state and presets are code-only. Configure constraints after
generated initialization. Attach handlers in application code.

## Accessibility and practical considerations

Use Space to toggle a time, arrows to step, F6 to switch endpoints, Enter to
apply and Escape to cancel. Touch either spinner or a command button. The
spinner peers expose the prompts and accessible time entry. A separate status
reports Next day, Same day, open or empty state, or validation errors.
The default inline size is 480 × 156 logical units. Below 400 wide, allocate
at least 234 height for stacked fields. For 1.5× text, provide 360 × 324
logical units for the default labels. In a smaller host, place the editor in
a scrolling container with that content size so all commands stay reachable.
Allow more room for longer translations. Resize preserves the draft and focus. For a compact popup opener use
a height around 48 and call `OpenPopup()` or `FocusEndpoint(true)` for the end.

## Related guides and API

- [TimePicker](time-picker.md) and [shared accessibility](../accessibility/semantic-model.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/develop/2.0.0/samples/ControlGallery/Panels/TimeRangePickerPanel.cs)
- [API reference](<xref:ModernFormsNext.TimeRangePicker>)
