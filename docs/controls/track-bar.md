# TrackBar

Selects a bounded integer using a movable slider. Use it for a relative setting such as zoom or volume.

Type `ModernFormsNext.TrackBar` in the `ModernFormsNext` assembly and NuGet package.
Inherits [`Control`](control.md).

Each example is a continuation of the previous one in a method on the UI
thread, with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup)
for imports, ownership and startup.

## Quick start

```csharp
var control = form.Controls.Add(new TrackBar { AccessibleName = "Zoom" });
```

## Configuration example

```csharp
control.Maximum = 20;
control.TickFrequency = 5;
control.SnapToTicks = true;
```

## Interaction example

```csharp
control.ValueChanged += (_, _) => form.Text = $"Zoom {control.Value}";
```

## Large ranges

```csharp
control.SnapToTicks = false;
control.Maximum = int.MaxValue;
control.SmallChange = 2;
control.Value = int.MaxValue - 1;
```

With focus on this horizontal slider, press Right or roll the wheel up.
The value reaches `int.MaxValue`. Repeating the action leaves it there.
Set `Minimum` to `int.MinValue` to use the full signed range. Moving left
or rolling down stops at that lower bound.

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Minimum` | `int` | 0 | Smallest value. |
| `Maximum` | `int` | 10 | Largest value for a new control. |
| `Value` | `int` | 0 | Current position. |
| `SnapToTicks` | `bool` | false | Optionally discretizes movement to the tick interval. |
| `SmallChange` | `int` | 1 | Arrow and wheel step in value units. |
| `LargeChange` | `int` | 5 | Page Up and Page Down step in value units. |
| `TickFrequency` | `int` | 1 | Positive tick spacing from Minimum. |
| `TickStyle` | `TickStyle` | BottomRight | Sides on which ticks appear. |
| `Orientation` | `Orientation` | Horizontal | Values increase rightward or upward. |

## Methods and behavior

Set the bounds before assigning `Value`. Inverted bounds, values outside the
range, negative steps and nonpositive tick frequencies throw
`ArgumentOutOfRangeException`. A zero step disables that adjustment.
Home and End select the endpoints.

When snapping is enabled, each nonzero key or wheel step moves one tick.
For example, the ticks from 0 to 10 at frequency 4 are 0, 4, 8 and 10.
Stepping back from 10 selects 8. Assignments and pointer input preserve
the endpoints and round interior offsets to the nearest multiple of the
frequency (ties use the even tick index), then clamp to the range.

Dragging maps the available pixels to rounded offsets from the minimum.
Many values can share a pixel. The renderer draws each tick position once
per enabled side, including the final position even for a short interval.
Resize the control to spread out dense marks. Snapping works even with
`TickStyle.None`. Changing the value repaints without resizing the control.

## Events

Input and direct `Value` assignments store the new value before raising
`Scroll` and then `ValueChanged`. Both use `EventArgs.Empty`. Read `Value`
in the handler. Adjustments caused by narrowing the range, enabling snapping
or changing the frequency raise only `ValueChanged`. An unchanged effective
value raises neither event. At a limit the wheel can scroll a parent.

## Platform support

The control logic and managed rendering are shared. Windows is the primary runtime. Android support is experimental. The platform matrix lists the qualified host, input and accessibility scenarios.
See the [platform matrix](../platforms/android.md) for Android release evidence.

## Designer support

Built-in data preview can use supported serializable properties. Wire application event handling and runtime state in code. Toolbox presence and editability follow the type and property metadata.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

Keep its name and associated value legible when the tick marks are sparse.

## Related guides and API

- [Accessibility/semantic model](../accessibility/semantic-model.md)
- [Control fundamentals](control-fundamentals.md) and [shared accessibility](../accessibility/semantic-model.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/master/samples/ControlGallery/Panels/TrackBarPanel.cs)
- [API reference](<xref:ModernFormsNext.TrackBar>)
