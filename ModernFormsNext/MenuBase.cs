using System;
using System.Drawing;
using System.Linq;
using ModernFormsNext.Renderers;

namespace ModernFormsNext
{
    /// <summary>
    /// Represents a base class for all Menu related controls.
    /// </summary>
    public abstract class MenuBase : Control
    {
        private readonly MenuItem root_item;
        internal MenuItem RootItem => root_item;
        internal virtual System.Collections.Generic.IEnumerable<MenuItem> DisplayItems => Items;
        private MenuItem? pressedItem;

        internal void CancelMenuPress() => pressedItem = null;

        /// <inheritdoc/>
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (GetTopLevelMenu() is ToolBar { AllowOverflow: true })
                pressedItem = GetItemAtLocation(e.Location);
            base.OnMouseDown(e);
        }

        internal bool AcceptPress(MenuItem? item)
        {
            if (GetTopLevelMenu() is not ToolBar { AllowOverflow: true }) return true;
            var pressed = pressedItem;
            pressedItem = null;
            return pressed != null && pressed == item;
        }

        internal override void RefreshRoutedCommandSource() => root_item?.RefreshCommandContext();

        /// <inheritdoc/>
        protected override void Dispose(bool disposing)
        {
            // Retiring an active command menu must not leave the application pointing to it.
            // Reuse normal deactivation; popup ownership and construction remain unchanged.
            if (disposing && ReferenceEquals(Application.ActiveMenu, this)) Deactivate();
            // Submenu popups borrow their parent's items. Only the logical menu owner releases
            // commands; closing or disposing a borrowed rendering host must not retire them.
            if (disposing && root_item is MenuRootItem root && ReferenceEquals(root.Control, this))
                root_item.Dispose();
            base.Dispose(disposing);
        }

        /// <summary>
        /// Initializes a new instance of the MenuBase class.
        /// </summary>
        protected MenuBase ()
        {
            root_item = new MenuRootItem (this);
        }

        /// <summary>
        /// Initializes a new instance of the MenuBase class with the provided root MenuItem.
        /// </summary>
        protected MenuBase (MenuItem root)
        {
            root_item = root;
        }

        // Shows the Menu.
        private void Activate ()
        {
            // Click/command handlers may dispose this owner before activation resumes.
            if (IsDisposed || Disposing) return;
            IsActivated = true;

            if (IsTopLevelMenu)
                Application.ActiveMenu = this;
        }

        internal void EndActivation()
        {
            IsActivated = false;
            if (ReferenceEquals(Application.ActiveMenu, this))
                Application.ActiveMenu = null;
        }

        // Hides the Menu.
        internal virtual void Deactivate ()
        {
            EndActivation();
            SelectedItem = null;
            root_item.HideDropDown ();
        }

        /// <summary>
        /// Get the MenuItem at the specified location.
        /// </summary>
        /// <param name="location">A point in client device pixels.</param>
        /// <returns>The displayed item, including the More button, or null outside all items.</returns>
        public MenuItem? GetItemAtLocation (Point location)
        {
            if (this is ToolBar bar) bar.EnsureLayout();
            return DisplayItems.FirstOrDefault(item => item.Bounds.Contains(location));
        }

        /// <summary>
        /// Get the top level Menu control, if any.
        /// </summary>
        public MenuBase? GetTopLevelMenu ()
        {
            if (IsTopLevelMenu)
                return this;

            return root_item.GetTopMenu ();
        }

        /// <summary>
        /// Gets a value indicating if the Menu is currently visible.
        /// </summary>
        public bool IsActivated { get; private set; }

        /// <summary>
        /// Gets a value indicating the Menu should close on click.
        /// </summary>
        protected virtual bool IsReleaseOnClick => true;

        /// <summary>
        /// Gets a value indicating this is a top level menu.
        /// </summary>
        protected virtual bool IsTopLevelMenu => false;

        /// <summary>
        /// Gets this menu's items. An adaptive toolbar retains every logical item here.
        /// The More popup exposes a read-only view of the borrowed items.
        /// </summary>
        public virtual MenuItemCollection Items => root_item.Items;

        /// <summary>
        /// Lays out the child menu items.
        /// </summary>
        protected abstract void LayoutItems ();

        /// <inheritdoc/>
        protected override void OnClick (MouseEventArgs e)
        {
            base.OnClick (e);

            var clicked_item = GetItemAtLocation (e.Location);
            if (!AcceptPress(clicked_item)) return;

            // Clicking the currently dropped down item releases the menu
            if (IsActivated && IsReleaseOnClick && clicked_item == SelectedItem) {
                Deactivate ();
                return;
            }

            // If we clicked an item, raise the Click events
            if (clicked_item != null) {
                if (clicked_item.Enabled) {
                    SelectedItem = clicked_item;
                    clicked_item.OnClick (e);
                    OnItemClicked (e, clicked_item);
                    if (this is ToolBar { AllowOverflow: true } && !clicked_item.HasItems)
                        Deactivate();
                    else if (this is not ToolBar { AllowOverflow: true } || clicked_item.IsDropDownOpened)
                        Activate ();
                }
            } else {
                Deactivate ();
            }
        }

        /// <summary>
        /// Raises the HoverChanged event.
        /// </summary>
        protected virtual void OnHoverChanged (MenuItem? oldItem, MenuItem? newItem) { }

        /// <summary>
        /// Raises the ItemClicked event.
        /// </summary>
        protected virtual void OnItemClicked (MouseEventArgs e, MenuItem item) { }

        /// <inheritdoc/>
        protected override void OnMouseLeave (EventArgs e)
        {
            base.OnMouseLeave (e);

            SetHover (null);
        }

        /// <inheritdoc/>
        protected override void OnMouseMove (MouseEventArgs e)
        {
            base.OnMouseMove (e);

            SetHover (GetItemAtLocation (e.Location));
        }

        /// <inheritdoc/>
        protected override void OnPaint (PaintEventArgs e)
        {
            base.OnPaint (e);

            LayoutItems ();

            RenderManager.Render (this, e);
        }

        /// <summary>
        /// Gets or sets the currently selected item on this surface, including More when expanded.
        /// Returns null when no displayed item is selected.
        /// </summary>
        public MenuItem? SelectedItem {
            get => DisplayItems.FirstOrDefault (tp => tp.Selected);
            internal set {
                var old = SelectedItem;

                // Nothing is changing
                if (old == value)
                    return;

                if (old != null)
                    old.Selected = false;

                if (value != null) {
                    value.Selected = true;
                    Activate ();
                }

                Invalidate ();
            }
        }

        // Sets the specified item (or none) as the active hover.
        internal void SetHover (MenuItem? item)
        {
            var old = DisplayItems.FirstOrDefault (tp => tp.Hovered);

            if (item is null || item != old) {
                // Clear any existing hovers
                if (old != null) {
                    old.Hovered = false;
                    Invalidate (old.Bounds);
                }

                if (item == null) {
                    OnHoverChanged (old, item);
                    return;
                }
            }

            if (item.Hovered || !item.Enabled)
                return;

            item.Hovered = true;

            Invalidate (item.Bounds);
            OnHoverChanged (old, item);
        }
    }
}
