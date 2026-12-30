# PatternEntryPad

Collect a sequence of points for a drawing or coordination exercise. The application decides how to use the result. Concealment is a visual option only. This widget provides no security boundary, authentication, verification or storage. Use the platform's authentication facilities for actual secrets.

Type `ModernFormsNext.PatternEntryPad` in the `ModernFormsNext` assembly and NuGet package.
Inherits [`Control`](control.md). The examples run consecutively on the UI thread with an existing `Form form`. The form owns the added controls.

## Quick start

```csharp
var pad = form.Controls.Add(new PatternEntryPad { AccessibleName = "Drawing exercise" });
```

## Configuration example

```csharp
pad.Columns = 4;
pad.Width = 320;
pad.AllowedNodes = new[] { 0, 1, 2, 3, 7, 11 };
pad.MinimumLength = 3;
pad.ShowNodeNumbers = true;
pad.DotDiameter = 40;
pad.ConcealTrace = true;
```

## Interaction example

```csharp
var alternative = form.Controls.Add(new Button { Top = 260, Width = 240, Text = "Finish alternate task" });
alternative.Click += (_, _) => form.Text = "Alternate task finished";
pad.AlternativeRequested += (_, _) => alternative.Select();
pad.PatternCompleted += (_, e) =>
{
    form.Text = e.Nodes.Count >= 3 ? "Exercise finished" : "Try again";
    pad.Reset();
};
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Rows` | int | 3 | 1–8. Changing dimensions restores all nodes. |
| `Columns` | int | 3 | 1–8. Configure both dimensions before the allowed set. |
| `AllowedNodes` | IReadOnlyList&lt;int&gt;? | null | Copied set of zero-based row-major indices. Null enables all, empty enables none. |
| `AllowRepeats` | bool | false | Permit returning to a target after choosing another. Consecutive samples on one target coalesce. |
| `IncludeSkippedNodes` | bool | true | Include available targets crossed in either direction, including diagonals. False uses sampled hits only. |
| `MinimumLength` | int | 1 | 1–256. Choose a reachable minimum for the available nodes and repeat policy. |
| `ConcealTrace` | bool | false | Hide the path and selected dot colors. Keyboard focus stays visible. |
| `DotDiameter` | int | 14 | 1–96 logical units, limited to half the shorter cell edge. |
| `PathWidth` | int | 4 | 1–48 logical units, limited to the painted dot radius. |
| `DotColor` | SKColor? | null | Theme foreground unless overridden. |
| `PathColor` | SKColor? | null | Theme accent unless overridden. |
| `ShowNodeNumbers` | bool | false | Display one-based labels. The scaled theme font is constrained by dot size and omitted below eight logical units. |
| `State` | PatternEntryState | Idle | Read-only phase. Contains no result. |

## Methods and behavior

Drag from an available dot and release on an available dot. Targets are discs of radius one third of the shorter cell edge. A fast stroke from the upper left to lower right of the default grid includes the center. Reverse direction reverses that order. Leaving the pad cancels immediately, even if the contact later returns. Starting between dots allows an enclosing panel to scroll.

Use arrows to move among available nodes, Space to choose, Enter to finish and Escape or Back to cancel. Tab moves focus normally. On the default grid, Space, Right, Right, Space, Enter returns indices 0, 1 and 2. A release or Enter below the minimum cancels. A 257th accepted node cancels the entire exercise. Cells smaller than four logical units cannot start an entry. For touch, allow at least 48 logical units per cell. The initial size is 240 by 240.

Call `Reset()` to clear the buffer and return to Idle. Input policy changes, detach, disabling, hiding, losing focus or capture, deactivation, resize, DPI changes, conflicting contacts and disposal interrupt pending input. A later release cannot revive it. Changing paint options repaints the same exercise. Invalid dimensions, node indices, lengths and drawing sizes throw `ArgumentOutOfRangeException`.

## Events

The first choice sets Pending. A valid release, Enter or accessible completion copies the logical indices, sets Completed and clears the buffer before raising `PatternCompleted` synchronously. The release path delivers the event before ordinary MouseUp subscribers. The read-only event snapshot belongs to the recipient. Resetting or starting a new entry in the handler leaves that new state intact. Cancellation sets Cancelled without raising completion. Starting again needs no explicit reset.

F2 and the alternative action cancel a partial exercise before raising `AlternativeRequested`. Subscribe to offer a separate application-owned task.

## Platform support

Windows is primary. In ControlGallery, select PatternEntryPad and try both pads in light and dark themes at 100% and 225%. Toggle the numbered trace, interrupt a drag and switch focus. The headless Gallery tests exercise those scales through framework rendering. Native display scaling and assistive technology require separate hardware checks.

[Experimental Android](../platforms/android.md) uses the shared touch route. Managed backend tests cover rotation, Back and activity host replacement. Confirm scaled text, TalkBack, touch target comfort, suspension and rotation on a device before relying on a particular host.

## Designer support

The scalar dimension, length, repeat, crossing, concealment, number and size options have default-value metadata. Set nullable Skia colors and the allowed set in code for portability across property editors. State and AllowedNodes are hidden from property browsing and serialization. Wire events in code. No pending or completed sequence property is available to persist. See the [Designer host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

Give the pad a stable accessible name. Available nodes have one-based names and Invoke actions. Complete, Cancel and the optional alternative are separate actions. Choosing a node does not update a semantic value, description or selection. The control does not log, copy to the clipboard or save a result. Ordinary input callbacks and application-enabled diagnostics can observe input. Avoid recording coordinates, event results or screenshots of user entries.

## Related guides and API

- [Control fundamentals](control-fundamentals.md)
- [Accessibility](../accessibility/semantic-model.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/develop/2.0.0/samples/ControlGallery/Panels/PatternEntryPadPanel.cs)
- [API reference](<xref:ModernFormsNext.PatternEntryPad>)
