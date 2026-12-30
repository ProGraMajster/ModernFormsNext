# Watermark layer

Type `ModernFormsNext.WatermarkLayer` in the `ModernFormsNext` assembly and NuGet package.

Use `Control.Watermark` to annotate a preview or staging surface. The annotation is visible
in rendered pixels and offers **no capture protection**. It does not watermark a source document.
The following examples continue in one UI-thread method with a `Form form` and the
[standard imports](control-fundamentals.md#example-setup).

## Quick start

```csharp
var preview = form.Controls.Add(new Panel {
    Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(12),
    Watermark = new WatermarkLayer()
});
preview.Controls.Add(new TextBox { Bounds = new(20, 20, 200, 32), Text = "Edit me" });
preview.Controls.Add(new Button { Bounds = new(20, 900, 160, 40), Text = "Last page" });
```

## Configuration example

```csharp
var ink = new SolidColorBrush(SKColors.SteelBlue);
var radius = 6f;
var draft = new WatermarkLayer {
    SecondaryText = "LOCAL PREVIEW", TextBrush = ink,
    TileSize = new(200, 100), Gap = new(24, 16), Phase = new(8, -4),
    Rotation = -15, Opacity = .3f, ScrollWithContent = true,
    Painter = (canvas, tile) => {
        using var paint = new SKPaint { Color = SKColors.SteelBlue, IsAntialias = true };
        canvas.DrawCircle(24, tile.MidY, radius, paint);
    }
};
preview.Watermark = draft;
```

## Interaction example

```csharp
var mode = form.Controls.Add(new Button { Dock = DockStyle.Top, Text = "Center once" });
mode.Click += (_, _) => {
    preview.Watermark = draft with {
        Repeat = false, Alignment = ModernFormsNext.ContentAlignment.MiddleCenter,
        Phase = PointF.Empty, ScrollWithContent = false
    };
};
radius = 9;
preview.InvalidateWatermark();
ink.Color = SKColors.DarkSlateBlue;
```

## Properties

| Property | Default | Meaning |
| --- | --- | --- |
| `Text` | DRAFT | Centered primary line. Null or empty hides the line. |
| `SecondaryText` | null | Optional second line at 65% of primary size. Each line allows 1024 UTF-16 units. |
| `FontSize` | 24 | Logical size from 1 to 256. Active theme text scale applies once, with the resulting primary size clamped to 1–512. |
| `TextBrush` | null | Uses the current foreground and typeface. Supply a shared solid or gradient brush for both lines. |
| `Image` | null | Borrowed SKImage stretched to the tile behind the other content. |
| `Painter` | null | Synchronous vector callback on a tile cache miss. |
| `TileSize` | 160 × 88 | Logical width and height from 1 to 4096. |
| `Gap` | 32 × 24 | Extra space after each tile from 0 to 4096 per axis. Ignored for single placement. |
| `Phase` | (0, 0) | Logical offset after alignment, positive right and down, up to ±1,000,000 per axis. |
| `Alignment` | TopLeft | Anchor tile in the padded viewport, including for a repeating grid. |
| `Rotation` | −25 | Clockwise degrees from −360 to 360 around the tile center. Content clips inside the tile. |
| `Opacity` | 0.16 | Multiplier from 0 to 1 applied once to the finished tile. Zero hides it. |
| `Repeat` | true | Repeat in both axes. False draws the anchor only. |
| `ScrollWithContent` | false | True subtracts the target ScrollableControl offset after alignment and phase. |

All numbers must be finite. Invalid settings throw `ArgumentOutOfRangeException` during
initialization. Oversized lines clip. The simple Skia text path uses the selected typeface
without paragraph shaping or automatic font fallback. Use a painter or image for complex lettering.

## Methods and behavior

Assign a new instance or use `with` to replace the artwork. Set `preview.Watermark = null`
to detach, or assign `new WatermarkLayer()` to reset to defaults. Setting the same instance
does nothing. Call `InvalidateWatermark()` after changing state captured by a painter.
Brush edits and theme changes automatically invalidate the tile. Ordinary movement and resize
recompute placement at paint time. Ancestor scrolling moves the target once. Controls with
private document scrolling use viewport placement unless the caller updates phase explicitly.

Each target caches one raster including the gap, bounded to 1024 × 1024 pixels (4 MiB of
pixel data). Large cells are downsampled and very fine features may disappear. Repetition
uses one shader draw. Scale, resolved foreground, typeface and theme text scale participate in
cache reuse. Replacement, reset and disposal release owned paint and observer references.
Keep the borrowed image alive until detached from every target. Never store or dispose the
callback canvas. Bound the work done by your painter and keep it free of tree mutations and
recursive rendering. Exceptions propagate and an incomplete tile is discarded.

## Events

Assignment updates subscriptions and cache before requesting repaint. A created control
raises its ordinary invalidation notification. No watermark-specific event or layout pass
is added. On paint the target draws its background, content and managed children, then the
watermark, above-content effects and focus overlay. Within the clipped tile the order is
image, painter, primary line and secondary line. Existing scroll events report committed
offsets before the next repaint. Keep updates and disposal on the UI thread.

## Platform support

The annotation covers managed Skia content only. Same-window child HWNDs on Windows and
native Views on Android occupy a [native airspace band](../native-view-hosting.md#airspace-order-and-unsupported-composition)
above all Skia content. A hosted native WebView, video surface or other native peer therefore
remains unmarked, even inside the target subtree. Changing sibling order cannot change that.
Headless test leases have no OS airspace and cannot establish native coverage. The HWND
test checks input and external UI Automation on a managed button inside a real window.

Experimental Android uses the embedded surface's existing density transform. Pass host
text scaling through the theme, or adjust the font size when the theme does not supply it.
A managed test cannot certify device fonts, hardware rendering or TalkBack.

Use **Watermark** in ControlGallery at 100% and 225%. Edit the top field, click and
keyboard-activate the lower button, scroll to the last line, toggle pinning, hide and show
the layer, and resize. Check focus rings, padding, stale pixels and screen-reader navigation.

## Designer support

Configure this layer in C# after initialization. The property is hidden from browsing and
Designer serialization. No watermark settings or delegates are serialized.

## Accessibility and practical considerations

The layer adds no child, tab stop, hit target, accessible name or live announcement.
Provide important status separately in accessible text. Check underlying text contrast.
For an explicit rendered preview, choose a target with or without the annotation before
rendering. Use a separate undecorated preview for clean output when the live view must
stay marked. There is no automatic export policy or new export API.

## Related guides and API

- [Control](control.md)
- [Panel](panel.md)
- [ScrollableControl](scrollable-control.md)
- [WatermarkLayer API](<xref:ModernFormsNext.WatermarkLayer>)
