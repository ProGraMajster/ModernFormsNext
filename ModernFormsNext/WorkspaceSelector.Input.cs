using System.Drawing;
using System.Globalization;
using ModernFormsNext.Accessibility;
using ModernFormsNext.WindowKit.Input;
using SkiaSharp;

namespace ModernFormsNext;

public sealed partial class WorkspaceSelector
{
    private readonly record struct Options(SKBitmap? Icon, string? Header, bool Separator, bool Filtered,
        Action<Page, PaintEventArgs, bool>? Painter);

    private sealed class Grip : Button, ISingleContactTarget
    {
        private readonly WorkspaceSelector owner;
        private int pointer, start, initial, dpi;
        private PointerDeviceKind kind;
        internal bool Dragging { get; private set; }

        internal Grip(WorkspaceSelector owner)
        {
            this.owner = owner;
            Text = "━";
            AccessibleName = "Resize workspace shortcuts";
            AccessibleAutomationId = "WorkspaceGrip";
            InputBindings.Add(new KeyBinding(new DelegateCommand(() => owner.Adjust(1)), new KeyGesture(Keys.Up)));
            InputBindings.Add(new KeyBinding(new DelegateCommand(() => owner.Adjust(-1)), new KeyGesture(Keys.Down)));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (Dragging || e.Button != MouseButtons.Left || !Capture) return;
            Dragging = true;
            pointer = e.PointerId;
            kind = e.PointerKind;
            start = e.ScreenLocation.Y;
            dpi = DeviceDpi;
            initial = owner.DisplayedShortcutCount;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!Dragging || pointer != e.PointerId || kind != e.PointerKind) return;
            if (!Capture || dpi != DeviceDpi || dpi <= 0) { Stop(); return; }
            double delta = ((double)start - e.ScreenLocation.Y) * 96 / dpi / owner.height;
            int next = (int)Math.Clamp(initial + Math.Round(delta, MidpointRounding.AwayFromZero), 0, owner.Pages.Count);
            if (next == owner.DisplayedShortcutCount) return;
            try { owner.VisibleShortcutCount = next; }
            catch (Exception change)
            {
                try { if (pointer == e.PointerId && kind == e.PointerKind) Stop(); }
                catch (Exception cleanup) { throw new AggregateException(change, cleanup); }
                throw;
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            // Never synthesize capture on release. A cancellation or newer focus route wins.
            if (Dragging && (pointer != e.PointerId || kind != e.PointerKind)) { Stop(); return; }
            Dragging = false;
            base.OnMouseUp(e);
        }

        internal void Stop()
        {
            if (Dragging) CancelPointerInteraction();
        }

        internal override void CancelPointerInteraction(int? pointerId = null)
        {
            if (Dragging && pointerId is not null && pointerId != pointer) return;
            Dragging = false;
            base.CancelPointerInteraction(pointerId);
        }
    }

    private sealed class Shortcut : Button
    {
        private readonly WorkspaceSelector owner;
        private readonly bool popup;
        private bool compact;
        internal Page Area { get; }
        internal Options Options { get; set; }

        internal Shortcut(WorkspaceSelector owner, Page page, bool popup)
        {
            this.owner = owner;
            this.popup = popup;
            Area = page;
            Command = new DelegateCommand(() => { if (Current) owner.ActivateWorkspace(page); });
        }

        internal bool Retained => !IsDisposed && !Disposing && !owner.retiring &&
            (popup ? Parent == owner.menu && owner.entries.Contains(this) :
                Parent == owner.strip && owner.shortcuts.TryGetValue(Area, out var current) && ReferenceEquals(current, this));

        private bool Current => Retained && !Options.Filtered && Visible && owner.open == popup &&
            owner.Pages.Contains(Area) && owner.PresentationHost.Owns(Area);

        internal void UpdateLabel(bool compact, int index, bool rtl)
        {
            string label = Options.Header ?? Area.Title;
            if (string.IsNullOrWhiteSpace(label)) label = $"Workspace {index + 1}";
            AccessibleName = label;
            if (!Retained || owner.dirty) return;
            this.compact = compact;
            Image = Options.Painter is null ? Options.Icon : null;
            if (!Retained || owner.dirty) return;
            Text = Options.Painter is not null ? string.Empty : !compact ? label : Image is null ? StringInfo.GetNextTextElement(label) : string.Empty;
            if (!Retained || owner.dirty) return;
            TextAlign = compact ? ContentAlignment.MiddleCenter : rtl ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft;
            ImageAlign = TextAlign;
            TextImageRelation = rtl ? TextImageRelation.TextBeforeImage : TextImageRelation.ImageBeforeText;
            TabIndex = index;
            Enabled = Area.Enabled && !Area.IsRetiringPage;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Options.Painter is { } paint)
            {
                int state = e.Canvas.Save();
                try { paint(Area, e, compact); }
                finally { e.Canvas.RestoreToCount(state); }
            }
            if (Options.Separator)
                e.Canvas.FillRectangle(new Rectangle(0, 0, ClientRectangle.Width, e.LogicalToDeviceUnits(1)), Theme.BorderLowColor);
            if (!ReferenceEquals(owner.SelectedPage, Area)) return;
            int size = e.LogicalToDeviceUnits(3);
            e.Canvas.FillRectangle(new Rectangle(owner.FlowDirection == FlowDirection.RightToLeft ? Math.Max(0, ClientRectangle.Width - size) : 0,
                0, size, ClientRectangle.Height), Theme.ForegroundColor);
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new Peer(this);

        private sealed class Peer(Shortcut button) : ControlAccessibleObject(button)
        {
            internal override bool HasViewVisibility => true;
            private bool reading;

            private Shortcut? Live
            {
                get
                {
                    if (reading || Owner is not Shortcut item) return null;
                    reading = true;
                    try
                    {
                        // Capture both branches before asking any application-supplied peer.
                        // The canonical lifetime bounds depth and detects even a remove/reinsert.
                        var area = new AccessibilityControlLifetime(item.Area);
                        var row = new AccessibilityControlLifetime(item);
                        if (!item.Current || !Permitted(item.Area, null) || !Permitted(item.Parent, item.owner))
                            return null;
                        return ReferenceEquals(item, Owner) && item.Current && area.IsCurrent && row.IsCurrent &&
                            !ExplicitlyHidden(item.Area) && !ExplicitlyHidden(item) ? item : null;
                    }
                    catch (Exception) { return null; }
                    finally { reading = false; }
                }
            }

            private static bool Permitted(Control? node, Control? stop)
            {
                // Inactive pages are physically hidden by their presentation frame. Only
                // explicit semantic hiding should suppress their navigation affordance.
                for (int depth = 0; node is not null && node != stop; depth++, node = node.Parent)
                {
                    if (depth >= 512 || node.AccessibilityView == AccessibilityView.Hidden) return false;
                    var peer = node.AccessibilityObject;
                    if (peer.IsSensitive || (peer.State & AccessibleStates.Protected) != 0 ||
                        node.Visible && peer.View == AccessibilityView.Hidden) return false;
                }
                return node == stop;
            }

            private static bool ExplicitlyHidden(Control? node)
            {
                for (int depth = 0; node is not null; depth++, node = node.Parent)
                    if (depth >= 512 || node.AccessibilityView == AccessibilityView.Hidden) return true;
                return false;
            }

            public override bool IsSensitive => Live is null;
            public override string? DefaultAction => Live is null ? null : base.DefaultAction;
            public override string? Description => Live is null ? null : base.Description;
            public override string? Help => Live is null ? null : base.Help;
            public override string? Name { get => Live?.AccessibleName; set { } }
            public override string? Value { get => null; set { } }
            public override string? AutomationId { get => null; set { } }
            public override AccessibilityView View => Live is null ? AccessibilityView.Hidden : base.View;
            public override Rectangle Bounds => Live is null ? Rectangle.Empty : base.Bounds;
            public override AccessibleObject? Parent => Live is null ? null : base.Parent;
            public override AccessibleStates State => Live is { } item ? base.State | AccessibleStates.Selectable |
                (ReferenceEquals(item.Area, item.owner.SelectedPage) ? AccessibleStates.Selected : AccessibleStates.None)
                : AccessibleStates.Protected | AccessibleStates.Unavailable;
            public override AccessibleActions SupportedActions => Live is { Enabled: true }
                ? base.SupportedActions | AccessibleActions.Select : AccessibleActions.None;
            public override bool PerformAction(AccessibleActions action, object? parameter = null)
            {
                if (Live is not { Enabled: true } item) return false;
                return action == AccessibleActions.Select && parameter is null
                    ? item.owner.ActivateWorkspace(item.Area) : base.PerformAction(action, parameter);
            }
        }
    }
}
