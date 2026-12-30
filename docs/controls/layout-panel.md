# LayoutPanel

Switch how existing children are arranged while preserving their bindings, TabIndex,
ownership and focus. Every child remains in the control tree.

Type `ModernFormsNext.LayoutPanel` in the `ModernFormsNext` assembly and NuGet package.
Inherits [Panel](panel.md). Run the examples in sequence on the UI thread with
an existing `Form form` as in [example setup](control-fundamentals.md#example-setup).

## Quick start

```csharp
var tiles = form.Controls.Add(new LayoutPanel { Dock = DockStyle.Fill, AutoScroll = true });
var first = tiles.Controls.Add(new Button { Text = "Featured", Tag = true });
tiles.Controls.Add(new Button { Text = "More" });
```

## Configuration example

```csharp
tiles.Padding = new Padding(12);
tiles.Spacing = 8;
first.AutoSize = true;
```

## Interaction example

```csharp
first.Click += (_, _) => tiles.Spacing = tiles.Spacing == 8 ? 16 : 8;
```

In ControlGallery, open **LayoutPanel**, use **Switch layout** and change
**Spacing** in each mode. The [featured tiles implementation](https://github.com/ProGraMajster/ModernFormsNext/blob/develop/2.0.0/samples/ControlGallery/Panels/LayoutPanelPanel.cs)
shows the complete external strategy, including preferred child measurement and a
full-width lead tile selected by its Tag.

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Strategy` | `PanelLayoutStrategy?` | null | Built-in vertical stack. Assign an application strategy to replace it. |
| `Spacing` | `int` | 0 | Nonnegative logical gap. Custom strategies can read it through the context. |

## Methods and behavior

Derive from `ModernFormsNext.Layout.PanelLayoutStrategy`. Override both methods.
Each receives a fresh `PanelLayoutContext`. Access participants by index from
zero through `Count - 1`. Hidden children and implicit scrollbars are excluded.

* `Measure` returns desired content size for AutoSize. Zero on a proposed axis
  means unconstrained. A positive constraint exhausted by padding leaves one
  logical pixel. Use `context.Measure(child, availableSize)` to query preferred
  size. The stack uses authored sizes for children with AutoSize off.
* `Arrange` receives the actual available content size, which can be zero.
  Call `context.Arrange(child, bounds)` once per participant. Arrangement can
  run independently of measurement. The panel honors minimum and maximum sizes,
  mirrors leading offsets in RTL and adds padding and scroll offsets. It publishes
  the extent of the arranged rectangles and reflows when scrollbars change the viewport.
  All coordinates and dimensions must be nonnegative logical integers whose edges
  and padded totals fit in Int32. Dock, Anchor and margins do not position stack
  children. A strategy may explicitly consume margins or other child metadata.
* Contexts expire on callback return and release child references after internal
  placement. If a child measurement hides, moves or disposes a later sibling,
  the panel discards that snapshot and retries with the current participants.
  A control from another panel is still an invalid argument. Invalid dimensions and ineligible children
  throw argument exceptions. Overflow, duplicate or missing placements and
  recursive measurement fail before applying staged bounds. Do not mutate live
  bounds or retain contexts. Bounds events raised during application are ordinary
  control events and cannot be rolled back.
* Replacement detaches the old invalidation handler. The application owns its
  strategies and disposes any resources after detachment. A change during a
  callback discards pending results and retries. After eight unsuccessful passes
  the panel throws InvalidOperationException. If a callback throws, its strategy
  stays installed. Set `tiles.Strategy = null` to restore the stack, or correct the
  callback and call `tiles.PerformLayout()`. Neither recovery requires reparenting.

## Events

The normal Layout event precedes arrangement. Call protected `InvalidateLayout()`
on the UI thread after changing a strategy setting. Layout may run synchronously.
When multiple panels share a strategy, each receives the request in subscription
order even if another fails. The first exception propagates after notification.
Batch changes with SuspendLayout and ResumeLayout. A Tag change alone needs an
explicit layout request.

## Platform support

Windows and experimental Android share logical units. Test text scaling separately
from display density. Use a virtualizing items control for large data sets.

## Designer support

Spacing and ordered children round-trip as authored data. The safe preview uses
the built-in stack. Install custom strategies in application code after initialization.
The preview ignores runtime strategy metadata.

## Accessibility and practical considerations

Give children meaningful names and a deliberate tab order. Mirroring changes
geometry without reversing traversal. Provide a keyboard action for every touch
target and allow space for larger text.

## Related guides and API

- [Right-to-left layout](../right-to-left-layout.md)
- [LayoutPanel](<xref:ModernFormsNext.LayoutPanel>)
- [PanelLayoutStrategy](<xref:ModernFormsNext.Layout.PanelLayoutStrategy>)
- [PanelLayoutContext](<xref:ModernFormsNext.Layout.PanelLayoutContext>)
