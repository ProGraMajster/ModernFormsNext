# RadioButton

Selects one option from a group. Group related options under the same parent and use separate containers for unrelated groups.

Type `ModernFormsNext.RadioButton` in the `ModernFormsNext` assembly and NuGet package.
Inherits [`Control`](control.md).

Each example is a continuation of the previous one in a method on the UI
thread, with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup)
for imports, ownership and startup.

## Quick start

```csharp
var density = form.Controls.Add(new Panel { Width = 220, Height = 90 });
var compact = density.Controls.Add(new RadioButton { Text = "Compact", Checked = true });
```

## Configuration example

```csharp
// Restore a saved preference after constructing the default choice.
var roomy = new RadioButton { Text = "Roomy", Top = 32, Checked = true };
density.Controls.Add(roomy);
// roomy.Checked is true and compact.Checked is false.
```

## Interaction example

```csharp
void UpdateTitle()
{
    form.Text = compact.Checked ? "Compact" : "Roomy";
}

compact.CheckedChanged += (_, _) => { if (compact.Checked) UpdateTitle(); };
roomy.CheckedChanged += (_, _) => { if (roomy.Checked) UpdateTitle(); };
UpdateTitle();
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `AutoCheck` | `bool` | true | Selects this radio on activation. |
| `Checked` | `bool` | false | Marks the radio as selected. |

## Methods and behavior

The last checked option to join an immediate parent wins, even when inserted at
index zero. This applies to assigning `Parent`, adding controls in order with
`AddRange`, and moving a checked option between panels. A disabled sibling can
lose its selection. Nested panels form independent groups.

Adding an unchecked option or assigning the same parent leaves selection alone.
Setting `Parent = null` preserves the detached option’s value. Neither removal
nor setting `Checked = false` selects a replacement. Parent containers dispose
their children. Dispose a detached option if you no longer need it.

On the UI thread, a click or releasing Space or Enter on a focused option selects
it before `Click` when `AutoCheck` is enabled. Activating a selected option keeps
it selected. Setting `AutoCheck = false` still allows programmatic selection
and does not exempt an option from the group rule. Changing selection repaints
the glyph without requesting layout.

## Events

Each actual value change raises one synchronous `CheckedChanged`. On ordinary
selection the old option reports deselection first, then the new one reports
selection. An already checked arrival only causes the displaced sibling to report
a change, before the arrival’s `ParentChanged`. In the example the initializer
selected Roomy before it had a parent, so call `UpdateTitle()` once after wiring
the handlers. A handler can move an option or select a different sibling.
Read the current state after nested notifications return.

## Platform support

The control logic and managed rendering are shared. Windows is the primary runtime. Android support is experimental. The platform matrix lists the qualified host, input and accessibility scenarios.
See the [platform matrix](../platforms/android.md) for Android release evidence.

## Designer support

Built-in data preview can use supported serializable properties. Wire application event handling and runtime state in code. Toolbox presence and editability follow the type and property metadata.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

The selected option exposes both checked and selected states. State and value
notifications follow `CheckedChanged`. Give each radio button a distinct label and test tab order against the surrounding group.

## Related guides and API

- [Accessibility/semantic model](../accessibility/semantic-model.md)
- [Control fundamentals](control-fundamentals.md) and [shared accessibility](../accessibility/semantic-model.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/master/samples/ControlGallery/Panels/RadioButtonPanel.cs)
- [API reference](<xref:ModernFormsNext.RadioButton>)
