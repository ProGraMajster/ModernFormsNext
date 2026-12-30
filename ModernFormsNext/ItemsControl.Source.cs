using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using ModernFormsNext.Virtualization;

namespace ModernFormsNext;

public abstract partial class ItemsControl
{
    private readonly Queue<(NotifyCollectionChangedEventArgs Notification, int Count)> itemChanges = new();
    private bool handlingItemChanges;

    /// <summary>Replaces the borrowed indexed source, clearing logical selection/focus and all old bindings.</summary>
    /// <param name="source">A UI-thread IList, or null for an empty source. The host never disposes it or its values.</param>
    /// <remarks>
    /// Subscribes to INotifyCollectionChanged, or IBindingList when INCC is absent. Indexed notifications preserve
    /// occurrence identity; unknown/out-of-order indices conservatively reset it. Mutate on the owning UI thread.
    /// Runtime templates and sources are deliberately protected hooks rather than Designer-serialized delegates.
    /// A paged provider must expose cached synchronous values; getters must not block the dispatcher.
    /// </remarks>
    protected void SetItemsSource(IList? source)
    {
        VerifyItemsAccess();
        if (ReferenceEquals(source, itemsSource)) return;
        long requestVersion = itemsVersion;
        int count = source?.Count ?? 0;
        if (requestVersion != itemsVersion || IsDisposed || disposingItems) return;
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        UnsubscribeSource();
        int oldCount = sourceCount;
        itemsSource = source; sourceCount = count;
        itemsVersion++;
        itemChanges.Clear();
        bool selectionChanged = selectedIndex != -1;
        selectedIndex = focusedIndex = -1; restoreFocus = false;
        UpdateItemAccessibility(ItemIndexChange.Reset(oldCount, count));
        SubscribeSource();
        ResetMetrics((-1, 0), requestLayout: false);
        long version = itemsVersion;
        ReplaceGenerator();
        if (version != itemsVersion || IsDisposed || disposingItems) return;
        if (selectionChanged) OnSelectedIndexChanged(EventArgs.Empty);
        if (version == itemsVersion && !IsDisposed && !disposingItems)
        {
            RequestItemsLayout(); Invalidate();
            if (version == itemsVersion && !IsDisposed && !disposingItems) OnItemsChanged(ItemIndexChange.Reset(oldCount, count));
        }
    }

    /// <summary>Publishes a conservative reset after a source without notifications changes.</summary>
    /// <remarks>UI thread only. Clears logical selection/focus and bindings because occurrence history is unknown.
    /// Use after same-count replacements in a plain IList; unnotified count changes are also detected by layout.</remarks>
    protected void RefreshItemsSource()
    {
        VerifyItemsAccess();
        if (itemsSource is not null) HandleItemsChanged(itemsSource, new(NotifyCollectionChangedAction.Reset));
    }

    /// <summary>Observes a source replacement or indexed change after canonical logical and binding state is committed.</summary>
    /// <param name="change">The immutable occurrence mapping; source replacement is reported as a reset.</param>
    /// <remarks>UI thread only. The base does nothing. Overrides may reenter, replace a source or dispose;
    /// the old change must not overwrite newer state. This is not raised for a property-only binding refresh.</remarks>
    protected virtual void OnItemsChanged(ItemIndexChange change) { }

    private void SubscribeSource()
    {
        if (itemsSource is INotifyCollectionChanged observable) observable.CollectionChanged += HandleItemsChanged;
        else if (itemsSource is IBindingList binding) binding.ListChanged += HandleBindingListChanged;
    }

    private void UnsubscribeSource()
    {
        if (itemsSource is INotifyCollectionChanged observable) observable.CollectionChanged -= HandleItemsChanged;
        else if (itemsSource is IBindingList binding) binding.ListChanged -= HandleBindingListChanged;
    }

    private void HandleBindingListChanged(object? sender, ListChangedEventArgs e)
    {
        if (!ReferenceEquals(sender, itemsSource)) return;
        VerifyItemsAccess();
        if (e is ProjectionListChange projection)
        {
            HandleItemsChanged(sender, projection.Mapping);
            return;
        }
        long countVersion = itemsVersion;
        int currentCount = itemsSource!.Count;
        if (countVersion != itemsVersion || IsDisposed || disposingItems || !ReferenceEquals(sender, itemsSource)) return;
        if ((e.ListChangedType is ListChangedType.ItemAdded or ListChangedType.ItemChanged or ListChangedType.ItemMoved) &&
                (uint)e.NewIndex >= (uint)currentCount ||
            e.ListChangedType == ListChangedType.ItemMoved && (uint)e.OldIndex >= (uint)sourceCount ||
            e.ListChangedType == ListChangedType.ItemDeleted && (uint)e.NewIndex >= (uint)sourceCount ||
            e.ListChangedType == ListChangedType.ItemChanged && currentCount != sourceCount)
        {
            // Unknown/all-item or nested out-of-order notifications have no safe occurrence
            // index. Normalize before looking up a value or refreshing an old container.
            HandleItemsChanged(sender, new(NotifyCollectionChangedAction.Reset));
            return;
        }
        if (e.ListChangedType == ListChangedType.ItemChanged && e.PropertyDescriptor is not null)
        {
            // Canonical DataBindings already observe properties; the default textual adapter also needs
            // a bounded refresh. Property changes do not replace an occurrence or clear logical selection.
            SuspendLayout();
            try { generator?.RefreshItem(e.NewIndex); }
            finally { ResumeLayout(!disposingItems && generator?.IsDisposed != true); }
            if (!disposingItems && !IsDisposed) RequestItemsLayout();
            return;
        }
        NotifyCollectionChangedEventArgs notification = e.ListChangedType switch
        {
            ListChangedType.ItemAdded => new(NotifyCollectionChangedAction.Add, itemsSource![e.NewIndex], e.NewIndex),
            ListChangedType.ItemDeleted => new(NotifyCollectionChangedAction.Remove, (object?)null, e.NewIndex),
            ListChangedType.ItemMoved => new(NotifyCollectionChangedAction.Move, itemsSource![e.NewIndex], e.NewIndex, e.OldIndex),
            ListChangedType.ItemChanged => new(NotifyCollectionChangedAction.Replace, itemsSource![e.NewIndex], (object?)null, e.NewIndex),
            _ => new(NotifyCollectionChangedAction.Reset)
        };
        HandleItemsChanged(sender, notification);
    }

    private void HandleItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (!ReferenceEquals(sender, itemsSource)) return;
        VerifyItemsAccess();
        itemsVersion++;
        long countVersion = itemsVersion;
        int count = itemsSource!.Count;
        if (countVersion != itemsVersion || IsDisposed || disposingItems || !ReferenceEquals(sender, itemsSource)) return;
        itemChanges.Enqueue((e, count));
        if (handlingItemChanges) return;
        handlingItemChanges = true;
        SuspendLayout();
        try
        {
            for (int pass = 0; itemChanges.TryDequeue(out var pending); pass++)
            {
                if (pass == 64) throw new InvalidOperationException("Item source notifications did not stabilize after 64 callbacks.");
                if (IsDisposed || disposingItems) return;
                var anchor = CaptureAnchor();
                CaptureFocusedOccurrence();
                ItemIndexChange change;
                var notification = pending.Notification;
                try { change = ItemIndexChange.FromNotification(notification, sourceCount, pending.Count); }
                catch (ArgumentException)
                {
                    // Another observer can publish nested mutations before this handler receives the outer
                    // notification. The old index history is then unknowable; reset rather than invent identity.
                    notification = new(NotifyCollectionChangedAction.Reset);
                    change = ItemIndexChange.Reset(sourceCount, pending.Count);
                }
                int previousSelection = selectedIndex;
                // The generator must still retire replaced visuals. Logical indices can follow
                // a key-preserving replacement or a projection-wide reorder independently.
                int Map(int index) => notification switch
                {
                    ProjectionReset reset => reset.Map(index),
                    ProjectionReplacement replacement => replacement.Mapping.Map(index),
                    _ => change.MapIndex(index)
                };
                selectedIndex = Map(selectedIndex);
                focusedIndex = Map(focusedIndex);
                anchor = (Map(anchor.Index), anchor.Offset);
                if (measurementAnchor is not null) measurementAnchor = anchor.Index >= 0 ? anchor : null;
                metrics?.ApplyChange(change);
                sourceCount = pending.Count;
                UpdateItemAccessibility(change);
                var currentGenerator = generator;
                long version = itemsVersion;
                // Commit logical state before clearing/preparing visual bindings can call application code.
                if (virtualizationEnabled) currentGenerator?.NotifyItemsChanged(notification, sourceCount);
                if (version != itemsVersion || IsDisposed || disposingItems) continue;
                if (selectedIndex != previousSelection) OnSelectedIndexChanged(EventArgs.Empty);
                if (version != itemsVersion || IsDisposed || disposingItems) continue;
                RestoreAnchor(anchor);
                RequestItemsLayout();
                Invalidate();
                if (version == itemsVersion && !IsDisposed && !disposingItems) OnItemsChanged(change);
            }
        }
        finally
        {
            handlingItemChanges = false;
            // Preserve the original template/generator failure. Its cleanup has already retired
            // owned controls; do not immediately enter the faulted generator from a deferred layout.
            ResumeLayout(!disposingItems && generator?.IsDisposed != true);
        }
    }

    private void UpdateItemAccessibility(in ItemIndexChange change)
    {
        // Update only already requested canonical peers, before native/template callbacks can
        // observe the new collection. No per-source identity array or second semantic tree.
        if (IsAccessibilityObjectCreated && AccessibilityObject is ControlAccessibleObject peer)
            peer.ApplyCollectionItemChange(change);
    }
}
