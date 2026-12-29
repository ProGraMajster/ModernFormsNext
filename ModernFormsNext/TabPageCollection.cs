using System;
using System.Collections.ObjectModel;
using System.Linq;

namespace ModernFormsNext
{
    /// <summary>
    /// Manages pages and their matching headers on the UI thread.
    /// </summary>
    /// <remarks>
    /// Selection follows <see cref="TabStripItemCollection"/>. Removing, replacing or
    /// clearing pages detaches them without disposal or close requests. Use
    /// <see cref="TabControl.CloseTab"/> for a cancellable close.
    /// </remarks>
    public class TabPageCollection : Collection<TabPage>
    {
        private readonly TabControl owner;
        private readonly TabStrip tab_strip;

        internal TabPageCollection (TabControl owner, TabStrip tabStrip)
        {
            this.owner = owner;
            tab_strip = tabStrip;
        }

        /// <summary>
        /// Adds the TabPage to the collection.
        /// </summary>
        /// <param name="item">The detached item to append.</param>
        /// <returns>The same item, which selection handlers may have removed.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
        /// <exception cref="ArgumentException">The item already has an owner.</exception>
        public new TabPage Add (TabPage item)
        {
            base.Add (item);

            return item;
        }

        /// <summary>
        /// Adds a new TabPage to the collection with the specified text.
        /// </summary>
        /// <param name="text">The caption for the new item.</param>
        /// <returns>The newly created item.</returns>
        public TabPage Add (string text) => Add (new TabPage (text));

        internal bool IsEditing => editDepth != 0;
        private int editDepth;

        private void ValidatePage (TabPage item)
        {
            ArgumentNullException.ThrowIfNull (item);
            if (item.Parent is not null || item.TabStripItem.Parent is not null)
                throw new ArgumentException ("The page already has an owner.", nameof (item));
            Control.CheckParentingCycle (owner, item);
        }

        // Parent and layout callbacks can themselves edit pages. Publish the final selection
        // only after the outer edit has synchronized headers and explicit child controls.
        private void Edit (Action update)
        {
            editDepth++;
            owner.SuspendLayout ();
            try {
                update ();
            } finally {
                editDepth--;
                try {
                    if (!IsEditing)
                        owner.SynchronizeSelection ();
                } finally {
                    owner.ResumeLayout ();
                }
            }
        }

        private void Attach (TabPage item)
        {
            item.Visible = false;
            int index = IndexOf (item);
            if (index >= 0 && item.Parent is null)
                owner.Controls.Insert (Math.Min (index, owner.Controls.Count), item);
        }

        /// <inheritdoc/>
        /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
        /// <exception cref="ArgumentException">The new item already has an owner.</exception>
        protected override void InsertItem (int index, TabPage item)
        {
            ValidatePage (item);
            Edit (() => {
                base.InsertItem (index, item);
                tab_strip.Tabs.Insert (index, item.TabStripItem);
                Attach (item);
            });
        }

        /// <inheritdoc/>
        protected override void RemoveItem (int index)
        {
            var previous = this[index];
            Edit (() => {
                base.RemoveItem (index);
                tab_strip.Tabs.RemoveAt (index);
                owner.Controls.Remove (previous);
            });
        }

        /// <inheritdoc/>
        /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
        /// <exception cref="ArgumentException">The new item already has an owner.</exception>
        protected override void SetItem (int index, TabPage item)
        {
            var previous = this[index];
            if (ReferenceEquals (previous, item))
                return;

            ValidatePage (item);
            Edit (() => {
                base.SetItem (index, item);
                tab_strip.Tabs[index] = item.TabStripItem;
                owner.Controls.Remove (previous);
                Attach (item);
            });
        }

        /// <inheritdoc/>
        protected override void ClearItems ()
        {
            if (Count == 0)
                return;

            var previous = this.ToArray ();
            Edit (() => {
                base.ClearItems ();
                tab_strip.Tabs.Clear ();
                foreach (var page in previous)
                    owner.Controls.Remove (page);
            });
        }
    }
}
