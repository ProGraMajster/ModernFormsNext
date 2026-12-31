using System;
using System.Drawing;
using System.Linq;
using System.ComponentModel;
using System.Windows.Input;
using ModernFormsNext.DataBinding;
using ModernFormsNext.Renderers;
using SkiaSharp;

namespace ModernFormsNext
{
    /// <summary>
    /// Represents a MenuItem menu item.
    /// </summary>
    public class MenuItem : ILayoutable, IDisposable, ICommandBindingTargetProvider
    {
        private MenuItemCollection? items;
        private MenuDropDown? dropdown;
        private bool checkedState;
        private bool enabled = true;
        private bool selected;
        private string text = string.Empty;
        private MenuItem? parent;
        private CommandSource? commandSource;
        private bool commandEnabled = true;
        private Func<bool>? sectorSelection;
        private bool disposed;
        private bool IsDisposedItem => disposed || Parent?.IsDisposedItem == true;

        /// <summary>Gets or sets the command executed after Click through the shared action-source path.</summary>
        /// <remarks>
        /// Assign on the UI thread. Null preserves event-only use. Effective Enabled combines local
        /// intent, the owning control and CanExecute; changes invalidate rendering/accessibility.
        /// Activation queries before Click and queries the current binding again after Click.
        /// Commands are borrowed: removing/disposing an item never cancels or disposes shared work.
        /// Assign delegates in code-behind; Designer does not serialize this runtime-only property.
        /// </remarks>
        /// <example><code>
        /// menu.Items.Add(new MenuItem("Save") { Command = save, CommandParameter = document });
        /// </code></example>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ICommand? Command {
            get => commandSource?.Command;
            set
            {
                ObjectDisposedException.ThrowIf(disposed, this);
                using var change = new PieMenu.ItemChange(ReferenceEquals(commandSource?.Command, value) ? null : Palette);
                (commandSource ??= new(this)).Command = value;
            }
        }

        /// <summary>Gets or sets the nullable parameter passed unchanged to CanExecute and Execute.</summary>
        /// <remarks>
        /// Assign on the UI thread. Changing the reference refreshes availability; in-place changes
        /// require CanExecuteChanged. The current value after Click is used. Runtime-only in Designer.
        /// </remarks>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public object? CommandParameter {
            get => commandSource?.Parameter;
            set
            {
                ObjectDisposedException.ThrowIf(disposed, this);
                using var change = new PieMenu.ItemChange(ReferenceEquals(commandSource?.Parameter, value) ? null : Palette);
                (commandSource ??= new(this)).Parameter = value;
            }
        }

        /// <summary>Gets or sets a borrowed explicit target for RoutedCommand; ordinary ICommand ignores it.</summary>
        /// <remarks>
        /// Set on the UI thread. The target must be within the logical owner's tree. Menus and toolbars
        /// default to that owner; context menus default to their Show origin. Popup controls never
        /// become an implicit route across windows. Runtime-only in Designer.
        /// </remarks>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Control? CommandTarget {
            get => commandSource?.Target;
            set
            {
                ObjectDisposedException.ThrowIf(disposed, this);
                using var change = new PieMenu.ItemChange(ReferenceEquals(commandSource?.Target, value) ? null : Palette);
                (commandSource ??= new(this)).Target = value;
            }
        }

        private Control? LogicalOwnerControl => this is MenuRootItem root ? root.Control : Parent?.LogicalOwnerControl;
        internal PieMenu? Palette => LogicalOwnerControl as PieMenu;
        // Ordinary menus permit aliases. Parent alone cannot prove detachment
        // after one of several references is removed.
        internal int CollectionReferences { get; set; }
        internal bool DisposedLocally => disposed;
        internal MenuDropDown? CommandContextOwner => LogicalOwnerControl as MenuDropDown;
        private Control? CommandContext => LogicalOwnerControl is MenuDropDown popup ? popup.CommandContext : LogicalOwnerControl;
        bool ICommandBindingTargetProvider.IsCommandSourceDisposed => IsDisposedItem;
        bool ICommandBindingTargetProvider.IsCommandSourceActive =>
            LogicalOwnerControl is { IsDisposed: false, Disposing: false } &&
            (CommandContextOwner is null || CommandContext is not null) &&
            CommandRouting.IsSourceActive(CommandContext);
        Control? ICommandBindingTargetProvider.CommandSourceControl => CommandContext;
        void ICommandBindingTargetProvider.SetCommandEnabled(bool value)
        {
            if (commandEnabled == value) return;
            commandEnabled = value;
            using var change = new PieMenu.ItemChange(Palette);
            OwnerControl?.Invalidate();
            OwnerControl?.NotifyAccessibilityClients(Accessibility.AccessibleEvents.StateChange);
        }

        internal void RefreshCommandContext()
        {
            commandSource?.RefreshOwner();
            if (items is not null)
                foreach (var item in items.ToArray()) item.RefreshCommandContext();
        }

        /// <summary>Releases this item's command bindings and those of its currently owned children.</summary>
        /// <remarks>
        /// Call on the UI thread. Idempotent; activation is disabled afterwards. Owning menu/tool bar
        /// disposal also releases its items. Removed items remain reusable until explicitly disposed.
        /// Commands, parameters, targets and caller-owned images are never disposed or cancelled.
        /// This does not change the existing popup/window ownership model.
        /// </remarks>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            using var change = new PieMenu.ItemChange(Palette);
            commandSource?.Dispose();
            if (items is not null)
                foreach (var item in items.ToArray()) item.Dispose();
            if (OwnerControl is { IsDisposed: false, Disposing: false } owner && CommandRouting.IsSourceActive(owner))
            {
                owner.Invalidate();
                owner.NotifyAccessibilityClients(Accessibility.AccessibleEvents.StateChange);
            }
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Initializes a new instance of the MenuItem class.
        /// </summary>
        public MenuItem ()
        {
        }

        /// <summary>
        /// Initializes a new instance of the MenuItem class.
        /// </summary>
        public MenuItem (string text, SKBitmap? image = null, EventHandler<MouseEventArgs>? onClick = null)
        {
            Text = text;
            Image = image;
            Click += onClick;
        }

        /// <summary>
        /// Gets the bounding box of this menu item.
        /// </summary>
        public Rectangle Bounds { get; private set; }

        /// <summary>
        /// Raised when the menu item is clicked.
        /// </summary>
        public event EventHandler<MouseEventArgs>? Click;

        /// <summary>
        /// Gets or sets a value indicating whether the item represents an active command state.
        /// </summary>
        /// <remarks>
        /// Tool bars render checked items with a persistent highlight. Setting this property does
        /// not toggle the value automatically when the item is clicked.
        /// </remarks>
        public bool Checked {
            get => checkedState;
            set {
                if (checkedState == value)
                    return;

                checkedState = value;
                using var change = new PieMenu.ItemChange(Palette);
                OwnerControl?.Invalidate (Bounds);
                OwnerControl?.NotifyAccessibilityClients(Accessibility.AccessibleEvents.StateChange);
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the menu item is enabled.
        /// </summary>
        public bool Enabled {
            get => !IsDisposedItem && enabled && commandEnabled && OwnerControl?.Enabled == true;
            set {
                if (enabled != value) {
                    enabled = value;
                    using var change = new PieMenu.ItemChange(Palette);
                    OwnerControl?.Invalidate ();
                    OwnerControl?.NotifyAccessibilityClients(Accessibility.AccessibleEvents.StateChange);
                }
            }
        }

        /// <summary>
        /// Returns a preferred size the menu item would like to be.
        /// </summary>
        public virtual Size GetPreferredSize (Size proposedSize)
        {
            var owner = OwnerControl;

            if (owner is null)
                return proposedSize;

            var renderer = RenderManager.GetRenderer<Renderer> (owner);

            if (owner is Menu menu && renderer is MenuRenderer menu_renderer)
                return menu_renderer.GetPreferredItemSize (menu, this, proposedSize);

            if (owner is ToolBar tb && renderer is ToolBarRenderer tb_renderer)
                return tb_renderer.GetPreferredItemSize (tb, this, proposedSize);

            if (owner is MenuDropDown mdd && renderer is MenuDropDownRenderer mdd_renderer)
                return mdd_renderer.GetPreferredItemSize (mdd, this, proposedSize);

            if (owner is Ribbon rb && renderer is RibbonRenderer rb_renderer)
                return rb_renderer.GetPreferredItemSize (rb, this, proposedSize);

            return proposedSize;
        }

        // Traverses MenuItems and MenuDropDowns to get the top menu
        internal MenuBase? GetTopMenu ()
        {
            var root = this;

            while (root.Parent != null)
                root = root.Parent;

            return (root.OwnerControl as MenuBase);
        }

        /// <summary>
        /// Gets a value indicating if this menu item has any child items.
        /// </summary>
        public bool HasItems => items?.Any () == true;

        /// <summary>
        /// Closes the menu item's drop down.
        /// </summary>
        public void HideDropDown ()
        {
            selected = false;
            dropdown?.Hide ();
            IsDropDownOpened = false;

            // Recursively close any child dropdowns
            foreach (var child in Items)
                child.HideDropDown ();
        }

        /// <summary>
        /// Gets a value indicating the mouse cursor is currently hovering over this menu item.
        /// </summary>
        public bool Hovered { get; internal set; }

        /// <summary>
        /// Gets or sets an image to be displayed on the menu item.
        /// </summary>
        public SKBitmap? Image
        {
            get;
            set
            {
                if (ReferenceEquals(field, value)) return;
                field = value;
                using var change = new PieMenu.ItemChange(Palette);
            }
        }

        /// <summary>
        /// Gets a value indicating this menu item's drop down is currently open.
        /// </summary>
        public bool IsDropDownOpened { get; private set; }

        /// <summary>
        /// Gets the collection of menu items contained by this menu item.
        /// </summary>
        public MenuItemCollection Items => items ??= new MenuItemCollection (this);

        /// <summary>
        /// Gets or sets the margin of this menu item.
        /// </summary>
        public Padding Margin { get; set; } = Padding.Empty;

        /// <summary>
        /// Activates the item, raising Click before executing its current command.
        /// </summary>
        /// <remarks>Derived implementations must call base to retain enabled guards and command routing.
        /// In a PieMenu, cancellation or a change of selection, session or binding
        /// during dispatch suppresses the remaining steps of this activation.</remarks>
        protected internal virtual void OnClick (MouseEventArgs e)
        {
            if (this is MenuSeparatorItem || !Enabled || (commandSource is not null && !commandSource.CanExecute())) return;
            var current = sectorSelection;
            if (current != null && !current()) return;
            Click?.Invoke (this, e);
            if (!disposed && Enabled && (current == null || current())) commandSource?.Execute(current);
        }

        // Pie selections are transactions. A handler can close, replace or reopen the
        // menu during either query, so the shared command path must recheck ownership.
        internal void InvokeSector(MouseEventArgs e, Func<bool> current)
        {
            if (sectorSelection != null) return;
            sectorSelection = current;
            try { OnClick(e); }
            finally { sectorSelection = null; }
        }

        // The Control that owns this menu item.
        private Control? OwnerControl {
            get {
                if (ParentControl != null)
                    return ParentControl;

                if (this is MenuRootItem root)
                    return root.Control;

                return Parent?.OwnerControl;
            }
        }

        // Accessibility peers use the same owning control to transform item-local bounds without
        // exposing MenuItem internals or introducing a platform-specific node type.
        internal Control? AccessibilityOwnerControl => OwnerControl;

        /// <summary>
        /// Gets or sets the amount of padding to apply to the menu item.
        /// </summary>
        public Padding Padding { get; set; } = new Padding (14, 3, 14, 3);

        /// <summary>
        /// The parent menu item this item belongs to, if any.
        /// </summary>
        public MenuItem? Parent {
            get => parent;
            internal set {
                if (ReferenceEquals(parent, value)) return;
                LinkParent(value);
                RefreshCommandContext();
            }
        }

        // Publish both sides of a palette edit before invoking command callbacks.
        internal void LinkParent(MenuItem? value)
        {
            parent = value;
            ParentControl = null;
        }

        // The control this MenuItem is parented to, for example a MenuDropDown or a Menu
        internal Control? ParentControl { get; set; }

        /// <summary>
        /// Gets a value indicating if this menu item is currently selected.
        /// </summary>
        public bool Selected {
            get => selected;
            internal set {
                if (selected != value) {
                    selected = value;

                    if (value)
                        ShowDropDown ();
                    else
                        HideDropDown ();
                }
            }
        }

        /// <summary>
        /// Sets the bounds of the menu item. This API is considered internal and is not intended for public use.
        /// </summary>
        public void SetBounds (int x, int y, int width, int height, BoundsSpecified specified = BoundsSpecified.All)
        {
            Bounds = new Rectangle (x, y, width, height);
        }

        /// <summary>
        /// Shows this menu items drop down, if any.
        /// </summary>
        /// <remarks>A <see cref="PieMenu"/> displays child items in place and ignores this call.</remarks>
        public void ShowDropDown ()
        {
            if (HasItems && Palette == null && OwnerControl != null) {
                dropdown = dropdown ??= new MenuDropDown (this);

                var dropdown_location = Point.Empty;

                if (OwnerControl is Menu || OwnerControl is ToolBar)
                    dropdown_location = OwnerControl.PointToScreen (new Point (Bounds.Left + 1, Bounds.Bottom));
                else if (OwnerControl is MenuDropDown)
                    dropdown_location = OwnerControl.PointToScreen (new Point (Bounds.Right - 1, Bounds.Top));

                dropdown.Show (OwnerControl, dropdown_location);
                IsDropDownOpened = true;
            }
        }

        /// <summary>
        /// Gets or sets the text of the menu item.
        /// </summary>
        public string Text
        {
            get => text;
            set
            {
                value ??= string.Empty;
                if (text == value)
                    return;

                text = value;
                using var change = new PieMenu.ItemChange(Palette);
                OwnerControl?.Invalidate();
                OwnerControl?.NotifyAccessibilityClients(Accessibility.AccessibleEvents.NameChange);
            }
        }

        /// <summary>
        /// Gets or sets the explanatory text displayed when the pointer rests over this item in a
        /// <see cref="ToolBar"/>.
        /// </summary>
        public string ToolTipText { get; set; } = string.Empty;
    }
}
