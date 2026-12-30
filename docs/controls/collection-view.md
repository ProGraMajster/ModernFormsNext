# CollectionView

Binds a data sequence to reusable control containers. The viewport creates the controls it needs and can recycle detached containers as it scrolls.

Type `ModernFormsNext.CollectionView` in the `ModernFormsNext` assembly and NuGet package.
Inherits `ItemsControl`.

Each example is a continuation of the previous one in a method on the UI
thread, with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup)
for imports, ownership and startup.

## Quick start

```csharp
var control = form.Controls.Add(new CollectionView());
```

## Configuration example

```csharp
control.ItemsSource = new[] { "Alpha", "Beta", "Gamma" };
control.SelectedIndex = 1;
```

## Interaction example

```csharp
control.ItemInvoked += (_, args) => form.Text = $"Item {args.Index}: {args.Item}";
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `ItemsLayout` | `ItemsLayout` | Stack | Selects stack, wrap or justified geometry. |
| `JustifiedOptions` | `JustifiedLayoutOptions` | Square previews | Runtime aspect ratios, row heights and spacing. |
| `ItemsSource` | `IList` | null | Provides the items. |
| `ItemTemplate` | `IItemContainerFactory<Control>` | null | Defines container creation and binding when supplied. |
| `DataTemplate` | `DataTemplate` | null | Creates one reusable control shape and prepares it with typed source values. |
| `SelectedItem` | `object` | null | Current logical selection. |

## Methods and behavior

RefreshItems() re-reads a source that does not send collection-change notifications. Use the virtualization snapshot APIs for diagnostics and the [template guide](../collection-view.md#runtime-templates) for reuse.

## Justified archive rows

Set `ItemsLayout.Justified` for portrait and landscape previews. The provider
returns cached width divided by height for a logical index. Keep its index
mapping in sync with the source, including insertions and moves. The control
does no image I/O. A template draws the preview in the resulting bounds.
The **Justified gallery** page in ControlGallery demonstrates this with 10,000
synthetic prints.

```csharp
double?[] ratios = [0.5, 2, null];
control.JustifiedOptions = new JustifiedLayoutOptions(
    i => ratios[i], targetHeight: 120, minimumHeight: 80, maximumHeight: 180, spacing: 4);
control.ItemsLayout = ItemsLayout.Justified;

// After a batch of metadata arrives, on the owning UI thread
ratios[2] = 1.5;
control.InvalidateAspectRatios();
```

The example uses the default heights and gap in logical pixels. Leave
`ItemOrientation` vertical and `VariableItemSize` false. Incompatible changes
throw `InvalidOperationException`. The default provider is null. Missing,
nonfinite and out-of-range ratios outside 1/8 through 8 use a square.
The callback runs synchronously on the UI thread and exceptions propagate.
Designer persists the layout choice. Set the borrowed provider and policy
in application code.

Rows take consecutive items near the target height and share rounded edges
to keep the gap exact. Whole rows fit the width unless the maximum height
leaves trailing space. The final row stays left aligned and never grows above
the target. A single wide print can shrink below the minimum to fit, with a
one-pixel floor. Zero usable width realizes no prints. An extent exceeding
the integer scroll range throws `OverflowException`. Use a bounded source
window in that case. Scrollbar visibility is decided at full width. If
narrowing shortens the content enough to fit, one pixel of scroll range
keeps the scrollbar stable.

A source change, new policy or explicit invalidation rebuilds the metadata
and row index in linear time and space. Batch late corrections. A width
change reuses the ratios. Repacking retains the first visible occurrence
and its offset where the new row height and scroll range allow. A reset
discards occurrence identity. Ordinary scrolling uses binary search and
realizes intersecting rows plus `CacheItemCount` extra occurrences on each
side. Compare `AspectRatioReadCount` and `PackedItemCount` in
`GetVirtualizationSnapshot()` with live and created container counts.
A scrollbar probe can pack the same data twice without extra provider calls.

Up and Down select the closest horizontal center in the adjacent row, with
ties going to the earlier index. Left and Right follow source order.
`ScrollToItem` and accessible reveal use the same index without changing
selection. Logical items remain available even when their visual is recycled.

## Events

ItemInvoked reports the data item and index. The shared selection APIs keep the logical selection independent from realized controls.

## Platform support

The control logic and managed rendering are shared. Windows is the primary runtime. Android support is experimental. The platform matrix lists the qualified host, input and accessibility scenarios.
See the [platform matrix](../platforms/android.md) for Android release evidence.

## Designer support

The standard Designer previews available metadata and serializable appearance. Supply runtime data, templates, delegates and native integrations in code.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

Expose meaningful item labels and keep template reset behavior compatible with recycling. Offscreen rows can have logical semantics without a persistent child Control.

## Large observable sources

Keep an indexed observable source on the UI dispatcher. Selection belongs to
the source occurrence, independently of the realized row. When changing the
same instance of a plain list, call `RefreshItems()` to notify the control.

```csharp
var entries = new System.Collections.ObjectModel.ObservableCollection<string>();
for (var index = 0; index < 10_000; index++)
    entries.Add($"Entry {index}");
control.CacheItemCount = 2;
control.ItemSize = new Size(240, 32);
control.ItemsSource = entries;
control.SelectedIndex = 9000;
control.ScrollToItem(9000);
```

A real application can assign an `IItemContainerFactory<Control>` to
`ItemTemplate`. Create an unparented row, bind the current occurrence in
`PrepareContainer`, and clear its subscriptions and transient state in
`ClearContainer`. The host owns returned containers. The detailed guide
shows a full factory and selection behavior across indexed source mutations.

## Related guides and API

- [Collection view](../collection-view.md)
- [Control fundamentals](control-fundamentals.md) and [shared accessibility](../accessibility/semantic-model.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/master/samples/ControlGallery/Panels/CollectionViewPanel.cs)
- [API reference](<xref:ModernFormsNext.CollectionView>)
