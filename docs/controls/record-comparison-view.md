# RecordComparisonView

Preview a metadata import one field at a time. The application supplies formatted values and classifies each change. The view collects explicit decisions without modifying the archive.

Type `ModernFormsNext.RecordComparisonView` in the `ModernFormsNext` assembly and NuGet package.
Inherits `Control`.

## Quick start

These examples continue in a single method on the UI thread with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup).

```csharp
var review = form.Controls.Add(new RecordComparisonView {
    Dock = DockStyle.Fill, AccessibleName = "Metadata import"
});
review.SetRows([
    new("title", "Title", new RecordDisplayValue("Station"),
        new RecordDisplayValue("Central Station"), RecordChangeKind.Modified, true),
    new("date", "Date", null, new RecordDisplayValue("1928"), RecordChangeKind.Added, true),
    new("tags", "Tags", new RecordDisplayValue(null),
        new RecordDisplayValue(""), RecordChangeKind.Modified, true),
    new("format", "Format", new RecordDisplayValue("Photo"),
        new RecordDisplayValue("Photo"), RecordChangeKind.Unchanged)
]);
```

The date was missing. The tags field was present with a null value and the import proposes an empty string. Missing, null and empty have separate display markers. Display strings may contain line breaks, whitespace or the same characters as a marker.

## Configuration example

```csharp
review.Labels = new RecordComparisonLabels(Before: "In archive", After: "From import");
review.ChangedOnly = true;
```

## Interaction example

```csharp
review.ChoicesChanged += (_, _) =>
    form.Text = $"{review.GetChoices().Count} visible decisions";
review.TryChoose("date", RecordChoice.Use);
var allExplicit = review.GetChoices(includeFiltered: true);
review.TryChoose("date", null);
```

The saved snapshot still contains the date decision. Clearing it in the view leaves the date undecided. Refresh your summary after changing the filter too.

## Inspecting full values

Click or tap **Details** on any field, or focus the field and press Enter. A [DocumentViewer](document-viewer.md) replaces the list temporarily. It wraps the complete label, status and both values as plain text. Use the up and down buttons or Page Up and Page Down to read successive pages. Arrow keys scroll by a line. Home and End reach the first and last pages. Back or Escape returns focus to the same field without making a choice.

A literal has a separate heading with its UTF-16 length. For example, a literal `(null)` appears below `Text [6]`, while a present null appears as `(null)` alone. Two spaces appear below `Text [2]`. The viewer receives the original string without trimming or markup interpretation. Translate `Literal`, `Missing`, `Null`, `Empty` and the navigation captions through `Labels`.

Only the inspected field needs a document. Replacing the snapshot, changing the filter or changing captions closes the document so a reused key cannot keep stale details on screen.

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `ChangedOnly` | `bool` | false | Hides exactly the rows marked Unchanged and resets navigation. |
| `Labels` | `RecordComparisonLabels` | English captions | Localizes headings, status, markers, actions and undecided state. |

## Methods and behavior

Call all review APIs on the creating UI thread before disposal. The application owns the input sequence. `SetRows` snapshots it synchronously and rejects blank keys or labels, null rows, unknown change kinds and ordinal duplicate keys before changing the review. A newer update during enumeration takes precedence.

Use a stable, case-sensitive string key per field in one dataset. Reordering equal rows preserves decisions through filtering and container recycling. A removed row or any change to its label, status, display values or permission drops its decision, even if its key is reused. For a different record or a new underlying proposal with identical display strings, call `SetRows([])` first or use a new view.

Rows default to read-only. `TryChoose` accepts Keep, Use or null for an editable, unfiltered key, including one outside the viewport. It returns false for missing, filtered or read-only keys and no-op requests. `GetChoices()` includes explicit decisions in the current filter. Pass true to include previous decisions hidden by filtering. Selection, navigation and filtering never approve a field. The view performs no parsing, merging or persistence.

## Events

`ChoicesChanged` runs synchronously after a change or after a replacement discards one or more choices. Filtering alone does not raise it. Read current choices in the handler. A newer mutation or disposal during refresh suppresses a stale notification.

## Platform support

Windows and experimental Android share Skia drawing, hit testing and the bounded [CollectionView](collection-view.md) host. The view owns its children. It stores an indexed snapshot proportional to the dataset and realizes controls only for the viewport and cache.

## Designer support

The Toolbox reads the Data category and the ChangedOnly property and ChoicesChanged event from standard metadata. Set rows and localized captions at runtime. The Designer does not serialize decisions or run a data provider.

## Accessibility and practical considerations

Tab into the list, navigate with Home, End and arrows, then press K to keep, U to use or Delete to clear. Click or tap the corresponding action. Each logical field exposes its full label, status, both values and current decision. Every field has an invokable Details button, including offscreen. Editable fields also have Keep and Use buttons. A choice change updates the logical field name and the state of both decision buttons. Old actions retire on source or filter replacement.

The status is textual and the chosen action has a check mark and stronger outline. The columns stack when available width or larger text requires it. The list shows single-line previews with ellipses. Inspect Details before deciding when a label or value is truncated. Avoid sensitive values in the supplied display text. Test translations at the target font scale.

## Related guides and API

- [CollectionView](collection-view.md)
- [Control fundamentals](control-fundamentals.md)
- Open RecordComparisonView in ControlGallery for the interactive archive example.
