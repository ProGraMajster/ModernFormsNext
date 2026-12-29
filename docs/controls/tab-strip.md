# TabStrip

Displays tab headers independently of content. Use it when your application manages the active content region itself.

Type `ModernFormsNext.TabStrip` in the `ModernFormsNext` assembly and NuGet package.
Inherits [`Control`](control.md).

Each example is a continuation of the previous one in a method on the UI
thread, with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup)
for imports, ownership and startup.

## Quick start

```csharp
var control = form.Controls.Add(new TabStrip());
control.Tabs.Add(new TabStripItem("Output"));
```

## Configuration example

```csharp
control.Tabs.Add(new TabStripItem("Errors"));
control.SelectedIndex = 0;
```

## Interaction example

```csharp
control.SelectedTabChanged += (_, _) => form.Text = control.SelectedTab?.Text ?? "Output";
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Tabs` | `TabStripItemCollection` | Empty | Header item collection. |
| `SelectedIndex` | `int` | -1 when empty | Selected header. |
| `ShowCloseButtons` | `bool` | false | Enables optional close affordances. |

## Methods and behavior

Add TabStripItem entries and update the associated content when SelectedTab changes. Apply close requests to the model you own.

The first insertion selects its header. Inserting or removing earlier headers
changes the index silently. Removing the active header selects its predecessor,
or the new first header when removing index zero. Replacement selects the new
header in that slot. These positional rules include disabled headers. Keyboard
navigation skips disabled headers. Clearing or removing the last header leaves
`SelectedIndex == -1` and `SelectedTab == null`. Setting either empty value
explicitly keeps selection empty across edits to a nonempty strip.

```csharp
var output = control.SelectedTab!;
control.Tabs.Insert(0, new TabStripItem("Log")); // Output moves to index 1.
control.Tabs.Remove(output); // Log becomes active.
control.Tabs.Clear(); // No selection.
control.Tabs.Add(output); // Output is active again.
```

Make edits on the UI thread. Structural edits align the focus index with
selection, clear header and close hover, and request layout and repaint.
Remove an item before moving it to another strip. Null items and items already
owned by a strip are rejected. Assigning the same item to its slot does nothing.
Detached items lose their parent and hit targets. Icons remain caller-owned.

## Events

SelectedTabChanged fires once per change of header identity, including replacement at the same index and deselection. Handlers see the updated collection and can change it again. TabCloseButtonClicked requests a close; the application owns the corresponding content.

## Platform support

The control logic and managed rendering are shared. Windows is the primary runtime. Android support is experimental. The platform matrix lists the qualified host, input and accessibility scenarios.
See the [platform matrix](../platforms/android.md) for Android release evidence.

## Designer support

Built-in data preview can use supported serializable properties. Wire application event handling and runtime state in code. Toolbox presence and editability follow the type and property metadata.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

Keep labels distinguishable, including for an icon-heavy strip. TabControl uses an implicit strip when it owns content.

## Related guides and API

- [Shadows and typography](../shadows-and-typography.md)
- [Control fundamentals](control-fundamentals.md) and [shared accessibility](../accessibility/semantic-model.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/master/samples/ControlGallery/Panels/TabStripPanel.cs)
- [API reference](<xref:ModernFormsNext.TabStrip>)
