using System;
using System.Collections.ObjectModel;

namespace ModernFormsNext
{
    /// <summary>
    /// Owns the headers of one <see cref="TabStrip"/> on the UI thread.
    /// </summary>
    /// <remarks>
    /// The first insertion selects its item. Edits preserve a surviving selection, including
    /// an explicit empty selection. Removing the selected item selects its predecessor or
    /// the new first item if there is no predecessor. Replacing it selects the replacement.
    /// Clear detaches every item without disposing icons. Structural edits reset hover,
    /// align keyboard focus with selection and request layout and repaint.
    /// </remarks>
    public class TabStripItemCollection : Collection<TabStripItem>
    {
        private readonly TabStrip owner;
        private int hovered_index = -1;
        private int close_button_hovered_index = -1;

        internal TabStripItemCollection (TabStrip owner)
        {
            this.owner = owner;
        }

        /// <summary>
        /// Adds the TabStripItem to the collection.
        /// </summary>
        /// <param name="item">The detached item to append.</param>
        /// <returns>The same item, which selection handlers may have removed.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
        /// <exception cref="ArgumentException">The item already has an owner.</exception>
        public new TabStripItem Add (TabStripItem item)
        {
            base.Add (item);

            return item;
        }

        /// <summary>
        /// Adds a new TabStripItem to the collection with the specified text.
        /// </summary>
        /// <param name="text">The caption for the new item.</param>
        /// <returns>The newly created item.</returns>
        public TabStripItem Add (string text) => Add (new TabStripItem { Text = text });

        internal int FocusedIndex => SelectedIndex;

        internal int CloseButtonHoveredIndex {
            get => close_button_hovered_index;
            set {
                if (close_button_hovered_index != value) {
                    close_button_hovered_index = value;
                    owner.Invalidate ();
                }
            }
        }

        /// <summary>
        /// Gets or sets the index of the tab the mouse is currently hovered over.
        /// </summary>
        internal int HoveredIndex {
            get => hovered_index;
            set {
                if (hovered_index != value) {
                    hovered_index = value;
                    owner.Invalidate ();
                }
            }
        }

        internal int SelectedIndex { get; set; } = -1;

        private static void ValidateItem (TabStripItem item)
        {
            ArgumentNullException.ThrowIfNull (item);
            if (item.Parent is not null)
                throw new ArgumentException ("The item already belongs to a tab strip.", nameof (item));
        }

        // Commit all indices before invoking user code. A handler can mutate the collection
        // again, so the outer operation must never restore a saved index after notification.
        private void CommitEdit (int index, bool selectionChanged)
        {
            hovered_index = close_button_hovered_index = -1;
            SelectedIndex = index;
            if (selectionChanged)
                owner.NotifySelectionChanged ();
            else
                owner.RefreshHeaderTypography ();
        }

        /// <inheritdoc/>
        /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
        /// <exception cref="ArgumentException">The new item already has an owner.</exception>
        protected override void InsertItem (int index, TabStripItem item)
        {
            ValidateItem (item);
            base.InsertItem (index, item);
            item.Parent = owner;

            int shifted = SelectedIndex >= index ? SelectedIndex + 1 : SelectedIndex;
            CommitEdit (Count == 1 ? 0 : shifted, Count == 1);
        }

        /// <inheritdoc/>
        protected override void RemoveItem (int index)
        {
            var item = this[index];
            base.RemoveItem (index);
            item.Detach ();

            if (SelectedIndex == index)
                CommitEdit (Count == 0 ? -1 : Math.Max (0, index - 1), true);
            else
                CommitEdit (SelectedIndex > index ? SelectedIndex - 1 : SelectedIndex, false);
        }

        /// <inheritdoc/>
        /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
        /// <exception cref="ArgumentException">The new item already has an owner.</exception>
        protected override void SetItem (int index, TabStripItem item)
        {
            var previous = this[index];
            if (ReferenceEquals (previous, item))
                return;

            ValidateItem (item);
            base.SetItem (index, item);
            previous.Detach ();
            item.Parent = owner;
            CommitEdit (SelectedIndex, SelectedIndex == index);
        }

        /// <inheritdoc/>
        protected override void ClearItems ()
        {
            if (Count == 0)
                return;

            foreach (var item in this)
                item.Detach ();
            base.ClearItems ();
            CommitEdit (-1, SelectedIndex != -1);
        }
    }
}
