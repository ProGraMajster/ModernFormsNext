# DotMatrixDisplay

Use this passive readout for a counter or short measurement. Format the original
text yourself so its sign, decimal separator and units match the intended audience.

Type `ModernFormsNext.DotMatrixDisplay` in the `ModernFormsNext` assembly and NuGet package.
Inherits [Control](control.md). These examples continue in the same UI-thread
method with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup).

## Quick start

```csharp
var reading = form.Controls.Add(new DotMatrixDisplay {
    Bounds = new Rectangle(12, 12, 240, 64), Text = "-12.5 °C"
});
```

## Configuration example

```csharp
reading.FixedCells = 8;
reading.DotShape = DotMatrixShape.Square;
reading.TextAlign = ModernFormsNext.ContentAlignment.MiddleRight;
reading.BackColor = SKColors.Black;
reading.Palette = new DotMatrixPalette(SKColors.Cyan, new SKColor(24, 52, 56));
reading.ScalePolicy = DotMatrixScaling.Text;
```

## Interaction example

```csharp
var advance = form.Controls.Add(new Button {
    Bounds = new Rectangle(12, 86, 160, 36), Text = "Next reading"
});
advance.Click += (_, _) => {
    reading.Text = "+23,7 °C";
    if (reading.IsClipped)
        reading.DotScale = 0.75f;
};
```

For a full interactive example including a custom star glyph, open
**DotMatrixDisplay** in [ControlGallery](../../samples/ControlGallery/Panels/DotMatrixPanel.cs).
When space is limited, check clipping again after scaling. Offer an ordinary
[Label](label.md) beside the display when the complete value must remain visible.

## Properties

| Property | Default and behavior |
| --- | --- |
| `Text` | Empty. Set a formatted string, including signs and separators. |
| `FixedCells` | 0 measures content. A positive count through 256 reserves that many cells even when empty. |
| `TextAlign` | MiddleLeft. Physical horizontal and vertical alignment within the padded client. Short fixed readings align inside the grid too. Center leaves an odd spare cell on the right. |
| `Resolution` | Immutable 5 × 7 grid. Both dimensions accept 1 through 16. Tiny grids lose detail. |
| `GlyphProvider` | Null uses the built-in font. Providers are borrowed and never disposed by the display. |
| `DotShape` | Circle or Square. |
| `DotDiameter` | 3, from 1 through 64 unscaled units. |
| `DotSpacing` | 1, from 0 through 64 unscaled units. Cells have one extra empty column between them. |
| `DotScale` | 1, finite multiplier from 0.25 through 8. |
| `ScalePolicy` | Logical follows DPI. Device uses physical pixels. Text multiplies DPI by the resolved font size divided by 14. The combined multiplier is limited to 0.125 through 32. |
| `MatrixBounds` | Unclipped grid in control-local device pixels, without glow. Empty when there are no cells. |
| `IsClipped` | True for overflow on either axis or text omitted by a limit. |
| `Palette` | Null follows the current style. Default active dots use foreground and inactive dots use foreground with alpha 42. |
| `OnColor` | Nullable override of the active palette entry. |
| `OffColor` | Nullable override of the inactive palette entry. |
| `ShowInactiveDots` | True includes empty dots and blank reserved cells. |
| `Glow` | False. A static halo is suppressed when disabled, motion is reduced, animations are disabled or duration scale is zero. |
| `HighContrast` | False. Set true to use the style foreground alone without inactive dots or glow. System high contrast automatically takes precedence and uses platform foreground and background colors when available. Returning to normal contrast restores the authored palette. |

## Methods and behavior

Set properties on the UI thread. Undefined enum values, nonfinite scales and
out-of-range numbers throw `ArgumentOutOfRangeException`. A null resolution
throws `ArgumentNullException`. Reset overrides with null, replace the grid
with `new DotMatrixResolution()`, and restore scalar defaults from the table.
Set `Text = string.Empty` and `FixedCells = 0` to clear all cells.

The first 256 extended graphemes, or fewer for fixed cells, occupy one cell
each in logical input order from left to right. There is no shaping, bidi
reordering, normalization, wrapping or automatic RTL mirroring. The display
clips at the padded client edge without stretching or changing its own size.
At default settings a single cell measures 19 × 27 logical units. The next
cell starts 24 units later. Right alignment in a narrow panel can hide the sign.

The original 5 × 7 font samples Latin letters, ASCII digits, signs, dot,
comma, Arabic decimal separator, degree sign and common punctuation. Unsupported
elements such as Arabic or Hebrew letters, emoji and combining sequences
become one question mark each. An isolated surrogate also becomes a question
mark. A cluster exceeding 64 UTF-16 units ends the preview with a question mark.
For specialized scripts supply `IDotMatrixGlyphProvider.GetGlyph`. Return a
row-major string of exactly columns times rows ASCII bits, or null to delegate
to `DotMatrixFont`. Invalid output or an ordinary provider exception also
delegates. Providers must finish promptly and avoid modifying the control during
paint. A synchronous change to the provider, text, grid, visual properties or
parent cancels that lookup and the rest of the current dot pass, even when
the callback throws. A surviving display requests a fresh frame instead of
caching the interrupted result. Disposing the display ends the pass. A
provider that mutates on every call may prevent a complete frame. The
display cannot limit work inside application callbacks.

Each display caches at most 128 masks, clearing on the next miss or provider
or resolution replacement. Install a new provider instance for different data.
Dot offsets follow pitch changes. No timer drives the readout. Paint objects
are disposed per frame and the caller owns the provider.

## Events

A different string updates the cell snapshot, requests repaint for the changed
range when practical, then raises `TextChanged`, accessible name change and
accessible value change in that order. A change beyond the visual limit can
skip repaint. Equal text raises none. Visual settings repaint without changing
the semantic value or firing text events.

## Platform support

Windows supports normal framework drawing and read-only UI Automation.
The native integration test injects 100% and 225% DPI into owned windows.
This does not move a window between physical monitors. Experimental Android
uses the shared renderer, density and resolved text size. The managed test
covers the Android window and accessibility mapper. Device font preferences,
TalkBack speech and physical touch require separate device verification.

## Designer support

The property grid supports text, fixed cells, alignment, shape, diameter,
spacing, multiplier, scale policy, inactive visibility, high contrast and glow.
Configure grid, provider, palette and nullable color overrides in code.
Measured bounds and clipping are runtime outputs. Detached previews use
authored values and do not subscribe to window preferences or motion policy.
Live preference updates start when a mounted display paints.

## Accessibility and practical considerations

The display is nonselectable static text. Its read-only value always uses the
original text, including clipped and unsupported graphemes. The default name
also uses it unless an explicit accessible name is supplied. Use a separate
button for actions. Check active and inactive contrast against the actual
background and avoid low-contrast overrides.

## Related guides and API

[Control fundamentals](control-fundamentals.md) · [Label](label.md) ·
[DotMatrixDisplay source](../../ModernFormsNext/DotMatrixDisplay.cs)
