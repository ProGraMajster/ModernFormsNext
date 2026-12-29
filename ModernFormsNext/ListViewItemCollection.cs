using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using SkiaSharp;

namespace ModernFormsNext
{
    /// <summary>
    /// Stores the items of one <see cref="ListView"/> in display order.
    /// </summary>
    /// <remarks>
    /// Edit on the owning UI thread. Add, insert and index assignment require an unattached
    /// instance and throw <see cref="ArgumentException"/> for an item already in any slot,
    /// except that assigning the current instance to its own slot does nothing.
    /// Distinct items can have identical content. Use <see cref="Move"/> to reorder an item.
    /// </remarks>
    /// <example>
    /// <code>
    /// var item = inbox.Items.Add("Report");
    /// inbox.Items.Remove(item);
    /// archive.Items.Add(item);
    /// </code>
    /// </example>
    public class ListViewItemCollection : Collection<ListViewItem>, INotifyCollectionChanged
    {
        private readonly ListView owner;

        internal ListViewItemCollection (ListView owner)
        {
            this.owner = owner;
        }

        /// <summary>Occurs after an indexed collection mutation has committed on the UI thread.</summary>
        /// <remarks>Membership and <see cref="ListViewItem.Parent"/> are already committed.
        /// The virtualization host observes the same event. Rejected edits and same-slot
        /// assignments raise no event. Exceptions from handlers do not roll back a change.</remarks>
        public event NotifyCollectionChangedEventHandler? CollectionChanged;

        /// <summary>Moves one occurrence without replacing its logical identity.</summary>
        /// <param name="oldIndex">The current occurrence index.</param>
        /// <param name="newIndex">The occurrence's final index.</param>
        /// <remarks>Preserves selection and measured metadata in virtualized mode. Call on the UI thread.</remarks>
        /// <exception cref="ArgumentOutOfRangeException">Either index is outside the collection.</exception>
        public void Move (int oldIndex, int newIndex)
        {
            owner.VerifyItemMutationAccess ();
            if ((uint)oldIndex >= (uint)Count) throw new ArgumentOutOfRangeException (nameof(oldIndex));
            if ((uint)newIndex >= (uint)Count) throw new ArgumentOutOfRangeException (nameof(newIndex));
            if (oldIndex == newIndex) return;
            var item = this[oldIndex];
            Items.RemoveAt (oldIndex);
            Items.Insert (newIndex, item);
            CollectionChanged?.Invoke (this, new (NotifyCollectionChangedAction.Move, item, newIndex, oldIndex));
            owner.Invalidate ();
            owner.NotifyAccessibilityClients (Accessibility.AccessibleEvents.Reorder);
        }

        /// <summary>
        /// Adds a new ListViewItem to the collection with the specified text.
        /// </summary>
        /// <param name="text">The label. A null value becomes an empty string.</param>
        /// <returns>The newly attached item.</returns>
        public ListViewItem Add (string text)
        {
            var item = new ListViewItem {
                Text = text
            };

            Add (item);

            return item;
        }

        /// <summary>
        /// Adds a new ListViewItem to the collection with the specified text and image.
        /// </summary>
        /// <param name="text">The label. A null value becomes an empty string.</param>
        /// <param name="image">The caller-owned bitmap to display.</param>
        /// <returns>The newly attached item.</returns>
        public ListViewItem Add (string text, SKBitmap image)
        {
            var item = new ListViewItem {
                Text = text,
                Image = image
            };

            Add (item);

            return item;
        }

        /// <summary>Detaches every item before raising a single reset notification.</summary>
        protected override void ClearItems ()
        {
            owner.VerifyItemMutationAccess ();
            bool selectionChanged = Items.Any(item => item.Selected);

            foreach (var item in Items)
                item.Parent = null;

            base.ClearItems ();

            CollectionChanged?.Invoke (this, new (NotifyCollectionChangedAction.Reset));

            owner.Invalidate ();
            owner.NotifyAccessibilityClients(Accessibility.AccessibleEvents.Reorder);
            if (selectionChanged)
                owner.NotifyAccessibilityClients(Accessibility.AccessibleEvents.SelectionRemove);
        }

        /// <summary>Attaches a new item before notifying listeners of the insertion.</summary>
        /// <param name="index">The zero-based insertion position, from zero through Count.</param>
        /// <param name="item">The unattached item.</param>
        /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
        /// <exception cref="ArgumentException">The item already belongs to a list.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The insertion position is invalid.</exception>
        protected override void InsertItem (int index, ListViewItem item)
        {
            owner.VerifyItemMutationAccess ();
            ArgumentNullException.ThrowIfNull (item);
            RequireDetached (item);
            base.InsertItem (index, item);

            item.Parent = owner;
            CollectionChanged?.Invoke (this, new (NotifyCollectionChangedAction.Add, item, index));
            if (IsSelectedHere (item)) owner.OnItemSelectionChanged (item);
            owner.Invalidate ();
            owner.NotifyAccessibilityClients(Accessibility.AccessibleEvents.Reorder);
            if (IsSelectedHere (item))
                owner.NotifyAccessibilityClients(Accessibility.AccessibleEvents.Selection);
        }

        /// <summary>Detaches the item before notifying listeners of its removal.</summary>
        /// <param name="index">The zero-based index to remove.</param>
        /// <exception cref="ArgumentOutOfRangeException">The index is outside the collection.</exception>
        protected override void RemoveItem (int index)
        {
            owner.VerifyItemMutationAccess ();
            var item = this[index];
            bool selectionChanged = item.Selected;

            base.RemoveItem (index);

            item.Parent = null;
            CollectionChanged?.Invoke (this, new (NotifyCollectionChangedAction.Remove, item, index));
            owner.Invalidate ();
            owner.NotifyAccessibilityClients(Accessibility.AccessibleEvents.Reorder);
            if (selectionChanged)
                owner.NotifyAccessibilityClients(Accessibility.AccessibleEvents.SelectionRemove);
        }

        /// <summary>Replaces an item and commits both parent links before raising a replacement notification.</summary>
        /// <param name="index">The zero-based position to replace.</param>
        /// <param name="item">An unattached item or the current instance at this position.</param>
        /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
        /// <exception cref="ArgumentException">The item already occupies another position in this or another list.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The index is outside the collection.</exception>
        protected override void SetItem (int index, ListViewItem item)
        {
            owner.VerifyItemMutationAccess ();
            ArgumentNullException.ThrowIfNull (item);
            var old_item = this[index];
            if (ReferenceEquals (old_item, item))
                return;

            RequireDetached (item);
            bool oldSelected = old_item.Selected;
            base.SetItem (index, item);
            old_item.Parent = null;
            item.Parent = owner;
            CollectionChanged?.Invoke (this, new (NotifyCollectionChangedAction.Replace, item, old_item, index));
            if (IsSelectedHere (item)) owner.OnItemSelectionChanged (item);
            owner.Invalidate ();
            owner.NotifyAccessibilityClients(Accessibility.AccessibleEvents.Reorder);
            if (oldSelected)
                owner.NotifyAccessibilityClients(Accessibility.AccessibleEvents.SelectionRemove);
            if (IsSelectedHere (item))
                owner.NotifyAccessibilityClients(Accessibility.AccessibleEvents.Selection);
        }

        private static void RequireDetached (ListViewItem item)
        {
            if (item.Parent is not null)
                throw new ArgumentException ("Remove the item from its current ListView before adding it again.", nameof(item));
        }

        // Synchronous collection and invalidation handlers can move the item to a different list.
        private bool IsSelectedHere (ListViewItem item) => ReferenceEquals (item.Parent, owner) && item.Selected;
    }
}
