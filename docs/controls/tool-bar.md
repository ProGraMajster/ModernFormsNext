# ToolBar

Displays managed MenuItem actions in a toolbar. Use command sources to keep availability shared across toolbar and shortcut entry points.

Type `ModernFormsNext.ToolBar` in the `ModernFormsNext` assembly and NuGet package.
Inherits `MenuBase`.

Each example is a continuation of the previous one in a method on the UI
thread, with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup)
for imports, ownership and startup.

## Quick start

```csharp
var control = form.Controls.Add(new ToolBar());
var refresh = new MenuItem("Refresh");
control.Items.Add(refresh);
```

## Configuration example

```csharp
control.Dock = DockStyle.Top;
control.AllowOverflow = true;
control.OverflowText = "More commands"; // Use a localized resource in the application.
refresh.OverflowPriority = int.MaxValue;
control.Items.Add(new MenuSeparatorItem());
for (int i = 1; i <= 10; i++)
    control.Items.Add($"Document {i}").OverflowPriority = -i;
var export = control.Items.Add("Export");
export.Items.Add("PDF", onClick: (_, _) => form.Text = "Export PDF");
```

## Interaction example

```csharp
refresh.Click += (_, _) => form.Text = "Refresh requested";
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `AllowOverflow` | `bool` | `false` | Move commands into More when their measured widths exceed the client width. |
| `OverflowText` | `string` | `"More"` | Localized caption, tooltip and accessible name. Null or whitespace resets the default. |
| `Items` | `MenuItemCollection` | Empty | Commands and optional drop-down entries. |
| `Style` | `ControlStyle` | Per-instance | Controls bar presentation. |

## Methods and behavior

Add items through Items. An item with child items participates in the drop-down behavior inherited from MenuBase.

### Resize and priority

Narrow the window until More appears. The bar reserves space for the button,
then moves lower `MenuItem.OverflowPriority` values first. The full integer
range is supported. Zero is the default. Later items move first on ties.
The original order is preserved on both surfaces, with one separator between
surviving groups. At extremely small widths even a command pinned with
`int.MaxValue` moves into More. The button uses all remaining space and
shows an ellipsis when its label cannot fit. A zero-width control has no
pointer target.

Set properties and change collections on the UI thread. Font, DPI, icons,
padding, labels and submenu indicators affect the measured device width.
A default-height bar grows with its font. Explicit heights and vertically
stretched layouts remain under application control. Layout changes dismiss
the popup. The next paint or hit test uses the new layout. In right-to-left
layouts the strip starts at the right edge.

`Items` remains the owning collection. `GetItemAtLocation` uses device
coordinates and can return the presentation-only More button. Its children
are a read-only view. Edit the original items. A hidden command has empty
bounds until its menu opens. The popup borrows the same objects, so checked
state, enabled state, parameters, explicit targets and tooltips follow them.
Removing an item leaves it reusable. Disposing the bar releases the remaining
items and popup windows. Shared commands and images remain caller-owned.

### Short displays

When the platform constrains popup height, the overflow menu and nested
submenus display one page of complete rows at a time. Use the arrows at
the top and bottom or the mouse wheel to change pages. Keyboard navigation
reveals the selected command automatically. Accessibility clients can call
`ScrollIntoView` for an offscreen command while its menu is open. Commands
on other pages have empty bounds. Page changes dismiss child menus and
cancel pending pointer presses. At 320 × 240 with enlarged text, use the
bottom arrow repeatedly to reach Export. Horizontal margins shrink if
needed to preserve a usable row.

## Events

Handle the item's Click or configure its Command. Do not rely on the parent Control.Click to identify a toolbar command.

## Platform support

The control logic and managed rendering are shared. Windows is the primary runtime. Android support is experimental. The platform matrix lists the qualified host, input and accessibility scenarios.
See the [platform matrix](../platforms/android.md) for Android release evidence.

## Designer support

The Layout category exposes `AllowOverflow`. Configure individual command priorities in code. Built-in data preview can use supported serializable properties. Wire application event handling and runtime state in code. Toolbox presence and editability follow the type and property metadata.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

With overflow enabled, focus the bar and use Left and Right, Home or End to
choose a command. Enter or Space invokes it or opens its menu. Use Up and
Down within menus, Right to enter a submenu and Left to return (reversed in
RTL). Escape dismisses the menus. Modified key gestures remain available to
the normal input bindings. Accessibility clients can expand More and invoke
its children. Each action occurs once in the logical tree.

Give image-only items meaningful labels and offer keyboard access through shortcuts where appropriate.

## Related guides and API

- [Commands](../commands.md)
- [Control fundamentals](control-fundamentals.md) and [shared accessibility](../accessibility/semantic-model.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/master/samples/ControlGallery/Panels/ToolBarPanel.cs)
- [API reference](<xref:ModernFormsNext.ToolBar>)
