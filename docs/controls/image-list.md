# ImageList

Stores shared bitmap assets for consumers that accept ImageList images by key or index. Set a consistent image size for the consuming controls.

Type `ModernFormsNext.ImageList` in the `ModernFormsNext` assembly and NuGet package.
Inherits `Component`.

Each example is a continuation of the previous one in a method on the UI
thread, with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup)
for imports, ownership and startup.

## Quick start

```csharp
var control = new ImageList();
form.Disposed += (_, _) => control.Dispose();
var button = form.Controls.Add(new Button { Text = "Save", ImageList = control });
```

## Configuration example

```csharp
control.ImageSize = new SKSize(24, 24);
using var source = new SKBitmap(32, 32);
source.Erase(SKColors.CornflowerBlue);
IDictionary<string, SKBitmap> images = control.Images;
images.Add("save", source);
button.ImageKey = "save";
```

## Interaction example

```csharp
// Add stored a resized copy. Passing the source leaves the button image intact.
bool removed = images.Remove(new KeyValuePair<string, SKBitmap>("save", source));
var entries = new KeyValuePair<string, SKBitmap>[images.Count + 1];
images.CopyTo(entries, 1);
foreach (var entry in control.Images)
    Console.WriteLine(entry.Key);

button.Click += (_, _) => {
    button.ImageKey = string.Empty;
    if (images.Remove(entries[1]))
        form.Text = "Save image removed";
};
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Images` | `ImageCollection` | Empty | Bitmap collection. |
| `ImageSize` | `SKSize` | 32 by 32 | Nominal image dimensions. |

## Methods and behavior

Set `ImageSize` in pixels before adding images. Changing the size while the list is
nonempty throws `InvalidOperationException`. Each `Add` stores a copy, even at the
target size. Dispose the source when you finish using it. Assigning through either
indexer transfers the supplied bitmap directly and disposes the previous image.
Use a fresh bitmap for each assignment.

Keys are unique and case-sensitive. `ImageIndex` is zero-based. Both forms of
enumeration and `CopyTo` return key/value pairs in insertion order, including
the same stored references you get by key or index. Finish enumeration before
changing the collection. The next move of an invalidated enumerator throws
`InvalidOperationException`.

An empty list writes nothing, even at the end of the array. `CopyTo` rejects a
null array with `ArgumentNullException`, a negative offset or one past the
array length with `ArgumentOutOfRangeException`, and insufficient remaining
space with `ArgumentException` before writing any entries.

Pair-based `Contains` and `Remove` require the same key and stored instance.
A different bitmap with identical pixels fails both checks. A successful removal,
replacement, `Clear` or list disposal releases the affected stored bitmaps.
Treat all retrieved references as borrowed, including those in copied arrays.

Update shared images on the UI thread. Clear or redirect consuming controls'
`ImageKey` or `ImageIndex` before removing an image. Later indices shift down.
Collection changes raise no change event, so request layout or repaint on the
consuming controls when needed.

## Events

The component provides image data. Listen to events on the consuming controls and keep the list alive while they refer to it.

## Platform support

The control logic and managed rendering are shared. Windows is the primary runtime. Android support is experimental. The platform matrix lists the qualified host, input and accessibility scenarios.
See the [platform matrix](../platforms/android.md) for Android release evidence.

## Designer support

Use supported component tray metadata when available. Configure runtime data, handlers and resources in code.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

Provide text or an accessible name for actions represented by icons. Share reusable assets and follow their ownership contract.

## Related guides and API

- [ImageCollection API](<xref:ModernFormsNext.ImageCollection>)
- [Control fundamentals](control-fundamentals.md) and [shared accessibility](../accessibility/semantic-model.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/master/samples/ControlGallery/Panels/ImageListPanel.cs)
- [API reference](<xref:ModernFormsNext.ImageList>)
