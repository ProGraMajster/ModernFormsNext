# StatusBar

Show one line of status text or opt into independent sections for state, progress and actions.

Type `ModernFormsNext.StatusBar` in the `ModernFormsNext` assembly and NuGet package.
Inherits [`Control`](control.md).

Each example is a continuation of the previous one in a method on the UI
thread, with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup)
for imports, ownership and startup.

## Quick start

```csharp
var control = form.Controls.Add(new StatusBar { Text = "Ready" });
```

## Configuration example

```csharp
control.AccessibleName = "Document status";
control.Items.Add(new StatusBarItem("state") { Text = "Ready", Priority = 100, MinimumWidth = 60 });
var activity = new StatusBarItem("activity") {
    Text = "Indexing", Progress = 35, Alignment = StatusBarAlignment.Center,
    Stretch = true, MinimumWidth = 96, MaximumWidth = 180, Priority = 60
};
control.Items.Add(activity);
control.Items.Add(new StatusBarItem("branch") {
    Text = "main", Alignment = StatusBarAlignment.End, Priority = 20
});
control.Items.Add(new StatusBarItem("encoding") {
    Text = "UTF-8", Alignment = StatusBarAlignment.End, MinimumWidth = 60
});
var zoom = new StatusBarItem("zoom") {
    Text = "100%", ToolTipText = "Increase zoom", Alignment = StatusBarAlignment.End,
    MinimumWidth = 56, Priority = 80
};
control.Items.Add(zoom);
```

## Interaction example

```csharp
zoom.Command = new DelegateCommand(() => zoom.Text = "125%");
activity.Progress = 70;
control.Text = "Connected"; // Displayed again after control.Items.Clear().
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Dock` | `DockStyle` | Bottom | Default layout position. |
| `Text` | `string` | Empty | Original one-line message when the collection is empty. |
| `Items` | `StatusBarItemCollection` | Empty | Ordered, independently mutable sections. |
| `ShowOverflow` | `bool` | True | Offer a menu for collapsed entries. |
| `ItemDefinitions` | `string` | Empty | Designer JSON for the complete list. |

## Methods and behavior

Reading `Items` leaves the legacy text, default bottom docking, 25-pixel logical height and padding of three intact. Adding any entry starts item mode. Hiding all entries leaves a blank strip. Clearing the collection restores the latest `Text`.

Give each item a unique nonblank, case-sensitive ID. The synthetic overflow button reserves `More`. Mutate on the UI thread. One bar owns each attached item. Removing or replacing an entry detaches its command subscription and permits reuse. Disposing the bar disposes attached items. The caller retains ownership of images, commands, parameters and targets. Keep borrowed bitmaps alive while assigned. Use `Separator = true` with a narrow minimum and width for a divider.

Widths are logical pixels in the range 1–65535. Minimum, preferred and maximum default to 32, 80 and 4096. Setting a limit past the other moves the other limit with it. Captions use one clipped line with ellipsis and do not change the width. A nullable percentage from 0 through 100 draws a progress strip with the framework progress renderer. Null removes it.

1. Admit visible entries by descending priority, preserving collection order for ties. Stop at the first minimum that cannot fit. Reserve up to 24 logical pixels for More if needed, evicting the lowest retained entries first. With no drawable area there is no hit target.
2. Grant preferred widths in priority order, then share remaining space among stretching entries up to their maximums. Integer remainders go to later entries after smaller capacities have been satisfied.
3. Place each group in collection order. Start and end attach to the strip edges. Center uses the strip midpoint and shifts just enough to avoid overlap. RTL mirrors the result. At 160 logical pixels the example retains Ready and zoom and moves the other three entries to More.

More opens a framework context menu on a form. Previous and Next move through pages of eight entries. Set `OverflowText`, `PreviousPageText` and `NextPageText` to localize the button tooltip, accessible name and navigation captions. A change dismisses the open menu. Protected, hidden or inaccessible ancestry suppresses popup content and logical peers. Set `ShowOverflow = false` to hide collapsed entries until the window grows. Keep essential actions reachable elsewhere in hosts without popup support.

## Events

An enabled item with a Click handler or command is actionable. Separators and plain messages are read-only. Activation checks availability, raises Click, then checks the current command and parameter again. A removed item cannot finish a pending activation. Routed commands start at the status bar unless a target in its tree is supplied. Changes to the caption or percentage reuse layout. Inherited TextChanged still observes fallback updates.

## Platform support

The control logic and managed rendering are shared. Windows is the primary runtime. Android support is experimental. The platform matrix lists the qualified host, input and accessibility scenarios.
See the [platform matrix](../platforms/android.md) for Android release evidence.

## Designer support

Edit `ItemDefinitions` in the property grid. For example, `[{"Id":"state","Text":"Ready"},{"Id":"zoom","Text":"100%","Alignment":"End"}]` defines two sections. Each object uses the public item property names. Invalid input is rejected by the setter before replacing entries. Assigning the entire array detaches previous entries. The generated C# sets the same string. Wire images, events and commands after initialization because this format excludes runtime objects.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

Use short captions and set the bar’s AccessibleName. Each displayed entry has its own logical peer with the item ID, caption and role. Progress reports a read-only range. A tooltip provides extra help. Use Left, Right, Home and End to navigate actions, then Enter or Space to activate. In More, use Up and Down, Enter or Space, and Escape to dismiss. A larger text scale can clip captions within the fixed height. Increase the bar height and item widths for longer labels and keep a second route to important failures.

## Related guides and API

- [Control fundamentals](control-fundamentals.md)
- [Control fundamentals](control-fundamentals.md) and [shared accessibility](../accessibility/semantic-model.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/master/samples/ControlGallery/Panels/StatusBarPanel.cs)
- [API reference](<xref:ModernFormsNext.StatusBar>)
