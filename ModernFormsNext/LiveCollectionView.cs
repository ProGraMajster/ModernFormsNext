using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.ExceptionServices;

namespace ModernFormsNext;

/// <summary>One typed ordering criterion for a local projection.</summary>
/// <typeparam name="T">Source item type.</typeparam>
public sealed class LiveSort<T>
{
    internal Comparison<T> Compare { get; }

    private LiveSort(Comparison<T> compare) => Compare = compare;

    /// <summary>Creates a criterion using a typed selector without inspecting member names.</summary>
    /// <typeparam name="TValue">Sort value type.</typeparam>
    /// <param name="selector">Pure item-to-value function.</param>
    /// <param name="descending">Reverse the operands when true. Defaults to ascending.</param>
    /// <param name="comparer">Ordering including null handling, or the default value comparer.</param>
    /// <returns>An immutable criterion. Source order breaks ties after the last criterion.</returns>
    /// <exception cref="ArgumentNullException">The selector is null.</exception>
    public static LiveSort<T> By<TValue>(Func<T, TValue> selector, bool descending = false, IComparer<TValue>? comparer = null)
    {
        ArgumentNullException.ThrowIfNull(selector);
        comparer ??= Comparer<TValue>.Default;
        return new((a, b) => descending
            ? comparer.Compare(selector(b), selector(a))
            : comparer.Compare(selector(a), selector(b)));
    }
}

// A reset still retires visual bindings. Only logical selection and currency can follow
// these occurrence IDs. Event args hold indices, never a chain of previous snapshots.
internal sealed class ProjectionReset(int[] indices) : NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset)
{
    internal int Map(int index) => (uint)index < (uint)indices.Length ? indices[index] : -1;
}

internal sealed class ProjectionReplacement(ProjectionReset mapping, object? item, object? previous, int index)
    : NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Replace, item, previous, index)
{
    internal ProjectionReset Mapping => mapping;
}

internal sealed class ProjectionListChange(ProjectionReset mapping, ListChangedType type, int index, int oldIndex)
    : ListChangedEventArgs(type, index, oldIndex)
{
    internal ProjectionReset Mapping => mapping;
}

/// <summary>Read-only, synchronous local projection of borrowed items, with independent selection per consumer.</summary>
/// <typeparam name="T">Source item type. Delegates must handle any null items in the source.</typeparam>
/// <typeparam name="TKey">Non-null logical key with stable equality and hash code.</typeparam>
/// <remarks>
/// Use on the constructing thread (the UI thread for bound controls), including source and item notifications.
/// Indexed edits track occurrences, even repeated references. Reset matches equal keys in source occurrence order.
/// A changed key starts a new occurrence. Removed or filtered selections clear. Binding currency falls back to
/// the nearest valid position. Dispose after detaching controls. The source and items are never disposed.
/// </remarks>
/// <example><code>
/// using var view = new LiveCollectionView&lt;string, string&gt;(new[] { "b", "a" }, s =&gt; s);
/// view.SetSort(LiveSort&lt;string&gt;.By(s =&gt; s, comparer: StringComparer.Ordinal));
/// </code></example>
public sealed class LiveCollectionView<T, TKey> : IReadOnlyList<T>, INotifyCollectionChanged, IBindingList, IDisposable
    where TKey : notnull
{
    private sealed record Row(T Item, TKey Key, long Id, bool Included);
    private readonly record struct Slot(T Item, Row? Previous, bool Changed);
    private readonly int owner = Environment.CurrentManagedThreadId;
    private readonly HashSet<string>? properties;
    private readonly HashSet<INotifyPropertyChanged> observed = new(ReferenceEqualityComparer.Instance);
    private readonly List<Slot> slots = [];
    private readonly HashSet<object> changedItems = new(ReferenceEqualityComparer.Instance);
    private IReadOnlyList<T>? source;
    private Func<T, TKey>? key;
    private Predicate<T>? filter;
    private LiveSort<T>[] sorts = [];
    private Row[] visible = [];
    private (TKey Key, long Id)[]? recovery;
    private long nextId;
    private int deferrals;
    private volatile bool disposed;
    private bool processing, dirty, reload, requery;
    private NotifyCollectionChangedEventArgs? singleEdit;

    /// <summary>Creates a source-order snapshot and observes subsequent collection notifications when available.</summary>
    /// <param name="source">Synchronous, indexed source. Only INotifyCollectionChanged supplies structural
    /// notifications. For plain lists and BindingList sources without it, call Refresh after structural edits.</param>
    /// <param name="key">Pure logical key selector. Equal keys are disambiguated by occurrence.</param>
    /// <param name="liveProperties">Null disables item tracking (default). Empty observes all properties.
    /// Otherwise supply exact names used by the key, predicate, ordering and display.</param>
    /// <exception cref="ArgumentNullException">The source or key delegate is null.</exception>
    /// <exception cref="InvalidOperationException">A key result is null or notifications do not stabilize.</exception>
    public LiveCollectionView(IReadOnlyList<T> source, Func<T, TKey> key, IEnumerable<string>? liveProperties = null)
    {
        this.source = source ?? throw new ArgumentNullException(nameof(source));
        this.key = key ?? throw new ArgumentNullException(nameof(key));
        properties = liveProperties is null ? null : new(liveProperties, StringComparer.Ordinal);
        try
        {
            if (source is INotifyCollectionChanged changes) changes.CollectionChanged += SourceChanged;
            Refresh();
        }
        catch { Dispose(); throw; }
    }

    /// <summary>Copies the rows of already loaded pages into one local snapshot, without fetching missing pages.</summary>
    /// <param name="loaded">Finite in-memory pages in source order. Create a new snapshot to include later pages.</param>
    /// <param name="key">Logical identity selector, as for the constructor.</param>
    /// <exception cref="ArgumentNullException">The page sequence or key selector is null.</exception>
    /// <returns>A caller-owned projection. Filtering, ordering and Count cover loaded rows only.</returns>
    public static LiveCollectionView<T, TKey> FromLoadedPages(IEnumerable<IEnumerable<T>> loaded, Func<T, TKey> key)
    {
        ArgumentNullException.ThrowIfNull(loaded);
        ArgumentNullException.ThrowIfNull(key);
        return new(loaded.SelectMany(page => page).ToArray(), key);
    }

    /// <summary>Gets or sets the inclusion predicate. Null includes all items. Changes request a refresh.</summary>
    /// <value>The requested predicate, including any change awaiting publication.</value>
    /// <remarks>If evaluation fails the last published snapshot remains readable. Correct the predicate or source and retry.</remarks>
    public Predicate<T>? Filter
    {
        get => filter;
        set { Verify(); filter = value; Invalidate(); }
    }

    /// <summary>Replaces the ordering. Pass no arguments to restore source order.</summary>
    /// <param name="criteria">Most significant first. The array is copied.</param>
    /// <exception cref="ArgumentNullException">The array or an element is null.</exception>
    public void SetSort(params LiveSort<T>[] criteria)
    {
        Verify();
        ArgumentNullException.ThrowIfNull(criteria);
        foreach (var criterion in criteria) ArgumentNullException.ThrowIfNull(criterion);
        sorts = (LiveSort<T>[])criteria.Clone();
        Invalidate();
    }

    /// <summary>Re-reads the source, keys and predicates, including edits made without notifications.</summary>
    /// <remarks>Delegates run synchronously. A failure leaves the previous projection intact and propagates to the caller.</remarks>
    public void Refresh()
    {
        Verify();
        reload = true;
        Invalidate();
    }

    /// <summary>Re-reads one source occurrence after a property edit or same-index replacement.</summary>
    /// <remarks>Preserves a matching key and re-evaluates repeats of both old and new references.
    /// Use Refresh after unreported structural edits, including moves.</remarks>
    /// <param name="sourceIndex">Zero-based source index, before sorting or filtering.</param>
    /// <exception cref="ArgumentOutOfRangeException">Index outside the current source.</exception>
    public void NotifyItemChanged(int sourceIndex)
    {
        Verify();
        if ((uint)sourceIndex >= (uint)source!.Count) throw new ArgumentOutOfRangeException(nameof(sourceIndex));
        if (!reload && slots.Count == source.Count)
        {
            var slot = slots[sourceIndex];
            T current = source[sourceIndex];
            slots[sourceIndex] = new(current, slot.Previous, true);
            if (!typeof(T).IsValueType)
            {
                if (slot.Item is object old) changedItems.Add(old);
                if (current is object item) changedItems.Add(item);
            }
        }
        else reload = true;
        Request(null);
    }

    /// <summary>Delays publication while continuing to track indexed edits.</summary>
    /// <returns>An idempotent owner-thread scope. The last outstanding scope publishes once, even in a finally block.</returns>
    public IDisposable DeferRefresh()
    {
        Verify();
        deferrals++;
        return new Scope(this);
    }

    private sealed class Scope(LiveCollectionView<T, TKey> view) : IDisposable
    {
        private LiveCollectionView<T, TKey>? target = view;
        public void Dispose()
        {
            if (target is not { } current) return;
            if (!current.disposed) current.Verify();
            target = null;
            if (!current.disposed && --current.deferrals == 0) current.Drain();
        }
    }

    /// <summary>Raised after commit, before ListChanged. Complex edits publish a single reset.</summary>
    public event NotifyCollectionChangedEventHandler? CollectionChanged;

    /// <summary>Raised once per published collection change for binding-list consumers.</summary>
    public event ListChangedEventHandler? ListChanged;

    /// <summary>Gets the published visible count.</summary>
    /// <value>Zero when empty or disposed. Deferred edits do not change this value until publication.</value>
    public int Count => visible.Length;

    /// <summary>Gets the visible item at a zero-based projection index.</summary>
    /// <param name="index">Index in the published snapshot.</param>
    /// <value>The borrowed item at that position.</value>
    /// <exception cref="IndexOutOfRangeException">The index is outside the visible list.</exception>
    public T this[int index] => visible[index].Item;

    /// <inheritdoc/>
    public IEnumerator<T> GetEnumerator() => visible.Select(row => row.Item).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private void Verify()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (Environment.CurrentManagedThreadId != owner)
            throw new InvalidOperationException("Apply collection and item changes on the view's owning thread.");
    }

    private void Invalidate()
    {
        requery = true;
        Request(null);
    }

    private void Request(NotifyCollectionChangedEventArgs? edit)
    {
        singleEdit = dirty ? null : edit;
        dirty = true;
        Drain();
    }

    private void SourceChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (disposed) return;
        Verify();
        int i = e.NewStartingIndex, old = e.OldStartingIndex;
        int delta = source!.Count - slots.Count;
        if (!reload)
        {
            switch (e.Action)
            {
                case NotifyCollectionChangedAction.Add when delta == 1 && e.NewItems?.Count == 1 && (uint)i <= slots.Count:
                    slots.Insert(i, new(source[i], null, true));
                    break;
                case NotifyCollectionChangedAction.Remove when delta == -1 && e.OldItems?.Count == 1 && (uint)old < slots.Count:
                    slots.RemoveAt(old);
                    break;
                case NotifyCollectionChangedAction.Replace when delta == 0 && i == old && e.NewItems?.Count == 1 &&
                    e.OldItems?.Count == 1 && (uint)i < slots.Count:
                    slots[i] = new(source[i], slots[i].Previous, true);
                    break;
                case NotifyCollectionChangedAction.Move when delta == 0 && e.NewItems?.Count == 1 &&
                    (uint)i < slots.Count && (uint)old < slots.Count:
                    var moved = slots[old];
                    slots.RemoveAt(old);
                    slots.Insert(i, moved);
                    break;
                default:
                    reload = true;
                    break;
            }
        }
        Request(reload ? null : e);
    }

    private void PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (disposed) return;
        Verify();
        if (properties!.Count != 0 && !string.IsNullOrEmpty(e.PropertyName) && !properties.Contains(e.PropertyName)) return;
        // A batch may contain thousands of property signals, including repeats.
        // Collect senders once and match all occurrences in the next projection pass.
        if (sender is null) requery = true;
        else changedItems.Add(sender);
        Request(null);
    }

    private void Observe(Slot[] input)
    {
        if (properties is null || disposed) return;
        HashSet<INotifyPropertyChanged> wanted = new(ReferenceEqualityComparer.Instance);
        foreach (var slot in input)
            if (slot.Item is INotifyPropertyChanged item) wanted.Add(item);
        foreach (var item in observed)
            if (!wanted.Contains(item)) item.PropertyChanged -= PropertyChanged;
        observed.IntersectWith(wanted);
        foreach (var item in wanted)
            if (observed.Add(item)) item.PropertyChanged += PropertyChanged;
    }

    private void Drain()
    {
        if (processing || deferrals != 0 || disposed) return;
        processing = true;
        ExceptionDispatchInfo? failure = null;
        try
        {
            for (int pass = 0; dirty && deferrals == 0 && !disposed; pass++)
            {
                if (pass == 64) throw new InvalidOperationException("Projection callbacks did not stabilize.");
                dirty = false;
                var edit = singleEdit;
                singleEdit = null;
                Row[] next;
                Slot[] input;
                try
                {
                    input = reload ? ReadSource() : slots.ToArray();
                    if (disposed) break;
                    Observe(input);
                    next = Project(input, edit);
                }
                catch
                {
                    // Keep only the published snapshot and key history. A failed reset may
                    // precede observer reconciliation, or an event add accessor may throw
                    // after attaching. Never pin removed, invisible rows until the next edit.
                    recovery ??= Identities();
                    slots.Clear();
                    singleEdit = null;
                    DetachItems();
                    dirty = reload = true;
                    throw;
                }
                if (disposed) break;
                // User code changed the inputs during evaluation. Never publish this intermediate result.
                if (dirty || deferrals != 0)
                {
                    dirty = requery = true;
                    singleEdit = null;
                    continue;
                }
                slots.Clear();
                slots.AddRange(input);
                recovery = null;
                changedItems.Clear();
                reload = requery = false;
                var previous = visible;
                visible = next;
                Publish(previous, edit, ref failure);
            }
        }
        finally { processing = false; }
        failure?.Throw();
    }

    private (TKey Key, long Id)[] Identities() => slots
        .Where(slot => slot.Previous is not null)
        .Select(slot => (slot.Previous!.Key, slot.Previous.Id)).ToArray();

    private Slot[] ReadSource()
    {
        var items = source!.ToArray();
        var input = new Slot[items.Length];
        Dictionary<TKey, Queue<long>> matches = [];
        foreach (var (oldKey, id) in recovery ?? Identities())
        {
            if (!matches.TryGetValue(oldKey, out var queue)) matches.Add(oldKey, queue = new());
            queue.Enqueue(id);
        }
        for (int i = 0; i < items.Length; i++)
        {
            var value = GetKey(items[i]);
            long id = matches.TryGetValue(value, out var queue) && queue.TryDequeue(out var old) ? old : ++nextId;
            input[i] = new(items[i], new(items[i], value, id, false), true);
        }
        return input;
    }

    private TKey GetKey(T item)
    {
        Verify();
        return key!(item) ?? throw new InvalidOperationException("A projection key cannot be null.");
    }

    private Row[] Project(Slot[] input, NotifyCollectionChangedEventArgs? edit)
    {
        var order = sorts;
        var include = filter;
        var all = requery || reload;
        List<int> indices = new(input.Length);
        for (int i = 0; i < input.Length; i++)
        {
            var (item, row, changed) = input[i];
            if (all || changed || row is null || (changedItems.Count != 0 && item is object valueItem && changedItems.Contains(valueItem)))
            {
                var value = reload && row is not null ? row.Key : GetKey(item);
                long id = row is not null && EqualityComparer<TKey>.Default.Equals(value, row.Key) ? row.Id : ++nextId;
                row = new(item, value, id, include?.Invoke(item) ?? true);
                input[i] = new(item, row, false);
            }
            if (row.Included) indices.Add(i);
        }

        int Compare(int left, int right)
        {
            foreach (var criterion in order)
            {
                int result = criterion.Compare(input[left].Item, input[right].Item);
                if (result != 0) return result;
            }
            return left.CompareTo(right);
        }

        if (order.Length != 0 && edit is not null && !all)
        {
            // Only the edited occurrence can change its relative order. Reuse the
            // published permutation, then binary-insert that row with its new tie rank.
            int changed = edit.NewStartingIndex;
            Dictionary<long, int> positions = new(indices.Count);
            foreach (int i in indices)
                if (i != changed) positions.Add(input[i].Previous!.Id, i);
            indices.Clear();
            foreach (var row in visible)
                if (positions.TryGetValue(row.Id, out int index)) indices.Add(index);
            if (changed >= 0 && input[changed].Previous!.Included)
            {
                int at = indices.BinarySearch(changed, Comparer<int>.Create(Compare));
                indices.Insert(~at, changed);
            }
        }
        else if (order.Length != 0) indices.Sort(Compare);
        return indices.ConvertAll(i => input[i].Previous!).ToArray();
    }

    private void Publish(Row[] previous, NotifyCollectionChangedEventArgs? edit, ref ExceptionDispatchInfo? failure)
    {
        Dictionary<long, int> positions = new(visible.Length);
        for (int i = 0; i < visible.Length; i++) positions.Add(visible[i].Id, i);
        int[] map = Array.ConvertAll(previous, row => positions.GetValueOrDefault(row.Id, -1));
        var reset = new ProjectionReset(map);
        NotifyCollectionChangedEventArgs notification = reset;
        var type = ListChangedType.Reset;
        int index = -1, from = -1;
        if (edit is not null)
        {
            if (previous.Length < visible.Length)
            {
                index = positions[slots[edit.NewStartingIndex].Previous!.Id];
                notification = new(NotifyCollectionChangedAction.Add, (object?)visible[index].Item, index);
                type = ListChangedType.ItemAdded;
            }
            else if (previous.Length > visible.Length)
            {
                index = Array.IndexOf(map, -1);
                notification = new(NotifyCollectionChangedAction.Remove, (object?)previous[index].Item, index);
                type = ListChangedType.ItemDeleted;
            }
            else if (edit.Action == NotifyCollectionChangedAction.Move)
            {
                if (!positions.TryGetValue(slots[edit.NewStartingIndex].Previous!.Id, out index)) return;
                from = Array.IndexOf(map, index);
                if (index == from) return;
                notification = new(NotifyCollectionChangedAction.Move, (object?)visible[index].Item, index, from);
                type = ListChangedType.ItemMoved;
            }
            else if (edit.Action == NotifyCollectionChangedAction.Replace)
            {
                if (!positions.TryGetValue(slots[edit.NewStartingIndex].Previous!.Id, out int at)) return;
                if (map[at] == -1 || map[at] == at)
                {
                    index = at;
                    notification = new ProjectionReplacement(reset, visible[at].Item, previous[at].Item, at);
                    type = ListChangedType.ItemChanged;
                }
            }
            else return;
        }

        // Deliver the committed snapshot to both contracts even if an earlier observer fails.
        var binding = new ProjectionListChange(reset, type, index, from);
        foreach (NotifyCollectionChangedEventHandler handler in CollectionChanged?.GetInvocationList() ?? [])
        {
            if (disposed) return;
            try { handler(this, notification); }
            catch (Exception ex) { failure ??= ExceptionDispatchInfo.Capture(ex); }
        }
        foreach (ListChangedEventHandler handler in ListChanged?.GetInvocationList() ?? [])
        {
            if (disposed) return;
            try { handler(this, binding); }
            catch (Exception ex) { failure ??= ExceptionDispatchInfo.Capture(ex); }
        }
    }

    private void DetachItems()
    {
        foreach (var item in observed) item.PropertyChanged -= PropertyChanged;
        observed.Clear();
        changedItems.Clear();
    }

    /// <summary>Detaches observers and releases all rows, delegates and subscribers. Repeated calls have no effect.</summary>
    /// <remarks>Detach consumers first. After disposal Count is zero and mutations throw.</remarks>
    public void Dispose()
    {
        if (disposed) return;
        Verify();
        disposed = true;
        if (source is INotifyCollectionChanged changes) changes.CollectionChanged -= SourceChanged;
        DetachItems();
        recovery = null;
        slots.Clear();
        visible = [];
        sorts = [];
        key = null;
        filter = null;
        source = null;
        singleEdit = null;
        CollectionChanged = null;
        ListChanged = null;
    }

    object? IList.this[int index] { get => this[index]; set => throw new NotSupportedException(); }
    bool IList.IsReadOnly => true;
    bool IList.IsFixedSize => true;
    bool ICollection.IsSynchronized => false;
    object ICollection.SyncRoot => this;
    void ICollection.CopyTo(Array array, int index) => ((ICollection)this.ToArray()).CopyTo(array, index);
    int IList.IndexOf(object? value) => Array.FindIndex(visible, row => Equals(row.Item, value));
    bool IList.Contains(object? value) => ((IList)this).IndexOf(value) >= 0;
    int IList.Add(object? value) => throw new NotSupportedException();
    void IList.Insert(int index, object? value) => throw new NotSupportedException();
    void IList.Remove(object? value) => throw new NotSupportedException();
    void IList.RemoveAt(int index) => throw new NotSupportedException();
    void IList.Clear() => throw new NotSupportedException();
    bool IBindingList.AllowEdit => false;
    bool IBindingList.AllowNew => false;
    bool IBindingList.AllowRemove => false;
    bool IBindingList.SupportsChangeNotification => true;
    bool IBindingList.SupportsSearching => false;
    bool IBindingList.SupportsSorting => false;
    bool IBindingList.IsSorted => sorts.Length > 0;
    ListSortDirection IBindingList.SortDirection => throw new NotSupportedException();
    PropertyDescriptor? IBindingList.SortProperty => null;
    object IBindingList.AddNew() => throw new NotSupportedException();
    void IBindingList.AddIndex(PropertyDescriptor property) => throw new NotSupportedException();
    void IBindingList.RemoveIndex(PropertyDescriptor property) => throw new NotSupportedException();
    void IBindingList.ApplySort(PropertyDescriptor property, ListSortDirection direction) => throw new NotSupportedException();
    void IBindingList.RemoveSort() => throw new NotSupportedException();
    int IBindingList.Find(PropertyDescriptor property, object keyValue) => throw new NotSupportedException();
}
