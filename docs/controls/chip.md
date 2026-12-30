# Chip

Type `ModernFormsNext.Chip` in the `ModernFormsNext` package inherits [Control](control.md).
A passive tag, action button, choice or filter can have a separate trailing remove button.
Use all examples on the UI thread in a method with a `Form form`, following the
[example setup](control-fundamentals.md#example-setup).

## Quick start

```csharp
var tag = form.Controls.Add(new Chip { Text = "Assigned to me", Width = 220 });
```

## Configuration example

```csharp
tag.Kind = ChipKind.Filter;
tag.Removable = true;
tag.StyleChecked.BackgroundColor = SKColors.DarkSlateBlue;
tag.StyleError.Border.Color = SKColors.OrangeRed;
```

## Interaction example

```csharp
tag.Removing += (_, e) => e.Cancel = tag.Checked;
tag.RemovalRequested += (_, _) => tag.Visible = false;
tag.CheckedChanged += (_, _) => form.Text = tag.Checked ? "Filtered" : "All";
```

## Properties

| Property | Default | Meaning |
| --- | --- | --- |
| `Kind` | Passive | Action runs a command, Choice selects, Filter toggles. |
| `Checked` | false | Requests selection subject to group policy. |
| `ShowCheck` | true | Reserves a leading check slot for choices and filters. |
| `Removable` | false | Shows a separate trailing button and enables Delete. |
| `RemoveText` | Remove | Localizable nonblank prefix for the accessible close name. |
| `HasError` | false | Shows the validation style at rest. |
| `Key` | generated | Nonblank ordinal identity. Set before adding to a group. |
| `Icon` | null | Borrowed bitmap or avatar. The caller disposes it after use. |
| `Content` | null | A fresh owned IChipContent paints the clipped label slot in device pixels. |

## Methods and behavior

Keep Text meaningful even with custom content. The framework measures it and exposes it
to accessibility. Replacing Content disposes the previous renderer. Assign null to
restore ordinary text or clear Icon and Command. Use a fresh chip for factory defaults.
Set Kind back to Passive to clear a choice or filter. Clear HasError after validation.
Configure Style, StyleHover, StylePressed, StyleFocused, StyleDisabled, StyleError and
StyleChecked independently. At rest error takes precedence over checked. Interaction
priority is disabled, pressed, hover, focus, then rest. Invalidate after live style edits.
Passive text has no Tab stop or focus action. Its close button remains reachable.
Below 80 logical pixels each target gets half the width, rounded toward the active body
or toward close for passive text. A zero-area part cannot be activated. Use a group
to preserve at least 40 logical pixels per target and ellipsize long text.

## Events

- Action activation checks availability, raises Invoking, then Click and executes the
  current admitted command. Cancel Invoking to stop the sequence. Command and
  CommandParameter are borrowed. Replacement or detachment during Click retires the
  previous activation. Exceptions propagate. AsyncCommand manages its own progress.
- A choice or filter raises CheckedChanging, then the same event on any displaced
  selection. A veto prevents the entire change. CheckedChanged follows the committed
  state, displaced entries first. Required repairs bypass cancellation.
- RequestRemoval raises Removing, then RemovalRequested unless canceled. A manual
  group detaches the chip after the callback. The application owns detached chips
  and must dispose or reuse them. A standalone or bound chip stays until the owner
  acts. Neither close nor Delete enters the body action path. Reentrant activation
  of the same action is rejected.

## Platform support

Windows uses shared Skia rendering and UI Automation. Experimental Android uses the
managed window surface and accessibility bridge. Injected DPI changes and managed
input tests do not establish physical monitor, Android device or TalkBack behavior.

## Designer support

Set Text, Kind, Removable, RemoveText, ShowCheck and HasError in the property grid.
Set runtime selection after Kind and group policy. Supply keys, commands, images,
custom renderers, state overrides and callbacks in C#.

## Accessibility and practical considerations

The body exposes text, button Invoke, radio Select or checkbox Toggle according to Kind.
Tab reaches the remove button separately. Space or Enter activates the focused part.
Delete requests removal. Localize RemoveText and Text together. RTL moves close to the left.

## Related guides and API

- [ChipGroup](chip-group.md) and [Chip API](<xref:ModernFormsNext.Chip>)
- [ControlGallery Chips panel](https://github.com/ProGraMajster/ModernFormsNext/blob/develop/2.0.0/samples/ControlGallery/Panels/ChipPanel.cs)
