# CheckBox

Represents an independent option. Three-state mode can represent an inherited or mixed value.

Type `ModernFormsNext.CheckBox` in the `ModernFormsNext` assembly and NuGet package.
Inherits [`Control`](control.md).

Each example is a continuation of the previous one in a method on the UI
thread, with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup)
for imports, ownership and startup.

## Quick start

```csharp
var control = form.Controls.Add(new CheckBox { Text = "Enable alerts" });
```

## Configuration example

```csharp
control.ThreeState = true;
```

## Interaction example

```csharp
control.CheckedChanged += (_, _) => Console.WriteLine($"Checked = {control.Checked}");
control.CheckStateChanged += (_, _) => form.Text = control.CheckState.ToString();

control.Checked = true;                       // Prints True and updates the title.
control.CheckState = CheckState.Indeterminate; // Only the title changes.
control.CheckState = CheckState.Indeterminate; // Neither handler runs.
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `ThreeState` | `bool` | false | Allows the indeterminate state during user cycling. |
| `AutoCheck` | `bool` | true | Updates state on activation. |
| `Checked` | `bool` | false | True for both Checked and Indeterminate. |
| `CheckState` | `CheckState` | Unchecked | The exact state, including Indeterminate. |

## Methods and behavior

Set `CheckState` on the UI thread to restore a mixed value, even in two-state mode.
Assigning `Checked = true` selects `CheckState.Checked`, so it clears a mixed
state while keeping the Boolean value true. Assigning false selects Unchecked.
A state change requests a repaint without requesting layout.

## Events

With `AutoCheck` enabled, a click or release of Space or Enter updates the
state before `Click`. In three-state mode the cycle is as follows.

| Transition | Events before `Click`, in order |
| --- | --- |
| Unchecked → Checked | `CheckedChanged`, `CheckStateChanged` |
| Checked → Indeterminate | `CheckStateChanged` |
| Indeterminate → Unchecked | `CheckedChanged`, `CheckStateChanged` |

Two-state activation toggles between Unchecked and Checked. It raises
`CheckedChanged` followed by `CheckStateChanged`. With `AutoCheck` disabled, activation still raises
`Click` and leaves the state alone. Programmatic changes follow the same
property event rules without raising `Click`. Assigning the current enum
value raises neither event.

## Platform support

The control logic and managed rendering are shared. Windows is the primary runtime. Android support is experimental. The platform matrix lists the qualified host, input and accessibility scenarios.
See the [platform matrix](../platforms/android.md) for Android release evidence.

## Designer support

Built-in data preview can use supported serializable properties. Wire application event handling and runtime state in code. Toolbox presence and editability follow the type and property metadata.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

Give the option a text label. After each `CheckStateChanged`, accessibility
clients receive `StateChange` then `ValueChange`. Indeterminate is exposed
as Mixed even though `Checked` is true.

## Related guides and API

- [Accessibility/semantic model](../accessibility/semantic-model.md)
- [Control fundamentals](control-fundamentals.md) and [shared accessibility](../accessibility/semantic-model.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/master/samples/ControlGallery/Panels/CheckBoxPanel.cs)
- [API reference](<xref:ModernFormsNext.CheckBox>)
