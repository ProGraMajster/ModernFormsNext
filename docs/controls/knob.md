# Knob

Use a circular input for a bounded setting such as gain or a rotation angle.
Type `ModernFormsNext.Knob` in the `ModernFormsNext` assembly and NuGet package.
Inherits [Control](control.md). The examples continue in one UI-thread method with
an existing `Form form`. See [example setup](control-fundamentals.md#example-setup).

## Quick start

```csharp
var gain = form.Controls.Add(new Knob {
    AccessibleName = "Gain in decibels", Minimum = -60, Maximum = 6,
    Value = -12, SmallChange = .5m, LargeChange = 6, SnapToSteps = true
});
```

## Configuration example

```csharp
var angle = form.Controls.Add(new Knob {
    Left = 140, AccessibleName = "Angle in degrees", KnobStyle = KnobStyle.Dial,
    StartAngle = 300, SweepAngle = 120, Maximum = 120, Value = 59,
    ShowTicks = true, TickFrequency = 10
});
```

## Interaction example

```csharp
gain.ValueChanged += (_, _) => form.Text = $"Gain {gain.Value:0.0} dB";
angle.ValueCommitted += (_, _) => form.Text = $"Angle {angle.Value:0.##}°";
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Minimum` | decimal | 0 | Inclusive lower bound. |
| `Maximum` | decimal | 100 | Inclusive upper bound. |
| `Value` | decimal | 0 | Bindable, clamped setting. |
| `SmallChange` | decimal | 1 | Arrow, plus/minus, wheel and snap interval. |
| `LargeChange` | decimal | 10 | Page Up and Page Down increment. |
| `SnapToSteps` | bool | false | Snap all changes to the nearest stop. |
| `StartAngle` | double | 135 | Minimum angle in clockwise degrees from the right. |
| `SweepAngle` | double | 270 | Travel greater than zero and at most 360 degrees. |
| `Clockwise` | bool | true | Physical direction of increase. |
| `KnobStyle` | KnobStyle | Arc | Filled arc or dial face. |
| `ShowPointer` | bool | true | Moving thumb or dial needle. |
| `ShowValue` | bool | true | Localized center text when space permits. |
| `ShowTicks` | bool | false | Show a sampled scale of at most 128 marks. |
| `TickFrequency` | decimal | 10 | Visual interval independent of snapping. |
| `ReadOnly` | bool | false | Block user and accessibility edits. |

## Methods and behavior

Set bounds before the value. Moving a bound past its opposite moves both to
the new bound. Equal bounds disable input. Changes and frequency must be
positive. Angles must be finite. Start angles wrap modulo 360. Invalid
intervals and angles throw `ArgumentOutOfRangeException`.

Snapping starts at Minimum and includes Maximum even for a partial final step.
For 0–10 with step 3, the stops are 0, 3, 6, 9 and 10. At 9.5 the higher stop
wins. Full-circle endpoints share a position and retain distinct values.

Press inside the centered circle to capture without jumping. Each move uses
the shortest signed turn since the previous sample. For the angle example,
dragging clockwise from 359° to 1° moves 59 to about 61. Overshoot clamps
at the endpoint and reversing moves away immediately. The inner fifth of
the radius clears the angular reference until the next sample outside it.
The renderer uses the smaller client dimension and inherits theme and font
settings. No animation timer is required.

## Events

An effective change raises `ValueChanged`, including updates by binding or code.
Bindings see the change before the accessibility value notification and
the repaint request. An invalidation callback can start a new edit without
replaying the old change. A completed drag with a net change then raises `ValueCommitted` once. Each
effective key, wheel or accessibility edit commits immediately. Replacing
the value in a callback or interrupting a drag cancels the pending commit.
The latest applied value remains. A second contact on the same knob cancels
rotation. Moving focus to a sibling cancels the old drag and allows the sibling
to rotate. An unrelated button release does not finish a left-button drag.
Hiding, disabling, reparenting, changing geometry or losing capture cancels
the edit. A replacement press establishes its own origin. Use the UI thread for all changes.

## Designer compatibility

The Designer writes decimal settings as tagged values with invariant decimal
strings, preserving fractional zeros. Documents without these settings retain
their previous format. Older readers cannot open the new decimal kind.
Use a matching Designer and code generator when sharing these documents.

## Platform support

Windows exposes a slider with UI Automation RangeValue. The experimental
[Android host](../platforms/android.md) routes touch and semantic progress
actions. Hardware and screen reader behavior depend on the host.

## Designer support

Choose Knob in the toolbox. Enter decimals with an invariant point in the
Property Grid. The Designer stores exact decimal values and emits C# decimal
literals. Static preview does not connect application event handlers.

## Accessibility and practical considerations

Set an accessible name including units. Use arrows or +/− for steps, Page Up
and Page Down for larger moves, and Home and End for endpoints. Horizontal
arrows mirror in RTL layouts. Wheel direction changes one step per event.
Disabled and read-only controls still display programmatic updates.
Platform range metadata uses doubles, so very close decimal values may
share one advertised position. Use an exact decimal binding for precision.

## Related guides and API

- [TrackBar](track-bar.md) for linear integer input
- [NumericUpDown](numeric-up-down.md) for editable numeric input
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/develop/2.0.0/samples/ControlGallery/Panels/KnobPanel.cs)
- [API reference](<xref:ModernFormsNext.Knob>)
