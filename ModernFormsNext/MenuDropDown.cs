using System;
using System.Drawing;
using System.Linq;

namespace ModernFormsNext
{
    /// <summary>
    /// Represents a MenuDropDown control.
    /// </summary>
    public class MenuDropDown : MenuBase
    {
        private Form? parent_form;
        private PopupWindow? popup;
        private int width = 400;
        private int height = 400;
        // Separate the Show origin from the popup's physical Control.Parent hierarchy.
        internal Control? CommandContext { get; private set; }
        private int commandActivationDepth;
        private bool releaseCommandContext;

        // Popup hiding precedes Click. Keep the logical origin only for that synchronous
        // activation (including borrowed submenu items), then detach it even if a handler fails.
        private void ReleaseCommandContext()
        {
            releaseCommandContext = true;
            if (commandActivationDepth != 0 || CommandContext is null) return;
            CommandContext = null;
            RefreshRoutedCommandSource();
        }

        /// <inheritdoc/>
        protected override void OnParentVisibleChanged(EventArgs e)
        {
            if (popup is { Visible: false }) ReleaseCommandContext();
            base.OnParentVisibleChanged(e);
        }

        /// <inheritdoc/>
        protected override void Dispose(bool disposing)
        {
            try { base.Dispose(disposing); }
            finally { if (disposing) CommandContext = null; }
        }

        /// <summary>
        /// Initializes a new instance of the MenuDropDown class.
        /// </summary>
        public MenuDropDown () : base ()
        {
            Dock = DockStyle.Fill;

            foreach (var item in Items)
                item.ParentControl = this;
        }

        /// <summary>
        /// Initializes a new instance of the MenuDropDown class with the provided root MenuItem.
        /// </summary>
        /// <param name="root">The borrowed root whose children will be displayed.</param>
        /// <exception cref="InvalidOperationException">The root belongs to an in-place <see cref="PieMenu"/>.</exception>
        public MenuDropDown (MenuItem root) : base (root)
        {
            if (root.Palette != null)
                throw new InvalidOperationException("A PieMenu renders its own nested levels.");
            Dock = DockStyle.Fill;

            foreach (var item in Items)
                item.ParentControl = this;
        }

        /// <inheritdoc/>
        internal override void Deactivate ()
        {
            base.Deactivate ();

            Hide ();
        }

        /// <inheritdoc/>
        public new static ControlStyle DefaultStyle = new ControlStyle (Control.DefaultStyle,
            (style) => {
                style.BackgroundColor = Theme.ControlMidColor;
                style.Border.Width = 1;
            });

        /// <inheritdoc/>
        public override Form? FindForm ()
        {
            if (base.FindForm () is Form f)
                return f;

            return parent_form;
        }

        /// <summary>
        /// Hides the drop down.
        /// </summary>
        public new void Hide ()
        {
            popup?.Hide ();
            ReleaseCommandContext();
        }

        /// <inheritdoc/>
        protected override void LayoutItems ()
        {
            if (Items.Count == 0)
                return;

            var sizes = Items.Select (i => i.GetPreferredSize (Size.Empty));

            width = sizes.Select (s => s.Width).Max ();
            height = sizes.Select (s => s.Height).Sum () + 2;

            var client_rect = new Rectangle (1, 1, width - 2, height - 2);

            StackLayoutEngine.VerticalExpand.Layout (client_rect, Items.Cast<ILayoutable> ());
        }

        /// <inheritdoc/>
        protected override void OnClick (MouseEventArgs e)
        {
            var clicked_item = GetItemAtLocation (e.Location);

            if (clicked_item != null && !clicked_item.HasItems) {

                if (!clicked_item.HasItems) {
                    var owner = clicked_item.CommandContextOwner;
                    if (owner is not null) owner.commandActivationDepth++;
                    try {
                        Application.ClosePopups ();
                        clicked_item.OnClick (e);
                        OnItemClicked (e, clicked_item);
                    } finally {
                        if (owner is not null && --owner.commandActivationDepth == 0 && owner.releaseCommandContext)
                            owner.ReleaseCommandContext();
                    }
                }
            }
        }

        /// <inheritdoc/>
        protected override void OnHoverChanged (MenuItem? oldItem, MenuItem? newItem)
        {
            if (newItem != null) {
                oldItem?.HideDropDown ();

                Items.FirstOrDefault (i => i.IsDropDownOpened)?.HideDropDown ();
            }

            newItem?.ShowDropDown ();
        }

        /// <summary>
        /// Scales size by specified factor.
        /// </summary>
        internal static Size ScaleSize (Size startSize, float x, float y)
        {
            var size = startSize;

            size.Width = (int)Math.Round ((float)size.Width * x);
            size.Height = (int)Math.Round ((float)size.Height * y);

            return size;
        }

        /// <summary>
        /// Shows the drop down at the specified location.
        /// </summary>
        public virtual void Show (Control parent, Point location)
        {
            ArgumentNullException.ThrowIfNull(parent);
            if (popup == null) {
                if (parent.FindForm () is not Form parent_form)
                    throw new InvalidOperationException ("Control 'parent' must belong to a Form.");

                this.parent_form = parent_form;
                popup = new PopupWindow (parent_form);
                popup.Controls.Add (this);
            }

            // Existing popups retain their first native owner. Do not route commands into a
            // foreign window if application code reuses that popup there; use one menu per Form.
            CommandContext = ReferenceEquals(parent.FindForm(), parent_form) ? parent : null;
            releaseCommandContext = false;
            RefreshRoutedCommandSource();

            LayoutItems ();
            popup.Size = ScaleSize (new Size (width, height), 1 / (float)Scaling, 1 / (float)Scaling);

            Invalidate ();
            popup.Show (location);
        }

        /// <inheritdoc/>
        public override ControlStyle Style { get; } = new ControlStyle (DefaultStyle);

        /// <inheritdoc/>
        public override bool Visible {
            get => popup?.Visible ?? false;
            set => popup?.Show ();
        }
    }
}
