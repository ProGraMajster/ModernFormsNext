# Divider

Separate settings sections with a plain rule, an inline heading or an action.

Type `ModernFormsNext.Divider` in the `ModernFormsNext` assembly and NuGet package.
Inherits [Control](control.md). The examples run in sequence on the UI thread with an existing
`Form form`. See [example setup](control-fundamentals.md#example-setup).

## Quick start

```csharp
var section = form.Controls.Add(new Divider {
    Bounds = new Rectangle(12, 16, 320, 48), Text = "Network"
});
```

## Configuration example

```csharp
section.RuleBrush = new SolidColorBrush(SKColors.Teal);
section.DashStyle = DividerDashStyle.Dash;
section.Inset = 8;
section.Offset = .25;
section.Wrap = true;
```

## Interaction example

```csharp
var action = new Button { Text = "Connect", Size = new Size(120, 36) };
section.AccessibleName = "Network";
section.Content = action;
action.Click += (_, _) => {
    section.Text = "Connecting";
    action.Visible = false;
};
```

The hidden action stays attached. The caption returns automatically. To reuse the button
elsewhere, set `section.Content = null` and add the detached button to its new parent.

## Properties

| Property | C# type | Initial value | Effect |
| --- | --- | --- | --- |
| `Orientation` | Orientation | Horizontal | Vertical keeps text upright. |
| `Thickness` | double | 0 | Hairline of one device pixel. Positive logical widths round to at least one pixel. |
| `RuleBrush` | Brush? | null | Current foreground by default. An explicit brush styles only the rule. |
| `DashStyle` | DividerDashStyle | Solid | Dash draws three widths then skips two. Dot alternates one on and one off. |
| `Inset` | int | 0 | Space at each end. |
| `DesiredLength` | int | 120 | Preferred length inside padding, including end insets. |
| `AutoSize` | bool | false | Requests the preferred size from the parent layout engine. |
| `Alignment` | DividerAlignment | Center | Near, Center or Far along the rule. |
| `Offset` | double | -1 | Use alignment at −1, or place a fraction from 0 to 1 of spare space before the caption. |
| `Gap` | int | 6 | Space between content and each remaining rule segment. |
| `Text` | string | empty | Inline caption. Whitespace alone leaves a continuous rule. |
| `Wrap` | bool | false | Enable multiline wrapping instead of single-line ellipsis. |
| `Image` | SKBitmap? | null | Borrowed icon before text, with four logical pixels between them. |
| `Content` | Control? | null | One hosted child. A visible child replaces both text and icon. |

## Methods and behavior

Lengths use logical pixels. Inset, gap, desired length and thickness accept 0 through 65535.
Nonfinite or out-of-range numbers throw `ArgumentOutOfRangeException`. Undefined enum values
throw `InvalidEnumArgumentException`. Validation precedes mutation. Restore defaults by
assigning the values above, including −1 to resume alignment and null to resume theme coloring.

The initial size is 120 by 24. Fixed bounds use the available length. In AutoSize layouts,
`GetPreferredSize` reserves the larger of the desired length and the content plus gaps and
insets. For wrapping, constrain the width. A narrow host clips oversized content, keeps
the caption inside its padded bounds and omits exhausted segments. A fixed child recovers
its authored size when space returns. A slot with no width or height hides the child from
input and accessibility and retires its focus. Expanding preserves the child’s local visibility
and tab selection without reclaiming focus. Each dash pattern starts at its segment's low coordinate.
Horizontal Near and fractional offsets mirror in right-to-left layouts. Vertical Near is always top.

## Events

Use the owning UI thread. Text changes request layout and repaint before `TextChanged`.
Changing content removes the previous child first, retiring its focus, then adds the new child.
`ControlRemoved` sees the empty slot and `ControlAdded` sees the new child. Parent changes use
ordinary Control events. Reassigning the same child does nothing. A second direct addition or
nested collection mutation throws `InvalidOperationException`. Observer exceptions propagate
without rollback. Inspect `Content` for the resulting assignment. A cycle or disposed candidate
is rejected before detaching the existing child.

A change to the default accessible projection through AccessibleName, caption, child visibility,
replacement or slot collapse requests a parent accessibility reorder. Listeners should read
the current tree on notification. A replacement can publish the intermediate empty slot.

The divider disposes an attached child. Detached controls belong to their new owner or caller.
Brush and image lifetimes remain with the caller. Brush changes invalidate painting. Invalidate
after editing a bitmap and detach it before disposal.

## Platform support

Windows is primary. The native test uses an owned HWND with injected 100% and 225% DPI
messages and an external UI Automation client. This does not exercise physical monitor changes.
The experimental [Android backend](../platforms/android.md) has a managed density, text scale,
touch and accessibility scenario. Physical devices, TalkBack and device GPU output require
separate checks. A transformed or resampled surface can rescale the final raster.

## Designer support

The [Designer](../visual-studio-designer-host.md) stores Text, AutoSize, Orientation, Alignment,
Offset, Inset, Gap, DesiredLength, Thickness, DashStyle and Wrap as scalar properties.
Use Reset for properties with default metadata. Assign Content, Image and RuleBrush in C#.

## Accessibility and practical considerations

The default decorative rule has no tab stop or active accessibility entry. Supply a caption
or AccessibleName for a header. Give an icon-only heading an explicit name. A hosted action
retains its own keyboard and accessibility behavior inside a group. Give the group and action
distinct names. Hidden children are excluded. Windows UI Automation exposes the caption as
a named Header, which is also used for table headers. Android maps this role to a ViewGroup.
Neither a UIA HeadingLevel nor an Android heading flag is set. Narrator and TalkBack heading
navigation is unverified and is outside this contract.

## Related guides and API

- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/develop/2.0.0/samples/ControlGallery/Panels/DividerPanel.cs)
- [FlowLayoutPanel](flow-layout-panel.md) and [TableLayoutPanel](table-layout-panel.md)
- [API reference](<xref:ModernFormsNext.Divider>)
