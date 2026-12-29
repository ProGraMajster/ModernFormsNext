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
        private int minimumLogicalWidth;
        private bool retiring;
        private bool showing;
        internal DropDownButton? AnchorButton { get; private set; }
        internal bool CanPresent => !retiring && !IsDisposed && !showing && commandActivationDepth == 0;
        private bool IsButtonMenu { get; set; }
        internal bool IsChoosing => commandActivationDepth != 0;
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
            if (!disposing) { base.Dispose(false); return; }
            if (retiring) return;
            retiring = true;
            try {
                if (Visible) Deactivate();
            } finally {
                try { ReleasePopup(); }
                finally {
                    CommandContext = null;
                    base.Dispose(true);
                }
            }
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
        public MenuDropDown (MenuItem root) : base (root)
        {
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
            if (popup is { Visible: true }) popup.Hide();
            else ReleaseCommandContext();
        }

        /// <inheritdoc/>
        protected override void LayoutItems ()
        {
            if (Items.Count == 0)
                return;

            var sizes = Items.Select (i => i.GetPreferredSize (Size.Empty));

            // The popup may acquire its actual density only after presentation (Android).
            // Convert the logical anchor width in this surface's current layout scale.
            width = sizes.Max(s => s.Width);
            int layoutWidth = Math.Max(LogicalToDeviceUnits(minimumLogicalWidth), width);
            height = sizes.Select (s => s.Height).Sum () + 2;

            var client_rect = new Rectangle (1, 1, layoutWidth - 2, height - 2);

            StackLayoutEngine.VerticalExpand.Layout (client_rect, Items.Cast<ILayoutable> ());
        }

        /// <inheritdoc/>
        protected override void OnDpiChanged(EventArgs e)
        {
            // Hit testing can precede the first paint after the host confirms popup density.
            if (IsButtonMenu) LayoutItems();
            base.OnDpiChanged(e);
        }

        /// <inheritdoc/>
        protected override void OnClick (MouseEventArgs e)
        {
            var clicked_item = GetItemAtLocation (e.Location);

            if (clicked_item is not null)
                ActivateItem(clicked_item, e);
        }

        // All button menu input paths dismiss before Click and retain the logical command
        // origin only through this activation. A handler cannot redirect it to a new window.
        internal bool ActivateItem(MenuItem item, MouseEventArgs e)
        {
            var owner = item.CommandContextOwner;
            if (item.HasItems || item is MenuSeparatorItem || !item.Enabled || owner?.IsChoosing == true)
                return false;
            if (owner is not null) owner.commandActivationDepth++;
            try {
                // Dismiss only this menu tree. A Closed observer can open another popup.
                if (owner?.AnchorButton is not null) owner.Deactivate();
                else Application.ClosePopups();
                item.OnClick(e);
                OnItemClicked(e, item);
                return true;
            } finally {
                if (owner is not null && --owner.commandActivationDepth == 0 && owner.releaseCommandContext)
                    owner.ReleaseCommandContext();
            }
        }

        internal void MoveHighlight(int direction)
        {
            int count = Items.Count;
            int index = Items.FirstOrDefault(item => item.Hovered) is { } current
                ? Items.IndexOf(current) : direction < 0 ? 0 : -1;
            for (int step = 0; step < count; step++) {
                index = (index + direction + count) % count;
                if (Items[index] is { Enabled: true } item && item is not MenuSeparatorItem) {
                    SetHover(item);
                    return;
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
        /// <param name="parent">The command origin in the owning form.</param>
        /// <param name="location">Screen position in device pixels.</param>
        /// <remarks>Call on the UI thread. Direct reuse across forms retains the original popup
        /// and suspends command routing. A <see cref="DropDownButton"/> instead requests a new
        /// presentation on its own form. Nested requests during activation or presentation are ignored.</remarks>
        /// <exception cref="ArgumentNullException">The parent is null.</exception>
        /// <exception cref="InvalidOperationException">The parent has no form.</exception>
        public virtual void Show(Control parent, Point location) => Present(parent, location, null);

        internal void Present(Control parent, Point location, DropDownButton? anchor)
        {
            ArgumentNullException.ThrowIfNull(parent);
            if (!CanPresent) return;
            var form = parent.FindForm() ?? throw new InvalidOperationException("Control 'parent' must belong to a Form.");
            showing = true;
            try {
                // Direct Show preserves the established first-owner, fail-closed routing contract.
                // Only a button session (including its borrowed submenus) can move the host.
                bool anchored = anchor is not null || parent is MenuDropDown { IsButtonMenu: true };
                if (AnchorButton is not null && Visible) Deactivate();
                if (anchored && form != parent_form) ReleasePopup();
                if (retiring || parent.FindForm() != form || form.InputBindingsClosed) return;
                if (popup is null) {
                    parent_form = form;
                    popup = new PopupWindow(form);
                    popup.Closed += PopupClosed;
                    popup.VisibleChanged += PopupVisibilityChanged;
                    popup.Controls.Add(this);
                }
                IsButtonMenu = anchored;
                AnchorButton = anchor;
                if (IsTopLevelMenu) Application.ActiveMenu ??= this;
                CommandContext = form == parent_form ? parent : null;
                releaseCommandContext = false;
                RefreshRoutedCommandSource();
                minimumLogicalWidth = anchor?.MatchButtonWidth == true ? anchor.Width : 0;
                LayoutItems();
                if (popup is null || retiring || parent.FindForm() != form ||
                    (anchor is not null && !anchor.CanFinishOpening(this, form))) return;

                popup.Size = anchored
                    ? new Size(Math.Max(minimumLogicalWidth, (int)Math.Ceiling(width / Scaling)), (int)Math.Ceiling(height / Scaling))
                    : ScaleSize(new Size(width, height), 1 / (float)Scaling, 1 / (float)Scaling);
                Invalidate();
                popup.Show(anchor?.GetPopupLocation(form, popup.Size) ?? location);
            } finally {
                showing = false;
                if (!Visible) EndPresentation();
            }
        }

        private void PopupVisibilityChanged(object? sender, EventArgs e)
        {
            if (!Visible) EndPresentation();
        }

        private void EndPresentation()
        {
            var anchor = AnchorButton;
            AnchorButton = null;
            IsButtonMenu = false;
            minimumLogicalWidth = 0;
            try {
                if (ReferenceEquals(Application.ActiveMenu, this)) base.Deactivate();
                foreach (var item in Items) item.Hovered = false;
            } finally {
                try { ReleaseCommandContext(); }
                finally { anchor?.MenuHidden(this, retiring); }
            }
        }

        private void PopupClosed(object? sender, EventArgs e)
        {
            if (ReferenceEquals(sender, popup)) ReleasePopup();
        }

        private void ReleasePopup()
        {
            if (popup is not { } previous) return;
            popup = null;
            parent_form = null;
            previous.Closed -= PopupClosed;
            previous.VisibleChanged -= PopupVisibilityChanged;
            // The adapter disposes its children on some backends. Detach borrowed menu content
            // before closing this window so another form can use the same commands and items.
            try { previous.Controls.Remove(this); }
            finally {
                try { if (!previous.IsBackendClosed) previous.Close(); }
                finally { if (!previous.adapter.IsDisposed) previous.adapter.Dispose(); }
            }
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
