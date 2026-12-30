using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Layout;
using ModernFormsNext.Renderers;

namespace ModernFormsNext
{
    /// <summary>
    /// Represents a ScrollableControl control.
    /// </summary>
    public partial class ScrollableControl : Control
    {
        private readonly HorizontalScrollBar hscrollbar;
        private readonly VerticalScrollBar vscrollbar;
        private readonly SizeGrip sizegrip;

        private Point scroll_position = Point.Empty;
        private Size canvas_size = Size.Empty;
        internal Size ScrollMinimumSize { get; set; }
        private Size auto_scroll_margin = Size.Empty;
        private bool auto_scroll = false;
        private readonly bool force_hscroll_visible = false;
        private readonly bool force_vscroll_visible = false;
        private bool preserve_anchor_layout_during_scrollbar_adjustment;

        /// <summary>
        /// Initializes a new instance of the ScrollableControl class.
        /// </summary>
        public ScrollableControl ()
        {
            hscrollbar = Controls.AddImplicitControl (new HorizontalScrollBar {
                Visible = false
            });

            hscrollbar.ValueChanged += HandleScroll;
            hscrollbar.RangeMetadataChanged += HandleScrollMetadata;

            vscrollbar = Controls.AddImplicitControl (new VerticalScrollBar {
                Visible = false
            });

            vscrollbar.ValueChanged += HandleScroll;
            vscrollbar.RangeMetadataChanged += HandleScrollMetadata;

            sizegrip = Controls.AddImplicitControl (new SizeGrip {
                Visible = false
            });

            SizeChanged += (o, e) => Recalculate (true);
            VisibleChanged += (o, e) => Recalculate (true);
        }

        /// <summary>
        /// Adjusts the scrollbars based on the currently contained controls.
        /// </summary>
        protected virtual void AdjustFormScrollbars (bool displayScrollbars)
            => Recalculate (preserve_anchor_layout_during_scrollbar_adjustment);

        /// <summary>
        /// Gets or sets a value indicating the user can scroll to controls beyond the ScrollableControl's bounds.
        /// </summary>
        public bool AutoScroll {
            get => auto_scroll;
            set {
                if (auto_scroll != value) {
                    auto_scroll = value;
                    PerformLayout (this, nameof (AutoScroll));
                }
            }
        }

        internal bool IsInternalScrollControl (Control c)
            => ReferenceEquals (c, hscrollbar) || ReferenceEquals (c, vscrollbar) || ReferenceEquals (c, sizegrip);

        internal Point TouchScrollPosition => scroll_position;

        // Existing client/scrollbar geometry, in device pixels; content bounds already carry
        // scroll movement. Never use the scrolled DisplayRectangle origin as a second offset.
        internal Rectangle NativeHostingViewport
        {
            get
            {
                var rectangle = ClientRectangle;
                if (hscrollbar.DesiredVisibility) rectangle.Height -= LogicalToDeviceUnits(hscrollbar.Height);
                if (vscrollbar.DesiredVisibility) rectangle.Width -= LogicalToDeviceUnits(vscrollbar.Width);
                rectangle.Width = Math.Max(0, rectangle.Width);
                rectangle.Height = Math.Max(0, rectangle.Height);
                return rectangle;
            }
        }

        // A touch host supplies logical-pixel finger movement. Moving the finger left/up advances
        // the corresponding scrollbar, while moving right/down rewinds it. Updating the real
        // scrollbar values keeps their thumbs and the existing ScrollWindow path synchronized.
        internal bool ScrollByTouchDelta (Point delta)
        {
            if (!AutoScroll || !Enabled || !Visible || IsDisposed || Disposing)
                return false;

            var oldHorizontal = hscrollbar.Value;
            var oldVertical = vscrollbar.Value;
            var newHorizontal = hscrollbar.Visible
                ? (int)Math.Clamp ((long)oldHorizontal - delta.X, hscrollbar.Minimum, hscrollbar.Maximum)
                : oldHorizontal;
            var newVertical = vscrollbar.Visible
                ? (int)Math.Clamp ((long)oldVertical - delta.Y, vscrollbar.Minimum, vscrollbar.Maximum)
                : oldVertical;

            var lifetime = new AccessibilityControlLifetime(this);
            scroll_update_depth++;
            Exception? failure = null;
            try {
                if (newHorizontal != oldHorizontal)
                    hscrollbar.SetValue(newHorizontal, ScrollEventType.ThumbTrack);
                if (lifetime.IsCurrent && Enabled && Visible && AutoScroll && newVertical != oldVertical)
                    vscrollbar.SetValue(newVertical, ScrollEventType.ThumbTrack);
                return hscrollbar.Value != oldHorizontal || vscrollbar.Value != oldVertical;
            } catch (Exception exception) { failure = exception; throw; }
            finally { EndScrollUpdate(failure); }
        }

        // Calculates and sets the current canvas size.
        private void CalculateCanvasSize ()
        {
            var width = 0;
            var height = 0;
            var clientOrigin = base.DisplayRectangle.Location;
            // PresentationPadding is already in logical layout units and includes the
            // current visual-state transition. Reading Padding here loses styled/animated
            // metrics; scaling the presentation value would apply DPI a second time.
            var padding = PresentationPadding;
            var extra_width = scroll_position.X + padding.Right - clientOrigin.X;
            var extra_height = scroll_position.Y + padding.Bottom - clientOrigin.Y;
            var layout_bounds = LayoutEngine == DefaultLayout.Instance
                ? Size.Empty
                : CommonProperties.GetLayoutBounds (this);

            foreach (var c in Controls) {
                if (IsInternalScrollControl (c))
                    continue;

                if (c.Dock == DockStyle.Right)
                    extra_width += c.Width;
                else if (c.Dock == DockStyle.Bottom)
                    extra_height += c.Height;
            }

            if (!ScrollMinimumSize.IsEmpty) {
                width = ScrollMinimumSize.Width;
                height = ScrollMinimumSize.Height;
            }

            // Non-default layout engines arrange children as a group and publish the full
            // content extent through CommonProperties. Reading individual child bounds is not
            // sufficient for flow/table layouts, especially on the same pass that adds or
            // removes children, because those bounds belong to the preceding arrangement.
            if (!layout_bounds.IsEmpty) {
                // Group layout extents are sizes, independent of the viewport origin. Include
                // both physical padding edges exactly once; omitting the leading edge leaves
                // the last few pixels unreachable for asymmetric padding and mirrored content.
                canvas_size.Width = Math.Max(width, (int)Math.Clamp(
                    (long)layout_bounds.Width + padding.Left + padding.Right, 0, int.MaxValue));
                canvas_size.Height = Math.Max(height, (int)Math.Clamp(
                    (long)layout_bounds.Height + padding.Top + padding.Bottom, 0, int.MaxValue));
                return;
            }

            foreach (var c in Controls) {
                if (IsInternalScrollControl (c))
                    continue;

                switch (c.Dock) {
                    case DockStyle.Left:
                        width = Math.Max (width, c.Right + extra_width);
                        continue;

                    case DockStyle.Top:
                        height = Math.Max (height, c.Bottom + extra_height);
                        continue;

                    case DockStyle.Bottom:
                    case DockStyle.Right:
                    case DockStyle.Fill:
                        continue;

                    default:
                        var anchor = c.Anchor;

                        if (anchor.HasFlag (AnchorStyles.Left) && !anchor.HasFlag (AnchorStyles.Right))
                            width = Math.Max (width, c.Right + extra_width);

                        if (anchor.HasFlag (AnchorStyles.Top) && !anchor.HasFlag (AnchorStyles.Bottom))
                            height = Math.Max (height, c.Bottom + extra_height);

                        continue;
                }
            }

            canvas_size.Width = width;
            canvas_size.Height = height;
        }

        /// <summary>
        /// Gets the layout viewport in logical pixels, inset by padding and scrollbars,
        /// with its origin translated by the current scroll offset.
        /// </summary>
        /// <remarks>
        /// Layout engines must position children relative to this origin to preserve scrolling
        /// when arranging them again. Its size remains the available viewport size; content
        /// extent is measured separately. Read this property on the UI thread.
        /// </remarks>
        public override Rectangle DisplayRectangle {
            get {
                // A ScrollableControl DisplayRectangle includes Padding, while a normal Control does not.
                var rect = base.DisplayRectangle;

                if (hscrollbar.DesiredVisibility)
                    rect.Height -= hscrollbar.Height;

                if (vscrollbar.DesiredVisibility)
                    rect.Width -= vscrollbar.Width;

                // ScrollWindow moves existing bounds by a delta. A subsequent layout must
                // recreate those same bounds from the canonical origin, even while hidden.
                rect.Offset (-scroll_position.X, -scroll_position.Y);
                return LayoutUtils.DeflateRect (rect, PresentationPadding);
            }
        }

        // Handles events from the scrollbars to update the window position.
        private void HandleScroll (object? sender, EventArgs e)
        {
            // Range clamping also occurs under a hidden ancestor. Use the scrollbar's
            // local state so Value changes still move children and the canonical offset.
            if (sender == vscrollbar && vscrollbar.DesiredVisibility)
                ScrollWindow (0, vscrollbar.Value - vscrollbar.Minimum - scroll_position.Y, vscrollbar.ValueChangeType);
            else if (sender == hscrollbar && hscrollbar.DesiredVisibility)
                ScrollWindow (hscrollbar.Value - hscrollbar.Minimum - scroll_position.X, 0, hscrollbar.ValueChangeType);
        }

        /// <summary>
        /// Provides access to the properties of the horizontal scrollbar.
        /// </summary>
        public ScrollProperties HorizontalScrollProperties => new ScrollProperties (hscrollbar);

        /// <inheritdoc/>
        protected override void OnLayout (LayoutEventArgs e)
        {
            var usesDerivedLayoutEngine = LayoutEngine != DefaultLayout.Instance;
            if (usesDerivedLayoutEngine) {
                // Derived layout engines must arrange their children and publish LayoutBounds
                // before the scroll range is calculated. Otherwise the range lags one pass behind.
                base.OnLayout (e);
            }

            CalculateCanvasSize ();

            // A Bounds layout runs after the client size has already changed. Keep the existing
            // anchor distances until DefaultLayout consumes them below; ResumeLayout(false)
            // would otherwise reinitialize every explicit child against the new client size.
            // Other layouts retain the established behavior, including presentation-padding
            // transitions where anchored explicit bounds intentionally stay unchanged.
            var previousPreserveAnchorLayout = preserve_anchor_layout_during_scrollbar_adjustment;
            preserve_anchor_layout_during_scrollbar_adjustment = string.Equals (
                e.AffectedProperty,
                PropertyNames.Bounds,
                StringComparison.Ordinal);

            try {
                AdjustFormScrollbars (AutoScroll);
            } finally {
                preserve_anchor_layout_during_scrollbar_adjustment = previousPreserveAnchorLayout;
            }

            // DefaultLayout keeps the established pre-adjustment order because it owns anchor
            // distance initialization during bounds and presentation-padding changes.
            if (!usesDerivedLayoutEngine)
                base.OnLayout (e);
        }

        /// <inheritdoc/>
        protected override void OnMouseWheel (MouseEventArgs e)
        {
            base.OnMouseWheel (e);

            if (e.Handled || !Enabled || !AutoScroll)
                return;

            if (e.Delta.Y != 0 && vscrollbar.Visible) {
                vscrollbar.RaiseMouseWheel (e);
                return;
            }

            if (e.Delta.X != 0 && hscrollbar.Visible)
                hscrollbar.RaiseMouseWheel (e);
        }

        /// <inheritdoc/>
        protected override void OnPaint (PaintEventArgs e)
        {
            base.OnPaint (e);

            RenderManager.Render (this, e);
        }

        /// <summary>
        /// Raises the Scroll event.
        /// </summary>
        /// <param name="e">The committed logical offsets and their cause.</param>
        /// <remarks>
        /// Called on the UI thread after child displacement and OnScrollViewportChanged. Call base.
        /// Subscribers are invoked from a snapshot; failures are collected, and callbacks for an
        /// obsolete position or removed/disposed viewport stop. NewValue is informational, not a
        /// cancellation or replacement request, and is restored before each subscriber.
        /// </remarks>
        protected virtual void OnScroll (ScrollEventArgs e)
        {
            if (Scroll is not { } handlers) return;
            var lifetime = new AccessibilityControlLifetime(this);
            long version = scrollPositionVersion;
            int committed = e.NewValue;
            List<Exception>? failures = null;
            foreach (EventHandler<ScrollEventArgs> handler in handlers.GetInvocationList()) {
                if (!lifetime.IsCurrent || version != scrollPositionVersion) break;
                e.NewValue = committed;
                try { handler(this, e); }
                catch (Exception exception) { (failures ??= []).Add(exception); }
            }
            e.NewValue = committed;
            if (failures is not null) throw new AggregateException(failures);
        }

        // Painted content can wrap again when vertical chrome narrows the viewport.
        // This must not mutate the caller's minimum or depend on the previous bar state.
        internal virtual int GetMinimumScrollHeight(int viewportWidth) => 0;

        // Recalculates all components of the ScrollableControl.
        private void Recalculate (bool doLayout)
        {
            scroll_update_depth++;
            Exception? failure = null;
            try {
            var canvas = canvas_size;
            // Canvas, child Bounds and scrollbar SetBounds all use logical layout units.
            // ClientRectangle is DPI-scaled and cannot be mixed into these calculations.
            var client = base.DisplayRectangle;

            canvas.Width += auto_scroll_margin.Width;
            canvas.Height += auto_scroll_margin.Height;

            var right_edge = client.Width;
            var bottom_edge = client.Height;
            var prev_right_edge = 0;
            var prev_bottom_edge = 0;

            var hscroll_visible = false;
            var vscroll_visible = false;

            var bar_size = 15;

            do {
                prev_right_edge = right_edge;
                prev_bottom_edge = bottom_edge;

                if ((force_hscroll_visible || (canvas.Width > right_edge && auto_scroll)) && client.Width > 0) {
                    hscroll_visible = true;
                    bottom_edge = client.Height - bar_size;
                } else {
                    hscroll_visible = false;
                    bottom_edge = client.Height;
                }

                // Start every solve at the full client width. Accumulate only within this
                // solve so a narrower image cannot alternate bar visibility indefinitely.
                if (auto_scroll)
                    canvas.Height = Math.Max(canvas.Height, GetMinimumScrollHeight(Math.Max(0, right_edge)));

                if ((force_vscroll_visible || (canvas.Height > bottom_edge && auto_scroll)) && client.Height > 0) {
                    vscroll_visible = true;
                    right_edge = client.Width - bar_size;
                } else {
                    vscroll_visible = false;
                    right_edge = client.Width;
                }
            }
            while (right_edge != prev_right_edge || bottom_edge != prev_bottom_edge);

            right_edge = Math.Max (right_edge, 0);
            bottom_edge = Math.Max (bottom_edge, 0);

            if (!vscroll_visible)
                vscrollbar.Value = vscrollbar.Minimum;

            if (!hscroll_visible)
                hscrollbar.Value = hscrollbar.Minimum;

            if (hscroll_visible) {
                hscrollbar.LargeChange = right_edge;
                hscrollbar.SmallChange = 5;
                hscrollbar.Maximum = ScrollMaximum(hscrollbar.Minimum, canvas.Width, right_edge);
            } else {
                // Reset through the displacement path even under a hidden ancestor.
                // Assigning only scroll_position would leave retained children shifted.
                ScrollWindow (-scroll_position.X, 0);
            }

            if (vscroll_visible) {
                vscrollbar.LargeChange = bottom_edge;
                vscrollbar.SmallChange = 5;
                vscrollbar.Maximum = ScrollMaximum(vscrollbar.Minimum, canvas.Height, bottom_edge);
            } else {
                ScrollWindow (0, -scroll_position.Y);
            }

            SuspendLayout ();
            try {
            var sizegrip_visible = hscroll_visible && vscroll_visible;

            hscrollbar.SetBounds (
                0,
                client.Height - bar_size,
                sizegrip_visible ? client.Width - bar_size : client.Width,
                bar_size);

            hscrollbar.Visible = hscroll_visible;

            vscrollbar.SetBounds (
                client.Width - bar_size,
                0,
                bar_size,
                sizegrip_visible ? client.Height - bar_size : client.Height);

            vscrollbar.Visible = vscroll_visible;

            sizegrip.SetBounds (
                client.Width - bar_size,
                client.Height - bar_size,
                bar_size,
                bar_size);

            sizegrip.Visible = sizegrip_visible;

            } finally { ResumeLayout (doLayout); }
            } catch (Exception exception) { failure = exception; throw; }
            finally { EndScrollUpdate(failure); }
        }

        /// <summary>
        /// Raised after an actual change to the committed logical viewport offset.
        /// </summary>
        /// <remarks>
        /// OldValue/NewValue are logical pixels relative to the axis minimum, not raw scrollbar
        /// values. Programmatic changes, range clamps and resets report ThumbPosition; arrows/wheel
        /// report small changes, track/page requests report large changes, and thumb/touch report
        /// ThumbTrack. No-op changes and visibility changes without movement emit nothing.
        /// Batched movement coalesces each axis and publishes horizontal before vertical, after
        /// child geometry and the derived viewport hook are current. Reentrant changes are drained
        /// without recursive notification; each next event uses the latest committed position.
        /// </remarks>
        /// <example><code>
        /// panel.Scroll += (_, e) =&gt; Console.WriteLine(
        ///     $"{e.ScrollOrientation}: {e.OldValue} -&gt; {e.NewValue} ({e.Type})");
        /// panel.VerticalScrollProperties.Value = 40;
        /// </code></example>
        public event EventHandler<ScrollEventArgs>? Scroll;

        // Scrolls the control by the requested offsets.
        private void ScrollWindow (int xOffset, int yOffset, ScrollEventType type = ScrollEventType.ThumbPosition)
        {
            if (xOffset == 0 && yOffset == 0)
                return;

            // A resize may clamp the scroll position before DefaultLayout consumes the old
            // anchor distances. Move as layout (not an explicit Location edit) in that case,
            // and avoid ResumeLayout(false), which also reinitializes those distances.
            var preserveAnchors = preserve_anchor_layout_during_scrollbar_adjustment
                && LayoutEngine == DefaultLayout.Instance;
            scroll_update_depth++;
            SuspendLayout ();
            List<Exception>? failures = null;
            try {
                // Commit first: a LocationChanged callback can scroll again. Its delta must be
                // measured from this position, and must not be overwritten when it returns.
                scroll_position.Offset (xOffset, yOffset);
                scrollPositionVersion++;
                if (xOffset != 0) pendingHorizontalType = type;
                if (yOffset != 0) pendingVerticalType = type;
                var lifetime = new AccessibilityControlLifetime(this);
                foreach (var c in Controls.ToArray()) {
                    if (!lifetime.IsCurrent || IsDisposed) break;
                    if (IsInternalScrollControl (c) || c.IsDisposed || !ReferenceEquals(c.Parent, this)) continue;
                    try {
                        if (preserveAnchors) {
                            var bounds = c.Bounds;
                            bounds.Offset (-xOffset, -yOffset);
                            ((IArrangedElement)c).SetBounds (bounds, BoundsSpecified.None);
                        } else {
                            c.Location = new Point (c.Left - xOffset, c.Top - yOffset);
                        }
                    }
                    catch (Exception error) { (failures ??= []).Add(error); }
                }
            } catch (Exception exception) { (failures ??= []).Add(exception); }
            finally {
                try { ResumeLayout (preserveAnchors); }
                catch (Exception exception) { (failures ??= []).Add(exception); }
                try { EndScrollUpdate(); }
                catch (Exception exception) { (failures ??= []).Add(exception); }
            }
            if (failures is not null) throw new AggregateException(failures);
        }

        /// <summary>
        /// Provides access to the properties of the vertical scrollbar.
        /// </summary>
        public ScrollProperties VerticalScrollProperties => new ScrollProperties (vscrollbar);
    }
}
