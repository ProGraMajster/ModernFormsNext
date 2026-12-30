# Card

Use a Card for a compact summary, settings section or actionable item. Choose a
[Panel](panel.md) for a plain viewport and a [GroupBox](group-box.md) for a
caption in a frame. A Card can contain just your controls.

Type `ModernFormsNext.Card` in the `ModernFormsNext` assembly and NuGet package.
Inherits [ScrollableControl](scrollable-control.md).

## Quick start

These examples continue in one method with an existing Form on its UI thread.

```csharp
var card = form.Controls.Add(new Card { Width = 300, Height = 210 });
var body = card.Controls.Add(new Label {
    Text = "Three reports are available.", Dock = DockStyle.Fill, Multiline = true
});
```

## Configuration example

```csharp
card.Text = "Reports";
card.Subtitle = "Last seven days";
card.Variant = CardVariant.Elevated;
card.Style.Border.Radius = 14;
var action = card.Controls.Add(new Button { Text = "Archive", Dock = DockStyle.Bottom });
```

## Interaction example

```csharp
card.Interactive = true;
card.Command = new DelegateCommand(() => card.IsSelected = !card.IsSelected);
action.Click += (_, _) => body.Text = "Archived";
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Text` | string | empty | Optional wrapping title and default accessible name. |
| `Subtitle` | string | empty | Second wrapping line and default accessible description. Null clears it. |
| `LeadingImage` | SKBitmap? | null | Borrowed icon or image fitted into up to 40 logical pixels. |
| `Variant` | CardVariant | Outlined | Changing presets replaces outline width and shadow. Flat removes both. Elevated uses a shared shadow description. |
| `AutoScrollMinSize` | Size | empty | Optional logical minimum canvas including padding. Negative dimensions throw. |
| `Interactive` | bool | false | Enables keyboard focus, TabStop, hover and surface activation. |
| `IsSelected` | bool | false | Persistent visual and accessible selection independent of keyboard focus. |
| `Command` | ICommand? | null | Optional action for the interactive surface. |
| `CommandParameter` | object? | null | Borrowed argument evaluated again after Click. |

## Methods and behavior

The default outline is one logical pixel, radius ten and padding twelve on
each side. Set BackgroundBrush, Style.Border and Shadow after choosing a
variant. When changing raw style fields after layout, request layout and
invalidate the surface. The parent paints and clips the shadow. Allow space in
Margin. Only header artwork and text use the rounded header clip.

The header consumes no space when empty. The padded DisplayRectangle below it
drives docking and anchoring. Put Fill content first and a Bottom action or
action panel last. Explicit coordinates stay relative to the card. At narrow
widths, limit the AutoSize width with MaximumSize and allow vertical growth
inside a scrolling parent. For a fixed-height card enable AutoScroll to
reach a long heading even without children. The heading wraps again when the
vertical bar appears. A bottom action scrolls with the content. Set the Fill
child’s height or MinimumSize for its minimum scrollable body. AutoScrollMinSize
remains a caller-owned lower bound as the card resizes. In a TableLayoutPanel
choose a percent column to constrain the card to a narrow viewport.
RightToLeft moves the image to the right and aligns both lines to that edge.

Children belong to the ordinary Controls collection. Adding a control to
another container reparents it. Remove it before disposing or reusing it.
Disposing the card disposes attached children. Release a borrowed bitmap only
after clearing or replacing it. In a recycled template clear item-specific
commands, selection and content before binding the next item.

## Events

A passive surface leaves child input alone. On an interactive surface a left
click, touch tap, Enter, Space, accessible invoke or PerformClick checks
availability, raises Click, then rechecks the current command before execution.
A child button uses its own route. A command that cannot execute leaves child
actions usable. Nested activation and execution after detachment are suppressed.
Exceptions propagate and a failed Click prevents execution.

## Platform support

Windows and experimental Android share managed measurement, drawing, input
and command routing. Apply platform text scale through ThemeApplyOptions once,
separately from display density. See the [platform matrix](../platforms/android.md).

## Designer support

Choose Card under Containers. Edit Text, Subtitle, Variant and Interactive and
add ordinary child controls. The Designer stores supported values and child
order in .mfdesign and generates C#. Assign borrowed images, commands and
parameters at runtime. Preview does not execute commands.

## Accessibility and practical considerations

Display cards expose a group. Interactive cards expose a button and advertise
Invoke while available. Give child actions distinct names. Selection is explicit.
A visible window tracks high contrast and adds a foreground outline. Detached
previews use local styles and never query live window settings. No motion runs by default. Optional
StyleTransitions use the shared scheduler and reduced-motion policy.

## Related guides and API

- [Shadows and typography](../shadows-and-typography.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/develop/2.0.0/samples/ControlGallery/Panels/CardPanel.cs)
- [API reference](<xref:ModernFormsNext.Card>)
