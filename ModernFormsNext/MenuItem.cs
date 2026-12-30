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
        private bool disposed;
        private int overflowPriority;
        private SKBitmap? image;
        private Padding padding = new Padding(14, 3, 14, 3);
        private Padding margin = Padding.Empty;
        internal ToolBar? Toolbar => LogicalOwnerControl as ToolBar;
        internal MenuDropDown? OpenMenu => dropdown is { Visible: true } ? dropdown : null;

        internal MenuItem(ToolBar owner, System.Collections.Generic.List<MenuItem> borrowed)
        {
            Parent = owner.RootItem;
            items = new MenuItemCollection(this, borrowed);
        }

        internal void PopupClosed(MenuDropDown host)
        {
            if (dropdown == host) dropdown = null;
        }

        internal void PopupHidden()
        {
            selected = IsDropDownOpened = false;
            foreach (var child in Items) {
                if (child.ParentControl != dropdown) continue;
                child.HideDropDown();
                child.ParentControl = null;
                child.SetBounds(0, 0, 0, 0);
            }
        }

        internal void ReleasePopup()
        {
            if (dropdown is null) return;
            HideDropDown();
            var host = dropdown;
            dropdown = null;
            host?.ReleaseWindow();
            if (items is null) return;
            foreach (var child in items) {
                child.ParentControl = null;
                child.ReleasePopup();
            }
        }

        /// <summary>Gets or sets how strongly a toolbar should retain this command on its primary strip.</summary>
        /// <value>Any integer. The default is zero. Higher values stay longer, with earlier items winning ties.</value>
        /// <remarks>Set on the UI thread. Only direct commands of a <see cref="ToolBar"/> with
        /// <see cref="ToolBar.AllowOverflow"/> enabled participate. Use <see cref="int.MaxValue"/>
        /// to pin a command while space permits. Even pinned items move to More if necessary.</remarks>
        [DefaultValue(0)]
        [Category("Layout")]
        public int OverflowPriority {
            get => overflowPriority;
            set {
                if (overflowPriority == value) return;
                overflowPriority = value;
                Toolbar?.ItemsChanged();
            }
        }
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
            set { ObjectDisposedException.ThrowIf(disposed, this); (commandSource ??= new(this)).Command = value; }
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
            set { ObjectDisposedException.ThrowIf(disposed, this); (commandSource ??= new(this)).Parameter = value; }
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
            set { ObjectDisposedException.ThrowIf(disposed, this); (commandSource ??= new(this)).Target = value; }
        }

        private Control? LogicalOwnerControl => this is MenuRootItem root ? root.Control : Parent?.LogicalOwnerControl;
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
            if (!value && Toolbar is { AllowOverflow: true } && IsDropDownOpened) HideDropDown();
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
            // More is a presentation-only view. Its toolbar retires it after detaching
            // the borrowed rows, even if a caller obtained the button through hit testing.
            if (disposed || Toolbar?.IsMore(this) == true) return;
            disposed = true;
            if (Toolbar is { AllowOverflow: true } bar) {
                bar.ItemsChanged();
                ReleasePopup();
            }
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
        /// Gets the current rendering host's device-pixel bounding box.
        /// A command in a closed toolbar overflow menu has empty bounds.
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
                OwnerControl?.Invalidate (Bounds);
                OwnerControl?.NotifyAccessibilityClients(Accessibility.AccessibleEvents.StateChange);
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the menu item is enabled.
        /// </summary>
        public bool Enabled {
            get => !IsDisposedItem && enabled && commandEnabled && OwnerControl?.Enabled == true && Toolbar is not { AllowOverflow: true, Enabled: false };
            set {
                if (enabled != value) {
                    enabled = value;
                    if (!value && Toolbar is { AllowOverflow: true } && IsDropDownOpened) HideDropDown();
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
            if (items != null)
                foreach (var child in items) child.HideDropDown ();
        }

        /// <summary>
        /// Gets a value indicating the mouse cursor is currently hovering over this menu item.
        /// </summary>
        public bool Hovered { get; internal set; }

        /// <summary>
        /// Gets or sets the borrowed image, or null for no icon. Changes remeasure an adaptive toolbar.
        /// </summary>
        public SKBitmap? Image {
            get => image;
            set { image = value; Toolbar?.ItemsChanged(); }
        }

        /// <summary>
        /// Gets a value indicating this menu item's drop down is currently open.
        /// </summary>
        public bool IsDropDownOpened { get; private set; }

        /// <summary>
        /// Gets the collection of menu items contained by this menu item.
        /// The toolbar More button exposes a read-only projection. Mutate the toolbar's own items instead.
        /// </summary>
        public MenuItemCollection Items => items ??= new MenuItemCollection (this);

        /// <summary>
        /// Gets or sets the device-pixel margin of this menu item. Defaults to zero.
        /// Changes remeasure an adaptive toolbar on the UI thread.
        /// </summary>
        public Padding Margin {
            get => margin;
            set { margin = value; Toolbar?.ItemsChanged(); }
        }

        /// <summary>
        /// Activates the item, raising Click before executing its current command.
        /// </summary>
        /// <remarks>Derived implementations must call base to retain enabled guards and command routing.</remarks>
        protected internal virtual void OnClick (MouseEventArgs e)
        {
            if (this is MenuSeparatorItem || !Enabled || (commandSource is not null && !commandSource.CanExecute())) return;
            Click?.Invoke (this, e);
            if (!disposed && Enabled) commandSource?.Execute();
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
        /// Gets or sets logical padding, initially 14 horizontally and 3 vertically on each side.
        /// An adaptive toolbar reserves additional room for icons and arrows.
        /// </summary>
        public Padding Padding {
            get => padding;
            set { padding = value; Toolbar?.ItemsChanged(); }
        }

        /// <summary>
        /// The parent menu item this item belongs to, if any.
        /// </summary>
        public MenuItem? Parent {
            get => parent;
            internal set {
                if (ReferenceEquals(parent, value)) return;
                if (Toolbar is { AllowOverflow: true } previous) {
                    previous.ItemsChanged();
                    ReleasePopup();
                }
                parent = value;
                // A previously displayed popup is only a rendering host, not a logical owner.
                ParentControl = null;
                RefreshCommandContext();
            }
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
        /// Shows the submenu at this item's current screen position.
        /// An adaptive toolbar ignores requests for disabled or undisplayed items.
        /// Open More before expanding a nested overflow command.
        /// </summary>
        public void ShowDropDown ()
        {
            if (HasItems && OwnerControl != null) {
                if (Toolbar is { AllowOverflow: true } toolbar) {
                    toolbar.EnsureLayout();
                    if (Bounds.IsEmpty || !Enabled) return;
                }
                dropdown ??= new MenuDropDown (this);
                if (Toolbar is { AllowOverflow: true } bar) {
                    foreach (var child in Items) child.ParentControl = dropdown;
                    dropdown.RightToLeft = bar.RightToLeft;
                }

                var dropdown_location = Point.Empty;

                if (OwnerControl is Menu || OwnerControl is ToolBar)
                    dropdown_location = OwnerControl.PointToScreen (new Point (Bounds.Left + 1, Bounds.Bottom));
                else if (OwnerControl is MenuDropDown)
                    dropdown_location = OwnerControl.PointToScreen (new Point (Bounds.Right - 1, Bounds.Top));

                if (Toolbar is { AllowOverflow: true, RightToLeft: RightToLeft.Yes })
                    dropdown_location = OwnerControl.PointToScreen(new Point(Bounds.Left, OwnerControl is ToolBar ? Bounds.Bottom : Bounds.Top));
                dropdown.Show (OwnerControl, dropdown_location);
                IsDropDownOpened = true;
            }
        }

        /// <summary>
        /// Gets or sets the menu label. Null becomes empty. Localizing a label on the UI thread
        /// dismisses open adaptive toolbar menus and schedules remeasurement.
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
                Toolbar?.ItemsChanged();
                OwnerControl?.Invalidate();
                OwnerControl?.NotifyAccessibilityClients(Accessibility.AccessibleEvents.NameChange);
            }
        }

        /// <summary>
        /// Gets or sets the explanatory text displayed when the pointer rests over this item in a
        /// <see cref="ToolBar"/> or its overflow menu.
        /// </summary>
        public string ToolTipText { get; set; } = string.Empty;
    }
}
