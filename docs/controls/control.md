# Control

Provides the common control tree, bounds, styling and input contract. Instantiate it as a minimal surface, or derive a reusable control when behavior belongs to your component.

Type `ModernFormsNext.Control` in the `ModernFormsNext` assembly and NuGet package.
Inherits `Component`.

Each example is a continuation of the previous one in a method on the UI
thread, with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup)
for imports, ownership and startup.

## Quick start

```csharp
var control = form.Controls.Add(new Control());
```

## Configuration example

```csharp
control.BackColor = SKColors.AliceBlue;
control.Size = new Size(120, 40);
```

## Interaction example

```csharp
control.Resize += (_, _) => form.Text = control.Size.ToString();
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `IsCaptureProtected` | `bool` | false | Refuses runtime image export for this mounted tree. |
| `Dock` | `DockStyle` | None | How the control consumes its parent's layout area. |
| `Visible` | `bool` | Effective host/ancestor state | Combines local visibility with host and ancestor visibility. |
| `TabStop` | `bool` | true | Allows tab traversal when the control can receive focus. |

## Methods and behavior

Use Controls.Add to attach children. Batch sibling changes with SuspendLayout and ResumeLayout. Invalidate schedules repaint, separate from performing layout.

### Export a selected control

Call from an explicit action on the owning UI thread after layout. The Label page
in ControlGallery exports a fixed gradient label to a local in-memory preview.

```csharp
var export = form.Controls.Add(new Button { Text = "Export locally", Top = 60, Width = 180 });
export.Click += async (_, _) =>
{
    using var capture = await ControlCapture.CaptureAsync(control,
        new CaptureOptions { Scale = 2, MaximumPixels = 256_000, MaximumBytes = 1_048_576 });
    if (capture.Status != CaptureStatus.Success)
        return; // Protected, stale and unsupported requests carry no PNG.
    using var preview = SKBitmap.Decode(capture.Png.ToArray());
    System.Diagnostics.Debug.Assert(preview.Width == capture.PixelWidth);
};
```

**Privacy boundary.** Use only for app-owned content approved for export.
Before binding a secret, set `settingsPanel.IsCaptureProtected = true`.
The local default is false. The policy applies to descendants even when selected
directly. The entire mounted host is refused for a marked control, password
character (including a mask provider), password keyboard scope or a private accessibility
peer. The walk includes hidden and implicit children. A `NativeViewHost`,
including an unattached placeholder, makes the host unsupported. This avoids
exposing content behind an island, including during scroll or overlap. No
protected subtree is painted into an intermediate capture buffer.

The trusted computing boundary includes application painters, themes, data
sources, accessibility callbacks and supplied images. Mark custom secrets
explicitly before drawing them, including mirrored images and native overlays
unknown to the framework. Update the explicit flag when a custom privacy policy
changes. A control or peer accessibility notification also revokes pending
work. Custom peers must signal privacy changes synchronously on the UI thread.
Only the selected host is inspected. Capture cannot infer private data in an ordinary label or sandbox
application code. It never asks for a display, screen recording, other process,
clipboard, file, network or agent access. Treat a successful PNG as private.
The caller controls retention and any subsequent use.

**Extent and rendering.** The result isolates the target and its managed
descendants at the current layout and scroll position. It intersects rectangular
ancestor viewports in device space. Other siblings, popups, independent windows,
chrome and diagnostic overlays are absent, even if they overlap the target.
It samples current presentation without ticking animations, scrolling, realizing
a full collection or draining the dispatcher. Target or ancestor transforms,
opacity effects, animated bounds or geometry clips that prevent rectangular
isolation return `Unsupported`. Descendant transforms and geometry clips use
normal composition. The outer target shadow, transient interaction effects and
focus overlays are omitted. Visible descendant shadows are unsupported.

The selected subtree cannot contain a print preview, document viewer (including
Markdown), data grid, link label, list view, menu, navigation pane, ribbon, tab
strip, tree view or the date picker calendar. These painters can generate pages,
resolve document resources or update layout and hit-test geometry during paint.
Capture returns `Unsupported` before painting these paths. Plain, rich and
Markdown source editors use existing scroll offsets without updating live
scrollbars. Pictures use the assigned bitmap or current decoded animation frame.
Pass the original paint arguments to base paint and renderer calls. Redirecting
a stock renderer to another control or reconstructing paint arguments revokes
capture.
`FullContent = true` always returns `Unsupported` before traversal. There is
no tiling or full-scroll fallback.

Capture repaints fresh premultiplied CPU bitmaps using the same control paint
entry point as Skia surfaces and Designer previews. TestHost shares the PNG
encoder but its whole-window test snapshot has a separate trust model. No GPU
readback occurs. Software and hardware windows can differ in font rasterization
and GPU-only content. Android supports the attached app tree only. No additional
native package, runtime code generation or reflection is required by capture.
AOT hosts still need their platform Skia assets and fonts, and custom painters
must support CPU canvases and the target's trimming configuration.

**Scheduling and limits.** One process-wide capture runs at a time. A second
request returns `Busy`. The UI phase checks up to 2,048 mounted controls at
depth up to 64 and invokes at most 512 paints totaling 4,194,304 source pixels
(16 MiB of four-byte rasters). Each dimension is capped at 8,192 pixels.
A worker resamples the clipped device raster with nearest-neighbor sampling
and encodes sRGB PNG. Output dimensions round up after multiplying by
`Scale` (default 1, greater than 0 through 4) and dividing by host density.
The default background is transparent. Set `Background` to composite over
another color. Output limits default to 2,097,152 pixels and 8,388,608 PNG
bytes. Lower either to a positive integer. The byte check precedes the managed
copy. Temporary Skia image copies, encoder storage and application allocations
are separate. Keep paint callbacks bounded and free of side effects.

Invalid arguments and wrong-thread calls throw synchronously. `Unavailable`
covers detached, closed or invisible targets. `LimitExceeded` rejects excess
work. Invalidation, tree changes, disposal or policy changes on the UI thread
can return `Stale`, even from another window on that thread. Request a fresh
capture after changes settle. Cancellation is cooperative between paints and
encoding steps, including a check after encoding. An in-progress native call
must return first. Painter and encoder errors can fault the task. Dispose the
result to clear borrowed PNG bytes. A completed export is detached and cannot
be revoked retroactively. Marshal any UI updates back to the UI dispatcher.

## Events

Layout observes layout passes. ParentChanged is raised once per actual reassignment. Do not mutate the tree from a background thread.

## Platform support

The control logic and managed rendering are shared. Windows is the primary runtime. Android support is experimental. The platform matrix lists the qualified host, input and accessibility scenarios.
See the [platform matrix](../platforms/android.md) for Android release evidence.

## Designer support

Built-in data preview can use supported serializable properties. Wire application event handling and runtime state in code. Toolbox presence and editability follow the type and property metadata.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

A generic container has no button or edit semantics. Use the appropriate role or a built-in control for actionable children.

## Related guides and API

- [Control fundamentals](control-fundamentals.md)
- [Control fundamentals](control-fundamentals.md) and [shared accessibility](../accessibility/semantic-model.md)
- [API reference](<xref:ModernFormsNext.Control>)
