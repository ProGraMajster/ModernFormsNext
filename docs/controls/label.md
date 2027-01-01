# Label

Displays short static text and optionally an image. Use it for captions, field descriptions and read-only status.

Type `ModernFormsNext.Label` in the `ModernFormsNext` assembly and NuGet package.
Inherits [`Control`](control.md).

Each example is a continuation of the previous one in a method on the UI
thread, with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup)
for imports, ownership and startup.

## Quick start

```csharp
var control = form.Controls.Add(new Label { Text = "Server status" });
```

## Configuration example

```csharp
control.AutoEllipsis = true;
control.Width = 120;
```

## Interaction example

```csharp
control.TextChanged += (_, _) => System.Diagnostics.Debug.WriteLine(control.Text);
```

## Text decorations

The font determines whether each line is present. Customize the two lines
independently while keeping the glyphs in the normal foreground.

```csharp
control.Width = 260;
control.Font = new ModernFormsNext.Font("Segoe UI", 20,
    ModernFormsNext.FontStyle.Underline | ModernFormsNext.FontStyle.Strikeout);
control.UnderlineColor = SKColors.Red;
control.UnderlineThickness = 2;
control.StrikethroughColor = SKColors.DodgerBlue;
control.StrikethroughThickness = 1.5;
```

Each property defaults to null. Values resolve independently through the
active `ControlStyle` and its parent styles. With no override, the foreground
(including a shared text brush) and the shaped font’s natural line thickness
apply. An explicit transparent color hides a line without clearing its font flag.
Null restores inheritance. Setting a color on regular text has no visible effect.

Thickness is a positive finite number of logical pixels up to 64, representable
as a positive single-precision value. Invalid input throws
`ArgumentOutOfRangeException` before changing the style. DPI scales an explicit
width once. Natural thickness follows the scaled font. Painting stays inside
the existing clip, so a very thick line may overlap glyphs or be clipped.
No extra line height is reserved. Increase `LineHeight` or the available height
if necessary. Synthetic ellipses and trailing whitespace runs receive no line.

Set properties on the control on its UI thread for a repaint without reflow.
Configure style nodes before use. Designer literals support nullable colors and
numbers, including nested style paths. The colors are copied values with no
disposable resources. A live resource can replace a color and restore the prior
local value when the binding is cleared.

```csharp
control.Resources["StatusLine"] = SKColors.OrangeRed;
control.SetResourceReference(nameof(Control.UnderlineColor), "StatusLine");
control.Resources["StatusLine"] = SKColors.SeaGreen;
control.ClearResourceReference(nameof(Control.UnderlineColor));
```

| Surface | How the lines are selected |
| --- | --- |
| Label, Button and other control-aware `DrawText` / `DrawTextLine` callers, TextBox, GroupBox captions and TabStrip headers | Whole-text font flags. An implicit tab strip uses the owning TabControl style. |
| [RichTextBox](rich-text-box.md) and the Markdown editor’s rich source surface | Existing font flags per formatted range. Paint values come from the rendering control. |
| [DocumentViewer](document-viewer.md) and MarkdownViewer | Existing links and strike runs, including wrapped links. |
| [LinkLabel](link-label.md) | LinkBehavior selects underlines in its own character renderer. No strikethrough support. |
| Raw typeface overloads, caller-owned text blocks and custom renderers | No implicit control style. |

Disabled controls and controls painted while the platform reports high contrast
use their original decoration paint. These properties do not change text,
selection, clipboard content or accessible names. The same control-aware canvas
overloads work in `PrintDocument.PrintPage`. Page coordinates are hundredths of
an inch. Use `RenderPreviewPages()` for in-memory output and dispose the pages.
The framework has no physical printer spooler.

In ControlGallery, open **Label** and compare **Font defaults** with
**Independent lines**, then select text in the editor below them.

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `AutoEllipsis` | `bool` | false | Truncates overflowing text when enabled. |
| `Multiline` | `bool` | false | Allows multiple display lines. |
| `UseMnemonic` | `bool` | true | Enables mnemonic interpretation. |

## Methods and behavior

Use inherited GetPreferredSize(Size) to measure the caption for the available layout.

## Events

TextAlignChanged reports alignment changes. Inherited TextChanged tracks new captions.

## Platform support

The control logic and managed rendering are shared. Windows is the primary runtime. Android support is experimental. The platform matrix lists the qualified host, input and accessibility scenarios.
See the [platform matrix](../platforms/android.md) for Android release evidence.

## Designer support

Built-in data preview can use supported serializable properties. Wire application event handling and runtime state in code. Toolbox presence and editability follow the type and property metadata.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

Keep meaningful status accessible when using ellipsis. Do not use a static label as an action surface.

## Related guides and API

- [Shadows and typography](../shadows-and-typography.md)
- [Control fundamentals](control-fundamentals.md) and [shared accessibility](../accessibility/semantic-model.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/master/samples/ControlGallery/Panels/LabelPanel.cs)
- [API reference](<xref:ModernFormsNext.Label>)
