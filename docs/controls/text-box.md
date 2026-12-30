# TextBox

Provides plain text editing, selection and clipboard interaction. Use the same control for single-line fields and multiline input.

Type `ModernFormsNext.TextBox` in the `ModernFormsNext` assembly and NuGet package.
Inherits [`ScrollControl`](scroll-control.md).

Each example is a continuation of the previous one in a method on the UI
thread, with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup)
for imports, ownership and startup.

## Quick start

```csharp
var control = form.Controls.Add(new TextBox { Placeholder = "Project name" });
```

## Configuration example

```csharp
control.MaxLength = 80;
control.AccessibleName = "Project name";
```

## Interaction example

```csharp
control.TextChanged += (_, _) => form.Text = control.Text;
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `MultiLine` | `bool` | false | Enables multiline input. |
| `ReadOnly` | `bool` | false | Prevents user edits when enabled. |
| `Placeholder` | `string` | Empty | Text rendered when the input is empty. |

## Methods and behavior

SelectAll() selects the content. Copy(), Cut() and Paste() use platform clipboard support. ScrollToCaret() reveals the active text position.

## Mixed-direction output

In the 2.0 development line, the default text layout places a number following
a Hebrew phrase to the left of that phrase in a Latin paragraph. The digits
keep their reading order. Selection endpoints are UTF-16 offsets into the
original string, even when its visual order differs.

```csharp
var output = form.Controls.Add(new TextBox {
    MultiLine = true,
    ReadOnly = true,
    Text = "MTD 12 | שלום 34 | OK (1)"
});
output.SelectionStart = 9;
output.SelectionEnd = 16;
```

Copying this selection yields `שלום 34` in logical order. Read-only mode
allows selection and copying. Clipboard availability depends on the platform.

RichTextKit 0.7.178 resolves each paragraph separately at LF, CR or U+2029.
Automatic base direction still follows the first strong character of the
block. Custom renderers using explicit RichTextKit style directions should
expect those spans to behave as directional isolates. Adjacent Arabic text
can therefore shape differently across a style direction boundary.

## Events

TextChanged observes text updates. TextCompositionChanged reports the current composition session separately from committed text.

## Platform support

The control logic and managed rendering are shared. Windows is the primary runtime. Android support is experimental. The platform matrix lists the qualified host, input and accessibility scenarios.
See the [platform matrix](../platforms/android.md) for Android release evidence.

## Designer support

Built-in data preview can use supported serializable properties. Wire application event handling and runtime state in code. Toolbox presence and editability follow the type and property metadata.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

Give the field a stable name. Composition and native candidate behavior follow the Windows IMM32 or Android InputConnection path.

## Validate committed input

Handle `Validating` for a form field that must contain a committed value.
This validation can cancel a participating focus transition. Keep live
composition changes separate from accepted text.

```csharp
control.Validating += (_, args) =>
{
    args.Cancel = string.IsNullOrWhiteSpace(control.Text);
    if (args.Cancel)
        form.Text = "Project name is required";
};
```

## Related guides and API

- [Text input](../text-input.md)
- [Control fundamentals](control-fundamentals.md) and [shared accessibility](../accessibility/semantic-model.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/master/samples/ControlGallery/Panels/TextBoxPanel.cs)
- [API reference](<xref:ModernFormsNext.TextBox>)
