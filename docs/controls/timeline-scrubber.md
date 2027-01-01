# TimelineScrubber

Seek within a finite time domain, inspect markers and optionally trim a loop.

Type `ModernFormsNext.TimelineScrubber` in the `ModernFormsNext` assembly and NuGet package.
Inherits [Control](control.md). The examples continue in one UI-thread method with an existing
`Form form`. See [example setup](control-fundamentals.md#example-setup).

## Quick start

```csharp
var ruler = form.Controls.Add(new TimelineScrubber
{
    AccessibleName = "Recording offset",
    Bounds = new Rectangle(16, 16, 540, 112),
    Maximum = TimeSpan.FromMinutes(12)
});
```

## Configuration example

```csharp
ruler.Markers = [
    new TimelineMarker("intro", TimeSpan.FromSeconds(5), "Introduction"),
    new TimelineMarker("edit", TimeSpan.FromSeconds(5), "Cut"),
    new TimelineMarker("outro", TimeSpan.FromMinutes(10), "Credits")
];
ruler.SnapToMarkers = true;
ruler.SelectionEnabled = true;
ruler.SetSelection(TimeSpan.FromSeconds(5), TimeSpan.FromMinutes(10));
ruler.SetViewport(TimeSpan.Zero, TimeSpan.FromMinutes(2));
```

## Interaction example

```csharp
TimeSpan requested = TimeSpan.Zero;
ruler.SeekRequested += (_, e) => requested = e.Time;
ruler.DragEnded += (_, e) => form.Text = e.Canceled ? "Canceled" : e.Time.ToString("c");
ruler.Position = TimeSpan.FromSeconds(6); // Clock update. requested remains zero.
```

## Properties

| Property | Initial value | Meaning |
| --- | --- | --- |
| `Minimum` | zero | Earliest signed offset |
| `Maximum` | one minute | Latest signed offset |
| `Position` | zero | Committed playhead, clamped to the domain |
| `VisibleStart` | zero | First visible tick |
| `VisibleEnd` | one minute | Last visible tick |
| `SelectionStart` | zero | Lower trim handle |
| `SelectionEnd` | one minute | Upper trim handle |
| `SelectionEnabled` | false | Enables both trim handles |
| `SnapInterval` | zero | Optional positive grid measured from Minimum |
| `SnapToMarkers` | false | Attract pointer edits within eight logical pixels |
| `Markers` | empty | Copied snapshot sorted by offset then ordinal ID |
| `SelectedMarker` | null | Explicit marker selection |
| `TickFormatter` | null | Optional pure label callback. Default uses the current culture and general duration format |

## Methods and behavior

All offsets use 100 ns ticks, including negative pre-roll and the full signed TimeSpan range.
SetDomain accepts equal endpoints, rejects reversed bounds, restores the full viewport and clamps
the playhead and trim. A full trim continues to span the whole recording. Assigning just one
domain limit moves the opposite limit when necessary. SetSelection clamps ordered endpoints
and rejects reversed input. SetViewport requires an ordered interval within the domain with
at least one tick unless the duration is zero. Offscreen values stay offscreen until a user edit
reveals them. Set the domain before assigning Position.

- Drag on the track or tap to seek. A marker tap selects the first ID at that time on release.
  Moving away, canceling the contact or starting a pinch abandons the pending tap.
  Ctrl+Left/Right visits each ID, including coincident points. Ordinary seeks clear selection.
  IDs must be nonblank and unique. Out-of-domain markers survive for later duration changes.
- Left/Right move by one grid step or one percent of the viewport, with a one-tick minimum.
  Horizontal movement mirrors in RTL. PageUp/Down move by about ten percent, at least one step.
  Home/End reach both endpoints, including a final partial grid interval. A nearby marker takes
  priority over the grid on interior pointer edits.
- Wheel, Up/Down, plus/minus or two touch contacts zoom. Shift+wheel, horizontal wheel,
  Shift+Left/Right or moving both contacts pan. A second touch cancels the pending seek on release.
- F6 cycles playhead, trim start and trim end. When handles coincide, use the upper handle
  below the track for start and the bottom handle for end. Handles stop at each other.
  Escape, lost capture, focus loss and replacement of the domain cancel a drag.

Snapshot construction sorts once. Painting skips dense clusters by binary search, draws wider
marks for groups and formats at most 32 labels. No control per point, automatic playback, frame
fetching, codec, timer or animation is involved. Applications supply their own UI-thread clock.
Pause clock assignments during a drag to avoid superseding the preview.

## Events

A playhead drag raises DragStarted, PositionChanging for distinct proposals, PositionChanged
when the committed value changes, SeekRequested once, then DragEnded.
Disposal, detachment and a replacement gesture suppress stale terminal callbacks. Keyboard and accessible
edits omit drag events. A canceled drag reports Canceled and has no seek. Trim edits raise
SelectionChanged instead of a seek. A programmatic Position assignment only raises PositionChanged
when the time changes. A handler that replaces state supersedes pending work. For example, if
PositionChanged adjusts the domain, the previous seek is suppressed. Disposal stops further callbacks.

## Platform support

Shared rendering and input support Windows and the experimental managed Android path.
Hardware, assistive technology and physical display changes require separate platform tests.
See the [platform matrix](../platforms/android.md).

## Designer support

The toolbox discovers the public control. Enter Minimum, Maximum, Position and SnapInterval
as invariant milliseconds in the property grid. A value of 0.0001 represents one tick. The
document stores canonical signed tick strings and generated C# reconstructs exact durations.
Set the domain before the position. Configure markers, formatter, view and trim in application
code. Preview uses literal properties without invoking application delegates.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

Give the slider an AccessibleName. RangeValue uses tick offsets relative to Minimum to retain
precision for small spans near very large timestamps. Double-based clients can round offsets
above 2^53. The invariant Value string preserves the exact signed time. Semantic controls
expose both enabled trim handles and previous/next marker actions.
Localize these with SelectionStartAccessibleName, SelectionEndAccessibleName,
PreviousMarkerAccessibleName and NextMarkerAccessibleName. Directional actions are available
only when a target exists. Clock updates announce whole-second transitions and endpoints. Pointer previews avoid
value announcements. Protected or sensitive ancestors suppress time and marker access.

## Related guides and API

- [TrackBar](track-bar.md) for bounded integers
- [ControlGallery demonstration](https://github.com/ProGraMajster/ModernFormsNext/blob/develop/2.0.0/samples/ControlGallery/Panels/TimelineScrubberPanel.cs)
- [API reference](<xref:ModernFormsNext.TimelineScrubber>)
