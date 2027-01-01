# WorkspaceSelector

Use a stack of shortcuts below a retained page when each area has its own list,
selection and scroll position. The footer keeps a **More workspaces** button
available even when no large shortcuts fit.

Type `ModernFormsNext.WorkspaceSelector` in the `ModernFormsNext` assembly and NuGet package.
Inherits `TabbedPage`.

The examples continue in one method on the UI thread with an existing `Form form`.
See [example setup](control-fundamentals.md#example-setup).

## Quick start

```csharp
var selector = new WorkspaceSelector();
form.Controls.Add(new PageHost { Page = selector, Dock = DockStyle.Fill });
foreach (string title in new[] { "Mail", "Calendar", "People", "Tasks", "Notes", "Archive" })
{
    var list = new ListBox { AccessibleName = title + " items" };
    for (int i = 1; i <= 40; i++) list.Items.Add($"{title} item {i}");
    selector.Pages.Add(new ContentPage { Title = title, Content = list });
}
```

## Configuration example

```csharp
var archive = (ContentPage)selector.Pages[5];
selector.ConfigureShortcut(archive, header: "Archive folders", separator: true);
selector.ShortcutHeight = 48;
selector.VisibleShortcutCount = 2;
```

## Interaction example

```csharp
selector.WorkspaceActivated += (_, _) => form.Text = selector.SelectedPage?.Title ?? "Workspaces";
if (selector.ActivateWorkspace(archive) && archive.Content is ListBox archiveList)
    archiveList.SelectedIndex = 12;
selector.Pages.Move(5, 2);
selector.ResetShortcutHeight();
selector.ResetVisibleShortcutCount();
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Pages` | `PageCollection` | Empty | Ordered pages owned while retained. |
| `SelectedPage` | `Page?` | null | Stable area key, independent of index or title. |
| `SelectedIndex` | `int` | -1 | Logical position, or -1 for no selection. |
| `VisibleShortcutCount` | `int` | 4 | Requested number of large shortcuts, at least zero. |
| `DisplayedShortcutCount` | `int` | 0 | Actual large rows after filtering and layout. |
| `ShortcutHeight` | `int` | 44 | Large row height in logical pixels, 24 through 256. |
| `FlowDirection` | `FlowDirection` | LeftToRight | RightToLeft mirrors placement while preserving logical order. |
| `IsOverflowOpen` | `bool` | false | Whether the in-tree flyout is open. |

## Methods and behavior

Use the page instance as the key. Store an application identifier separately if
you need to reconstruct a session. An empty ContentPage is valid. Add a ListBox,
NavigationPane or a custom scrollable Panel to each page. Its selection stays
with that control. Switching pages keeps each body alive, including the scroll
position subject to the body's normal range limits. A page without a list has
no item selection.

Drag the boundary up to expand or down to shrink. Only the initiating contact controls the drag. A resize, DPI change,
cancellation or Escape ends the gesture at its last committed count. Space
permits a 44-pixel footer, a 20-pixel grip and a 44-pixel body before the first
large row. Extra shortcuts use 44-pixel compact cells where they fit. The
remaining entries are available through the menu. Zero dimensions offer no
pointer target. Growing the selector restores the requested count.

Call `ConfigureShortcut` with all desired options on each call. A null header
tracks Title. Compact cells use the borrowed icon or first text element.
A custom painter receives a borrowed canvas and a compact flag. Keep the
label meaningful for assistive technology. Keep bitmaps alive until replaced
or removed and dispose them yourself. Filtering affects shortcut presentation
only. Calling the method with just the page restores its title and clears
overrides. Count and height have independent reset methods.

The first enabled addition selects automatically. Removal or disabling the
current area attempts the next enabled page, then the previous one, then
empty selection. Validation or a changing handler may veto a voluntary switch.
A successful removal closes the flyout and transfers the detached page to
the caller. Dispose it or add it to another host. Disposing the selector
disposes pages it still owns. Duplicate, disposed or already hosted pages and
out-of-range metrics are rejected. Use the UI thread for every mutation.

## Events

A shortcut invokes the cancellable `SelectedPageChanging` transaction, followed
by validation, committed presentation and `SelectedPageChanged`. Successful
activation then raises `WorkspaceActivated`, including when the same page is
invoked again. Reselection skips the change pair. Setting SelectedPage directly
or selecting a fallback does not activate. A newer selection during a callback
supersedes the earlier request. Exceptions after commitment propagate without
rolling back the page. `PagesChanged` observes committed membership or order.
`VisibleShortcutCountChanged` follows a changed request and its layout request.
Resizing without changing the requested count does not raise it.

## Platform support

Windows is primary. The Windows integration test sends DPI messages at 96 and
216 to an owned HWND, clicks through native mouse messages and invokes the
hidden Gallery entry from a separate UI Automation process. This cannot verify
physical monitor transitions. Experimental Android coverage uses managed
AndroidWindowImpl geometry, touch and accessibility with normalized appearance
signals. Device rendering, TalkBack and physical touch require a separate
[Android run](../platforms/android.md).

## Designer support

Author a PageHost with a WorkspaceSelector and nested Pages. The Designer
supports Title, SelectedIndex, FlowDirection, ShortcutHeight and
VisibleShortcutCount. Generation adds the pages before assigning the index.
Shortcut painters, borrowed images, filters, transient focus and flyout state
are runtime configuration. Use [Designer pages](../designer-pages.md) for the
nested ownership and preview rules.

## Accessibility and practical considerations

Use Up or Down on the grip, or Ctrl+Shift+Up or Down inside the selector.
Alt+Down opens the menu. Arrow keys traverse it. Enter activates a button.
Tab and Shift+Tab stay within the open menu. Escape dismisses it and returns
focus unless an observer has explicitly moved focus elsewhere. Multiple errors
during opening or closing are reported together with the initiating error first.
The menu also offers Show more and Show fewer actions.
It stays in the selector tree and lists all unfiltered pages, including
disabled entries. Use distinct titles for icon-only entries. A retired menu
entry cannot invoke a page. Protected, sensitive or explicitly hidden semantic
ancestry suppresses shortcut labels and actions. An inactive page hidden by
its host still has a reachable shortcut. If a semantic callback reparents the
control, the interrupted query or action fails closed.

In ControlGallery choose **WorkspaceSelector**, select an Archive item, scroll,
choose another area, press **Two large**, then **More…** and **Archive folders**.
Check the retained detail and scroll position. **All six** requests six rows
and **Reset** restores four rows of 44 logical pixels.

## Related guides and API

- [Page host](page-host.md), [tabbed pages](tabbed-page.md) and [navigation pane](navigation-pane.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/develop/2.0.0/samples/ControlGallery/Panels/WorkspaceSelectorPanel.cs)
- [API reference](<xref:ModernFormsNext.WorkspaceSelector>)
