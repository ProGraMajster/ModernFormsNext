# NumericUpDown

Edits a bounded decimal value using an embedded text field and step buttons. Use commit notifications when the distinction between typing and accepting matters.

Type `ModernFormsNext.NumericUpDown` in the `ModernFormsNext` assembly and NuGet package.
Inherits [`Control`](control.md).

Each example is a continuation of the previous one in a method on the UI
thread, with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup)
for imports, ownership and startup.

## Quick start

```csharp
var control = form.Controls.Add(new NumericUpDown());
```

## Configuration example

```csharp
control.Minimum = -100;
control.Maximum = 100;
control.DecimalPlaces = 2;
control.Value = 12m;
```

## Interaction example

```csharp
control.ValueChanged += (_, _) => form.Text = $"Editing {control.Value}";
control.ValueCommitted += (_, _) => form.Text = $"Quantity {control.Value}";
```

Focus the editor, press Ctrl+A, type `-5` and press Enter. The sign alone
leaves `Value` at 12. Typing `5` changes it to -5. Enter commits and displays
`-5.00` in en-US or `-5,00` in pl-PL. To try this in ControlGallery, use the
editable decimal field next to the read-only field on the NumericUpDown panel.

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Increment` | `decimal` | 1 | Amount added or subtracted by the step actions. |
| `DecimalPlaces` | `int` | 0 | Digits shown after the decimal separator. |
| `Minimum` | `decimal` | 0 | Inclusive lower bound. Set below zero to allow a leading minus sign. |
| `Maximum` | `decimal` | 100 | Inclusive upper bound. |
| `AllowDecimalValues` | `bool` | false | A positive `DecimalPlaces` enables this. Turning it off resets the precision to zero. |
| `AllowManualEdit` | `bool` | true | Set to false to block typing while retaining spinner actions. |
| `ReadOnly` | `bool` | false | Set to true to block typing while retaining spinner actions. |
| `Value` | `decimal` | 0 | Current numeric value. |

## Methods and behavior

UpButton() and DownButton() apply a step respecting the range and edit contract. Set the bounds before setting Value.

Keyboard input uses the current culture. Home followed by `-` makes a positive
number negative when the range permits it. The filter checks what remains
outside the selection, in either selection direction. Select the sign or the
decimal separator and type it again to move the caret just past it. A second
sign or separator is rejected without consuming the selection. The keyboard
filter accepts single-character signs and decimal separators. The separator
requires decimal values and 1–28 decimal places.

## Events

While typing, each parseable edit updates `Value` after rounding midpoint ties
away from zero and clamping to the inclusive range. `ValueChanged` fires only
when that edit changes the effective value. Enter or loss of editor selection
formats a valid value and raises `ValueCommitted` even if the value was already
current. Invalid text reverts to the current value without a commit. Escape
also restores the current value, which may already include earlier edits.

## Platform support

The control logic and managed rendering are shared. Windows is the primary runtime. Android support is experimental. The platform matrix lists the qualified host, input and accessibility scenarios.
See the [platform matrix](../platforms/android.md) for Android release evidence.

## Designer support

Built-in data preview can use supported serializable properties. Wire application event handling and runtime state in code. Toolbox presence and editability follow the type and property metadata.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

The editor inherits the effective typography of its owner. The native adapters expose a numeric range/stepper and its logical parts. Verify value announcement on the intended host.

## Related guides and API

- [Accessibility/current controls](../accessibility/current-controls.md)
- [Control fundamentals](control-fundamentals.md) and [shared accessibility](../accessibility/semantic-model.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/master/samples/ControlGallery/Panels/NumericUpDownPanel.cs)
- [API reference](<xref:ModernFormsNext.NumericUpDown>)
