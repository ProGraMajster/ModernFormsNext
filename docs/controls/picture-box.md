# PictureBox

Displays an SKBitmap with configurable sizing. It can also load an image from its location using the control's load path.

Type `ModernFormsNext.PictureBox` in the `ModernFormsNext` assembly and NuGet package.
Inherits [`Control`](control.md).

Each example is a continuation of the previous one in a method on the UI
thread, with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup)
for imports, ownership and startup.

## Quick start

```csharp
var control = form.Controls.Add(new PictureBox { AccessibleName = "Preview" });
```

## Configuration example

```csharp
var bitmap = new SKBitmap(20, 20);
bitmap.Erase(SKColors.Crimson);
control.Disposed += (_, _) => bitmap.Dispose();
control.Size = new Size(100, 100);
control.Padding = new Padding(20, 0, 0, 0);
control.SizeMode = PictureBoxSizeMode.CenterImage;
control.Image = bitmap;
```

At 100% scale with no border, the padded area starts at (20, 0) and measures
80 × 100. The bitmap starts at **(50, 40)**. Centering in an 80 × 100 area
at (0, 0) would put it at (30, 40), ignoring the left inset.

## Interaction example

```csharp
control.SizeModeChanged += (_, _) => form.Text = "Image fit changed";
control.SizeMode = PictureBoxSizeMode.Zoom;
```

Zoom now draws the square at (20, 10) with size 80 × 80. StretchImage would
fill the entire 80 × 100 area, changing the aspect ratio.

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `SizeMode` | `PictureBoxSizeMode` | Normal | Placement and scaling of the displayed bitmap. |
| `Image` | `SKBitmap` | null | Bitmap displayed by the control. |
| `ImageLocation` | `string` | null | Optional source for Load() |
| `IsErrored` | `bool` | false | State after an unsuccessful load. |

## Methods and behavior

Set image and sizing properties on the UI thread. Keep a directly assigned
bitmap alive while displayed and dispose it when no longer needed. Assign
`null` to clear it.

`CenterImage` keeps the source size in device pixels. Oversized images can
extend into padding and are clipped at the control edges. `Zoom` scales up
or down to fit while preserving proportions to whole pixels. Both center
within `PaddedClientRectangle`, including the border and scaled left and top
insets. Right and bottom padding also reduce the available size. Supply
padding in logical pixels and let the framework convert it once. Changing
padding or size mode requests a repaint even when the control stays the same
size.

To use the control's path/URL loader, assign ImageLocation or call Load(string). Observe IsErrored when using the loader.

## Events

Changing `SizeMode` with an image assigned requests parent layout before
raising `SizeModeChanged`. Reassigning the same mode raises no event.

## Platform support

The control logic and managed rendering are shared. Windows is the primary runtime. Android support is experimental. The platform matrix lists the qualified host, input and accessibility scenarios.
See the [platform matrix](../platforms/android.md) for Android release evidence.

## Designer support

Built-in data preview can use supported serializable properties. Wire application event handling and runtime state in code. Toolbox presence and editability follow the type and property metadata.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

Name meaningful images and retain text for information conveyed by decorative imagery. Avoid large decodes in a paint callback.

## Related guides and API

- [Control fundamentals](control-fundamentals.md)
- [Control fundamentals](control-fundamentals.md) and [shared accessibility](../accessibility/semantic-model.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/master/samples/ControlGallery/Panels/PictureBoxPanel.cs)
- [API reference](<xref:ModernFormsNext.PictureBox>)
