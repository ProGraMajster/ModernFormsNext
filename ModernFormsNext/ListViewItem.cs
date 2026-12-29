using System;
using System.Drawing;
using SkiaSharp;

namespace ModernFormsNext
{
    /// <summary>
    /// Represents one row or tile in a <see cref="ListView"/>.
    /// </summary>
    /// <remarks>
    /// Each instance can occupy only one slot across all lists. Change attached items
    /// on the owning UI thread. Removing an item does not dispose its image or tag.
    /// </remarks>
    public class ListViewItem
    {
        private bool selected;
        private string text = string.Empty;

        /// <summary>
        /// Gets the current bounding box of the item.
        /// </summary>
        public Rectangle Bounds { get; private set; }

        /// <summary>
        /// Gets or sets the image displayed on the item.
        /// </summary>
        public SKBitmap? Image { get; set; }

        /// <summary>
        /// Gets the ListView this item is currently a part of.
        /// </summary>
        /// <value>The current owner, or null before insertion and after removal, replacement or clearing.</value>
        /// <remarks>Scrolling a virtual item out of view does not change its owner.</remarks>
        public ListView? Parent { get; internal set; }

        /// <summary>
        /// Gets or sets a value indicating if the item is currently selected.
        /// </summary>
        /// <value>True when selected. The default is false.</value>
        /// <remarks>
        /// A change updates the owner's virtual selection when enabled, then requests an
        /// accessibility notification and repaint. A detached item only stores the flag.
        /// </remarks>
        public bool Selected
        {
            get => selected;
            set
            {
                if (selected == value)
                    return;

                selected = value;
                Parent?.OnItemSelectionChanged(this);
                Parent?.NotifyAccessibilityClients(
                    value
                        ? Accessibility.AccessibleEvents.Selection
                        : Accessibility.AccessibleEvents.SelectionRemove);
                Parent?.Invalidate();
            }
        }

        /// <summary>
        /// Sets the bounding box of the item. This is internal API and should not be called.
        /// </summary>
        public void SetBounds (int x, int y, int width, int height)
        {
            Bounds = new Rectangle (x, y, width, height);
        }

        /// <summary>
        /// Gets or sets an object with additional user data about this item.
        /// </summary>
        public object? Tag { get; set; }

        /// <summary>
        /// Gets or sets the text displayed on the item.
        /// </summary>
        /// <value>The label, initially empty. Assigning null stores an empty string.</value>
        /// <remarks>A changed label requests a name-change notification and repaint from the current owner.</remarks>
        public string Text
        {
            get => text;
            set
            {
                value ??= string.Empty;
                if (text == value)
                    return;

                text = value;
                Parent?.NotifyAccessibilityClients(Accessibility.AccessibleEvents.NameChange);
                Parent?.Invalidate();
            }
        }
    }
}
