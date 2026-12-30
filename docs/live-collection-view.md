# Live collection views

Use `LiveCollectionView<T, TKey>` when several controls need the same filtered
and sorted rows from a synchronous local list. The projection implements
`IReadOnlyList<T>`, read-only `IList`, `INotifyCollectionChanged` and
`IBindingList`. It never writes to the model. A control owns its own selection.
A [BindingSource](data-binding.md) wrapping the view owns currency.

## Share a projection

```csharp
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using ModernFormsNext;

var rows = new ObservableCollection<Job> { new(1, 1), new(2, 4), new(3, 4) };
using var jobs = new LiveCollectionView<Job, int>(rows, job => job.Id, [nameof(Job.Rank)]);
using var list = new CollectionView { ItemsSource = jobs, SelectedIndex = 0 };
using var pages = new CarouselView { ItemsSource = jobs, SelectedIndex = 0 };
jobs.Filter = job => job.Rank > 0;
jobs.SetSort(LiveSort<Job>.By(job => job.Rank, descending: true));
if (list.SelectedIndex != 2 || pages.SelectedIndex != 2) throw new InvalidOperationException();
rows[0].Promote();
if (list.SelectedIndex != 0 || pages.SelectedIndex != 0) throw new InvalidOperationException();
using (jobs.DeferRefresh())
{
    jobs.Filter = null;
    jobs.SetSort();
}
if (jobs[0] != rows[0] || rows[1].Id != 2) throw new InvalidOperationException();

sealed class Job(int id, int rank) : INotifyPropertyChanged
{
    public int Id { get; } = id;
    public int Rank { get; private set; } = rank;
    public event PropertyChangedEventHandler? PropertyChanged;
    public void Promote()
    {
        Rank += 10;
        PropertyChanged?.Invoke(this, new(nameof(Rank)));
    }
    public override string ToString() => $"Job {Id} ({Rank})";
}
```

Keep the view alive while controls borrow it. In a form, detach or dispose
consumers first, then dispose the projection. Disposal unsubscribes source and
item events, drops subscriptions and rows and leaves an empty view. Neither
source nor model objects are disposed.

## Ordering, keys and selection

By default all rows appear in source order and item observation is off.
Call `SetSort` with criteria in priority order. For example, add
`LiveSort<Job>.By(job => job.Id)` after the rank criterion to order ties by ID.
Each criterion uses its supplied comparer or the typed default. Descending
swaps operands. Remaining ties follow current source order, including moves.
The filter receives each candidate before sorting. Handle null items in your
delegates and choose a comparer that can order null sort values.

Use an immutable, non-null key with stable equality and hash code. Indexed
adds create occurrences. Moves carry them, even when two rows compare equal
or reference the same object. Replacing a row with the same key keeps the
occurrence. A changed key starts a new occurrence. Never mutate a key object
in place. For a reset or explicit `Refresh()`, the nth occurrence of each key
in source order matches the previous nth occurrence. Supply unique keys if a
reload can reorder different records sharing a key.

[CollectionView](collection-view.md) and [CarouselView](collection-utilities.md)
follow surviving selections through sort, clear and reset. A removed or
filtered-out selection clears to -1 and stays clear when the row returns.
Currency follows the occurrence or falls back to the old index clamped to the
new bounds, or -1 when empty. Changing a selection does not move another
control. Visual bindings and accessibility peers can be recreated on reset.
Reacquire peers and call `ScrollToItem` when an action should reveal a row.
Assigning a different source still uses each control's normal initialization.

## Updates and failures

Construct, edit, refresh and dispose on one owning thread, the UI thread when
bound. Marshal completed work there **before** editing the source. An off-thread
notification throws before publication, but the underlying collection may
already have changed. Stop the worker and call `Refresh()` on the owner.
There is no background scheduler or locking.

- The projection listens for structural edits through `INotifyCollectionChanged`.
  For a plain list or a `BindingList<T>` that only raises `ListChanged`,
  call `Refresh()` after additions, removals or moves. Set `liveProperties` to an
  empty array for all properties or provide exact case-sensitive names,
  including dependencies of the key, filter, sort and display. Null or empty
  property names signal all. Each observable reference is subscribed once,
  including filtered items. For trimming, use typed selectors and
  `NotifyItemChanged(sourceIndex)` with the unsorted index. This re-reads a
  same-index replacement (including an immutable record or struct) and
  refreshes repeats of both references. It cannot infer unreported moves.
  No property paths or member discovery are needed.
- Nested `DeferRefresh()` scopes can close in any order. Use `using` so
  exceptions release scopes. The last disposal publishes pending edits once.
  Earlier reads see the old membership and order, while borrowed objects
  remain mutable. Single indexed edits reuse predicate results and binary
  insert into sorted order. Publication still copies O(n) positions. Batch
  large imports to pay the snapshot and O(n log n) sort cost once.
- First the view commits the complete order. Then it delivers
  `CollectionChanged`, then `ListChanged`. Indexed add, remove, move and
  in-place replace carry visible indices. Invisible edits can produce no
  event. Reorders involving replacement, property refreshes and batches may
  issue one reset. ItemsControl subscribes to just the collection event when
  both are present. Use typed ordering on the view. BindingSource string
  filtering and property-descriptor sorting remain delegated capabilities.
- Keep selectors and comparers pure. Failed evaluation propagates and preserves
  the previous published order. Item observers detach on failure. Correct
  the requested settings or data and refresh to rebuild the subscriptions.
  Comparison exceptions may be wrapped by the runtime. Reentrant
  edits during evaluation restart the pass. Edits during callbacks wait until
  both notification paths finish. The first subscriber failure is rethrown
  after delivery. A loop that does not stabilize within 64 passes throws.
  Source collections may independently reject nested mutations.

## Loaded pages, Designer and platforms

`LiveCollectionView<Job, int>.FromLoadedPages(pages, job => job.Id)` takes a
one-time snapshot of finite, already loaded pages. Recreate it for a new page
set, or append loaded rows to a local observable cache under deferral.
Counts, filtering and sorting cover only loaded rows. There is no fetch,
server query, grid policy or estimate for unloaded data.

This is a runtime data object. Designer does not serialize the view,
delegates, ItemsSource or selected index. Configure control layout in Designer
and assign the source in C# after initialization.

In ControlGallery open **LiveCollectionView**. Choose **High first** and
verify order 1 moves to the end in both controls. **Raise list** moves it
to the front. **Raise all** batches changes. Use **Odd / all**, **Clear sort**
and **Match list** to compare independent selections. Navigate the list with
Home, End and the arrows. Buttons accept keyboard and touch activation.

The Windows test exercises an owned HWND with injected 96 and 216 DPI messages
and an external UI Automation client. This does not qualify physical monitor
transitions. The experimental Android managed fixture drives the backend at
2.25 density with 1.5 text scale, light/dark themes, touch and accessibility
actions. Physical Android rendering, TalkBack and device input need a device run.
