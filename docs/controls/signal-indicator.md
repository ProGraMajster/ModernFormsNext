# SignalIndicator

Type `ModernFormsNext.SignalIndicator` in the `ModernFormsNext` assembly and NuGet package.

## Quick start

```csharp
var link = form.Controls.Add(new SignalIndicator {
    AccessibleName = "Headset connection", Value = 60
});
```

## Configuration example

```csharp
link.Presentation = SignalStyle.Arcs;
link.Width = 240;
link.Height = 64;
link.ShowValue = true;
link.SegmentCount = 4;
link.StrokeWidth = 4;
link.HighColor = SKColors.Teal;
```

## Interaction example

```csharp
link.State = TelemetryState.Unknown;
link.ValueChanged += (_, _) => form.Text = $"Last reading {link.Value}";
link.Value = 0; // Still unknown until availability changes.
link.State = TelemetryState.Available;
link.ResetColors();
```

## Properties

| Property | Meaning |
| --- | --- |
| `Presentation` | Rising bars by default. Arcs draw a fan with short end ticks for empty steps. |
| `Value` | Finite percentage clamped to 0–100. Starts at zero, independently of connection state. |
| `State` | Available by default. Unknown, Unavailable and Disconnected replace the signal with dots, circled minus and cross respectively. |
| `SegmentCount` | 1–32, initially five. A step lights as soon as its lower boundary is exceeded. |
| `Orientation` | Horizontal by default. Vertical rotates the graphic counterclockwise. |
| `LowThreshold` | Inclusive low percentage, initially 20. |
| `MediumThreshold` | Inclusive middle percentage, initially 50. The low limit wins ties. |
| `Spacing` | Preferred gap, initially 2 logical pixels, range 0–32. |
| `StrokeWidth` | Preferred line width, initially 2 logical pixels, range 1–32. |
| `ShowValue` | Opt into current-culture whole percentages or state names where space permits. |
| `HighContrast` | Opt into single foreground ink. Empty bars remain outlined and empty arcs retain only end ticks. |

## Methods and behavior

Keep finite thresholds ordered within 0–100. Invalid limits, nonfinite readings, undefined enum values and out-of-range metrics throw `ArgumentOutOfRangeException`. Visual changes repaint within the existing bounds. Compact layouts reduce stroke and gaps before clipping. Set nullable LowColor, MediumColor, HighColor and OutlineColor per instance. ResetColors restores theme colors without resetting the reading. To clear telemetry, remove its bindings, select Unknown and set Value to zero.

Use the [one-way binding example](battery-indicator.md#interaction-example) with the same Value and State properties. Supply a binding context and notify on the UI thread. Remove old bindings before replacing a provider. Disposing the indicator detaches bindings without disposing application data. No service, permissions or animation are required.

When the requested segments would have less than eight device pixels per bar or four per arc, the graphic uses fewer steps. The limit uses the horizontal drawing extent after rotation, or the available radius for arcs. The configured count and accessible percentage stay unchanged. Very small controls may lose fine detail. Allow at least 16 pixels in both dimensions for status markers.

## Events

ValueChanged, StateChanged, LowThresholdChanged and MediumThresholdChanged fire once after the corresponding input changes and invalidation starts. Equal clamped readings are silent. Accessibility notifications follow the committed input. ValueChange reports the description first. RangeAvailabilityChanged follows only when a numeric range appears or disappears. RangeValueChanged reports an available number that changed or just became available. StateChange comes last when availability changes. Windows UIA clients should requery RangeValuePattern on availability changes. A retained range cannot read or write missing data. Missing readings stay hidden until Available. Nested updates expose the latest snapshot.

## Platform support

Windows is primary. Android is [experimental](../platforms/android.md). Managed tests cover mapping and scaled rendering. Physical-device presentation and TalkBack require separate checks.

## Designer support

The reflected Designer supports the scalar properties above. Set Skia colors and runtime bindings in code. Preview needs no network, radio or hardware adapter.

For a new indicator, set MediumThreshold to 80 before raising LowThreshold to 70. For 5/10, lower LowThreshold to 5 first. Equal limits are valid. The preview and generated initializer choose a safe order from the saved pair. Each changed limit raises its event once. Resolve inherited designs before generating overrides so the generator knows the declaring limits. Reopen the design in its project after parsing or deserializing it. Generation rejects unresolved inherited threshold overrides because either setter may conflict with the base control.

Clear a threshold field and commit the edit to remove its local setting. The default is 20 for LowThreshold or 50 for MediumThreshold. Resetting the middle limit while the low limit is 70 would invert the pair. The grid rejects that edit and preserves both values and the undo history. Clear the low limit first, then the middle limit. For 5/10, reset in the opposite order. Undo and redo apply to each accepted edit.

## Accessibility and practical considerations

On Windows, query RangeValuePattern availability after a state change. The managed UI Automation client can substitute a default for a missing property. Use `GetCurrentPropertyValue(RangeValuePattern.ValueProperty, true)` to distinguish `AutomationElement.NotSupported` from a real zero. A retained native range provider rejects reads and writes while the reading is missing.

The read-only accessible name defaults to Text or Signal. Set AccessibleName to identify the connection. Zero exposes a numeric range. Missing data exposes only its state description. No action or keyboard focus is required.

## Related guides and API

[BatteryIndicator](battery-indicator.md) · [API](<xref:ModernFormsNext.SignalIndicator>) · [Shared settings](<xref:ModernFormsNext.TelemetryIndicator>)

Use **Telemetry indicators** in ControlGallery to compare default bars with customized arcs and exercise source changes.
