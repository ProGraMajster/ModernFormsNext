# DescriptionList

Show one record as labeled, read-only values. Fields stay in source order when the available width changes. A missing value still has a position. A hidden field occupies no space and creates no child or accessibility peer.

Type `ModernFormsNext.DescriptionList` in the `ModernFormsNext` assembly and NuGet package.
Inherits [Panel](panel.md). These examples continue in one method on the UI thread with a [configured form](control-fundamentals.md#example-setup).

## Quick start

```csharp
var details = form.Controls.Add(new DescriptionList
{
    Dock = DockStyle.Fill,
    AutoScroll = true,
    Title = "Archive recording"
});
details.SetFields(
    new DescriptionField("title", "Track", "Coast"),
    new DescriptionField("credit", "Credit", null));
```

## Configuration example

The same list can switch from explicit descriptors to a live source. Keep keys independent of labels and translated strings.

```csharp
var record = new System.Collections.ObjectModel.ObservableCollection<DescriptionField>
{
    new("length", "Duration", 72.5m)
    {
        Formatter = (raw, culture) => ((decimal)raw).ToString("F1", culture) + " s"
    },
    new("status", "Status", "Ready")
    {
        ContentFactory = () => new Label { TextAlign = ModernFormsNext.ContentAlignment.MiddleCenter }
    },
    new("url", "Recording", "https://example.invalid/archive/coast.opus")
    {
        FullWidth = true, AllowCopy = true
    }
};
details.Columns = 2;
details.MinimumColumnWidth = 245;
details.LabelPercent = 35;
details.ShowColon = details.ShowBorder = details.ShowSeparators = true;
details.Bind(record, field => field);
```

## Interaction example

```csharp
record[0] = record[0] with
{
    ActionText = "Extend",
    Action = new DelegateCommand(() =>
        record[0] = record[0] with { Value = (decimal)record[0].Value! + 1 })
};
details.Culture = System.Globalization.CultureInfo.GetCultureInfo("de-DE");
record.RemoveAt(1);
```

Open **DescriptionList** in ControlGallery. Focus **Update**, narrow the window to a single column and widen it again. Press Space. Duration advances by one second, Credit disappears and the action retains focus. The long URL wraps. Only Source has a copy button.

## Properties

| Property | Default and behavior |
| --- | --- |
| `Title` | Empty. Null or empty removes the header. |
| `Columns` | 0 selects automatic sizing, up to 64. A fixed 1–64 count collapses as space runs out. |
| `MinimumColumnWidth` | 280 logical units, range 48–4096. A single column can shrink further. |
| `LabelPercent` | 0 measures labels. Values 1–99 request a percentage of each field's width. |
| `Stacked` | False. True always places values below labels. Compact horizontal fields also stack when text needs space. |
| `Gap` | 8 logical units, range 0–128. Separators reserve at least one unit between rows. |
| `ShowColon` | False. A visual suffix leaves the label's accessible name unchanged. |
| `ShowBorder` | False. Enables an inset outline. |
| `ShowSeparators` | False. Draws a rule between field rows. |
| `ValueAlignment` | TopLeft. Physical placement of standard text. Custom content controls its own alignment. |
| `Culture` | Null uses the current culture when projected. Set a culture explicitly or call RefreshFields after a culture change. |
| `RightToLeft` | Inherits. Mirrors column positions and label placement while retaining logical order. |

## Methods and behavior

Use `SetFields` for a snapshot and `Bind` for a repeatable sequence. The four-argument overload accepts separate key, label and value selectors. The descriptor overload also controls formatting, commands, icons and content. Use `RefreshFields()` for silent mutations. Call `SetFields()` to release the binding and remove all fields. This keeps presentation settings. Reset those independently to the defaults above.

Projection rejects null descriptors, blank labels or keys, duplicate ordinal keys including hidden fields, nonpositive spans and blank action captions. A span is limited to the current column count. `FullWidth` begins a separate row. Null values bypass the formatter. Null or empty formatted output displays an em dash without a copy button. Hide sensitive data with `Hidden`. Disabling copy alone leaves displayed text available to assistive technology.

A factory must return a fresh, unparented control. The list sets its text, accessible name and bounds. Equal factory delegates with the same key retain the control. Changing factories, removing or hiding a field, or disposing the list releases owned content. Keep the borrowed icon bitmap alive while assigned. Use appropriately sized icons, short action captions and a scrollable container for large records. `GetPreferredSize` measures the required height at a given width.

For a bounded record, use the quick start's fill docking and automatic scrolling. The width available for columns excludes padding, the optional outline and the visible vertical scrollbar. A change in scrollbar visibility can cause a second layout pass. The final row remains reachable after narrowing and widening a scrolled record. For content-sized height in a FlowLayoutPanel, set `AutoSize = true` and let the parent supply the width. Updating the fields requests a new parent layout.

## Events

Make changes and raise source notifications on the owning UI thread. Collection and property changes synchronously project fields, validate keys, format visible values and prepare factories before publishing children and requesting layout. Avoid changing the list from selectors, formatters and factories. Recursive projection throws. Invalid keys, formatter failures and factory errors leave the last valid controls in place. A notifying item must keep its key until removal. Repair a rejected observable edit at the source and refresh before using commands again.

Child callbacks such as ControlAdded, TextChanged and SizeChanged must not rebind the list or change its ownership during publication. Schedule those edits after the update returns. Once child changes begin, callbacks can have irreversible effects. If publication fails, the list clears the partial record, detaches subscriptions, retires commands and releases its owned content before propagating the error. A surviving list can be populated again. Disposing it stops publication.

Buttons follow normal focus and input handling. Click precedes command execution. Rebinding during a press or during Click prevents that activation from running either the previous or replacement command. A fresh activation uses the new binding. Actions receive the raw value. Omit `Action` to suppress them. Copy is opt-in and writes the formatted value. `TryCopyAsync` returns false on rejection or clipboard failure. Once handed to the platform, a write can finish after removal or rebinding. It cannot be revoked and completion never updates the new record.

## Platform support

Windows uses the framework's Skia renderer, buttons, clipboard service and HWND accessibility bridge. The native integration scenario drives 100% and 225% through WM_DPICHANGED. This exercises the window path without requiring a physical monitor switch. Experimental Android coverage uses the managed window backend with density 2.25, enlarged text, theme switching, touch and accessibility projection. Device input, platform clipboard permissions and TalkBack require separate device checks.

## Designer support

The Designer can persist the scalar presentation properties above except Culture. Column count and minimum width, and stacked mode and label percentage, are independent and can be assigned in either order. Invalid numeric ranges throw before assignment. Reset properties individually using the property grid. Supply fields, factories, icons, culture, selectors and commands in C# after initialization. Do not author or serialize generated child controls.

## Accessibility and practical considerations

The heading precedes label, named value and optional buttons in source order. `GetFields()` returns a borrowed snapshot of visible key, label and value pairs. Each value's accessible name includes its label. Buttons include the field name. Keyboard, touch and accessibility activation use the actual button controls. Reflow moves existing children, preserving selection. Removing a focused child uses the framework's ordinary focus retirement.

## Related guides and API

See [Label](label.md), [Button](button.md), [Panel](panel.md) and [TableLayoutPanel](table-layout-panel.md). The code-first types are `ModernFormsNext.DescriptionList` and `ModernFormsNext.DescriptionField`.
