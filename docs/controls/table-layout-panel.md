# TableLayoutPanel

Places controls on a grid using row and column style rules. Use spans for shared headers or larger content areas.

Type `ModernFormsNext.TableLayoutPanel` in the `ModernFormsNext` assembly and NuGet package.
Inherits [`Panel`](panel.md).

Each example is a continuation of the previous one in a method on the UI
thread, with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup)
for imports, ownership and startup.

## Quick start

```csharp
var control = form.Controls.Add(new TableLayoutPanel { ColumnCount = 2, RowCount = 2 });
var title = control.Controls.Add(new Label { Text = "Settings" });
```

## Configuration example

```csharp
control.SetCellPosition(title, new TableLayoutPanelCellPosition(0, 0));
control.SetColumnSpan(title, 2);
```

## Interaction example

```csharp
control.Layout += (_, _) => System.Diagnostics.Debug.WriteLine(control.GetColumnWidths().Length);
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `RowCount` | `int` | 0 | Initial row count. |
| `ColumnCount` | `int` | 0 | Initial column count. |
| `GrowStyle` | `TableLayoutPanelGrowStyle` | AddRows | How the grid grows when capacity is exceeded. |

## Methods and behavior

SetCellPosition takes logical column and row coordinates. SetRowSpan and SetColumnSpan reserve adjacent cells. GetControlFromPosition retrieves the occupant of a logical cell.

### Optional track limits

```csharp
var caption = new ColumnStyle(SizeType.AutoSize) { MinWidth = 60, MaxWidth = 120 };
control.ColumnStyles.Add(caption);
control.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 1) { MinWidth = 90 });
control.RowStyles.Add(new RowStyle(SizeType.Absolute, 48) { MaxHeight = 40 });
control.RowStyles.Add(new RowStyle(SizeType.Percent, 1) { MinHeight = 32 });
control.Width = 130; // The 150-pixel combined minimum overflows by 20 without borders or padding.
caption.MinWidth = 40;
caption.MaxWidth = null; // Remove the cap, keeping the minimum.
```

The default minimum is zero. A nullable maximum defaults to `null` (unbounded).
Zero is a real cap. Set finite, nonnegative values with minimum at most maximum.
Invalid edits throw `ArgumentOutOfRangeException` before changing the style.
To move from 60–120 to 10–30, lower the minimum first. To move back, raise
the maximum first. Use `SuspendLayout` and `ResumeLayout` to batch edits on
the owning UI thread. One effective setter requests one owner layout and repaint.
Detached styles and repeated values make no request.

Each axis selects its own allocation policy. With no column bounds, columns keep
their original allocation, including last-column expansion, even if a row is
bounded. The converse applies to rows. The untouched axis also keeps the
original Panel preferred size based on live child bounds. An AutoSize child in
an AutoSize track can instead require natural measurement when the opposite
span reaches a flexible limit, clamps a fixed declaration or contains a bounded
nested table. This lets text wrap at its measured width.

* Limits use logical pixels rounded to nearest, with ties to even. The host scales
  the result once. Extreme track lengths and aggregate measurement saturate at
  1,073,741,823 logical pixels to leave coordinate arithmetic headroom.
* Padding reduces the viewport. Limits include child margins and exclude cell
  borders. The arrays from `GetColumnWidths()` and `GetRowHeights()` include one
  trailing border per strip. An interior border contributes once to a span.
  A zero strip still follows the framework's one-pixel child placement floor.
* Absolute sizes are clamped. AutoSize starts from child demand, including
  margins. Shorter spans are measured first and missing demand is shared
  across flexible cells with room inside the span. Rows use the final column
  widths for wrapping. Fixed row spans also constrain width measurement.
* Positive Percent values are weights. Shares pinned at a bound leave the
  remaining budget to other weighted tracks. Rounding residue goes to the
  last eligible logical percentage. Zero weight receives its minimum.
  Remaining excess grows AutoSize tracks from the logical end to their caps,
  then stays blank. RTL mirrors positions without reordering tracks.
* In a shortage, AutoSize shrinks from the logical end to its minima. Hard
  minima and clamped Absolute sizes can overflow. Use a scrollable container
  when the content must remain reachable. Recheck at large text sizes.
* Preferred size uses content demand and the percentage scale needed to
  accommodate it, limited by finite proposals where possible. A zero proposal
  is unconstrained. Measurement leaves the declared width, height and weights
  intact. A recursive preferred-size query returns the current size. A change
  during measurement or placement restarts that calculation, including when
  a style is replaced or the last bound is removed. Each calculation stops
  after eight passes. If callbacks keep changing the range, the last placement
  stands until the next layout. Stop the changes and call `PerformLayout()`
  to settle the final declaration.

## Events

Use inherited Layout after a sizing pass. Defer additional mutations so the layout cannot reenter indefinitely.

## Platform support

The control logic and managed rendering are shared. Windows is the primary runtime. Android support is experimental. The platform matrix lists the qualified host, input and accessibility scenarios.
See the [platform matrix](../platforms/android.md) for Android release evidence.

## Designer support

Select the table and edit **ColumnStyles** or **RowStyles** in Layout. Enter
ordered entries such as `AutoSize,0,60,120;Percent,1,90,*`. The four fields are
mode, declaration, minimum and maximum. Use a decimal point and `*` for an
unbounded maximum. Clear the field to restore implicit styles. Each collection
edit is one undo operation. Edit inherited collections in their declaring design.
The same entries persist in `.mfdesign`, feed the preview and generate typed
constructor calls. Existing designs without entries keep their original defaults.

Built-in data preview can use supported serializable properties. Wire application event handling and runtime state in code. Toolbox presence and editability follow the type and property metadata.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

Right-to-left layout can mirror the physical grid. Preserve logical tab order when coordinates are mirrored.

## Related guides and API

- [Right to left layout](../right-to-left-layout.md)
- [Control fundamentals](control-fundamentals.md) and [shared accessibility](../accessibility/semantic-model.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/master/samples/ControlGallery/Panels/TableLayoutPanelPanel.cs)
- [API reference](<xref:ModernFormsNext.TableLayoutPanel>)
