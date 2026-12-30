# DataGridView

Displays managed columns and rows with selection, scrolling, sorting and supported cell editing. Choose explicit columns when display order or formatting matters.

Type `ModernFormsNext.DataGridView` in the `ModernFormsNext` assembly and NuGet package.
Inherits [`Control`](control.md).

Each example is a continuation of the previous one in a method on the UI
thread, with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup)
for imports, ownership and startup.

## Quick start

```csharp
var control = form.Controls.Add(new DataGridView());
```

## Configuration example

```csharp
control.DataSource = new[] { new { Customer = "Northwind", OpenOrders = 3 } };
control.ReadOnly = true;
```

## Interaction example

```csharp
control.SelectionChanged += (_, _) => form.Text = $"Row {control.SelectedRowIndex}";
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `DataSource` | `IList` | null | Optional bound data. |
| `ReadOnly` | `bool` | false | Suppresses editing when true. |
| `CurrentCell` | `DataGridViewCell` | null | Current cell when a row and column are selected. |

## Methods and behavior

Use BeginEdit, EndEdit or CancelEdit around the current editable cell. SortByColumn orders the selected column using grid semantics. GetCellBounds exposes its visible geometry.

## Events

CellBeginEdit, CellEndEdit and CellValueChanged cover the edit lifecycle. Observe SelectionChanged separately from a committed value.

## Platform support

The control logic and managed rendering are shared. Windows is the primary runtime. Android support is experimental. The platform matrix lists the qualified host, input and accessibility scenarios.
See the [platform matrix](../platforms/android.md) for Android release evidence.

## Designer support

The standard Designer previews available metadata and serializable appearance. Supply runtime data, templates, delegates and native integrations in code.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

The grid exposes row/column, header, selection and value semantics. Check accessibility and editing for each custom cell presentation.

## Editable rows and explicit columns

Use explicit columns and rows when the application owns the values rather
than projecting a source. Pick `CellSelect` when the user's operation acts
on one cell.

```csharp
var editable = form.Controls.Add(new DataGridView
{
    SelectionMode = DataGridViewSelectionMode.CellSelect,
    RowHeadersVisible = true
});
editable.Columns.Add("Customer", 160);
editable.Columns.Add("Open orders", 90);
editable.Rows.Add("Northwind", "3");
editable.SelectedRowIndex = 0;
editable.SelectedColumnIndex = 1;
editable.CellValueChanged += (_, _) => form.Text = "Orders updated";
```

For a bound read-write grid, make sure the model property is writable and
the cell type supports editing. A read-only model is useful for the
projection shown above. When selecting a cell programmatically, use
`BeginEdit()` to request editing and inspect the result before assuming an
editor is open. The native accessibility guide documents value and reveal
patterns for the default cell path.

## Review a page or all matching items

Keep a [QuerySelection](<xref:ModernFormsNext.QuerySelection>) in the application
when bulk review spans unloaded pages. This portable model is independent of
the grid's current cell, single selection, data binding and paging strategy.
Use it on one thread, normally the UI thread. It never fetches rows, updates
controls, executes a query or performs the reviewed action.

Supply a stable query token covering filter and access scope, and a revision
pinning **exact eligible membership**. Obtain these from the authoritative
source. A mutable filter, a page number or a saved search that resolves to
the latest results cannot pin membership. Use nonblank canonical string keys,
compared ordinally and case-sensitively, for the same entity across pages.
Only mark a row eligible after confirming membership for these tokens.
Unresolved and disabled rows default to ineligible and do not change stored
keys. If actual eligibility changes, start a new revision.

```csharp
var selection = new QuerySelection("team-7/open", "v12", 100_000);
var request = selection.Current; // Capture before loading the page.
QuerySelectionRow[] page =
[
    new("order-17", true), new("order-23", true), new("locked")
];
selection.SetPage(request, page, true); // Two explicit keys.
selection.SelectAllMatching(selection.Current);
selection.SetPage(selection.Current, [page[0]], false);
var review = selection.Current;
var header = selection.ProjectPage(review, page);
form.Text = $"{header.State}: {review.SelectedCount} selected"; // 99,999
selection.Reset(review, "team-7/open", "v13"); // Unknown total, empty selection.
selection.SelectAllMatching(selection.Current);
var countRequest = selection.Current;
selection.ResolveEligibleTotal(countRequest, 120); // Still all matching, now 120.
```

- Capture the snapshot for each load and discard a late response if it no
  longer equals `Current`. Also check the requested page is still visible.
  Never relabel an old response with a fresh snapshot. A foreign or stale
  snapshot throws `InvalidOperationException`, even after returning to the
  same filter. Reset always invalidates requests. Use `Clear` to return to
  explicit mode within the current revision.
- `SetPage` and `ProjectPage` enumerate the supplied page once. Duplicate keys
  anywhere on a page (even disabled rows), blank keys and evidence exceeding
  a known eligible total throw `ArgumentException`. No partial changes are
  published. Repeated keys on separate pages retain the same selection.
  If an iterator changes selection, its newer state survives. Enumeration
  errors propagate. The model cannot verify claims about unseen members.
- `ProjectPage` counts eligible rows only. Disable an empty header and show it
  unchecked. A partial selection displays `Indeterminate`. Activating a mixed
  header can select that page. Only `SelectAllMatching` enters whole-query
  mode. It needs no rows. Storage tracks explicit keys or exclusions plus
  temporary page data. `SelectedCount` is exact in explicit mode. In whole-query
  mode it is the eligible total minus exclusions, or null for an unknown total.
- For a late authoritative count, call `ResolveEligibleTotal` with the snapshot
  captured for that count request. Resolution preserves keys, exclusions and mode
  without reading any rows. The earlier snapshot keeps its unknown total.
  A count below the number of stored keys is invalid. Repeating the same known
  total has no effect. A different known count or changed membership requires
  a new revision and `Reset`. Never attach a stale count to a newer request.
- `Changed` delivers the committed snapshot synchronously once per change.
  Read its local `Version` for ordering. A handler can project rows but must
  defer further writes. A throwing handler stops delivery without rollback.
  Unsubscribe long-lived observers when leaving the view.
- Show the captured query, revision, count and included keys (or exclusions
  when `AllMatching` is true) for review. The example's old review remains
  pinned to v12. Discard an obsolete review in the UI. At execution the
  backend must **atomically** compare query and revision, verify authorization
  and eligibility, and perform the action against that pinned set. Reject
  expired or mismatched tokens and request fresh review. A client-side
  version check alone cannot protect against concurrent source changes.

In **ControlGallery → Query selection**, press Space on **Select page**,
choose **All matching**, uncheck item 1, then go forward and back. The mixed
header reports one of two eligible items. **Review only** shows the exclusion.
**Change filter** clears the proposal and shows an unknown total (`?`).
The sample uses shared controls with managed mouse, keyboard and touch tests.

## Related guides and API

- [Accessibility/grids and calendars](../accessibility/grids-and-calendars.md)
- [Control fundamentals](control-fundamentals.md) and [shared accessibility](../accessibility/semantic-model.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/master/samples/ControlGallery/Panels/DataGridViewPanel.cs)
- [API reference](<xref:ModernFormsNext.DataGridView>)
