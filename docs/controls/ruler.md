# Ruler

Display coordinates beside a viewport or slide a scale beneath a fixed cursor.

Type `ModernFormsNext.Ruler` in the `ModernFormsNext` assembly and NuGet package.
Inherits [Control](control.md). Run these examples in sequence on the UI thread with an existing
`Form form`. See [example setup](control-fundamentals.md#example-setup).

## Quick start

```csharp
var scale = form.Controls.Add(new Ruler { Dock = DockStyle.Top, AccessibleName = "Drawing coordinate" });
```

## Configuration example

```csharp
scale.SetRange(-500, 500);
scale.Origin = -20;
scale.Zoom = 4;
scale.MajorInterval = 20;
scale.MinorInterval = 2;
scale.UnitFormatter = n => $"{n:G5} u";
scale.Value = 10;
double x = scale.ValueToPosition(10); // 120 with no left padding or border
double coordinate = scale.PositionToValue(x);
```

## Interaction example

```csharp
scale.Editable = true;
scale.SnapToTicks = true;
scale.ValueChanging += (_, e) => e.Cancel = e.NewValue > 400;
scale.ValueChanged += (_, _) => form.Text = $"Coordinate {scale.Value}";
scale.FixedCursor = true;
scale.Marker = RulerMarker.Triangle;
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Minimum` | double | 0 | Inclusive lower bound. |
| `Maximum` | double | 100 | Inclusive upper bound. |
| `Value` | double | 0 | Bindable reading. Programmatic writes clamp and preserve fractions. |
| `Orientation` | Orientation | Horizontal | Horizontal increases rightward, vertical downward. |
| `Mirrored` | bool | false | Reflect the entire axis about the content center. |
| `Origin` | double | 0 | Coordinate at the displaced start in normal mode. |
| `Offset` | double | 0 | Displacement in logical pixels along the increasing axis. |
| `Zoom` | double | 1 | Logical pixels per measurement unit. |
| `MajorInterval` | double | 10 | Label and page step in measurement units. |
| `MinorInterval` | double | 1 | Minor tick, arrow and snap step. |
| `UnitFormatter` | Func<double, string>? | null | Pure UI-thread callback for labels and accessible text. Null uses current-culture G12. Empty text suppresses a label. |
| `Marker` | RulerMarker | Line | Line, Triangle or None. |
| `FixedCursor` | bool | false | Center the current reading plus Offset and move the scale instead. |
| `Editable` | bool | false | Allow pointer, keyboard and semantic editing when the bounds differ. |
| `SnapToTicks` | bool | false | Round user input to the nearest minor multiple from zero. Ties go away from zero. Endpoints remain reachable. |

## Methods and behavior

The default size is 240 by 36 logical pixels. Size a vertical ruler explicitly. The normal
position is the start of `LogicalPaddedClientRectangle` plus `Offset + (value - Origin) * Zoom`.
For a mirrored axis subtract that distance from the far edge. Fixed mode substitutes the
center and Value for the start and Origin. The saved Origin applies again when fixed mode ends.
For example, pan a view 12 logical pixels to the right by adding 12 to Offset on an unmirrored
axis. Change the formatter to convert displayed units while keeping bindings in world coordinates.
Physical units require explicit application calibration. Display density alone cannot establish them.

Use `ValueToPosition` for unclipped logical coordinates and `PositionToValue` for bounded input.
Both include asymmetric borders and padding. Preserve doubles until painting. Extreme projections
saturate at finite double limits. Inversion cannot recover differences lost to floating-point precision.
Nonfinite arguments, nonpositive zoom or intervals, inverted ranges and undefined enum values throw
`ArgumentOutOfRangeException`. Use `SetRange` to move both bounds together. Equal bounds give one
read-only reading. A marker outside the visible scale is hidden.

`GetVisibleTicks()` yields minor then major series in increasing value order. Both grids start at
multiples of the interval from zero. Coincident major marks overlay minor ones. Each series skips
offscreen values, doubles its stride for dense scales and stops at 512 marks or loss of numerical
progress. The renderer measures single-line glyph bounds, keeps the first fitting major label in
value order and leaves a three-logical-pixel gap before the next. Changes invalidate painting.
The renderer borrows the canvas and style typeface and disposes temporary Skia resources.

To reset, disable editing and fixed mode, clear the formatter, restore the table defaults and
call `SetRange(0, 100)` before assigning zero. Existing bindings and veto handlers still apply.
The gallery Reset button restores its example viewport, reading and units.

## Events

An effective change raises `ValueChanging` before committing the bounds and reading. Cancellation
also rejects any bound change requiring that clamp. A nested change supersedes the old proposal.
After invalidation, `ValueChanged` observes the new value, followed by accessibility notifications.
Unchanged readings raise neither event. A bound-only change updates range metadata. For two-way
editing set a BindingContext and bind Value with DataSourceUpdateMode.OnPropertyChanged.

## Platform support

Windows is the primary target. Android is experimental. Its host scales the borrowed canvas and
converts physical pointer coordinates to logical pixels. Managed rendering and input tests cannot
establish device behavior, TalkBack speech, physical calibration or mixed-monitor transitions.
See the [platform matrix](../platforms/android.md).

## Designer support

The metadata reader exposes the numeric, Boolean and enum properties above with their defaults.
Configure UnitFormatter, bindings, veto handlers and coordinated panning in C#. Use SetRange in
code for a wholly negative range when assignment order matters. See the
[Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

Provide a distinct AccessibleName for each axis. Passive scales have no tab stop. The slider exposes
RangeValue, read-only when unavailable or passive. In edit mode, drag the marker or drag the scale
under a fixed cursor. Arrow keys follow the axis. Home and End select the bounds, Page Up increases
and Page Down decreases. The ruler does not consume wheel input.

The first contact inside the editable scale owns the drag. Other contacts on that ruler cannot move
or release it. Releasing or canceling the owner, canceling all input, losing focus or capture, disabling
the ruler or reconfiguring the scale ends the drag. A change to bounds, padding, borders or DPI
invalidates the drag anchor before the next move. Start a new drag in the updated geometry.
Passive rulers and touches in the padding leave scrolling to the surrounding viewport.

Collapsing an editable range to a single reading retires focus, clears TabStop and reports a read-only
range. Tab can then reach the next eligible control. Restoring a nonempty interval while Editable
remains true restores selectability and TabStop without stealing focus.
Allow additional height or width for larger fonts and long unit names.

## Related guides and API

- [Semantic model](../accessibility/semantic-model.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/develop/2.0.0/samples/ControlGallery/Panels/RulerPanel.cs)
- [API reference](<xref:ModernFormsNext.Ruler>)
