# ConstrainedBox

Give a preview, pixel grid or interactive control a real layout rectangle. The child keeps its normal input, focus, painting and accessibility paths.

Type `ModernFormsNext.ConstrainedBox` in the `ModernFormsNext` assembly and NuGet package.
Inherits [Control](control.md). The examples continue in one UI-thread method with an existing `Form form`.

## Quick start

```csharp
var preview = new Button { Text = "Activate preview", Margin = new Padding(4) };
var box = form.Controls.Add(new ConstrainedBox {
    Dock = DockStyle.Fill, Padding = new Padding(8), Content = preview
});
```

## Configuration example

```csharp
box.AspectRatio = new Size(16, 9);
box.SizeIncrement = new Size(32, 18);
box.WidthScale = 0.75;
box.Rounding = ConstraintRounding.Nearest;
```

## Interaction example

```csharp
preview.Click += (_, _) => {
    box.ResetConstraints();
    box.AspectRatio = new Size(1, 1);
    System.Diagnostics.Debug.WriteLine(box.ContentRectangle);
};
```

## Properties

| Property | Type | Default | Meaning |
| --- | --- | --- | --- |
| `Content` | Control? | null | The one attached child. |
| `ContentRectangle` | Rectangle | Empty | Actual child bounds relative to this host, in logical pixels. |
| `AspectRatio` | Size | Empty | Positive integer width and height, or Empty to disable. |
| `WidthScale` | double | 1 | Target fraction of available width in (0, 1]. |
| `HeightScale` | double | 1 | Target fraction of available height in (0, 1]. |
| `SizeIncrement` | Size | Empty | Independent logical multiples. Zero disables an axis. |
| `MinimumContentSize` | Size | Empty | Lower limits inside the available space. |
| `MaximumContentSize` | Size | Empty | Upper limits. Zero leaves that axis unbounded. |
| `Rounding` | ConstraintRounding | Down | Down, Nearest (ties up) or Up. |
| `ContentAlignment` | ContentAlignment | MiddleCenter | Physical alignment independent of text direction. |

## Methods and behavior

Use the UI thread. Set `Content` to replace or reparent. Assigning null detaches without disposal. Disposing the host disposes its attached child. If a removal callback disposes either control, fills the slot or transfers the incoming child, that newer decision takes precedence. Adding a second distinct child directly throws `InvalidOperationException`. Negative size components, partial ratios and invalid or nonfinite fractions throw `ArgumentOutOfRangeException`. Undefined enum values throw `InvalidEnumArgumentException`.

1. The parent lays out the host normally, including inherited `MinimumSize` and `MaximumSize`. The box uses the logical client area minus padding and child margins. It controls the child's bounds regardless of child Dock and Anchor.
2. Child minimum wins even when it causes clipping at the trailing edges. Available space, child maximum and content maximum cap the content minimum. A zero maximum component means no limit.
3. Preserve the reduced ratio when a positive multiple fits. Snap to the joint grid when possible. Otherwise relax the steps first. If the ratio cannot fit, use independent axes and relax each impossible step separately. For example, a 101 × 81 slot with a 16:9 ratio and 32 × 18 grid yields 96 × 54. With a 127 × 129 grid it still yields 96 × 54.
4. During arrangement, aim for the scaled slot, using the limiting axis for a ratio. Round on the legal grid and clamp. Down may select zero when the target is smaller than one step. Up can exceed the target within available space. Centering leaves the odd extra logical pixel on the right or bottom. The framework maps bounds to device pixels once at the current scale. Increments apply in logical units.
5. During measurement, zero means unbounded on each proposed axis. Ask the child for its preferred size with bounded scaled hints and use the smallest ratio envelope around its desired size before step rounding. Reserve space for the fractions, margins, padding and border. A hidden or absent child contributes no size or margin. Use AutoSize for intrinsic layout or supply bounds to fill a flexible slot.

`ResetConstraints()` restores the eight writable geometry properties in one suspended layout, retaining the child and inherited settings.

At integer and half-pixel boundaries, the box checks whether dividing the boundary by the slot reproduces the configured fraction exactly. For example, 29 logical pixels at a width scale of 0.29 need a 100-pixel slot. With a width increment of 29 and Down, 100 yields 29 and 99 yields zero. With an increment of one, 99 yields 28.

### Live AutoSize and sibling reflow

An AutoSize box in FlowLayoutPanel or TableLayoutPanel reflows when the child requests a new preferred size. For example, changing the caption of an AutoSize GroupBox updates its width and moves the following sibling. This framework version measures Button and Label from their specified bounds. Text alone leaves those preferred sizes unchanged. Set their Size when the desired footprint changes. A custom child with changing intrinsic metrics should request parent layout when its metrics change.

TableLayoutPanel asks for minimum width with a one-pixel width and an unbounded height. An AutoSize box preserves its intrinsic width for this probe so a neighboring percent column cannot claim all the space. A real one-pixel cell still constrains the final arrangement.

## Events

A changed constraint requests layout. The inherited Layout event runs before the engine assigns bounds. Read `ContentRectangle` from child LocationChanged and SizeChanged or after layout returns. An unchanged rectangle produces no new bounds notifications. SuspendLayout defers the work until ResumeLayout.

## Platform support

Windows is primary. In ControlGallery choose ConstrainedBox, activate the default preview, switch between 16:9 and Square, resize and reset. Compare the reported bounds with the clickable area at 100% and 225%. Synthetic DPI messages on an HWND do not establish physical monitor behavior. Experimental Android uses the shared tree. Managed surface tests cover scaled text, appearance, touch and virtual actions. Verify Android hardware and TalkBack separately.

## Designer support

The toolbox discovers ConstrainedBox through control metadata. The simple Designer serializer supports WidthScale, HeightScale, Rounding and ContentAlignment. Set the Size pairs (AspectRatio, SizeIncrement, MinimumContentSize and MaximumContentSize) in C#. Content and ContentRectangle are hidden from property serialization. Attach the child in code. No dedicated Designer editor is supplied.

## Accessibility and practical considerations

The host is outside the tab order. Give the child a meaningful accessible name and enough room for enlarged text. Check Tab, Space and clicks near the aligned edges. A collapsed rectangle provides no pointer target.

## Related guides and API

[Control](control.md) · [FlowLayoutPanel](flow-layout-panel.md) · [TableLayoutPanel](table-layout-panel.md) · [Control fundamentals](control-fundamentals.md)
