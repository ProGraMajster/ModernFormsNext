# MapView

Type `ModernFormsNext.MapView` in the `ModernFormsNext` assembly and NuGet package.
Inherits [Control](control.md).

Display places supplied by your application without a device location permission.
The examples continue in one UI-thread method with an existing `Form form`.

## Quick start

```csharp
var map = form.Controls.Add(new MapView {
    Dock = DockStyle.Fill, AccessibleName = "Ferry route",
    Provider = new SchematicMapProvider(), Center = new MapPoint(0, 179)
});
map.Markers.Add(new MapMarker("dock", new MapPoint(0, 179),
    "Dock", "Ferry departure", "Board at 09:00"));
map.SelectedMarkerId = "dock";
```

## Configuration example

```csharp
map.MaximumZoom = 14;
map.PanLatitudeLimit = 75;
map.MapStyle = MapStyle.Dark;
map.Markers.Add(new MapMarker("bay", new MapPoint(0, -179), "Bay"));
form.Shown += (_, _) => map.FitToMarkers(32);
```

Fit after layout. These pins span two degrees across the date line.
`FitBounds` removes the largest empty longitude gap, then fits projected latitude
and longitude with symmetric logical padding and room for the credit.
Empty input or insufficient space returns false and preserves the camera.
A single point uses maximum zoom. Camera limits take priority over a complete fit.

## Interaction example

```csharp
map.SelectionChanged += (_, _) => form.Text = map.SelectedMarkerId is { } id
    ? map.Markers[id].Label : "Ferry route";
map.PaintOverlay += (_, e) => {
    var p = map.ToClient(new MapPoint(0, 180));
    using var paint = new SKPaint { Color = SKColors.Coral };
    float scale = (float)e.Scaling;
    e.Canvas.DrawCircle(p.X * scale, p.Y * scale, 5 * scale, paint);
};
```

## Properties

| Property | Meaning |
| --- | --- |
| `Center` | Latitude then longitude in degrees, initially (0, 0). North and east are positive. |
| `Zoom` | Fractional level, initially 2. Level zero spans 256 logical pixels. |
| `MinimumZoom` | Lower bound, initially 0. |
| `MaximumZoom` | Upper bound, initially 22. |
| `PanLatitudeLimit` | Absolute center latitude limit, initially 85.0511287798066°. |
| `Provider` | Borrowed source. Null leaves overlays and pins on a blank map. |
| `MapStyle` | Requested source palette, initially Light. Independent of the UI theme. |
| `Attribution` | Provider credit on a wrapping strip. Allow enough space for its complete text. |
| `Markers` | Ordered pins with unique ordinal IDs and optional borrowed bitmap icons. |
| `SelectedMarkerId` | Null closes the callout. Replacing metadata with the same ID preserves selection. |

## Methods and behavior

Use `ToClient` and `FromClient` with logical pixels relative to the upper left.
The north-up Web Mercator camera is centered on the full client rectangle.
`MapPoint` rejects nonfinite input, latitudes outside the projection and
longitudes outside ±180°. +180° normalizes to −180°. Horizontal panning
wraps, and projection chooses the nearest copy of each pin. `PanBy` moves the
center east and south for positive inputs. `ZoomAt` preserves the geographic
anchor unless constrained by the projection or pan limit.

Implement `IMapProvider` to supply your own data. Read its `Capabilities` to
check offline, layer and rotation support. This viewer renders one raster
layer without rotation. The included source draws fictional islands and roads
on demand. Neither the control nor this source performs HTTP, requests location,
reads credentials or persists tiles. Keep secrets and private positions out of
public marker metadata, credits and provider logs. The view suppresses provider
load errors and omits geographic details from point and tile diagnostic strings.

Workers request zero-based XYZ tiles at the integer zoom, from the northwest.
Return a new 256×256 premultiplied BGRA8888 bitmap with a 1024-byte stride
or null for missing imagery. A successful return transfers exclusive ownership,
even after cancellation. Dispose any unreturned allocation yourself.
The view retains at most 64 tiles (16 MiB) plus four active results (1 MiB for
conforming providers). At most 64 placements in the central eight rows and
columns are planned, leaving extreme viewport edges blank. Providers must
bound their own decoding and transport buffers. Set `AllowMemoryCache` false
to retain only the current display set until a camera or size change.
Use only sources permitting these display lifetimes and a plain text credit.

After connectivity returns call `ReloadTiles()`. A failed request leaves a blank
tile without a retry loop. Changing source or style, hiding, detaching or
disposing retires the current images. A cancelled provider that ignores its
token occupies its slot until it completes, so four stalled loads can delay a
replacement source. Keep the source alive through outstanding work.

## Events

`SelectionChanged` follows a changed ID, including removal of the selected pin.
`PaintOverlay` records drawing commands for composition between tiles and pins.
Use the supplied scale on the borrowed recording canvas. Changing provider, camera or
markers during the callback discards that recording. Invalidate after changing overlay data. Update the camera and collection on the UI thread.

## Platform support

Managed Skia rendering on Windows and the experimental Android host.
The ControlGallery **MapView** panel starts with one selected place.
Use **Fit pins**, zoom and switch palettes. No key or native map peer is required.
Managed tests cannot certify a physical touchscreen, TalkBack or monitor transition.

## Designer support

Configure zoom, zoom bounds, latitude limit and palette as scalars. Supply the
provider, center, markers, selection and overlay handlers in application code.

## Accessibility and practical considerations

Tab to the map. Arrows pan, plus and minus zoom, Home fits, Page Up and
Page Down cycle pins, Enter or Space selects, and Escape clears. Click or tap
a pin to show its callout, drag to pan and use the wheel to zoom at the pointer.
A map inside a scrolling panel owns the first touch. Drag outside it to scroll
the parent. Additional touches on the map are ignored until release.
Each pin exposes its ID, name, description and an invoke action. Provide concise
labels and accessible descriptions. Long labels truncate visually. Keep icon
bitmaps alive while installed and dispose them after removal.

## Related guides and API

See [Control](control.md), [Control fundamentals](control-fundamentals.md)
and the XML documentation for `IMapProvider`, `MapPoint` and `MapMarker`.
