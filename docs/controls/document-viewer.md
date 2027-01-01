# DocumentViewer

Displays a structured Document with selectable text, links and images. Use MarkdownViewer to construct document blocks from Markdown source.

Type `ModernFormsNext.DocumentViewer` in the `ModernFormsNext` assembly and NuGet package.
Inherits [`ScrollControl`](scroll-control.md).

Each example is a continuation of the previous one in a method on the UI
thread, with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup)
for imports, ownership and startup.

## Quick start

```csharp
var control = form.Controls.Add(new DocumentViewer());
```

## Configuration example

```csharp
control.Dock = DockStyle.Fill;
control.MaxImageDownloadBytes = 2 * 1024 * 1024;
```

## Interaction example

```csharp
control.LinkClicked += (_, _) => form.Text = "Document link activated";
```

## Link and strike paint

```csharp
control.Document = new ModernFormsNext.Documents.MarkdownParser()
    .Parse("See [the long installation instructions](https://example.com) or ~~old steps~~.");
control.UnderlineColor = SKColors.Red;
control.UnderlineThickness = 2;
control.StrikethroughColor = SKColors.Gray;
```

Each line follows its existing shaped link or strike runs. The control-wide
paint does not create link destinations or change hit testing. Leave a color
null to follow the run foreground, including link hover and pressed colors.
There is no per-link thickness property. See [text decorations](label.md#text-decorations).

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Document` | `Document` | Empty model | Model being displayed. |
| `SelectedText` | `string` | Empty without a selected range | Text in the selection. |

## Methods and behavior

Select(start, length), SelectAll() and Copy() operate on displayed text. InvalidateDocumentLayout() requests a new layout after model changes.

## Events

LinkClicked lets the host apply its own link policy. Do not open untrusted destinations without checking them.

## Platform support

The control logic and managed rendering are shared. Windows is the primary runtime. Android support is experimental. The platform matrix lists the qualified host, input and accessibility scenarios.
See the [platform matrix](../platforms/android.md) for Android release evidence.

## Designer support

Built-in data preview can use supported serializable properties. Wire application event handling and runtime state in code. Toolbox presence and editability follow the type and property metadata.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

The viewer exposes document and viewport semantics. Set conservative image byte and pixel limits for untrusted content.

## Related guides and API

- [Markdown](../markdown.md)
- [Control fundamentals](control-fundamentals.md) and [shared accessibility](../accessibility/semantic-model.md)
- [API reference](<xref:ModernFormsNext.DocumentViewer>)
