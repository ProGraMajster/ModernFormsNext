using ModernFormsNext.WindowKit;
using ModernFormsNext.WindowKit.Backend;
using ModernFormsNext.WindowKit.Controls;
using ModernFormsNext.WindowKit.Input;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;
using System;
using System.ComponentModel;
using System.Threading.Tasks;

namespace ModernFormsNext
{
    /// <summary>
    /// Represents a top-level window to display to the user.
    /// </summary>
    public partial class Form : WindowBase, ICloseable
    {
        // If the border is only 1 pixel it's too hard to resize, so we may steal some pixels from the client area
        private const int MINIMUM_RESIZE_PIXELS = 4;

        private IWindowImpl? dialog_parent;
        private Form? dialog_owner;
        private DialogResult dialog_result = DialogResult.None;
        private TaskCompletionSource<DialogResult>? dialog_task;
        private bool dialog_owner_input_suspended;
        private LoadState load_state;
        private Exception? load_failure;
        private System.Drawing.Size minimum_size;
        private System.Drawing.Size maximum_size;
        private readonly FormClientArea client_area;

        private bool window_icon_needs_clear;
        private bool setting_window_icon;
        private bool show_focus_cues;
        private string text = string.Empty;
        private bool use_system_decorations;

        private enum LoadState { NotStarted, Loading, Completed, Failed }

        /// <summary>
        /// Initializes a new instance of the Form class.
        /// </summary>
        public Form () : this(CreateWindowImpl())
        {
        }

        // Qualification tools can select an isolated renderer for this native form only.
        internal Form(Rendering.IRenderingBackend renderingBackend) : this(CreateWindowImpl(), renderingBackend)
        {
        }

        internal Form(IWindowBaseImpl window) : this(window, null)
        {
        }

        private Form(IWindowBaseImpl window, Rendering.IRenderingBackend? renderingBackend) : base(window, renderingBackend)
        {
            // The client area must be an internal root child, not the public
            // Controls collection. Dock layout processes children from the back,
            // so the title bar is added after the fill host to reserve the top
            // edge before the client host consumes the remaining area.
            client_area = base.Controls.AddImplicitControl (new FormClientArea ());
            TitleBar = base.Controls.AddImplicitControl (new FormTitleBar ());

            Resizeable = !HostManagesWindow;
            ApplySystemDecorations (use_system_decorations);

            Window.Closing = (e) => {
                var args = new CancelEventArgs ();

                OnClosing (args);

                return args.Cancel;
            };

            ClientSize = DefaultSize;
            notifiedWindowState = WindowState;
            Window.WindowStateChanged = OnBackendWindowStateChanged;
        }

        internal bool IsAccessibilityDialog => dialog_parent is not null;

        private static IWindowBaseImpl CreateWindowImpl()
        {
            Application.GetRenderingBackend();
            if (TestWindowFactoryScope.TryCreateWindow() is { } testWindow)
                return testWindow;

            FrameworkBootstrap.EnsureInitialized();
            return AvaloniaGlobals.GetRequiredService<IWindowingPlatform>().CreateWindow();
        }

        private bool HostManagesWindow => window.TryGetFeature(typeof(IWindowHostPolicy)) is
            IWindowHostPolicy { IsHostManaged: true };

        /// <summary>
        /// Gets or sets whether the form can be maximized.
        /// </summary>
        public bool AllowMaximize {
            get => TitleBar.AllowMaximize;
            set => TitleBar.AllowMaximize = value;
        }

        /// <summary>
        /// Gets or sets whether the form can be minimized.
        /// </summary>
        public bool AllowMinimize {
            get => TitleBar.AllowMinimize;
            set => TitleBar.AllowMinimize = value;
        }

        /// <summary>Requests platform activation of this live, visible form.</summary>
        /// <remarks>
        /// Call on the UI thread. The platform may refuse foreground activation or confirm it
        /// asynchronously. Observe <see cref="WindowBase.IsActive"/>, <see cref="WindowBase.Activated"/>
        /// and <see cref="WindowBase.Deactivated"/> for the actual result; this method does not
        /// set activity or raise those events itself. An already active form needs no request.
        /// This does not show hidden forms, recreate closed windows, restore a minimized form,
        /// or change modal ownership/input restrictions. Native platform activation policy applies.
        /// Backend exceptions propagate without changing managed activity on behalf of the request.
        /// </remarks>
        /// <exception cref="ObjectDisposedException">The form has been closed or disposed.</exception>
        /// <exception cref="InvalidOperationException">The form is hidden, including before its first Show.</exception>
        /// <example><code>
        /// form.Show();
        /// form.Activated += (_, _) => Console.WriteLine("Platform confirmed activation.");
        /// form.Activate();
        /// </code></example>
        public void Activate ()
        {
            ObjectDisposedException.ThrowIf(IsBackendClosed || InputBindingsClosed, this);
            if (!Visible)
                throw new InvalidOperationException("A hidden form cannot be activated. Show it explicitly first.");
            // The existing backend callback commits IsActive before notifying observers, so
            // Activate from an Activated handler is a no-op rather than a recursive request.
            if (IsActive) return;
            window.Activate ();
        }

        /// <summary>
        /// Begins dragging the window to move it.
        /// </summary>
        public void BeginMoveDrag ()
        {
            if (ChromeInteractionMode == WindowChromeInteractionMode.EmbeddedChild || HostManagesWindow)
                return;

            Window.BeginMoveDrag (new PointerPressedEventArgs ());
        }

        /// <summary>
        /// Gets or sets whether this form owns top-level chrome interactions or is hosted as an
        /// embedded child whose parent owns move and resize behavior.
        /// </summary>
        /// <remarks>
        /// This is an explicit hosting contract. It must not be inferred from the current parent
        /// HWND or window styles because those can change during Designer reattachment.
        /// </remarks>
        internal WindowChromeInteractionMode ChromeInteractionMode { get; set; }
            = WindowChromeInteractionMode.TopLevel;

        /// <summary>
        /// Gets or sets bounds with a physical screen-pixel location and a logical-pixel size.
        /// </summary>
        public new System.Drawing.Rectangle Bounds {
            get => new System.Drawing.Rectangle (Location, Size);
            set {
                Location = value.Location;
                Size = value.Size;
            }
        }

        /// <inheritdoc/>
        public override void Close ()
        {
            // Before first display, OpenForms cannot distinguish cancellation from closure.
            // Keep explicit modal completion even if the backend does not call Closed inline.
            if (!TryCloseWindow()) return;

            CompleteDialogClose ();
        }

        // Backend-initiated close and authoritative host cleanup must release the same modal
        // relationship as Form.Close. Detach first: activation and task continuations can reenter.
        internal void CompleteDialogClose ()
        {
            var parent = dialog_parent;
            var owner = dialog_owner;
            var task = dialog_task;
            bool restoreOwnerInput = dialog_owner_input_suspended;
            dialog_parent = null;
            dialog_owner = null;
            dialog_task = null;
            dialog_owner_input_suspended = false;

            try {
                if (restoreOwnerInput && parent is not null && owner?.InputBindingsClosed != true && owner?.adapter.IsDisposed != true) {
                    parent.SetEnabled (true);
                    parent.Activate ();
                }
            }
            finally {
                // A failing native activation must not leave an otherwise closed dialog's task pending.
                task?.TrySetResult (dialog_result);
            }
        }

        /// <summary>
        /// Raised before the form is closed, allowing close to be programatically canceled.
        /// </summary>
        public event EventHandler<CancelEventArgs>? Closing;

        /// <summary>Occurs once when this form is prepared for its first display, before the native window is shown.</summary>
        /// <remarks>
        /// Raised synchronously on the UI thread by both <see cref="WindowBase.Show"/> and
        /// <see cref="ShowDialog(Form)"/>, after initial managed layout. Controls are available;
        /// changes to controls, size and startup position are laid out before positioning and showing.
        /// This is not native-window creation, activation, or first paint. Hide/Show does not repeat
        /// Load or reset Shown. A nested Show during preparation is ignored; Hide cancels the current
        /// display attempt without resetting Load. A successful Close prevents display permanently.
        /// An exception propagates without showing or disposing user controls; later display attempts
        /// throw InvalidOperationException and do not retry initialization. Async void handlers are
        /// not awaited. Construct a new instance to retry failed initialization.
        /// </remarks>
        /// <example><code>
        /// var form = new Form();
        /// form.Load += (_, _) => form.Controls.Add(new Label { Text = "Ready" });
        /// form.Show();
        /// </code></example>
        public event EventHandler? Load;

        /// <summary>Raises <see cref="Load"/> during the first managed preparation for display.</summary>
        /// <param name="e">The event data.</param>
        /// <remarks>
        /// Called on the UI thread before native Show, after initial layout, through the common
        /// Show/ShowDialog lifecycle. Overrides must call base to notify subscribers. Changes made
        /// here participate in layout and centering before display. Hide/Show does not repeat this
        /// hook; an exception fails initialization permanently. This hook does not await async work
        /// and does not indicate first paint. Do not call it to simulate showing a form.
        /// </remarks>
        protected virtual void OnLoad(EventArgs e) => Load?.Invoke(this, e);

        internal override void PrepareToShow(long version)
        {
            if (load_state == LoadState.Failed)
                throw new InvalidOperationException("This form failed to initialize for display. Create a new form instance.", load_failure);
            if (load_state == LoadState.Loading) return;
            if (shown) return;

            // Run managed layout without opening the native window. WindowBase's preparation
            // guard also covers callbacks from layout and centering, not just the Load event.
            LayoutBeforeShow(adapter, version);
            if (dialog_owner?.IsBackendClosed == true) Hide();
            if (!IsCurrentShowRequest(version)) return;
            if (load_state == LoadState.NotStarted) {
                load_state = LoadState.Loading;
                try {
                    OnLoad(EventArgs.Empty);
                    load_state = LoadState.Completed;
                }
                catch (Exception exception) {
                    load_failure = exception;
                    load_state = LoadState.Failed;
                    throw;
                }
            }
            if (dialog_owner?.IsBackendClosed == true) Hide();
            if (IsCurrentShowRequest(version)) LayoutBeforeShow(adapter, version);
        }

        private void LayoutBeforeShow(Control control, long version)
        {
            if (!IsCurrentShowRequest(version) || control.IsDisposed) return;
            control.PerformLayout();
            foreach (var child in control.Controls.GetAllControls().ToArray()) {
                if (!IsCurrentShowRequest(version)) break;
                if (ReferenceEquals(child.Parent, control)) LayoutBeforeShow(child, version);
            }
        }

        /// <inheritdoc/>
        protected override System.Drawing.Size DefaultSize => new System.Drawing.Size (1080, 720);

        /// <summary>
        /// Gets the default style for all forms.
        /// </summary>
        public new static ControlStyle DefaultStyle = new ControlStyle (Control.DefaultStyle,
         (style) => {
             style.BackgroundColor = Theme.BackgroundColor;
             style.Border.Color = Theme.AccentColor2;
             style.Border.Width = 1;
         });

        /// <summary>
        /// Gets the collection of controls hosted in the form client area.
        /// </summary>
        /// <remarks>
        /// Unlike the internal window root, this collection does not include managed
        /// decoration controls such as <see cref="TitleBar"/>. Coordinates of controls
        /// added here are relative to the client area below the managed title bar,
        /// matching WinForms-style designer expectations.
        /// </remarks>
        public override Control.ControlCollection Controls => client_area.Controls;

        /// <summary>
        /// Gets or sets the usable client size of the form in logical pixels.
        /// </summary>
        /// <remarks>
        /// When managed decorations are enabled, the client size excludes the custom
        /// title bar and form border. Generated designer code should assign this
        /// property when the design document stores the intended form surface size.
        /// </remarks>
        public System.Drawing.Size ClientSize {
            get {
                var displayRectangle = DisplayRectangle;
                return new System.Drawing.Size (
                    Math.Max (0, displayRectangle.Width),
                    Math.Max (0, displayRectangle.Height - ManagedTitleBarHeight));
            }
            set {
                if (ClientSize == value) return;
                var clientWidth = Math.Max (0, value.Width);
                var clientHeight = Math.Max (0, value.Height);
                var border = CurrentStyle.Border;

                Window.Resize (new Size (
                    clientWidth + border.Left.GetWidth () + border.Right.GetWidth (),
                    clientHeight + ManagedTitleBarHeight + border.Top.GetWidth () + border.Bottom.GetWidth ()));
            }
        }

        /// <summary>
        /// Occurs when the usable logical-pixel <see cref="ClientSize"/> changes.
        /// </summary>
        /// <remarks>
        /// Raised on the UI thread after root/client layout, following Resize and SizeChanged
        /// when Size also changed. Managed title-bar or border layout can change ClientSize
        /// without changing Size. This is not an alias for SizeChanged. Handlers observe the
        /// committed value; repeated values are ignored. Passive style changes are observed
        /// when the next window layout applies them. Reentrancy and exception handling follow
        /// WindowBase geometry events. This does not describe Android Activity/View resizing.
        /// </remarks>
        public event EventHandler? ClientSizeChanged;

        /// <summary>Raises <see cref="ClientSizeChanged"/> after the client area has been laid out.</summary>
        /// <param name="e">The event data.</param>
        /// <remarks>Called on the UI thread. Overrides must call base to notify subscribers.</remarks>
        protected virtual void OnClientSizeChanged(EventArgs e) => NotifyGeometryObservers(ClientSizeChanged, e);

        // Root layout also runs while the base constructor is installing implicit controls.
        internal override System.Drawing.Size? GeometryClientSize =>
            client_area is null || TitleBar is null ? null : ClientSize;
        internal override void NotifyClientSizeChanged() => OnClientSizeChanged(EventArgs.Empty);

        /// <summary>
        /// Gets or sets the dialog result for the form.
        /// </summary>
        public DialogResult DialogResult {
            get => dialog_result;
            set {
                dialog_result = value;

                // If we're showing a dialog, setting this closes the dialog
                if (dialog_result != DialogResult.None && dialog_parent is not null)
                    Close ();
            }
        }
        /// <summary>
        /// Gets the next control in tab order.
        /// </summary>
        /// <param name="start">The control to start from.</param>
        /// <param name="forward">True to get the next control, false to get the previous control.</param>
        public Control? GetNextControl (Control? start, bool forward = true) => adapter.GetNextControl (start, forward);

        /// <summary>
        /// Gets or sets the icon for the form.
        /// </summary>
        /// <remarks>
        /// Set on the UI thread. The managed <see cref="TitleBar"/> borrows this bitmap;
        /// keep it alive until it is replaced or the form is disposed. Its image fits a
        /// centered 16-logical-pixel square at the current DPI. Supply a larger source bitmap
        /// for high-DPI detail; this decoded-pixel API does not select frames from ICO files.
        /// Windows synchronously copies the pixels into a per-window native icon. Assign
        /// again to refresh changed pixels. Replacement, clearing and teardown release the
        /// native copy without disposing your source. Hiding keeps the icon installed.
        /// If a native callback interrupts installation, Windows retains potentially
        /// installed handles until a confirmed change or final window destruction.
        /// Backend support varies; Android does not support a per-Form launcher icon.
        /// </remarks>
        /// <example><code>
        /// using var icon = SKBitmap.Decode("application-icon-64.png");
        /// using var form = new Form { Image = icon };
        /// Application.Run(form);
        /// </code></example>
        /// <value>A borrowed bitmap, or <see langword="null"/> (the default) to clear the custom icon.</value>
        /// <exception cref="ObjectDisposedException">The form is closed or disposed.</exception>
        /// <exception cref="InvalidOperationException">On Windows, the caller is on another thread,
        /// an icon update is in progress, or the native icon could not be installed.</exception>
        public SKBitmap? Image {
            get => TitleBar.Image;
            set {
                ObjectDisposedException.ThrowIf(IsBackendClosed || InputBindingsClosed, this);
                if (setting_window_icon)
                    throw new InvalidOperationException("A form icon change is already in progress.");

                setting_window_icon = true;
                try {
                    // Even a failed send can have installed the first native copy.
                    // Keep a pending clear until the backend confirms removal.
                    if (value is not null) window_icon_needs_clear = true;
                    Window.SetIcon (value);
                    if (value is null) window_icon_needs_clear = false;
                }
                finally {
                    setting_window_icon = false;
                    // A synchronous platform callback can dispose the Form before
                    // SetIcon returns. Drain that clear after native installation.
                    if (InputBindingsClosed) ReleaseWindowIcon();
                }
                ObjectDisposedException.ThrowIf(IsBackendClosed || InputBindingsClosed, this);
                TitleBar.Image = value;
            }
        }

        // Component disposal can occur without Close (for example, an unused dialog).
        // TitleBar.Image is independently writable, so it cannot track native ownership.
        internal void ReleaseWindowIcon()
        {
            if (!window_icon_needs_clear || setting_window_icon || IsBackendClosed) return;
            Window.SetIcon(null);
            window_icon_needs_clear = false;
            TitleBar.Image = null;
        }

        /// <summary>
        /// Gets or sets the window position in physical screen pixels, including negative coordinates.
        /// </summary>
        public new System.Drawing.Point Location {
            get => window.Position.ToDrawingPoint ();
            set {
                if (window.Position.ToDrawingPoint () != value)
                    Window.Move (value.ToPixelPoint ());
            }
        }

        private WindowElement GetElementAtLocation (int x, int y)
        {
            var left = false;
            var right = false;

            if (x < Math.Max (Style.Border.Left.GetWidth (), MINIMUM_RESIZE_PIXELS))
                left = true;
            else if (x >= ScaledSize.Width - Math.Max (Style.Border.Right.GetWidth (), MINIMUM_RESIZE_PIXELS))
                right = true;

            if (y < Math.Max (Style.Border.Top.GetWidth (), MINIMUM_RESIZE_PIXELS))
                return left ? WindowElement.TopLeftCorner : right ? WindowElement.TopRightCorner : WindowElement.TopBorder;
            else if (y >= ScaledSize.Height - Math.Max (Style.Border.Bottom.GetWidth (), MINIMUM_RESIZE_PIXELS))
                return left ? WindowElement.BottomLeftCorner : right ? WindowElement.BottomRightCorner : WindowElement.BottomBorder;

            return left ? WindowElement.LeftBorder : right ? WindowElement.RightBorder : WindowElement.Client;
        }

        internal override bool HandleMouseDown (int x, int y)
        {
            if (HostManagesWindow) return false;
            if (ChromeInteractionMode == WindowChromeInteractionMode.EmbeddedChild)
                return false;

            var element = GetElementAtLocation (x, y);

            switch (element) {
                case WindowElement.TopBorder:
                    Window.BeginResizeDrag (WindowEdge.North, new PointerPressedEventArgs ());
                    return true;
                case WindowElement.RightBorder:
                    Window.BeginResizeDrag (WindowEdge.East, new PointerPressedEventArgs ());
                    return true;
                case WindowElement.BottomBorder:
                    Window.BeginResizeDrag (WindowEdge.South, new PointerPressedEventArgs ());
                    return true;
                case WindowElement.LeftBorder:
                    Window.BeginResizeDrag (WindowEdge.West, new PointerPressedEventArgs ());
                    return true;
                case WindowElement.TopLeftCorner:
                    Window.BeginResizeDrag (WindowEdge.NorthWest, new PointerPressedEventArgs ());
                    return true;
                case WindowElement.TopRightCorner:
                    Window.BeginResizeDrag (WindowEdge.NorthEast, new PointerPressedEventArgs ());
                    return true;
                case WindowElement.BottomLeftCorner:
                    Window.BeginResizeDrag (WindowEdge.SouthWest, new PointerPressedEventArgs ());
                    return true;
                case WindowElement.BottomRightCorner:
                    Window.BeginResizeDrag (WindowEdge.SouthEast, new PointerPressedEventArgs ());
                    return true;
            }

            return false;
        }

        internal override bool HandleMouseMove (int x, int y)
        {
            if (HostManagesWindow) return false;
            if (ChromeInteractionMode == WindowChromeInteractionMode.EmbeddedChild)
                return base.HandleMouseMove (x, y);

            var element = GetElementAtLocation (x, y);

            switch (element) {
                case WindowElement.TopBorder:
                    window.SetCursor (Cursors.TopSide.cursor.PlatformCursor);
                    return true;
                case WindowElement.RightBorder:
                    window.SetCursor (Cursors.RightSide.cursor.PlatformCursor);
                    return true;
                case WindowElement.BottomBorder:
                    window.SetCursor (Cursors.BottomSide.cursor.PlatformCursor);
                    return true;
                case WindowElement.LeftBorder:
                    window.SetCursor (Cursors.LeftSide.cursor.PlatformCursor);
                    return true;
                case WindowElement.TopLeftCorner:
                    window.SetCursor (Cursors.TopLeftCorner.cursor.PlatformCursor);
                    return true;
                case WindowElement.TopRightCorner:
                    window.SetCursor (Cursors.TopRightCorner.cursor.PlatformCursor);
                    return true;
                case WindowElement.BottomLeftCorner:
                    window.SetCursor (Cursors.BottomLeftCorner.cursor.PlatformCursor);
                    return true;
                case WindowElement.BottomRightCorner:
                    window.SetCursor (Cursors.BottomRightCorner.cursor.PlatformCursor);
                    return true;
            }

            return base.HandleMouseMove (x, y);
        }

        /// <summary>
        /// Identifies who owns native move and resize interactions for a form.
        /// </summary>
        internal enum WindowChromeInteractionMode
        {
            /// <summary>
            /// The form is a normal top-level window and owns move and resize behavior.
            /// </summary>
            TopLevel,

            /// <summary>
            /// The form is embedded in another native window which owns placement and sizing.
            /// </summary>
            EmbeddedChild
        }

        /// <summary>
        /// Gets or sets the maximum drawable window size in logical pixels.
        /// </summary>
        /// <remarks>
        /// Set on the UI thread. <see cref="System.Drawing.Size.Empty"/> clears the upper limit.
        /// A nonempty value can lower <see cref="MinimumSize"/>. Both effective limits are
        /// committed to the backend before size clamping and notifications. MaximumSizeChanged
        /// precedes MinimumSizeChanged when both change; an unchanged value is silent.
        /// Reentrant constraint changes or close/dispose suppress remaining obsolete notifications.
        /// Callback failures propagate after still-current notifications, without rolling back limits.
        /// </remarks>
        public System.Drawing.Size MaximumSize {
            get => maximum_size;
            set => SetSizeConstraint(value, minimum: false);
        }

        /// <summary>
        /// Gets or sets the minimum drawable window size in logical pixels.
        /// </summary>
        /// <remarks>
        /// Set on the UI thread. <see cref="System.Drawing.Size.Empty"/> clears the lower limit.
        /// A nonempty value can raise <see cref="MaximumSize"/>. Both effective limits are
        /// committed to the backend before size clamping and notifications. MinimumSizeChanged
        /// precedes MaximumSizeChanged when both change; an unchanged value is silent.
        /// Reentrant constraint changes or close/dispose suppress remaining obsolete notifications.
        /// Callback failures propagate after still-current notifications, without rolling back limits.
        /// </remarks>
        public System.Drawing.Size MinimumSize {
            get => minimum_size;
            set => SetSizeConstraint(value, minimum: true);
        }

        /// <summary>
        /// Gets or sets the name of the form.
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// Raises the Closing event.
        /// </summary>
        public virtual void OnClosing (CancelEventArgs e)
        {
            Closing?.Invoke (this, e);
        }

        /// <summary>
        /// Called when the theme changes.
        /// </summary>
        /// <remarks>
        /// The base implementation refreshes framework-owned chrome and the complete nested
        /// control tree, then schedules one batched repaint for this window. Overrides should call
        /// the base implementation so active visual states are resolved against the new theme.
        /// </remarks>
        protected internal virtual void OnThemeChanged (EventArgs e)
        {
            RefreshThemeVisuals (e);
        }

        internal override void SetWindowStartupLocation (IWindowBaseImpl? owner = null)
        {
            if (HostManagesWindow) return;
            var scaling = Scaling;

            // TODO: We really need non-client size here.
            var rect = new PixelRect (
                PixelPoint.Origin,
                PixelSize.FromSize (window.ClientSize, scaling));

            if (StartPosition == FormStartPosition.CenterScreen) {
                var screen = Screens.ScreenFromPoint (owner?.Position ?? Location.ToPixelPoint ());

                if (screen != null) {
                    var position = screen.WorkingArea.CenterRect (rect).Position.ToDrawingPoint ();

                    // Ensure we don't position the titlebar offscreen
                    position.X = Math.Max (position.X, screen.WorkingArea.X);
                    position.Y = Math.Max (position.Y, screen.WorkingArea.Y);

                    Location = position;
                }
            } else if (StartPosition == FormStartPosition.CenterParent) {
                if (owner != null) {
                    // TODO: We really need non-client size here.
                    var ownerRect = new PixelRect (
                        owner.Position,
                        PixelSize.FromSize (owner.ClientSize, scaling));
                    Location = ownerRect.CenterRect (rect).Position.ToDrawingPoint ();
                }
            }
        }

        /// <summary>
        /// Displays the window to the user modally, preventing interaction with other windows until closed.
        /// </summary>
        /// <param name="parent">The live owning form whose input is disabled until this dialog closes.</param>
        /// <returns>The dialog result after closure, or the already assigned non-None result.</returns>
        /// <remarks>
        /// Call on the UI thread. Closing may be canceled; a canceled close keeps the owner disabled
        /// and the returned task pending. A Shown handler may close the dialog synchronously.
        /// Load runs before disabling the owner. Hide during Load cancels this display attempt and
        /// completes the task with the current result; the initialized form may be shown later.
        /// A Load exception is propagated synchronously and is not retried by later display attempts.
        /// </remarks>
        public Task<DialogResult> ShowDialog (Form parent)
        {
            ArgumentNullException.ThrowIfNull (parent);
            if (IsPreparingShow)
                throw new InvalidOperationException ("A modal operation cannot start while this form is preparing for display.");
            ObjectDisposedException.ThrowIf(parent.IsBackendClosed, parent);
            if (dialog_task is not null)
                throw new InvalidOperationException ("This form already has an active modal operation.");
            var task = new TaskCompletionSource<DialogResult> ();
            dialog_task = task;

            // If the DialogResult has already been set we don't show the dialog
            if (dialog_result != DialogResult.None) {
                dialog_task = null;
                task.SetResult (dialog_result);
                return task.Task;
            }

            dialog_parent = parent.Window;
            dialog_owner = parent;
            try {
                if (!ShowDialog (parent.Window, () => {
                    ObjectDisposedException.ThrowIf(parent.IsBackendClosed, parent);
                    Window.SetParent (parent.Window);
                    // Mark before retirement: a failing text callback still needs restoration.
                    dialog_owner_input_suspended = true;
                    parent.SetTextInputActive(false);
                    if (ReferenceEquals(dialog_task, task))
                        adapter.NotifyAccessibilityClients(Accessibility.AccessibleEvents.StateChange);
                })) CompleteDialogClose ();
            }
            catch (Exception showFailure) {
                try { CompleteDialogClose (); }
                catch (Exception cleanupFailure) {
                    throw new AggregateException ("The dialog failed to show and owner restoration also failed.", showFailure, cleanupFailure);
                }
                throw;
            }

            // Shown can close the dialog and clear the field before ShowDialog returns.
            return task.Task;
        }

        /// <summary>
        /// Gets a value indicating a focus rectangle should be drawn on the selected control.
        /// </summary>
        public bool ShowFocusCues {
            get => show_focus_cues;
            internal set {
                if (show_focus_cues != value) {
                    show_focus_cues = value;
                    Invalidate ();
                }
            }
        }

        /// <summary>
        /// Gets or sets the drawable window size in logical pixels.
        /// </summary>
        /// <remarks>
        /// This property represents the native drawable window size including
        /// ModernFormsNext managed decorations. Use <see cref="ClientSize"/> when
        /// setting the design surface size for user controls.
        /// </remarks>
        public new System.Drawing.Size Size {
            get => new System.Drawing.Size ((int)window.ClientSize.Width, (int)window.ClientSize.Height);
            set {
                if (Size != value) Window.Resize (new ModernFormsNext.WindowKit.Size (value.Width, value.Height));
            }
        }

        /// <inheritdoc/>
        public override ControlStyle Style { get; } = new ControlStyle (DefaultStyle);

        /// <summary>
        /// Gets or sets the text for the form title bar.
        /// </summary>
        public string Text {
            get => text;
            set {
                if (text != value) {
                    text = value;
                    Window.SetTitle (text);
                    TitleBar.Text = text;
                    adapter.NotifyAccessibilityClients(Accessibility.AccessibleEvents.NameChange);
                }
            }
        }

        /// <summary>
        /// Gets the title bar for the form.
        /// </summary>
        public FormTitleBar TitleBar { get; }

        /// <summary>
        /// Gets or sets whether the form should use the operating system's title bar and decorations,
        /// or use managed decorations.  The default is false.  This must be changed before the form
        /// is shown for the first time.
        /// </summary>
        public bool UseSystemDecorations {
            get => use_system_decorations;
            set {
                if (shown)
                    throw new InvalidOperationException ($"Cannot change {nameof (UseSystemDecorations)} once a Form has been shown.");

                ApplySystemDecorations (value);
            }
        }

        /// <summary>
        /// Gets or sets the state of the form (normal/minimized/maximized).
        /// </summary>
        /// <remarks>
        /// Call on the UI thread. While hidden this property retains the state requested for
        /// the next Show; configuration alone does not raise WindowStateChanged. When visible,
        /// the getter reflects the actual backend state, and changes may also update geometry.
        /// </remarks>
        public FormWindowState WindowState {
            get => (FormWindowState)Window.WindowState;
            set => Window.WindowState = (WindowState)value;
        }

        private IWindowImpl Window => (IWindowImpl)window;

        private void ApplySystemDecorations (bool value)
        {
            UpdateWindowGeometry(() => ApplySystemDecorationsCore(value));
            if (shown) Invalidate();
        }

        private void ApplySystemDecorationsCore (bool value)
        {
            // Keep the platform window synchronized even when the requested value
            // matches the field default. Generated designer code can explicitly set
            // UseSystemDecorations = false, and that assignment must still force the
            // backend into managed-decoration mode before the form is shown.
            use_system_decorations = value;
            TitleBar.Visible = !use_system_decorations && !HostManagesWindow;
            Style.Border.Width = use_system_decorations || HostManagesWindow ? 0 : 1;
            Window.SetSystemDecorations (value ? SystemDecorations.Full : SystemDecorations.None);

            // Managed decorations are drawn by FormTitleBar, so the backend must not
            // reserve any platform chrome/title-bar area. Leaving the backend on its
            // default PreferSystemChrome hint can create an unpainted strip between the
            // custom title bar and Dock.Fill content.
            Window.SetExtendClientAreaChromeHints (value ? ExtendClientAreaChromeHints.Default : ExtendClientAreaChromeHints.NoChrome);
            Window.SetExtendClientAreaTitleBarHeightHint (value ? -1 : 0);
            Window.SetExtendClientAreaToDecorationsHint (!value);
        }

        private int ManagedTitleBarHeight => TitleBar.Visible ? TitleBar.Height : 0;

        private sealed class FormClientArea : Control
        {
            public FormClientArea ()
            {
                Dock = DockStyle.Fill;
                SetControlBehavior (ControlBehaviors.Selectable, false);
            }

            /// <inheritdoc/>
            protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
            {
                // The native drawable area can be smaller than managed chrome (notably
                // while minimized). Match ClientSize's empty-area contract before laying
                // out application children rather than passing negative fill dimensions.
                base.SetBoundsCore(x, y, Math.Max(0, width), Math.Max(0, height), specified);
            }

            protected override void OnPaintBackground (PaintEventArgs e)
            {
                // The form paints the visible background. Clear only the transparent
                // offscreen buffer for the client host so stale child-control pixels
                // cannot survive after move/remove operations.
                e.Canvas.Clear (SKColors.Transparent);
            }
        }

        private enum WindowElement
        {
            Client,
            TopBorder,
            RightBorder,
            BottomBorder,
            LeftBorder,
            TopLeftCorner,
            TopRightCorner,
            BottomLeftCorner,
            BottomRightCorner
        }
    }
}
