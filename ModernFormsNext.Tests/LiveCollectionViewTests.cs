using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using ModernFormsNext.DataBinding;
using Xunit;

namespace ModernFormsNext.Tests;

public sealed class LiveCollectionViewTests
{
    private sealed class Item(int id, int score) : INotifyPropertyChanged
    {
        private PropertyChangedEventHandler? handlers;
        public int Id { get; set; } = id;
        public int Score { get; set; } = score;
        public bool FailSubscription { get; set; }
        public int Observers => handlers?.GetInvocationList().Length ?? 0;
        public event PropertyChangedEventHandler? PropertyChanged
        {
            add
            {
                handlers += value;
                if (FailSubscription) throw new FormatException();
            }
            remove => handlers -= value;
        }
        public void Signal(string? name = nameof(Score)) => handlers?.Invoke(this, new(name));
        public override bool Equals(object? obj) => obj is Item other && Id == other.Id;
        public override int GetHashCode() => Id;
        public override string ToString() => $"{Id} / {Score}";
    }

    private sealed class Source : ObservableCollection<Item>
    {
        public void Reset(IEnumerable<Item> values)
        {
            Items.Clear();
            foreach (var item in values) Items.Add(item);
            OnCollectionChanged(new(NotifyCollectionChangedAction.Reset));
        }
    }

    [Fact]
    public void TwoControlsAndCurrencyFollowTheSecondOccurrenceEvenOnReset()
    {
        var shared = new Item(1, 5);
        var other = new Item(1, 3);
        Source source = [shared, other, shared, new(2, 4)];
        using var view = new LiveCollectionView<Item, int>(source, x => x.Id, [nameof(Item.Score)]);
        using var list = new CollectionView { ItemsSource = view, SelectedIndex = 2 };
        using var pages = new CarouselView { ItemsSource = view, SelectedIndex = 2 };
        using var binding = new BindingSource { DataSource = view, Position = 2 };
        int count = 0;
        binding.ListChanged += (_, _) => count++;
        void Check(int index)
        {
            Assert.Equal(index, list.SelectedIndex);
            Assert.Equal(index, pages.SelectedIndex);
            Assert.Equal(index, binding.Position);
            Assert.Same(view[index], list.SelectedItem);
            Assert.Same(list.SelectedItem, pages.SelectedItem);
            Assert.Same(list.SelectedItem, binding.Current);
        }
        view.SetSort(LiveSort<Item>.By(x => x.Score));
        Check(3);
        Assert.Equal(1, count);
        shared.Score = 1;
        shared.Signal("Ignored");
        Assert.Equal(1, count);
        shared.Signal();
        Check(1);
        view.SetSort();
        Check(2);
        Assert.Same(shared, source[0]);
        Assert.Same(other, source[1]);
        Assert.Same(shared, source[2]);
        source.Move(2, 0);
        Check(0);
        source.Reset([new(2, 9), new(1, 1), new(1, 2)]);
        Check(1);
        source[1] = new(1, 10);
        Check(1);
        view.Filter = x => x.Id == 2;
        Assert.Equal(-1, list.SelectedIndex);
        Assert.Equal(-1, pages.SelectedIndex);
        Assert.Equal(0, binding.Position);
        view.Filter = null;
        Assert.Equal(-1, list.SelectedIndex);
        list.SelectedIndex = 1;
        source[1].Id = 9;
        view.NotifyItemChanged(1);
        Assert.Equal(-1, list.SelectedIndex);
    }

    [Fact]
    public void IndexedEventsAreIncrementalAndStableWithCustomComparers()
    {
        Source source = [new(1, 1), new(2, 1), new(3, 3)];
        using var view = new LiveCollectionView<Item, int>(source, x => x.Id);
        int calls = 0;
        view.Filter = x => { calls++; return x.Score > 0; };
        view.SetSort(LiveSort<Item>.By(x => x.Score, true, Comparer<int>.Create((a, b) => a.CompareTo(b))));
        calls = 0;
        List<NotifyCollectionChangedAction> events = [];
        view.CollectionChanged += (_, e) => events.Add(e.Action);
        source.Insert(0, new(4, 1));
        source.Move(0, 2);
        source[2] = new(5, 1);
        source.RemoveAt(0);
        Assert.Equal(2, calls);
        Assert.Equal([3, 2, 5], view.Select(x => x.Id));
        Assert.Equal([NotifyCollectionChangedAction.Add, NotifyCollectionChangedAction.Move,
            NotifyCollectionChangedAction.Replace, NotifyCollectionChangedAction.Remove], events);
        Assert.Throws<NotSupportedException>(() => ((IList)view).Clear());
    }

    [Fact]
    public void NestedOutOfOrderScopesBoundWorkAndReleaseAfterExceptions()
    {
        Source source = [];
        using var view = new LiveCollectionView<Item, int>(source, x => x.Id);
        int events = 0, calls = 0;
        view.Filter = x => { calls++; return x.Score > 0; };
        view.CollectionChanged += (_, _) => events++;
        var first = view.DeferRefresh();
        var last = view.DeferRefresh();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 12_000; i++) source.Add(new(i, 1));
        first.Dispose();
        first.Dispose();
        Assert.Empty(view);
        Assert.Equal(0, calls);
        last.Dispose();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.InRange(bytes, 1, 24 * 1024 * 1024);
        Assert.Equal(12_000, calls);
        Assert.Equal(1, events);
        Assert.Throws<FormatException>(void () =>
        {
            using var outer = view.DeferRefresh();
            using var inner = view.DeferRefresh();
            source.Clear();
            throw new FormatException();
        });
        Assert.Empty(view);
        Assert.Equal(2, events);
    }

    [Fact]
    public void SeededMutationsMatchIndependentStableLinqReference()
    {
        var random = new Random(825);
        Source source = [];
        using var view = new LiveCollectionView<Item, int>(source, x => x.Id, []);
        bool sorted = false, filtered = false;
        for (int step = 0; step < 1600; step++)
        {
            int index = random.Next(source.Count);
            Item Create() => new(random.Next(8), random.Next(7));
            switch (source.Count == 0 ? 0 : random.Next(10))
            {
                case 0: source.Insert(random.Next(source.Count + 1), Create()); break;
                case 1: source.Add(source[index]); break;
                case 2: source.Move(index, random.Next(source.Count)); break;
                case 3: source[index] = Create(); break;
                case 4: source.RemoveAt(index); break;
                case 5: source[index].Score = random.Next(7); source[index].Signal(null); break;
                case 6: source.Reset(source.Reverse().ToArray()); break;
                case 7:
                    filtered = !filtered;
                    view.Filter = filtered ? x => x.Score > 2 : null;
                    break;
                case 8:
                    sorted = !sorted;
                    if (sorted) view.SetSort(LiveSort<Item>.By(x => x.Score), LiveSort<Item>.By(x => x.Id, true));
                    else view.SetSort();
                    break;
                default: view.Refresh(); break;
            }
            IEnumerable<Item> expected = source.Where(x => !filtered || x.Score > 2);
            if (sorted) expected = expected.OrderBy(x => x.Score).ThenByDescending(x => x.Id);
            Assert.True(expected.SequenceEqual(view, ReferenceEqualityComparer.Instance), $"Diverged at step {step}");
        }
    }

    [Fact]
    public void BothEventStreamsReplayAndTrackOccurrenceAndCurrencyThroughTenThousandEdits()
    {
        Source source = [];
        using var view = new LiveCollectionView<Item, int>(source, x => x.Id, []);
        using var list = new CollectionView { ItemsSource = view };
        using var binding = new BindingSource { DataSource = view };
        var random = new Random(906825);
        List<(int Token, Item Item)> model = [];
        List<Item> collection = [], bindingList = [];
        int token = 0, collections = 0, lists = 0;
        bool filtered = false, sorted = false;

        static void Replay(List<Item> mirror, int remove, int insert, Item? added, Item? prior)
        {
            if (remove >= 0)
            {
                if (prior is not null) Assert.Same(prior, mirror[remove]);
                mirror.RemoveAt(remove);
            }
            if (insert >= 0) mirror.Insert(insert, added!);
        }

        view.CollectionChanged += (_, e) =>
        {
            Assert.Equal(lists, collections++);
            if (e.Action == NotifyCollectionChangedAction.Reset) collection = [.. view];
            else Replay(collection, e.OldStartingIndex, e.NewStartingIndex, (Item?)e.NewItems?[0], (Item?)e.OldItems?[0]);
            Assert.True(collection.SequenceEqual(view, ReferenceEqualityComparer.Instance));
        };
        view.ListChanged += (_, e) =>
        {
            Assert.Equal(collections, ++lists);
            int at = e.NewIndex;
            switch (e.ListChangedType)
            {
                case ListChangedType.Reset: bindingList = [.. view]; break;
                case ListChangedType.ItemAdded: bindingList.Insert(at, view[at]); break;
                case ListChangedType.ItemDeleted: bindingList.RemoveAt(at); break;
                case ListChangedType.ItemChanged: bindingList[at] = view[at]; break;
                case ListChangedType.ItemMoved:
                    var moved = bindingList[e.OldIndex];
                    bindingList.RemoveAt(e.OldIndex);
                    bindingList.Insert(at, moved);
                    break;
                default: Assert.Fail("Unexpected binding notification"); break;
            }
            Assert.True(bindingList.SequenceEqual(view, ReferenceEqualityComparer.Instance));
        };

        List<(int Token, Item Item)> Visible()
        {
            var rows = model.Where(x => !filtered || x.Item.Score > 1);
            return (sorted ? rows.OrderByDescending(x => x.Item.Score).ThenBy(x => x.Item.Id) : rows).ToList();
        }

        for (int step = 0; step < 10_000; step++)
        {
            var before = Visible();
            int position = before.Count == 0 ? -1 : random.Next(before.Count);
            list.SelectedIndex = position;
            if (position >= 0) binding.Position = position;
            int selected = position < 0 ? -1 : before[position].Token;
            int index = random.Next(model.Count);
            int op = model.Count == 0 ? 0 : model.Count > 24 ? 2 : random.Next(10);
            int events = collections;
            switch (op)
            {
                case 0:
                case 1:
                    var add = op == 0 ? new Item(random.Next(5), random.Next(6)) : source[index];
                    int at = random.Next(model.Count + 1);
                    source.Insert(at, add);
                    model.Insert(at, (++token, add));
                    break;
                case 2:
                    source.RemoveAt(index);
                    model.RemoveAt(index);
                    break;
                case 3:
                    int destination = random.Next(model.Count);
                    var moved = model[index];
                    source.Move(index, destination);
                    model.RemoveAt(index);
                    model.Insert(destination, moved);
                    break;
                case 4:
                case 5:
                    var prior = model[index];
                    var replacement = new Item((prior.Item.Id + op - 4) % 5, 5 - prior.Item.Score);
                    source[index] = replacement;
                    model[index] = (op == 4 ? prior.Token : ++token, replacement);
                    break;
                case 6:
                    filtered = !filtered;
                    view.Filter = filtered ? x => x.Score > 1 : null;
                    break;
                case 7:
                    sorted = !sorted;
                    if (sorted) view.SetSort(LiveSort<Item>.By(x => x.Score, true), LiveSort<Item>.By(x => x.Id));
                    else view.SetSort();
                    break;
                case 8:
                    source[index].Score = random.Next(6);
                    source[index].Signal();
                    break;
                default:
                    var rows = source.Reverse().ToArray();
                    var byKey = model.ToLookup(x => x.Item.Id);
                    model.Clear();
                    foreach (var row in rows)
                    {
                        int ordinal = model.Count(x => x.Item.Id == row.Id);
                        model.Add((byKey[row.Id].ElementAt(ordinal).Token, row));
                    }
                    using (view.DeferRefresh())
                    {
                        using (view.DeferRefresh()) source.Reset(rows);
                        rows[0].Signal();
                        Assert.Equal(events, collections);
                    }
                    break;
            }
            var expected = Visible();
            int mapped = expected.FindIndex(x => x.Token == selected);
            int currency = mapped >= 0 ? mapped : expected.Count == 0 ? -1 : Math.Clamp(position, 0, expected.Count - 1);
            Assert.Equal(mapped, list.SelectedIndex);
            Assert.Equal(currency, binding.Position);
            Assert.True(expected.Select(x => x.Item).SequenceEqual(view, ReferenceEqualityComparer.Instance), $"Step {step}");
            Assert.True(collection.SequenceEqual(view, ReferenceEqualityComparer.Instance));
            Assert.True(bindingList.SequenceEqual(view, ReferenceEqualityComparer.Instance));
            Assert.Equal(collections, lists);
            bool changed = !before.Select(x => x.Token).SequenceEqual(expected.Select(x => x.Token))
                || !before.Select(x => x.Item).SequenceEqual(expected.Select(x => x.Item), ReferenceEqualityComparer.Instance);
            Assert.InRange(collections - events, changed || op >= 6 ? 1 : 0, 1);
        }
    }

    [Fact]
    public void FailedResetReleasesObsoleteObserversAndCanRetrySubscription()
    {
        var hidden = new Item(1, 0);
        Source source = [hidden];
        using var view = new LiveCollectionView<Item, int>(source, x => x.Id < 0 ? throw new FormatException() : x.Id, []);
        view.Filter = x => x.Score > 0;
        var next = new Item(-1, 3);
        Assert.Throws<FormatException>(() => source.Reset([next]));
        Assert.Equal(0, hidden.Observers);
        next.Id = 2;
        next.FailSubscription = true;
        Assert.Throws<FormatException>(view.Refresh);
        Assert.Equal(0, next.Observers);
        next.FailSubscription = false;
        view.Refresh();
        Assert.Equal(1, next.Observers);
        Assert.Same(next, Assert.Single(view));
        Assert.Throws<FormatException>(() => view.Filter = _ => throw new FormatException());
        Assert.Equal(0, next.Observers);
        Assert.Same(next, Assert.Single(view));
        view.Filter = null;
        Assert.Equal(1, next.Observers);
    }

    [Fact]
    public void DisposedScopeDoesNotPinDisposedView()
    {
        var (scope, weak) = CreateDisposedScope();
        scope.Dispose();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(weak.IsAlive);
        GC.KeepAlive(scope);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (IDisposable, WeakReference) CreateDisposedScope()
    {
        using var view = new LiveCollectionView<int, int>([1], i => i);
        return (view.DeferRefresh(), new WeakReference(view));
    }

    [Fact]
    public void ThrowingAndReentrantCallbacksNeverExposePartialOrder()
    {
        Source source = [new(1, 2), new(2, 1)];
        using var view = new LiveCollectionView<Item, int>(source, x => x.Id);
        Assert.Throws<FormatException>(() => view.Filter = _ => throw new FormatException());
        Assert.Equal(2, view.Count);
        view.Filter = null;
        Assert.Throws<InvalidOperationException>(() => view.SetSort(LiveSort<Item>.By<int>(_ => throw new FormatException())));
        Assert.Equal(1, view[0].Id);
        view.SetSort();
        bool added = false;
        view.Filter = _ =>
        {
            if (!added) { added = true; source.Add(new(3, 3)); }
            return true;
        };
        Assert.Equal(3, view.Count);
        List<string> events = [];
        view.CollectionChanged += (_, _) =>
        {
            if (view.Count != 3) return;
            source.Add(new(4, 4));
            throw new FormatException();
        };
        view.CollectionChanged += (_, _) => events.Add($"C{view.Count}");
        view.ListChanged += (_, _) => events.Add($"L{view.Count}");
        Assert.Throws<FormatException>(view.Refresh);
        Assert.Equal(["C3", "L3", "C4", "L4"], events);
        Assert.Equal(4, view.Count);
    }

    [Fact]
    public void NullKeysAndFailedConstructionDoNotRetainObservers()
    {
        Source source = [new(1, 2)];
        Assert.Throws<InvalidOperationException>(() => new LiveCollectionView<Item, string>(source, _ => null!, []));
        Assert.Equal(0, source[0].Observers);
        Assert.Throws<ArgumentNullException>(() => LiveSort<Item>.By<int>(null!));
        var item = source[0];
        source.Add(item);
        var weak = ObserveAndDispose(source);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(weak.IsAlive);
        Assert.Equal(0, item.Observers);
        GC.KeepAlive(source);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference ObserveAndDispose(Source source)
    {
        using var view = new LiveCollectionView<Item, int>(source, x => x.Id, []);
        Assert.Equal(1, source[0].Observers);
        source.RemoveAt(0);
        Assert.Equal(1, source[0].Observers);
        return new(view);
    }

    [Fact]
    public void ExplicitAndDeferredChangesRefreshEveryReferenceOnceAndDetachRemovedRows()
    {
        var item = new Item(1, 1);
        Source source = [item, item, new(2, 1)];
        using var view = new LiveCollectionView<Item, int>(source, x => x.Id, []);
        int evaluations = 0;
        view.Filter = x => { evaluations++; return x.Score > 0; };
        item.Score = 0;
        view.NotifyItemChanged(0);
        Assert.Single(view);
        evaluations = 0;
        using (view.DeferRefresh())
        {
            item.Score = 3;
            for (int i = 0; i < 10_000; i++) item.Signal();
        }
        Assert.Equal(2, evaluations);
        Assert.Equal(3, view.Count);
        source.RemoveAt(0);
        Assert.Equal(1, item.Observers);
        source.RemoveAt(0);
        Assert.Equal(0, item.Observers);
    }

    [Fact]
    public void BindingSourceWrapperMapsMovesAndReplacementsWithoutDuplicateNotifications()
    {
        Source source = [new(1, 1), new(2, 2), new(3, 3)];
        using var view = new LiveCollectionView<Item, int>(source, x => x.Id);
        using var binding = new BindingSource { DataSource = view, Position = 1 };
        using var list = new CollectionView { ItemsSource = binding, SelectedIndex = 1 };
        int events = 0;
        binding.ListChanged += (_, _) => events++;
        source.Move(0, 2);
        Assert.Equal(0, list.SelectedIndex);
        Assert.Equal(0, binding.Position);
        source[0] = new(2, 5);
        Assert.Same(source[0], list.SelectedItem);
        Assert.Same(list.SelectedItem, binding.Current);
        view.SetSort(LiveSort<Item>.By(x => x.Score));
        Assert.Equal(2, list.SelectedIndex);
        Assert.Equal(2, binding.Position);
        Assert.Equal(3, events);
        source.RemoveAt(0);
        Assert.Equal(-1, list.SelectedIndex);
        Assert.Equal(1, binding.Position);
    }

    [Fact]
    public void ComparerFailureRetainsSnapshotAndCanBeCorrected()
    {
        using var view = new LiveCollectionView<string?, string>(["b", null, "a"], x => x ?? "missing");
        var comparer = Comparer<string?>.Create((_, _) => throw new FormatException());
        Assert.Throws<InvalidOperationException>(() => view.SetSort(LiveSort<string?>.By(x => x, comparer: comparer)));
        Assert.Collection(view, x => Assert.Equal("b", x), Assert.Null, x => Assert.Equal("a", x));
        view.SetSort(LiveSort<string?>.By(x => x, comparer: StringComparer.Ordinal));
        Assert.Collection(view, Assert.Null, x => Assert.Equal("a", x), x => Assert.Equal("b", x));
    }

    [Fact]
    public void WorkerNotificationsFailBeforePublicationAndOwnerCanRecover()
    {
        Source source = [];
        using var view = new LiveCollectionView<Item, int>(source, x => x.Id);
        Exception? error = null;
        var thread = new Thread(() => error = Record.Exception(() => source.Add(new(1, 1))));
        thread.Start();
        thread.Join();
        Assert.IsType<InvalidOperationException>(error);
        Assert.Empty(view);
        view.Refresh();
        Assert.Single(view);
        var scope = view.DeferRefresh();
        view.Dispose();
        scope.Dispose();
        Assert.Throws<ObjectDisposedException>(view.Refresh);
    }

    private readonly record struct ValueRow(int Id, int Score);
    private sealed record ImmutableRow(int Id, int Score);

    [Fact]
    public void ExplicitSignalRereadsPlainImmutableRowsAndValueTypeReplacements()
    {
        List<ImmutableRow> rows = [new(7, 1)];
        using var view = new LiveCollectionView<ImmutableRow, int>(rows, x => x.Id) { Filter = x => x.Score > 0 };
        rows[0] = new(7, 0);
        view.NotifyItemChanged(0);
        Assert.Empty(view);

        List<ValueRow> values = [new(7, 1), new(8, 2)];
        using var sorted = new LiveCollectionView<ValueRow, int>(values, x => x.Id);
        sorted.SetSort(LiveSort<ValueRow>.By(x => x.Score));
        using var list = new CollectionView { ItemsSource = sorted, SelectedIndex = 0 };
        values[0] = new(7, 3);
        sorted.NotifyItemChanged(0);
        Assert.Equal(1, list.SelectedIndex);
        Assert.Equal(values[0], list.SelectedItem);
        values[0] = new(9, 0);
        sorted.NotifyItemChanged(0);
        Assert.Equal(-1, list.SelectedIndex);
        Assert.Equal(values[0], sorted[0]);
    }

    [Fact]
    public void ExplicitReplacementTracksOldAndNewRepeatsAndDetachesLastOccurrence()
    {
        var old = new Item(1, 1);
        var next = new Item(2, 0);
        List<Item> rows = [old, old, next];
        using var view = new LiveCollectionView<Item, int>(rows, x => x.Id, []) { Filter = x => x.Score > 0 };
        old.Score = 0;
        next.Score = 2;
        rows[0] = next;
        view.NotifyItemChanged(0);
        Assert.Collection(view, x => Assert.Same(next, x), x => Assert.Same(next, x));
        Assert.Equal(1, old.Observers);
        Assert.Equal(1, next.Observers);
        rows[1] = next;
        view.NotifyItemChanged(1);
        Assert.Equal(0, old.Observers);
        Assert.Equal(1, next.Observers);
        Assert.Equal(3, view.Count);
    }

    [Fact]
    public void BindingListWithoutCollectionNotificationsRequiresExplicitStructuralRefresh()
    {
        BindingList<int> values = [1];
        using var view = new LiveCollectionView<int, int>(values, i => i);
        int events = 0;
        view.ListChanged += (_, _) => events++;
        values.Add(2);
        Assert.Single(view);
        Assert.Equal(0, events);
        view.Refresh();
        Assert.Equal([1, 2], view);
        Assert.Equal(1, events);
    }

    [Fact]
    public void LoadedPagesAreLocalAndTypedExplicitSignalsNeedNoLiveSubscription()
    {
        var item = new Item(1, 0);
        using var view = LiveCollectionView<Item, int>.FromLoadedPages([[item], [new(2, 2)]], x => x.Id);
        view.Filter = x => x.Score > 0;
        Assert.Single(view);
        item.Score = 1;
        Assert.Equal(0, item.Observers);
        view.NotifyItemChanged(0);
        Assert.Equal(2, view.Count);
    }
}
