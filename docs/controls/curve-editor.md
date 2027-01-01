# CurveEditor

Edit a single numeric transfer function and sample it at any input. The optional
histogram shows the distribution of inputs behind the curve.

Type `ModernFormsNext.CurveEditor` in the ModernFormsNext assembly and NuGet package.
Inherits [Control](control.md). Run these examples in order on the UI thread
with a [configured form](control-fundamentals.md#example-setup).

## Quick start

```csharp
var editor = form.Controls.Add(new CurveEditor {
    AccessibleName = "Opacity transfer", Width = 360, Height = 220
});
```

## Configuration example

```csharp
editor.Curve = new CurveModel(
    [new(1, 0, 0), new(3, 128, .75), new(2, 255, 1)],
    maxX: 255, interpolation: CurveInterpolation.Smooth);
editor.Histogram = [.1, .2, .6, .8, .3, .1];
editor.SnapX = 1;
editor.SnapY = .05;
editor.ShowLabels = true;
```

## Interaction example

```csharp
editor.CurveChanged += (_, change) =>
    Console.WriteLine($"Opacity at 128 changed from {change.Before.Evaluate(128)} to {change.After.Evaluate(128)}");
editor.SelectedPoint = editor.Points[1];
editor.Curve = editor.Curve.Move(3, 128, .8);
double opacity = editor.Evaluate(128); // .8
```

## Properties

| Property | Meaning |
| --- | --- |
| `Curve` | Immutable committed snapshot. Defaults to the identity on [0,1] with fixed end inputs. |
| `Points` | Owned, read-only view of the committed knots, in increasing X order. |
| `SelectedPoint` | Initially the first knot. Assign by ID or clear with null. |
| `Interpolation` | Linear by default. Smooth uses a cubic with zero slope at each knot and no overshoot. |
| `Histogram` | Null or up to 4096 copied heights from 0 to 1. Equal-width bins cover the full domain. |
| `ShowGrid` | Ten divisions per visible axis by default. |
| `ShowAxes` | Shows the plot frame by default. |
| `ShowLabels` | Optional visible limit labels, omitted when space is insufficient. |
| `SnapX` | Nonnegative horizontal step from the input minimum, zero for continuous movement. |
| `SnapY` | Equivalent vertical step from the output minimum. |
| `Zoom` | Magnification from 1 to 64 on both axes. |
| `PanX` | Fraction of available horizontal travel, from 0 to 1. |
| `PanY` | Fraction of available vertical travel from the lower output bound. |
| `CurveData` | Invariant literal for the model excluding interpolation. |

## Methods and behavior

Construct a model from 2–4096 finite points. Positive IDs and inputs must be
unique. Point equality includes ID, X and Y. Construction copies and sorts
the data. Use a new snapshot to change bounds, reorder points or unlock
endpoints. Each bound pair must be finite and increasing. Locked input ends
must coincide with the domain limits. Their outputs remain editable.

Assign the result of `Add`, `Move` or `Remove` back to the editor. An invalid
insertion throws. A pointer insertion that snaps to an occupied input does
nothing. Moving past a neighbor stops at the closest representable input
on the original side, even when it is off-grid. Moving an output beyond
the range clamps it. Removal preserves locked ends and at least two points.
`Evaluate` holds the nearest output outside the outer knots. Nonfinite inputs
are rejected. Snap settings apply to gestures and keyboard steps. Direct
model and accessible value assignments retain full precision.

Click empty plot space to add a point, drag to move and right-click to remove.
Touch uses the same captured pointer path with a 22 logical pixel hit radius.
Page Up/Down selects the previous/next point. Home and End select the outer
points. Arrows move one snap interval or 1% of the full span. Insert splits
the next segment (the previous one at the end) if the snapped midpoint fits.
Delete removes the selection. Horizontal motion follows the mirrored RTL view.
Set zoom and pan from application controls. Resizing, scale and viewport changes
leave saved data untouched.

## Events

A drag previews a single knot without copying the full model on each move.
Release commits the new selection and model together. Other pointer buttons
do not end that drag. Changing plot geometry (including DPI, labels, direction
or size), assigning a model or changing selection cancels the pending gesture.
A replacement edit started from an invalidation handler takes precedence over
the interrupted operation. If an input handler and its cleanup both throw,
the input failure is first in the aggregate exception.
Escape, capture cancellation, hiding, disabling or detaching discard the preview.
A distinct snapshot assignment or completed data edit raises one synchronous
`CurveChanged` with immutable before/after values. Keep these for undo and guard
against recording your own replay. `SelectedPointChanged` follows when the
selected ID changes and the edit remains current. A nested assignment takes
precedence. Hiding, disabling or detaching during a callback retires pending
selection notifications. Handler exceptions propagate and never roll back an already published
snapshot. Use the UI thread for editor access. Detached models can be read on
other threads.

## Platform support

Windows and experimental managed Android surface input share the same model,
renderer and semantic actions. Physical touch, assistive technology and GPU
behavior require separate device validation. No chart package or animation
timer is needed. The editor owns and releases its cached drawing resources.

## Designer support

Choose CurveEditor in the toolbox. Edit the literal `CurveData` in the property
grid, for example `0,1,0,1,True;1,0,0;3,0.5,0.75;2,1,1`. The header contains
minX, maxX, minY, maxY and the lock flag. Each subsequent row contains ID, X
and Y. The preview reads bounded numeric literals without running application
callbacks. Interpolation is a separate property. Runtime selection, histogram
and model references are excluded from serialization.

## Accessibility and practical considerations

Give the editor a descriptive accessible name. Each point exposes an editable
invariant X,Y string and selection, focus, increment and decrement actions.
A ring distinguishes selection without relying on color. The curve uses the
current foreground and moves immediately, including with reduced motion.
On hosts exposing a high-contrast palette, its foreground and background
replace the plot colors while active. Applied theme text scaling controls the
size of axis labels.
At high zoom, adjust pan to reveal offscreen points. A retained point peer
stops exposing data and actions if the editor or an ancestor becomes hidden
from accessibility or protected. Removing its ID permanently retires that peer.
Reordering IDs preserves the live peers and announces a structure change.
Histogram inputs must report a stable count. A new assignment made while
reading the source wins over an older copy.

## Related guides and API

- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/develop/2.0.0/samples/ControlGallery/Panels/CurveEditorPanel.cs)
- [CurveEditor](<xref:ModernFormsNext.CurveEditor>) and [CurveModel](<xref:ModernFormsNext.CurveModel>)
