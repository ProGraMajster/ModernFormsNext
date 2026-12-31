using System;
using System.Collections.ObjectModel;
using System.Linq;
using SkiaSharp;

namespace ModernFormsNext
{
    /// <summary>
    /// Represents a collection of MenuItems.
    /// </summary>
    /// <remarks>Cycles are rejected before insertion. A <see cref="PieMenu"/> accepts only detached,
    /// live trees with a distinct item per position. Remove items before transferring ownership.
    /// An observer exception after a palette edit leaves the new ownership links in place.</remarks>
    public class MenuItemCollection : Collection<MenuItem>
    {
        private readonly MenuItem owner;

        internal MenuItemCollection (MenuItem owner)
        {
            this.owner = owner;
        }

        /// <summary>
        /// Adds the MenuItem to the collection.
        /// </summary>
        /// <typeparam name="T">The concrete menu item type.</typeparam>
        /// <param name="item">The item to append on the UI thread.</param>
        /// <returns>The added instance.</returns>
        /// <exception cref="ArgumentNullException">The item is null.</exception>
        /// <exception cref="InvalidOperationException">Insertion would create a cycle or violate palette ownership.</exception>
        /// <exception cref="ObjectDisposedException">The destination palette or parent is disposed.</exception>
        public T Add<T> (T item) where T : MenuItem
        {
            base.Add (item);
            return item;
        }

        /// <summary>
        /// Adds a new MenuItem to the collection with the specified text, image, and Click handler.
        /// </summary>
        /// <param name="text">The displayed label.</param>
        /// <param name="image">Optional caller-owned bitmap.</param>
        /// <param name="onClick">Optional synchronous activation handler.</param>
        /// <returns>The newly appended item.</returns>
        /// <exception cref="ObjectDisposedException">The destination palette or parent is disposed.</exception>
        public MenuItem Add (string text, SKBitmap? image = null, EventHandler<MouseEventArgs>? onClick = null)
        {
            return Add (new MenuItem (text, image, onClick));
        }

        // RefreshCommandContext follows parent links recursively. Reject cycles even
        // when composing a detached branch, before assigning Parent can recurse.
        private void ValidateInsertion(MenuItem item)
        {
            ArgumentNullException.ThrowIfNull(item);
            for (MenuItem? ancestor = owner; ancestor != null; ancestor = ancestor.Parent)
                if (ReferenceEquals(ancestor, item))
                    throw new InvalidOperationException("A menu item cannot contain itself or one of its ancestors.");

            if (item.Palette != null)
                throw new InvalidOperationException("Remove the item from its PieMenu before transferring it.");
            if (owner.Palette is not { } palette) return;
            ObjectDisposedException.ThrowIf(palette.IsDisposed || palette.Disposing || owner.DisposedLocally, owner);

            // Inspect the complete detached tree, including duplicates or broken owner
            // links produced before it was offered to this palette. Validate before
            // retiring an existing selection or removing the previous item.
            var seen = new HashSet<MenuItem>(ReferenceEqualityComparer.Instance);
            var pending = new Stack<(MenuItem Item, MenuItem? Parent)>();
            pending.Push((item, null));
            while (pending.TryPop(out var node))
            {
                if (node.Item is MenuRootItem || !seen.Add(node.Item) || node.Item.Parent != node.Parent ||
                    node.Item.CollectionReferences != (node.Parent == null ? 0 : 1) ||
                    node.Item.ParentControl != null || node.Item.DisposedLocally)
                    throw new InvalidOperationException("PieMenu requires a detached tree of distinct, live menu items.");
                if (node.Item.HasItems)
                    foreach (var child in node.Item.Items) pending.Push((child, node.Item));
            }
        }

        /// <inheritdoc/>
        protected override void ClearItems()
        {
            using (new PieMenu.ItemChange(owner.Palette))
            {
                if (owner.Palette == null)
                {
                    foreach (MenuItem item in Items) item.Parent = null;
                    foreach (MenuItem item in Items) item.CollectionReferences--;
                    base.ClearItems();
                }
                else
                {
                    var detached = Items.ToArray();
                    base.ClearItems();
                    foreach (var item in detached)
                    {
                        item.CollectionReferences--;
                        item.LinkParent(null);
                    }
                    // Unsubscribing one application command can throw. Still release
                    // the remaining subscriptions after publishing the empty tree.
                    Exception? error = null;
                    foreach (var item in detached)
                    {
                        try { item.RefreshCommandContext(); }
                        catch (Exception ex) { error ??= ex; }
                    }
                    if (error != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(error);
                }
                owner.AccessibilityOwnerControl?.NotifyAccessibilityClients(Accessibility.AccessibleEvents.Reorder);
            }
        }

        /// <inheritdoc/>
        protected override void InsertItem (int index, MenuItem item)
        {
            ValidateInsertion(item);
            using (new PieMenu.ItemChange(owner.Palette))
            {
                base.InsertItem (index, item);
                item.CollectionReferences++;

                item.Parent = owner;
                owner.AccessibilityOwnerControl?.NotifyAccessibilityClients(Accessibility.AccessibleEvents.Reorder);
            }
        }

        /// <inheritdoc/>
        protected override void RemoveItem (int index)
        {
            using (new PieMenu.ItemChange(owner.Palette))
            {
                var item = this[index];

                base.RemoveItem (index);
                item.CollectionReferences--;

                item.Parent = null;
                owner.AccessibilityOwnerControl?.NotifyAccessibilityClients(Accessibility.AccessibleEvents.Reorder);
            }
        }

        /// <inheritdoc/>
        protected override void SetItem (int index, MenuItem item)
        {
            if (owner.Palette != null && ReferenceEquals(this[index], item)) return;
            ValidateInsertion(item);
            using (new PieMenu.ItemChange(owner.Palette))
            {
                var old = this[index];
                if (owner.Palette == null)
                {
                    old.Parent = null;
                    base.SetItem(index, item);
                    old.CollectionReferences--;
                    item.CollectionReferences++;
                    item.Parent = owner;
                }
                else
                {
                    base.SetItem(index, item);
                    old.CollectionReferences--;
                    item.CollectionReferences++;
                    old.LinkParent(null);
                    item.LinkParent(owner);
                    try { old.RefreshCommandContext(); }
                    finally { item.RefreshCommandContext(); }
                }
                owner.AccessibilityOwnerControl?.NotifyAccessibilityClients(Accessibility.AccessibleEvents.Reorder);
            }
        }
    }
}
