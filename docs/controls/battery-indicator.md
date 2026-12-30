# BatteryIndicator

Type `ModernFormsNext.BatteryIndicator` in the `ModernFormsNext` assembly and NuGet package.

## Quick start

```csharp
var power = form.Controls.Add(new BatteryIndicator {
    AccessibleName = "Headset battery", Value = 52, Width = 220, ShowValue = true
});
```

## Configuration example

```csharp
power.SegmentCount = 8;
power.LowThreshold = 25;
power.MediumThreshold = 65;
power.LowColor = SKColors.DarkOrange;
power.Charging = true;
```

## Interaction example

Bind one way to a UI-thread source. Here a second control supplies observable values. The Gallery uses an in-memory peripheral implementing `INotifyPropertyChanged`.

```csharp
power.BindingContext = new BindingContext();
var source = form.Controls.Add(new BatteryIndicator { Top = 64, Value = 12 });
var level = power.DataBindings.Add(nameof(power.Value), source, nameof(source.Value),
    true, DataSourceUpdateMode.Never);
power.State = TelemetryState.Disconnected;
// On reconnection, refresh first so a stale reading is never displayed.
level.ReadValue();
power.State = TelemetryState.Available;
```

## Properties

| Property | Meaning |
| --- | --- |
| `Value` | Percentage, initially zero. Finite values clamp to 0–100. NaN and infinities throw. |
| `State` | Available by default. Unknown shows three dots, Unavailable a circled minus and Disconnected a cross. |
| `Charging` | A lightning bolt when true. Defaults to false. |
| `LowBattery` | Explicit warning, initially false. Either this flag or the low band shows an exclamation mark and selects low ink. |
| `LowThreshold` | Inclusive low limit, initially 20. |
| `MediumThreshold` | Inclusive middle limit, initially 50. Equal limits favor low. |
| `SegmentCount` | 1–32, default 5. Zero fills none. Each started step fills one segment. |
| `Orientation` | Horizontal fills right. Vertical fills upward. Text stays upright. |
| `Spacing` | Preferred gap of 2 logical pixels, range 0–32. |
| `StrokeWidth` | Preferred outline of 2 logical pixels, range 1–32. |
| `ShowValue` | False by default. Adds a rounded current-culture percentage or state name when space permits. |
| `HighContrast` | False by default. Forces theme foreground ink. Choose a contrasting background. |

## Methods and behavior

Set finite limits in order, 0 ≤ low ≤ middle ≤ 100. Raise the middle limit first when moving both above 50. Invalid limits, metrics and enum values throw `ArgumentOutOfRangeException` without mutation. Changes repaint within the assigned bounds. Gaps and strokes shrink in small rectangles. Increase width for large text.

`ResetColors()` clears `LowColor`, `MediumColor`, `HighColor` and `OutlineColor` to null, following theme warning, accent, secondary accent and foreground. Disabled ink follows the disabled foreground. For a reading reset, remove application bindings, set State to Unknown, then clear Value and both flags. Restore Available only after receiving a valid sample. Missing states hide retained readings and flags. A numeric update alone never reconnects.

Bindings activate after control creation with a binding context. Marshal notifications to the UI thread before raising them. Remove a binding before replacing its source. Disposal clears bindings and leaves ownership of the provider with the application. There is no permission request, polling, timer or animation to pause.

When the requested segments would have less than four device pixels per step, the graphic uses fewer steps. The limit uses the horizontal drawing extent after rotation. The configured count and accessible percentage stay unchanged. Very small controls may lose fine detail. Allow at least 16 pixels in both dimensions for status markers.

## Events

Each effective setter commits its input, invalidates and raises the corresponding event once. These are ValueChanged, StateChanged, ChargingChanged, LowBatteryChanged, LowThresholdChanged and MediumThresholdChanged. Equal inputs after clamping do nothing. Crossing a threshold leaves the explicit flag unchanged. Accessibility notifications follow the committed input. ValueChange reports the description first. RangeAvailabilityChanged follows only when a numeric range appears or disappears. RangeValueChanged reports an available number that changed or just became available. StateChange comes last when availability or effective flags change. Windows UIA clients should requery RangeValuePattern on availability changes. A retained range cannot read or write missing data. A flag change alone updates ValuePattern without reporting a numeric change. A nested property handler publishes the latest snapshot. Hidden reading and flag changes still raise their property events.

## Platform support

Windows is primary. Android is experimental. Managed density, text scaling and semantic mapping tests cannot verify a physical screen or TalkBack. See the [platform matrix](../platforms/android.md).

## Designer support

The scalar properties in the table use the reflected Designer editor. Configure nullable Skia colors, application bindings and handlers in C#. No service is contacted in preview. See the [Designer host guide](../visual-studio-designer-host.md).

For a new indicator, set MediumThreshold to 80 before raising LowThreshold to 70. For 5/10, lower LowThreshold to 5 first. Equal limits are valid. The preview and generated initializer choose a safe order from the saved pair. Each changed limit raises its event once. Resolve inherited designs before generating overrides so the generator knows the declaring limits. Reopen the design in its project after parsing or deserializing it. Generation rejects unresolved inherited threshold overrides because either setter may conflict with the base control.

Clear a threshold field and commit the edit to remove its local setting. The default is 20 for LowThreshold or 50 for MediumThreshold. Resetting the middle limit while the low limit is 70 would invert the pair. The grid rejects that edit and preserves both values and the undo history. Clear the low limit first, then the middle limit. For 5/10, reset in the opposite order. Undo and redo apply to each accepted edit.

## Accessibility and practical considerations

On Windows, query RangeValuePattern availability after a state change. The managed UI Automation client can substitute a default for a missing property. Use `GetCurrentPropertyValue(RangeValuePattern.ValueProperty, true)` to distinguish `AutomationElement.NotSupported` from a real zero. A retained native range provider rejects reads and writes while the reading is missing.

The accessible name defaults to Text or Battery. Use a device-specific AccessibleName. The read-only percentage range is absent for missing data. The description includes low and charging independently of visible text. The indicator does not take focus or offer editing actions.

## Related guides and API

[SignalIndicator](signal-indicator.md) · [API](<xref:ModernFormsNext.BatteryIndicator>) · [Shared settings](<xref:ModernFormsNext.TelemetryIndicator>)

Open **Telemetry indicators** in ControlGallery. Cycle the simulated level, charging and availability, then compare the default and customized examples with contrast enabled.
