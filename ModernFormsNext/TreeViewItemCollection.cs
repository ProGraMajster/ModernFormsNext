using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using SkiaSharp;

namespace ModernFormsNext
{
    /// <summary>
    /// Represents a collection of TreeViewItems.
    /// </summary>
    public class TreeViewItemCollection : Collection<TreeViewItem>
    {
        private readonly TreeViewItem owner;

        internal TreeViewItemCollection (TreeViewItem owner)
        {
            this.owner = owner;
        }

        /// <summary>
        /// Adds the TreeViewItem to the collection.
        /// </summary>
        public new TreeViewItem Add (TreeViewItem item)
        {
            base.Add (item);

            return item;
        }

        /// <summary>
        /// Adds a new TabStripItem to the collection with the specified text.
        /// </summary>
        public TreeViewItem Add (string text) => Add (new TreeViewItem (text));

        /// <summary>
        /// Adds a new TabStripItem to the collection with the specified text and image.
        /// </summary>
        public TreeViewItem Add (string text, SKBitmap image) => Add (new TreeViewItem (text) { Image = image });

        /// <summary>
        /// Appends nodes in enumeration order while suspending layout on the attached tree.
        /// </summary>
        /// <param name="children">The sequence of nodes to add, read once on the UI thread.</param>
        /// <exception cref="ArgumentNullException"><paramref name="children"/> is null.</exception>
        /// <remarks>
        /// Each node is added immediately through <see cref="Add(TreeViewItem)"/>, including
        /// normal invalidation and accessibility notifications. If enumeration or insertion
        /// fails, accepted nodes remain and the original exception propagates even if a
        /// layout callback also fails. Pending layout can run on exit unless the caller
        /// still holds a <see cref="Control.SuspendLayout"/> suspension.
        /// </remarks>
        /// <example>
        /// <code>
        /// var branch = new TreeViewItem("Projects");
        /// branch.Items.AddRange(new[] { new TreeViewItem("Client"), new TreeViewItem("Server") });
        /// </code>
        /// </example>
        public void AddRange (IEnumerable<TreeViewItem> children)
        {
            ArgumentNullException.ThrowIfNull (children);

            var tv = owner.TreeView;
            var completed = false;
            tv?.SuspendLayout ();

            try {
                foreach (var item in children)
                    Add (item);

                completed = true;
            } finally {
                try {
                    tv?.ResumeLayout ();
                } catch (Exception) when (!completed) {
                    // ResumeLayout releases the suspension even if a callback throws.
                    // Preserve the enumeration or insertion failure already in flight.
                }
            }
        }

        /// <inheritdoc/>
        protected override void ClearItems()
        {
            TreeView? treeView = owner.TreeView;
            TreeViewItem[] removedItems = Items.ToArray();

            foreach (TreeViewItem item in removedItems)
                item.Parent = null;

            base.ClearItems();
            owner.Invalidate();
            treeView?.OnAccessibilityItemsRemoved(removedItems);
            treeView?.NotifyAccessibilityClients(Accessibility.AccessibleEvents.Reorder);
        }

        /// <inheritdoc/>
        protected override void InsertItem (int index, TreeViewItem item)
        {
            base.InsertItem (index, item);

            item.Parent = owner;
            owner.Invalidate ();
            owner.TreeView?.NotifyAccessibilityClients(Accessibility.AccessibleEvents.Reorder);
        }

        /// <inheritdoc/>
        protected override void RemoveItem (int index)
        {
            var item = this[index];
            TreeView? treeView = owner.TreeView;

            base.RemoveItem (index);

            item.Parent = null;
            owner.Invalidate ();
            treeView?.OnAccessibilityItemsRemoved([item]);
            treeView?.NotifyAccessibilityClients(Accessibility.AccessibleEvents.Reorder);
        }

        /// <inheritdoc/>
        protected override void SetItem (int index, TreeViewItem item)
        {
            var old_item = this.ElementAtOrDefault (index);
            TreeView? treeView = owner.TreeView;

            if (old_item != null)
                old_item.Parent = null;

            base.SetItem (index, item);

            item.Parent = owner;
            owner.Invalidate ();
            if (old_item is not null)
                treeView?.OnAccessibilityItemsRemoved([old_item]);
            treeView?.NotifyAccessibilityClients(Accessibility.AccessibleEvents.Reorder);
        }
    }
}
