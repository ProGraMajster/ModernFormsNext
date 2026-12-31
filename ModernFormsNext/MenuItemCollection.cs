using System;
using System.Collections.ObjectModel;
using System.Linq;
using SkiaSharp;

namespace ModernFormsNext
{
    /// <summary>
    /// Represents a collection of MenuItems.
    /// </summary>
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
        public T Add<T> (T item) where T : MenuItem
        {
            base.Add (item);
            return item;
        }

        /// <summary>
        /// Adds a new MenuItem to the collection with the specified text, image, and Click handler.
        /// </summary>
        public MenuItem Add (string text, SKBitmap? image = null, EventHandler<MouseEventArgs>? onClick = null)
        {
            return Add (new MenuItem (text, image, onClick));
        }

        /// <inheritdoc/>
        protected override void ClearItems()
        {
            using (new PieMenu.ItemChange(owner.AccessibilityOwnerControl as PieMenu))
            {
                foreach (MenuItem item in Items)
                    item.Parent = null;

                base.ClearItems();
            }
            owner.AccessibilityOwnerControl?.NotifyAccessibilityClients(Accessibility.AccessibleEvents.Reorder);
        }

        /// <inheritdoc/>
        protected override void InsertItem (int index, MenuItem item)
        {
            using (new PieMenu.ItemChange(owner.AccessibilityOwnerControl as PieMenu))
            {
                base.InsertItem (index, item);

                item.Parent = owner;
            }
            owner.AccessibilityOwnerControl?.NotifyAccessibilityClients(Accessibility.AccessibleEvents.Reorder);
        }

        /// <inheritdoc/>
        protected override void RemoveItem (int index)
        {
            using (new PieMenu.ItemChange(owner.AccessibilityOwnerControl as PieMenu))
            {
                var item = this[index];

                base.RemoveItem (index);

                item.Parent = null;
            }
            owner.AccessibilityOwnerControl?.NotifyAccessibilityClients(Accessibility.AccessibleEvents.Reorder);
        }

        /// <inheritdoc/>
        protected override void SetItem (int index, MenuItem item)
        {
            using (new PieMenu.ItemChange(owner.AccessibilityOwnerControl as PieMenu))
            {
                var old_item = this.ElementAtOrDefault (index);

                if (old_item != null)
                    old_item.Parent = null;

                base.SetItem (index, item);

                item.Parent = owner;
            }
            owner.AccessibilityOwnerControl?.NotifyAccessibilityClients(Accessibility.AccessibleEvents.Reorder);
        }
    }
}
