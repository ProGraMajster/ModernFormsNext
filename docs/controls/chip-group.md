# ChipGroup

Type `ModernFormsNext.ChipGroup` in the `ModernFormsNext` package inherits
[FlowLayoutPanel](flow-layout-panel.md). The examples run together on the UI thread
with an existing `Form form` and the [standard imports](control-fundamentals.md#example-setup).

## Quick start

```csharp
var filters = form.Controls.Add(new ChipGroup { Width = 320, SelectionRequired = true });
```

## Configuration example

```csharp
filters.Multiple = true;
filters.RovingFocus = true;
filters.Spacing = 8;
var entries = new System.Collections.ObjectModel.ObservableCollection<ChipItem>();
filters.ItemsSource = entries;
```

## Interaction example

```csharp
foreach (string key in new[] { "Open", "Assigned", "Overdue" })
{
    entries.Add(new ChipItem(key, () =>
    {
        var item = new Chip { Text = key, Kind = ChipKind.Filter, Removable = true };
        item.RemovalRequested += (_, _) => entries.Remove(entries.Single(row => row.Key == key));
        return item;
    }));
}
```

## Properties

| Property | Default | Meaning |
| --- | --- | --- |
| `Multiple` | false | Permit multiple filters. Choices remain mutually exclusive. |
| `SelectionRequired` | false | Keep at least one eligible entry selected while one exists. |
| `RovingFocus` | false | Limit Tab stops to the active body and its visible close button. |
| `Spacing` | 6 | Gap on both axes in logical pixels, 0 through 1024. |
| `WrapContents` | true | Compact labels and wrap. False keeps a single row with horizontal overflow. |
| `AutoScroll` | true | Expose overflow through the existing scrollbars and touch path. |
| `ItemsSource` | null | Borrowed IReadOnlyList of keyed factories. |
| `SelectedKeys` | empty | Snapshot of checked keys in collection order. |

## Methods and behavior

In manual mode add live Chip instances to Controls with unique keys. The group manages
size, margins and tab stops. Use horizontal flow. Layout reserves at least 80 logical
pixels for removable chips and 40 for others. A smaller viewport scrolls. If a required
entry disappears or is individually hidden or disabled, the first eligible entry
takes its place when no selection remains. Hiding or disabling the whole group or
an ancestor preserves selection and blocks activation until the path is available again.
Closing or hiding the window also retires outstanding input.
To clear all selections, first set SelectionRequired to false and clear Checked on each chip.

Detach manual children before binding. Supply a filtered list and call RefreshItems after
nonobservable changes. Observable collections refresh automatically on the owning UI thread.
Keys use ordinal comparison. Duplicate or empty keys throw before changing the displayed
snapshot. Correct an invalid source before retrying. Factories must return fresh unparented
chips and must not mutate the source while it refreshes. Each refresh recreates the controls,
preserves surviving selections by key and disposes the previous controls and their owned
content. Keep persisted state in the application. Assign null to detach the source and
return to manual mode. Disposing the group also releases its subscription and children.

**Recovering from a failed refresh.** If a factory throws or returns a duplicate, disposed
or parented chip, the previous tree and subscription remain in place. The group disposes
fresh results it accepted. Correct the list and call RefreshItems, or assign a corrected
replacement. Once tree changes begin, application observers can already have seen the
new source. If attachment, detachment or layout fails, the group releases the subscription
and retires its partial tree. It propagates the original error. Chips moved by callbacks
stay with their new owner. Disposing or moving a newly attached chip interrupts publication
with InvalidOperationException. After correcting the callback, assign ItemsSource again
on the empty group. A disposed group cannot be reused. Selection and focus observers
run after publication and see the committed tree.

## Events

Observe CheckedChanged on each chip and read SelectedKeys. Required repair cannot be
vetoed. During ordinary changes a CheckedChanging handler may veto the transaction.
The group commits all affected Checked values before invalidating any chip for that
selection change. Invalidated observers can read the new keys immediately. If an
observer removes the selected chip, the group repairs required selection before
removal returns and queues the repair notifications. Nested activation cannot
override the change. An observer exception propagates without rolling back the
committed selection. It can interrupt CheckedChanged delivery, so read SelectedKeys
after handling an exception. Subsequent selection requests remain available.

Handle RemovalRequested to edit the application's collection. Without that handler an
accepted request leaves the borrowed list untouched. See [Chip event order](chip.md#events).

## Platform support

Windows and experimental Android use the shared flow engine. Managed Android input
and injected Windows DPI changes are qualification scenarios. Check physical devices
and assistive services separately.

## Designer support

Multiple, SelectionRequired, RovingFocus, Spacing and WrapContents are scalar settings.
Configure bound items, factories and behavioral callbacks in application code.

## Accessibility and practical considerations

Home and End select focus endpoints. Arrows wrap past disabled or hidden entries and
horizontal arrows mirror in RTL. Tab visits the close button when present.
Navigation skips passive text and lands directly on close for a removable passive tag. Reordering
retains focus by key. Filtering out a focused chip moves to the next eligible entry at
its old position or the preceding entry. Focus reveals offscreen chips.

## Related guides and API

- [Chip](chip.md), [FlowLayoutPanel](flow-layout-panel.md) and [ChipGroup API](<xref:ModernFormsNext.ChipGroup>)
- [ControlGallery Chips panel](https://github.com/ProGraMajster/ModernFormsNext/blob/develop/2.0.0/samples/ControlGallery/Panels/ChipPanel.cs)
