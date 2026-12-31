# PieMenu

Display a paint palette with selectable wedges and a paged list in the same control. The palette uses its own bounds. Reserve space in the layout or place it above a drawing surface. It does not create a native popup, dismiss unrelated windows or take over an existing press from another control.

Type `ModernFormsNext.PieMenu` in the `ModernFormsNext` assembly and NuGet package.
Inherits `Control`.

The following blocks continue in one UI-thread method with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup).

## Quick start

```csharp
var palette = form.Controls.Add(new PieMenu { AccessibleName = "Paint tools" });
var brush = palette.Items.Add(new PieMenuItem { Text = "Brush", Weight = 2, Checked = true });
var color = palette.Items.Add("Color");
var blue = color.Items.Add("Blue");
palette.Items.Add("Paste").Enabled = false;
```

## Configuration example

```csharp
palette.InnerRadius = 36;
palette.OuterRadius = 116;
palette.StartAngle = 135;
palette.SweepAngle = 270;
palette.GapAngle = 4;
blue.ToolTipText = "Use blue ink";
```

## Interaction example

```csharp
brush.Command = new DelegateCommand(_ => form.Text = "Brush selected");
blue.Click += (_, _) => form.Text = "Blue ink";
palette.Selecting += (_, e) => e.Cancel = e.Item == blue && !brush.Checked;
var reopen = form.Controls.Add(new Button { Left = 300, Text = "Tools" });
reopen.Click += (_, _) => palette.Open(new Point(140, 140));
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Items` | `MenuItemCollection` | Empty | Root items. Child items form the next level. |
| `PreviewItem` | `MenuItem?` | null | Current highlighted command, including a disabled item. |
| `InnerRadius` | `int` | 28 | Logical pixels, 0 through 4096. The exact center always cancels. |
| `OuterRadius` | `int` | 120 | Maximum logical pixels, 1 through 4096. |
| `StartAngle` | `double` | -90 | Finite clockwise degrees from the right, modulo 360. |
| `SweepAngle` | `double` | 360 | Finite degrees greater than zero through 360. |
| `GapAngle` | `double` | 2 | Finite degrees from 0 through 360 per positive-weight entry. |
| `ListMode` | `bool` | false | Requests the list. The fitted view can also require a list. |

## Methods and behavior

The default size is 280 × 320 logical pixels. `Open(location)` resets to the root, remembers prior focus and requests focus. Pass control-local logical coordinates. The center is clamped above the footer and the radius shrinks to fit. An active press retains its original hit geometry and painted center through resize and font changes. When DPI changes, the frozen geometry scales from the original press DPI. Release outside the current control cancels. `Close()` drops the gesture, hides the palette and restores a still eligible focus owner if focus has not moved elsewhere. Reopening preserves settings. If an observer calls Open or Close synchronously, the latest session controls visibility and focus. Restore the table values to reset geometry and view preference.

Build a detached tree of distinct, live items. Insertion rejects cycles, duplicates, disposed entries and items owned elsewhere with `InvalidOperationException`. Remove a branch before transferring it. Assigning the same instance back to its own slot has no effect. Observer exceptions propagate after the collection and parent links change. Synchronous observers cannot invoke a palette entry during mutation. Branches open in place and ignore `ShowDropDown()`.

Plain items weigh 1. `PieMenuItem.Weight` accepts finite values from 0 through 1,000,000, default 1. Invalid numbers throw `ArgumentOutOfRangeException`. Zero reserves no angle and remains reachable in the list. Separators have no angle or action. Each positive weight receives its proportion of the sweep after reserving gaps. Half a gap borders each end. Lower radial and angular edges are inclusive, upper edges exclusive. Right-to-left mirrors x and horizontal navigation. Tiny spans can lack a physical hit pixel or clip text. Use the list for precise access.

More than 64 siblings, no remaining sweep or no radial thickness selects the list automatically. At most 64 rows paint per page. At least one row fits above the footer when the surface is at least two device pixels tall. Prev and Next page through siblings. At the first and last page the corresponding button is disabled and preserves the highlighted row. When a ring cannot be displayed, the disabled view button reads **List only** and F2 leaves the preference alone. Enlarging the control restores the requested view when a ring fits. Very narrow or short rows and buttons clip labels and icons. Supply enough room for the font and pointer targets. The full text remains available to accessibility clients. Moving within a page preserves accessibility entry identity. Paging publishes a structure change before announcing the new selection. Request the new children after paging. Retired entries stay unavailable even after returning to their page.

## Events

1. A primary mouse, pen or touch press inside the control starts preview. Holding does not run a command. Dragging preserves the prior preview within three degrees of a shared boundary, capped at one third of the new span. Gaps and the dead zone clear preview. Releasing over a disabled item, gap, center or outside the ring never dispatches a leaf.
2. After the owning pointer's MouseUp handlers return, an enabled target raises `Selecting`. Cancel synchronously to keep the palette open. A branch replaces the current ring without raising its Click. Footer buttons require a press and release on the same button.
3. A leaf uses menu availability checks, then `MenuItem.Click`, then the shared command path with a fresh availability query. Routed commands start at the palette unless a valid target is supplied. A successful unchanged selection closes after dispatch. Checked state is caller-controlled. Exceptions propagate and release the activation guard.
4. Capture loss, cancellation, focus loss, hiding, disablement or a structural change invalidates the press. Changing a binding, checked state, text, geometry or level during selection invalidates the remaining dispatch. A callback that opens another session keeps it open. Commands and bitmaps are borrowed. Disposing the palette disposes attached items. Dispose removed items yourself.

## Platform support

Windows uses framework mouse and keyboard dispatch and UI Automation. The Windows integration test injects 96 and 216 DPI into a native Gallery HWND. This does not change monitor DPI. Experimental Android uses the managed window backend and the Android accessibility mapper. A mounted 320 × 480 logical viewport at density 2 with enlarged text exercises touch and theme changes. This does not establish device rendering, hardware stylus pressure, system font scaling, TalkBack or physical monitor behavior.

## Designer support

The Designer can round-trip the two radii, three angles and list preference as scalar properties. The empty preview runs no commands. Build the item tree and assign images, handlers, commands and targets in code after initialization. Items and preview state are excluded from serialization.

## Accessibility and practical considerations

Set a descriptive `AccessibleName` and item text. Exposed entries include their position, tooltip, checked and submenu state. Disabled items cannot invoke. The palette uses theme foreground/background inversion and an outline for keyboard focus. F2 toggles list preference, arrows move, Home and End select endpoints, Enter and Space accept. Escape cancels an active gesture first. Otherwise Escape, Backspace or Back returns one level and closes at the root. Use Tab to leave without selecting. Switching view, opening, focusing and moving never run a command.

In ControlGallery choose **PieMenu**, compare the default ring with the weighted arc, choose Color then Indigo, and use Open to repeat. Press F2 to reach the same commands as rows.

## Related guides and API

See [Menu](menu.md), [ContextMenu](context-menu.md) and [control fundamentals](control-fundamentals.md).
