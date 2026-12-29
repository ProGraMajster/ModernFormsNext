# NavigationPane

Displays a flat list of navigation choices with images. The application updates the active content in response to selection.

Type `ModernFormsNext.NavigationPane` in the `ModernFormsNext` assembly and NuGet package.
Inherits [`Control`](control.md).

Each example is a continuation of the previous one in a method on the UI
thread, with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup)
for imports, ownership and startup.

## Quick start

```csharp
var control = form.Controls.Add(new NavigationPane { AccessibleName = "Sections" });
control.SelectedItemChanged += (_, _) =>
    form.Text = control.SelectedItem?.Text ?? "Choose a section";
```

## Configuration example

```csharp
control.Width = 180;
control.Dock = DockStyle.Left;
var icon = new SKBitmap(16, 16);
form.Disposed += (_, _) => icon.Dispose();
var reports = control.Items.Add(new NavigationPaneItem(icon, "Reports"));
var orders = control.Items.Add(new NavigationPaneItem(icon, "Orders"));
control.SelectedItem = orders;
```

## Interaction example

```csharp
control.Items.RemoveAt(0); // Orders moves to index 0. No event.
control.Items[0] = new NavigationPaneItem(icon, "Archive"); // One event updates the title.
control.Items.RemoveAt(0); // SelectedItem is null and SelectedIndex is -1.
control.Items.Add(reports); // A detached choice can be used again.
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Items` | `NavigationPaneItemCollection` | Empty | Pane choices. |
| `SelectedIndex` | `int` | -1 | Index of the selected item. |
| `SelectedItem` | `NavigationPaneItem` | null | Current item. |

## Methods and behavior

Edit the collection on the UI thread. Adding to an empty pane selects the first
item. Set `SelectedItem` to null or `SelectedIndex` to -1 to deselect. Other
out-of-range indexes throw `ArgumentOutOfRangeException`. Assigning a nonmember
to `SelectedItem` throws `ArgumentException`.

| Edit | Selection and focus cue |
| --- | --- |
| Insert or remove before the selected choice | Follow the same object to its new index. |
| Replace the selected choice | Select the replacement at the same index. |
| Remove the selected choice | Select its predecessor, or the new first choice when removing index zero. |
| Remove the last choice or call `Clear()` | Clear selection and hover. |
| Edit a nonempty pane with no selection | Keep it deselected. |

A disabled choice ignores clicks. Programmatic selection and the positional
fallback can still select it. Hover follows a shifted item and clears when that
item leaves. The pane refreshes item bounds before the next hit test or paint.

An item has one owner. Inserting or replacing with a null item throws
`ArgumentNullException`. Reusing an attached item throws `ArgumentException`,
except that assigning it to its own slot does nothing. Removal, replacement and
clearing set the departing item's `Parent` to null. The application retains
ownership of its images and must keep them alive while displayed.

In ControlGallery, open NavigationPane, click the third icon, then choose
**Remove selected**. The highlight and label move to New folder. Remove all
choices and use **Reset folders** to restore the first selection.

## Events

Subscribe before adding the first item to observe automatic selection.
`SelectedItemChanged` runs synchronously once per change of object identity,
including selection and deselection. Ownership, indexes and the focus cue are
updated before the event. A handler can edit the collection again, causing a
nested event for each further change. Repaint is requested after notification.
The application manages the destination content.

## Platform support

The control logic and managed rendering are shared. Windows is the primary runtime. Android support is experimental. The platform matrix lists the qualified host, input and accessibility scenarios.
See the [platform matrix](../platforms/android.md) for Android release evidence.

## Designer support

Built-in data preview can use supported serializable properties. Wire application event handling and runtime state in code. Toolbox presence and editability follow the type and property metadata.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

Give the pane an accessible name and expose the current destination in the host.
The pane uses standard control focus and does not expose individual item peers.
Tab moves focus between controls. Bind application shortcuts through `KeyDown`
and assign a valid index if keyboard choice navigation is needed.

## Related guides and API

- [Pages and navigation](../pages-and-navigation.md)
- [Control fundamentals](control-fundamentals.md) and [shared accessibility](../accessibility/semantic-model.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/master/samples/ControlGallery/Panels/NavigationPanePanel.cs)
- [API reference](<xref:ModernFormsNext.NavigationPane>)
