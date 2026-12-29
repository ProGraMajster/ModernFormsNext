using System;
using System.ComponentModel;
using System.Linq;
using ModernFormsNext.WindowKit;
using ModernFormsNext.WindowKit.Controls;
using ModernFormsNext.WindowKit.Input.Raw;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.Rendering;

namespace ModernFormsNext
{
    /// <summary>
    /// Represents the base class for windows, like Form and PopupWindow
    /// </summary>
    public abstract partial class WindowBase : Component
    {
        private const int DOUBLE_CLICK_TIME = 500;
        private const int DOUBLE_CLICK_MOVEMENT = 4;

        internal IWindowBaseImpl window;
        internal ControlAdapter adapter;
        private readonly IWindowRenderSurface renderSurface;

        private TimeSpan last_click_time;
        private bool has_last_click;
        private Point last_click_point;
        // Test hosts supply the same monotonic time used by their animation clock. Native windows
        // use Stopwatch so clock corrections cannot create or suppress a double-click.
        internal Func<TimeSpan>? InputClock { get; set; }
        private Cursor? current_cursor;
        internal bool shown;
        private bool hiding;
        private bool closeAccepted;
        private bool preparingShow;
        private bool notifyingVisibility;
        private long visibilityVersion;
        private long activationVersion;

        /// <summary>
        /// Initializes a new instance of the <see cref="WindowBase"/> class for the specified platform window implementation.
        /// </summary>
        internal WindowBase(IWindowBaseImpl window, IRenderingBackend? renderingBackend = null)
        {
            this.window = window;
            renderSurface = (renderingBackend ?? Application.GetRenderingBackend()).CreateSurface(window);
            adapter = new ControlAdapter (this);
            adapter.RightToLeftChanged += (_, e) => OnRightToLeftChanged(e);
            geometrySize = Size;
            geometryLocation = Location;
            dpiScaling = Scaling;
            InitializeTextInput();
            window.SetInputRoot(adapter);

            window.Input = OnInput;
            window.Paint = DoPaint;
            window.Resized = (_, _) => UpdateWindowGeometry();
            window.PositionChanged = _ => UpdateWindowGeometry();
            window.ScalingChanged = OnBackendScalingChanged;
            window.Closed = OnBackendClosed;
            window.Activated = () => {
                if (backendClosed) return;
                bool changed = !IsActive;
                if (changed) {
                    IsActive = true;
                    activationVersion++;
                }
                long version = activationVersion;
                var failures = new System.Collections.Generic.List<Exception>();
                void Notify(Action action)
                {
                    try { action(); }
                    catch (Exception exception) { failures.Add(exception); }
                }
                // Native activation is already a fact. A custom editor's subscription or
                // native text method may fail, but cannot roll that fact back or hide it.
                if (changed) Notify(Application.NotifyLifecycleWindowStateChanged);
                if (!backendClosed && IsActive && version == activationVersion)
                    Notify(() => SetTextInputActive(true));
                if (changed && Activated is { } handlers)
                    foreach (EventHandler handler in handlers.GetInvocationList()) {
                        // A text/activation observer may hide, close or reactivate the window.
                        // Only the current transition can publish further activation events.
                        if (backendClosed || !IsActive || version != activationVersion) break;
                        Notify(() => handler(this, EventArgs.Empty));
                    }
                if (failures.Count == 1)
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failures[0]).Throw();
                if (failures.Count > 1)
                    throw new AggregateException("Window activation callbacks or text input activation failed.", failures);
            };
            window.Deactivated = () => {
                if (backendClosed) return;
                IsActive = false;
                activationVersion++;
                inputBindingResolver.Reset();
                var failures = new System.Collections.Generic.List<Exception>();
                void Cleanup(Action action)
                {
                    try { action(); }
                    catch (Exception exception) { failures.Add(exception); }
                }
                Cleanup(() => SetTextInputActive(false));
                Cleanup(Application.NotifyLifecycleWindowStateChanged);
                // Menu and popup cleanup are independent: a user callback in one must not
                // leave the other input owner alive after native deactivation.
                Cleanup(() => Application.ClosePopups(closePopups: false));
                Cleanup(() => Application.ClosePopups(closeMenus: false));
                if (Deactivated is { } handlers)
                    foreach (EventHandler handler in handlers.GetInvocationList())
                        Cleanup(() => handler(this, EventArgs.Empty));
                if (failures.Count == 1)
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failures[0]).Throw();
                if (failures.Count > 1)
                    throw new AggregateException("Window deactivation callbacks or input cleanup failed.", failures);
            };
            AttachInsetsProvider();
        }

        /// <summary>
        /// Gets the window bounds: a physical screen-pixel location and a logical-pixel size.
        /// </summary>
        public System.Drawing.Rectangle Bounds {
            get => new System.Drawing.Rectangle (Location, Size);
        }

        /// <summary>
        /// Gets the canonical platform-neutral accessibility object for this window.
        /// </summary>
        /// <remarks>
        /// The object is backed by the window's internal root adapter and exposes the window title,
        /// normalized window type, state, and user-control hierarchy without creating a native UI
        /// Automation provider. Mutable state must be read and acted upon on the UI thread.
        /// </remarks>
        public Accessibility.AccessibleObject AccessibilityObject => adapter.AccessibilityObject;

        private MouseEventArgs BuildMouseClickArgs (MouseButtons buttons, Point point, Keys keyData)
        {
            var click_count = 1;
            TimeSpan now = InputClock?.Invoke() ?? System.Diagnostics.Stopwatch.GetElapsedTime(0);
            TimeSpan elapsed = now - last_click_time;

            if (has_last_click && elapsed >= TimeSpan.Zero && elapsed.TotalMilliseconds < DOUBLE_CLICK_TIME && PointInDoubleClickRange (point))
                click_count = 2;

            var e = new MouseEventArgs (buttons, click_count, (int)point.X, (int)point.Y, System.Drawing.Point.Empty, keyData: keyData);

            has_last_click = click_count == 1;
            last_click_time = now;
            last_click_point = click_count > 1 ? Point.Empty : point;

            return e;
        }

        /// <summary>
        /// Closes and destroys the window.
        /// </summary>
        /// <remarks>Call on the UI thread. Accepted form closure removes membership before
        /// backend disposal. A membership observer failure is reported after cleanup.</remarks>
        public virtual void Close () => TryCloseWindow();

        // Report acceptance separately from the backend's Closed callback. In particular,
        // cancellation during Load cannot be inferred from membership in OpenForms.
        internal bool TryCloseWindow()
        {
            if (backendClosed) return true;
            if (closeAccepted) return false;
            if (this is Form f) {
                WindowKit.Threading.Dispatcher.UIThread.VerifyAccess();
                var args = new CancelEventArgs();
                f.OnClosing(args);
                if (args.Cancel || closeAccepted || backendClosed) return false;
            }

            RetireWindow();
            return true;
        }

        private void RetireWindow()
        {
            List<Exception>? failures = null;
            void Cleanup(Action action)
            {
                try { action(); }
                catch (Exception error) { (failures ??= []).Add(error); }
            }
            Cleanup(CommitWindowClose);
            Cleanup(adapter.CancelOwnedControlAnimationsForSubtree);
            Cleanup(ReleaseInputBindings);
            Cleanup(window.Dispose);
            if (failures is not null) {
                // A delayed backend callback must not leave the modal task pending when
                // Form.Close cannot reach its normal completion path.
                if (this is Form dialog) Cleanup(dialog.CompleteDialogClose);
                if (failures.Count == 1)
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failures[0]).Throw();
                throw new AggregateException("Window closure failed.", failures);
            }
        }

        // Forced test-host retirement also passes here after a canceled Close. Commit
        // terminal state before publication, even when the native Closed callback is delayed.
        internal void CommitWindowClose()
        {
            if (closeAccepted) return;
            closeAccepted = true;
            visibilityVersion++;
            if (this is Form form && ReferenceEquals(applicationRuntimeIdentity, Application.RuntimeIdentity))
                Application.OpenForms.Remove(form);
        }

        /// <summary>
        /// Raised when the window is closed.
        /// </summary>
        public event EventHandler? Closed;

        /// <summary>
        /// Gets the collection of user controls contained by the window.
        /// </summary>
        /// <remarks>
        /// Derived window types can expose a logical client-area collection while keeping
        /// framework-owned chrome controls in the internal root adapter.
        /// </remarks>
        public virtual Control.ControlCollection Controls => adapter.Controls;

        /// <summary>
        /// Gets the current style of this window instance.
        /// </summary>
        public virtual ControlStyle CurrentStyle => Style;

        /// <summary>
        /// Raised when the window is deactivated.
        /// </summary>
        public event EventHandler? Deactivated;

        /// <summary>
        /// Gets the default size of the window.
        /// </summary>
        protected virtual System.Drawing.Size DefaultSize => new System.Drawing.Size (100, 100);

        /// <summary>
        /// Gets the default style for all windows of this type.
        /// </summary>
        public static ControlStyle DefaultStyle = new ControlStyle (Control.DefaultStyle,
         (style) => {
             style.BackgroundColor = Theme.BackgroundColor;
         });

        /// <summary>
        /// Gets the unscaled bounds of the form not including borders.
        /// </summary>
        public System.Drawing.Rectangle DisplayRectangle
        {
            get
            {
                var safe = window.TryGetFeature(typeof(IWindowHostPolicy)) is IWindowHostPolicy { IsHostManaged: true }
                    ? Insets.SafeArea : default;
                int width = (int)window.ClientSize.Width, height = (int)window.ClientSize.Height;
                int left = Math.Min(width, CurrentStyle.Border.Left.GetWidth() + (int)Math.Ceiling(safe.Left));
                int top = Math.Min(height, CurrentStyle.Border.Top.GetWidth() + (int)Math.Ceiling(safe.Top));
                int right = CurrentStyle.Border.Right.GetWidth() + (int)Math.Ceiling(safe.Right);
                int bottom = CurrentStyle.Border.Bottom.GetWidth() + (int)Math.Ceiling(safe.Bottom);
                return new(left, top, Math.Max(0, width - left - right), Math.Max(0, height - top - bottom));
            }
        }

        internal virtual bool HandleMouseDown (int x, int y)
        {
            return false;
        }

        internal virtual bool HandleMouseMove (int x, int y)
        {
            window.SetCursor (current_cursor?.cursor?.PlatformCursor ?? Cursors.Arrow.cursor.PlatformCursor);
            return false;
        }

        /// <summary>
        /// Hides the window without destroying it.
        /// </summary>
        /// <remarks>
        /// Call on the UI thread. The current text composition is accepted before hiding.
        /// Native hiding and input-owner cleanup complete even if a completion observer throws;
        /// observer errors are then propagated to the caller.
        /// </remarks>
        public void Hide ()
        {
            if (backendClosed || hiding) return;
            hiding = true;
            long version = ++visibilityVersion;
            var popup = this as PopupWindow;
            long popupVersion = popup?.TextInputOwnershipVersion ?? 0;
            var failures = new System.Collections.Generic.List<Exception>();
            void Cleanup(Action action)
            {
                try { action(); }
                catch (Exception exception) { failures.Add(exception); }
            }
            try {
                IsActive = false;
                activationVersion++;
                inputBindingResolver.Reset();
                // Finish while the editor is still visible. The session is revoked before
                // its observers run; changing Visible first would reject the editor's finish.
                Cleanup(() => SetTextInputActive(false));
                // A completion observer may explicitly show this same window again. That
                // newer request owns visibility and must survive this older Hide operation.
                if (version == visibilityVersion) {
                    Cleanup(() => adapter.GetFocusScope().SetSuspended(true));
                    if (version == visibilityVersion && SetVisibleCore(false)) Cleanup(NotifyVisibleChanged);
                    // A visibility observer may show or close the window. The older Hide
                    // must not hide that newer display or retire its popup input lease.
                    if (version == visibilityVersion && !backendClosed && !Visible) {
                        Cleanup(window.Hide);
                        if (popup is not null)
                            Cleanup(() => popup.RestoreParentTextInput(popupVersion));
                        Cleanup(Application.NotifyLifecycleWindowStateChanged);
                    }
                }
            }
            finally { hiding = false; }
            if (failures.Count == 1)
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failures[0]).Throw();
            if (failures.Count > 1)
                throw new AggregateException("Window hide callbacks or input cleanup failed.", failures);
        }

        /// <summary>
        /// Marks the entire window as needing to be redrawn.
        /// </summary>
        /// <remarks>
        /// During an atomic theme update, repeated requests are coalesced into one platform
        /// invalidation for this window.
        /// </remarks>
        public void Invalidate () => Application.RequestVisualInvalidation (this);

        private FrameRequestPacer? experimentalFramePacer;
        private Rect? pendingDamage;

        /// <summary>Attaches the optional PerformanceLab probe on the owning UI thread.</summary>
        internal FrameRequestPacer AttachFrameRequestPacer(Func<TimeSpan> now, Action<TimeSpan?> setWake)
        {
            ObjectDisposedException.ThrowIf(backendClosed || InputBindingsClosed, this);
            if (experimentalFramePacer is not null)
                throw new InvalidOperationException("A frame request pacing probe is already attached.");
            var pacer = new FrameRequestPacer(now, setWake, damage =>
            {
                if (backendClosed || InputBindingsClosed || !Visible) return;
                damage = damage.Intersect(new Rect(window.ClientSize));
                if (damage.Width > 0 && damage.Height > 0) window.Invalidate(damage);
            });
            experimentalFramePacer = pacer;
            SyncFramePacingVisibility();
            return pacer;
        }

        internal void SyncFramePacingVisibility() =>
            experimentalFramePacer?.SetActive(Visible && this is not Form { WindowState: FormWindowState.Minimized });

        private void ReleaseFramePacer()
        {
            if (experimentalFramePacer is { } pacer) DetachFrameRequestPacer(pacer);
        }

        internal void DetachFrameRequestPacer(FrameRequestPacer pacer)
        {
            if (!ReferenceEquals(experimentalFramePacer, pacer)) return;
            experimentalFramePacer = null;
            pacer.Dispose();
        }
        private bool pendingFullDamage;

        internal void AccumulateDamage (Rect? rectangle)
        {
            if (rectangle is null) pendingFullDamage = true;
            else if (!pendingFullDamage)
                pendingDamage = pendingDamage is { } previous ? previous.Union (rectangle.Value) : rectangle;
        }

        internal void InvalidateLogicalRegion (Rect rectangle)
            => Application.RequestVisualInvalidation (this, rectangle);

        internal void InvalidateCore ()
        {
            // Terminal document/focus cleanup can still notify managed controls after Closed.
            // Keep those notifications, but no native paint target exists at this point.
            var damage = pendingFullDamage || pendingDamage is null ? new Rect (window.ClientSize) : pendingDamage.Value;
            pendingDamage = null;
            pendingFullDamage = false;
            if (backendClosed) return;
            damage = damage.Intersect (new Rect (window.ClientSize));
            if (damage.Width <= 0 || damage.Height <= 0) return;
            if (experimentalFramePacer is { } pacer)
                pacer.Request(damage);
            else
                window.Invalidate(damage);
        }

        internal void RefreshThemeVisuals (EventArgs e)
        {
            adapter.NotifyThemeChangedForSubtree (e);
            Invalidate ();
        }

        internal void RefreshThemeFrameVisuals ()
        {
            // Layout-affecting theme values commit before a transition starts. Per-frame color and
            // brush interpolation only needs the current visual state to be repainted, so bypass
            // control-specific OnThemeChanged layout/cache work on animation ticks.
            adapter.InvalidateThemeVisualForSubtree ();
            Invalidate ();
        }

        /// <summary>
        /// Marks the specified portion of the window as needing to be redrawn.
        /// </summary>
        /// <param name="rectangle">The damaged rectangle in logical window-client pixels.</param>
        public void Invalidate (System.Drawing.Rectangle rectangle)
            => InvalidateLogicalRegion (new Rect (rectangle.X, rectangle.Y, rectangle.Width, rectangle.Height));

        /// <summary>
        /// Gets the window position in physical screen pixels, including negative monitor coordinates.
        /// </summary>
        public System.Drawing.Point Location {
            get => window.Position.ToDrawingPoint ();
        }

        /// <summary>
        /// Occurs after the effective <see cref="Form.MaximumSize"/> changes.
        /// </summary>
        /// <remarks>
        /// Raised on the UI thread after the coherent pair of limits commits. A setter notifies
        /// its explicitly assigned property first and its coerced partner second. Reentrant limit
        /// changes or close/dispose stop obsolete notifications, including remaining subscribers.
        /// Observer failures propagate after still-current subscribers and property notifications.
        /// </remarks>
        public event EventHandler? MaximumSizeChanged;

        /// <summary>
        /// Occurs after the effective <see cref="Form.MinimumSize"/> changes.
        /// </summary>
        /// <remarks>
        /// Has the ordering, reentrancy and exception contract of <see cref="MaximumSizeChanged"/>.
        /// Handlers observe the committed pair and the backend's actual size after normal clamping.
        /// </remarks>
        public event EventHandler? MinimumSizeChanged;

        // A rejected or canceled press must not become a click on a late release.
        private MouseButtons rejectedPointerButtons;
        private MouseButtons pendingPointerButtons;

        private bool ConsumeRejectedPointerUp(MouseButtons button)
        {
            bool rejected = (rejectedPointerButtons & button) != 0;
            rejectedPointerButtons &= ~button;
            pendingPointerButtons &= ~button;
            return rejected;
        }

        private void RoutePointerDown(MouseEventArgs e)
        {
            pendingPointerButtons |= e.Button;
            rejectedPointerButtons |= e.Button;
            if (adapter.RaiseMouseDown(e) && (pendingPointerButtons & e.Button) != 0)
                rejectedPointerButtons &= ~e.Button;
        }

        private void OnInput (RawInputEventArgs e)
        {
            // Non-activating native popups keep keyboard/IME ownership on the parent HWND.
            // Only an editable popup borrows that transport; its canonical adapter/resolver
            // remains the sole route, and menus without text clients retain existing behavior.
            if (e is RawKeyEventArgs or RawTextInputEventArgs &&
                Application.ActivePopupWindow is PopupWindow popup && popup.Visible &&
                ReferenceEquals(popup.ParentForm, this) && popup.TextInputClient is not null) {
                ((WindowBase)popup).OnInput(e);
                return;
            }
            using var performance = PerformanceRecorder.BeginInput(adapter);
            if (e is RawPointerEventArgs me) {
                // WindowKit supplies logical client coordinates. Controls keep their established
                // device-space input contract, relative to the inside of the managed form border.
                me.Position *= window.RenderScaling;
                var contentPoint = new Point(me.Position.X - adapter.LogicalToDeviceUnits(CurrentStyle.Border.Left.GetWidth()),
                    me.Position.Y - adapter.LogicalToDeviceUnits(CurrentStyle.Border.Top.GetWidth()));

                switch (me.Type) {
                    case RawPointerEventType.CaptureLost:
                        // Platform capture loss replaces the missing mouse-up transition. Route it
                        // to the logical capture owner so a control can resolve its own gesture.
                        // Retire the buttons first so cleanup callbacks can start a fresh press.
                        rejectedPointerButtons |= pendingPointerButtons;
                        pendingPointerButtons = MouseButtons.None;
                        adapter.CancelCapturedPointerInteractionsInSubtree();
                        break;
                    case RawPointerEventType.LeftButtonDown:
                        if (Resizeable && HandleMouseDown ((int)me.Position.X, (int)me.Position.Y))
                            return;

                        var lbd_e = new MouseEventArgs (MouseButtons.Left, 1, (int)contentPoint.X, (int)contentPoint.Y, System.Drawing.Point.Empty, keyData: KeyEventArgs.FromInputModifiers (me.InputModifiers));
                        RoutePointerDown(lbd_e);
                        break;
                    case RawPointerEventType.LeftButtonUp:
                        if (ConsumeRejectedPointerUp(MouseButtons.Left)) break;
                        var lbu_e = BuildMouseClickArgs (MouseButtons.Left, contentPoint, KeyEventArgs.FromInputModifiers (me.InputModifiers));

                        if (lbu_e.Clicks > 1)
                            adapter.RaiseDoubleClick (lbu_e);

                        adapter.RaiseClick (lbu_e);
                        adapter.RaiseMouseUp (lbu_e);
                        break;
                    case RawPointerEventType.MiddleButtonDown:
                        var mbd_e = new MouseEventArgs (MouseButtons.Middle, 1, (int)contentPoint.X, (int)contentPoint.Y, System.Drawing.Point.Empty, keyData: KeyEventArgs.FromInputModifiers (me.InputModifiers));
                        RoutePointerDown(mbd_e);
                        break;
                    case RawPointerEventType.MiddleButtonUp:
                        if (ConsumeRejectedPointerUp(MouseButtons.Middle)) break;
                        var mbu_e = BuildMouseClickArgs (MouseButtons.Middle, contentPoint, KeyEventArgs.FromInputModifiers (me.InputModifiers));

                        if (mbu_e.Clicks > 1)
                            adapter.RaiseDoubleClick (mbu_e);

                        adapter.RaiseClick (mbu_e);
                        adapter.RaiseMouseUp (mbu_e);
                        break;
                    case RawPointerEventType.RightButtonDown:
                        var rbd_e = new MouseEventArgs (MouseButtons.Right, 1, (int)contentPoint.X, (int)contentPoint.Y, System.Drawing.Point.Empty, keyData: KeyEventArgs.FromInputModifiers (me.InputModifiers));
                        RoutePointerDown(rbd_e);
                        break;
                    case RawPointerEventType.RightButtonUp:
                        if (ConsumeRejectedPointerUp(MouseButtons.Right)) break;
                        var rbu_e = BuildMouseClickArgs (MouseButtons.Right, contentPoint, KeyEventArgs.FromInputModifiers (me.InputModifiers));

                        if (rbu_e.Clicks > 1)
                            adapter.RaiseDoubleClick (rbu_e);

                        adapter.RaiseClick (rbu_e);
                        adapter.RaiseMouseUp (rbu_e);
                        break;
                    case RawPointerEventType.LeaveWindow:
                        var lw_e = new MouseEventArgs (me.InputModifiers.ToMouseButtons (), 0, (int)contentPoint.X, (int)contentPoint.Y, System.Drawing.Point.Empty, keyData: KeyEventArgs.FromInputModifiers (me.InputModifiers));
                        adapter.RaiseMouseLeave (lw_e);
                        break;
                    case RawPointerEventType.Move:
                        if (Resizeable && HandleMouseMove ((int)me.Position.X, (int)me.Position.Y))
                            return;

                        var mea = new MouseEventArgs (me.InputModifiers.ToMouseButtons (), 0, (int)contentPoint.X, (int)contentPoint.Y, System.Drawing.Point.Empty, keyData: KeyEventArgs.FromInputModifiers (me.InputModifiers));
                        adapter.RaiseMouseMove (mea);
                        break;
                    case RawPointerEventType.Wheel:
                        if (me is RawMouseWheelEventArgs raw) {
                            var we = new MouseEventArgs (me.InputModifiers.ToMouseButtons (), 0, (int)contentPoint.X, (int)contentPoint.Y, new System.Drawing.Point ((int)raw.Delta.X, (int)raw.Delta.Y), keyData: KeyEventArgs.FromInputModifiers (me.InputModifiers));
                            adapter.RaiseMouseWheel (we);
                        }
                        break;
                }
            } else if (e is RawKeyEventArgs ke) {
                switch (ke.Type) {
                    case RawKeyEventType.KeyDown:
                        var kd_e = new KeyEventArgs(WindowKitExtensions.AddModifiers(WindowKitKeyMapper.ToFormsKey(ke.Key), ke.Modifiers));
                        try {
                            OnKeyDown (kd_e);
                            if (!kd_e.Handled && !InputBindingsClosed &&
                                (TextInputHost.IsCompositionEditingKey(kd_e.KeyData) ||
                                 !inputBindingResolver.ProcessKeyDown(kd_e, adapter.SelectedControl, adapter, this)))
                                adapter.RaiseKeyDown (kd_e);
                        }
                        finally {
                            // The backend already suppresses translated text/default OS input
                            // for handled keys. Keep managed and raw consumption consistent.
                            ke.Handled = kd_e.Handled;
                        }
                        break;
                    case RawKeyEventType.KeyUp:
                        var ku_e = new KeyEventArgs(WindowKitExtensions.AddModifiers(WindowKitKeyMapper.ToFormsKey(ke.Key), ke.Modifiers));

                        bool consumedRelease = inputBindingResolver.ProcessKeyUp(ku_e);
                        try {
                            OnKeyUp (ku_e);
                            if (!consumedRelease && !ku_e.Handled && !InputBindingsClosed)
                                adapter.RaiseKeyUp (ku_e);
                        }
                        finally {
                            ke.Handled = consumedRelease || ku_e.Handled;
                        }
                        break;
                }
            } else if (e is RawTextInputEventArgs te) {
                var kp_e = new KeyPressEventArgs (te.Text, KeyEventArgs.FromInputModifiers (te.Modifiers));

                OnKeyPress (kp_e);

                if (kp_e.Handled)
                    return;

                adapter.RaiseKeyPress (kp_e);
                e.Handled = true;
            }
        }

        private void DoPaint (Rect r)
        {
            // Mac tries to give us paints before the Form constructor completes
            if (!shown || backendClosed || InputBindingsClosed)
                return;

            using var frame = renderSurface.AcquireFrame(r);
            if (frame is null) return;
            var canvas = frame.Canvas;
            var scaled_display_rect = ScaledDisplayRectangle;

            using var performance = BeginPerformanceRender(frame);
            // Restore the content clip before drawing optional window-wide diagnostics. The
            // same canvas/backing is reused; there is no second control tree or paint pass.
            int saveCount = PerformanceRecorder.IsEnabled ? canvas.Save() : -1;
            try {
                // Native damage is logical; this raster surface and all existing painters are
                // device-space. Preserve untouched backing pixels outside the outward-rounded clip.
                canvas.ClipRect (new SKRect ((float)Math.Floor (frame.Damage.Left * frame.Scale),
                    (float)Math.Floor (frame.Damage.Top * frame.Scale), (float)Math.Ceiling (frame.Damage.Right * frame.Scale),
                    (float)Math.Ceiling (frame.Damage.Bottom * frame.Scale)));
                var e = new PaintEventArgs (frame.ImageInfo, canvas, frame.Scale);
                OnPaintBackground (e);
                e.Canvas.Save ();
                try {
                    e.Canvas.Scale ((float)Scaling);
                    e.Canvas.DrawBorder (new System.Drawing.Rectangle (0, 0, (int)window.ClientSize.Width, (int)window.ClientSize.Height), CurrentStyle);
                }
                finally { e.Canvas.Restore (); }
                OnPaint (e);

                e.Canvas.ClipRect (new SKRect (scaled_display_rect.Left, scaled_display_rect.Top, scaled_display_rect.Right, scaled_display_rect.Bottom));

                adapter.RaisePaint (e, includeBackground: true);
            }
            finally { if (saveCount >= 0) canvas.RestoreToCount(saveCount); }
            performance.Complete();
            if (PerformanceRecorder.IsEnabled)
                PerformanceRecorder.RenderOverlay(canvas, adapter,
                    (int)window.ClientSize.Width, (int)window.ClientSize.Height, Scaling);
            frame.Complete();
        }

        /// <summary>
        /// Raises the MaximumSizeChanged event.
        /// </summary>
        /// <param name="e">The event data.</param>
        /// <remarks>Called on the UI thread. Overrides must call base to notify current subscribers.</remarks>
        protected virtual void OnMaximumSizeChanged (EventArgs e)
        {
            NotifySizeConstraintObservers(MaximumSizeChanged, e);
        }

        /// <summary>
        /// Raises the MinimumSizeChanged event.
        /// </summary>
        /// <param name="e">The event data.</param>
        /// <remarks>Called on the UI thread. Overrides must call base to notify current subscribers.</remarks>
        protected virtual void OnMinimumSizeChanged (EventArgs e)
        {
            NotifySizeConstraintObservers(MinimumSizeChanged, e);
        }

        /// <summary>
        /// Paints the Form.
        /// </summary>
        /// <param name="e">A PaintEventArgs that contains the event data.</param>
        protected virtual void OnPaint (PaintEventArgs e)
        {
        }

        /// <summary>
        /// Paints the Form's background.
        /// </summary>
        protected virtual void OnPaintBackground (PaintEventArgs e)
        {
            e.Canvas.DrawBackground (new System.Drawing.Rectangle (System.Drawing.Point.Empty, ScaledSize), CurrentStyle);
        }

        /// <summary>
        /// Raises the Shown event.
        /// </summary>
        protected virtual void OnShown (EventArgs e) => Shown?.Invoke (this, e);

        /// <summary>Raises <see cref="VisibleChanged"/> after the public visibility value changes.</summary>
        /// <param name="e">The event data.</param>
        /// <remarks>
        /// Called on the UI thread. Overrides must call base to notify subscribers and retain
        /// existing adapter notifications. The first true transition follows Form.Load and
        /// precedes native Show and Shown. A close publishes its final false transition before
        /// Closed. This is a window lifecycle hook, not Control.Visible, activation or first paint.
        /// Observer errors are propagated after mandatory hide/close cleanup. Notifications for
        /// an older transition stop if a callback changes visibility again.
        /// </remarks>
        protected virtual void OnVisibleChanged (EventArgs e)
        {
            long version = visibilityVersion;
            bool visible = Visible;
            var failures = new System.Collections.Generic.List<Exception>();
            void Notify(Action action)
            {
                try { action(); }
                catch (Exception exception) { failures.Add(exception); }
            }
            // Preserve the existing Show/Hide adapter notification. Backend closure did not
            // notify the control tree and must not introduce a new Control.Visible contract.
            if (!backendClosed) Notify(() => adapter.RaiseParentVisibleChanged(e));
            if (VisibleChanged is { } handlers)
                foreach (EventHandler handler in handlers.GetInvocationList()) {
                    if (version != visibilityVersion || visible != Visible) break;
                    Notify(() => handler(this, e));
                }
            if (failures.Count == 1)
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failures[0]).Throw();
            if (failures.Count > 1)
                throw new AggregateException("Window visibility callbacks failed.", failures);
        }

        // The only writer of Visible. Callers choose a safe notification boundary so that
        // closure commits false before cleanup, but publishes it before Closed.
        private bool SetVisibleCore(bool value)
        {
            if (Visible == value) return false;
            Visible = value;
            SyncFramePacingVisibility();
            return true;
        }

        private void NotifyVisibleChanged()
        {
            bool previous = notifyingVisibility;
            notifyingVisibility = true;
            try { OnVisibleChanged(EventArgs.Empty); }
            finally { notifyingVisibility = previous; }
        }

        private bool TryCommitShowVisibility(long version)
        {
            try {
                if (SetVisibleCore(true)) NotifyVisibleChanged();
            }
            catch (Exception failure) {
                try {
                    // Roll back only our own unfinished show, never a newer callback's Show.
                    if (IsCurrentShowRequest(version) && Visible) Hide();
                }
                catch (Exception cleanup) {
                    throw new AggregateException("Window visibility notification and show rollback failed.", failure, cleanup);
                }
                throw;
            }
            return IsCurrentShowRequest(version) && Visible;
        }

        private bool PointInDoubleClickRange (Point point)
        {
            if (Math.Abs (point.X - last_click_point.X) > DOUBLE_CLICK_MOVEMENT)
                return false;

            return Math.Abs (point.Y - last_click_point.Y) <= DOUBLE_CLICK_MOVEMENT;
        }

        /// <summary>
        /// Converts a point from screen coordinates to window coordinates.
        /// </summary>
        public System.Drawing.Point PointToClient (System.Drawing.Point point)
        {
            var pt = window.PointToClient (new PixelPoint (point.X, point.Y));
            return new System.Drawing.Point ((int)pt.X, (int)pt.Y);
        }

        /// <summary>
        /// Converts a point from window coordinates to screen coordinates.
        /// </summary>
        public System.Drawing.Point PointToScreen (System.Drawing.Point point)
        {
            var pt = window.PointToScreen (new Point (point.X, point.Y));
            return new System.Drawing.Point (pt.X, pt.Y);
        }

        /// <summary>
        /// Gets or sets whether managed window chrome can initiate resizing.
        /// </summary>
        /// <remarks>
        /// Host-managed mobile windows cannot enable desktop resize interaction. Their native
        /// host controls size independently of this setting. Call on the owning UI thread.
        /// </remarks>
        /// <exception cref="PlatformNotSupportedException">The host owns resizing and true is requested.</exception>
        public bool Resizeable {
            get => resizeable;
            set {
                if (value && window.TryGetFeature(typeof(IWindowHostPolicy)) is IWindowHostPolicy { IsHostManaged: true })
                    throw new PlatformNotSupportedException("The native host owns this window's resize interaction.");
                resizeable = value;
            }
        }
        private bool resizeable;

        private System.Drawing.Size ScaledClientSize => new System.Drawing.Size ((int)(window.ClientSize.Width * window.RenderScaling), (int)(window.ClientSize.Height * window.RenderScaling));

        /// <summary>
        /// Gets the scaled bounds of the form not including borders.
        /// </summary>
        public System.Drawing.Rectangle ScaledDisplayRectangle {
            get {
                var display = DisplayRectangle;
                int left = adapter.LogicalToDeviceUnits(display.Left);
                int top = adapter.LogicalToDeviceUnits(display.Top);
                return new System.Drawing.Rectangle(left, top,
                    Math.Max(0, (int)ScaledClientSize.Width - left - adapter.LogicalToDeviceUnits((int)window.ClientSize.Width - display.Right)),
                    Math.Max(0, (int)ScaledClientSize.Height - top - adapter.LogicalToDeviceUnits((int)window.ClientSize.Height - display.Bottom)));
            }
        }

        /// <summary>
        /// Gets or sets the scaled size of the window.
        /// </summary>
        public System.Drawing.Size ScaledSize => new System.Drawing.Size ((int)ScaledClientSize.Width, (int)ScaledClientSize.Height);

        /// <summary>
        /// Gets the current scale factor of the window.
        /// </summary>
        public double Scaling => window.RenderScaling;

        /// <summary>
        /// Gets the non-owning platform handle for this window.
        /// </summary>
        /// <remarks>
        /// The returned handle remains owned by ModernFormsNext and is valid only for the
        /// lifetime of its native presentation. A host-managed window may recreate or detach
        /// that presentation while the Form survives; query this property again after attachment.
        /// Hosts must inspect <see cref="IPlatformHandle.HandleDescriptor"/>
        /// before using the value with platform APIs; the Windows backend reports <c>HWND</c>.
        /// Access this property from the UI thread after the window has been created.
        /// </remarks>
        /// <example>
        /// <code>
        /// var platformHandle = form.PlatformHandle;
        /// if (platformHandle.HandleDescriptor == "HWND")
        /// {
        ///     EmbedWindowsHandle(platformHandle.Handle);
        /// }
        /// </code>
        /// </example>
        public IPlatformHandle PlatformHandle => window.Handle;

        /// <summary>
        /// Gets the current scale factor of the desktop.
        /// </summary>
        public double DesktopScaling => window.DesktopScaling;

        internal Screens Screens => new Screens (window!.Screen);

        internal void SetCursor (Cursor cursor)
        {
            current_cursor = cursor;
        }

        internal virtual void SetWindowStartupLocation (IWindowBaseImpl? owner = null)
        {
        }

        /// <summary>
        /// Displays the window to the user.
        /// </summary>
        /// <remarks>Call on the UI thread. A successful first native display registers a form
        /// before Shown. A membership observer may close it synchronously, suppressing Shown.
        /// A failed notification does not undo a committed modeless display.</remarks>
        /// <exception cref="ObjectDisposedException">Closure has been accepted or the backend has closed.</exception>
        /// <exception cref="InvalidOperationException">A form is shown off the UI thread.</exception>
        public void Show ()
        {
            if (!TryPrepareShow(null, out long version)) return;
            if (!TryCommitShowVisibility(version)) return;

            // Native popups use ShowNoActivate, so a reused popup receives no Activated
            // callback. Reacquire its selected editor explicitly for every visible session.
            if (this is PopupWindow { IsPassive: false }) SetTextInputActive(true);
            if (backendClosed || !Visible || version != visibilityVersion) return;

            // Form startup positioning is prepared after Load, before committing visibility.
            if (this is not Form) SetWindowStartupLocation ();
            if (backendClosed || !Visible || version != visibilityVersion) return;
            ShowBackendWindow(false, version);

            if (backendClosed || !Visible || version != visibilityVersion) return;

            FinishShow(version, dialog: false);
        }

        internal bool ShowDialog (IWindowImpl parent, Action acquireOwnerInput)
        {
            if (!TryPrepareShow(parent, out long version)) return false;
            acquireOwnerInput();
            if (!IsCurrentShowRequest(version)) return false;
            if (!TryCommitShowVisibility(version)) return false;

            parent.SetEnabled (false);
            if (!IsCurrentShowRequest(version) || !Visible) return false;
            ShowBackendWindow(true, version);

            // A confirmed state observer can cancel the native show with Hide/Close.
            // Tell Form to retire this modal attempt and restore its owner's input.
            if (!IsCurrentShowRequest(version) || !Visible) return false;

            return FinishShow(version, dialog: true);
        }

        private bool FinishShow(long version, bool dialog)
        {
            Exception? notificationFailure = null;
            if (this is Form form) {
                try { Application.OpenForms.Add(form); }
                catch (Exception error) { notificationFailure = error; }
            }

            try {
                // A failed modal call cannot return the task for a live dialog. Retire
                // its backend before Form.ShowDialog restores the owner's input.
                if (dialog && notificationFailure is not null && !IsClosingOrClosed)
                    RetireWindow();
                if (!IsClosingOrClosed)
                    Application.NotifyLifecycleWindowStateChanged();
                if (IsCurrentShowRequest(version) && Visible && !shown) {
                    shown = true;
                    OnShown(EventArgs.Empty);
                }
            }
            catch (Exception error) when (notificationFailure is not null) {
                throw new AggregateException("Form registration and display callbacks failed.", notificationFailure, error);
            }
            if (notificationFailure is not null)
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(notificationFailure).Throw();
            // A registered dialog keeps its original modal session across Hide.
            // Only closure completes it, including synchronous closure from Shown.
            return !IsClosingOrClosed;
        }

        // Both modeless and modal showing use this boundary. Suppress nested Show before
        // advancing the request version: a Load handler's Show must not cancel its outer Show.
        private bool TryPrepareShow(IWindowBaseImpl? owner, out long version)
        {
            if (this is Form) WindowKit.Threading.Dispatcher.UIThread.VerifyAccess();
            ObjectDisposedException.ThrowIf(IsClosingOrClosed, this);
            version = visibilityVersion;
            // Show from a true visibility callback is already satisfied. In particular, it
            // must not turn an in-progress modal show into a nested modeless native Show.
            if (IsPreparingShow) return false;
            version = ++visibilityVersion;
            preparingShow = true;
            try {
                adapter.GetFocusScope().SetSuspended(false);
                PrepareToShow(version);
                if (!IsCurrentShowRequest(version)) return false;
                if (this is Form) SetWindowStartupLocation(owner);
                return IsCurrentShowRequest(version);
            }
            finally { preparingShow = false; }
        }

        internal bool IsPreparingShow => preparingShow || (notifyingVisibility && Visible);
        internal bool IsBackendClosed => backendClosed;
        internal bool IsClosingOrClosed => backendClosed || closeAccepted;
        internal long VisibilityOperationVersion => visibilityVersion;
        internal bool IsCurrentShowRequest(long version) => !IsClosingOrClosed && version == visibilityVersion;

        private void ShowBackendWindow(bool dialog, long version)
        {
            try { window.Show(true, dialog); }
            catch (Exception failure) {
                // State observers can fail synchronously during native show confirmation.
                // Retire only this unfinished display; never hide a newer reentrant Show.
                try { if (IsCurrentShowRequest(version) && Visible) Hide(); }
                catch (Exception cleanup) {
                    throw new AggregateException("Native show and visibility cleanup failed.", failure, cleanup);
                }
                throw;
            }
        }

        // Kept internal: Form owns Load; popup and other window lifecycles are unchanged.
        internal virtual void PrepareToShow(long version) { }

        /// <summary>
        /// Raised when the window is shown.
        /// </summary>
        public event EventHandler? Shown;

        /// <summary>
        /// Gets the drawable window size in logical pixels, including managed decorations.
        /// </summary>
        public System.Drawing.Size Size {
            get => new System.Drawing.Size ((int)window.ClientSize.Width, (int)window.ClientSize.Height);
        }

        /// <summary>
        /// Gets or sets the startup location of the window.
        /// </summary>
        public FormStartPosition StartPosition { get; set; } = FormStartPosition.CenterScreen;

        /// <summary>
        /// Gets the ControlStyle properties for this instance of the window.
        /// </summary>
        public virtual ControlStyle Style { get; } = new ControlStyle (DefaultStyle);

        /// <summary>
        /// Gets the managed visibility state of the window.
        /// </summary>
        public bool Visible { get; private set; }

        /// <summary>Occurs when <see cref="Visible"/> changes between true and false.</summary>
        /// <remarks>
        /// Raised synchronously on the UI thread after the value commits. Repeated Show on a
        /// visible window and Hide on a hidden window do not raise this event. The first true
        /// transition follows Form.Load; Hide/Show repeats visibility transitions but neither
        /// Load nor Shown. Closing a visible window publishes false before Closed. This event
        /// does not report Control.Visible, native handle creation, activation, minimization,
        /// first paint or Android Activity/View lifecycle. A handler may Hide, Show or Close;
        /// newer operations supersede unfinished older operations. Show from a true callback
        /// is ignored. Observer failures roll back an unfinished show and propagate after
        /// required hide/close cleanup. See the application lifecycle guide for examples.
        /// </remarks>
        public event EventHandler? VisibleChanged;
    }
}
