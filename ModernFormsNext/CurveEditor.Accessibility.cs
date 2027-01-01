using System.Drawing;
using System.Globalization;
using ModernFormsNext.Accessibility;
using ModernFormsNext.WindowKit.Platform.Accessibility;

namespace ModernFormsNext;

public sealed partial class CurveEditor
{
    /// <inheritdoc/>
    protected override AccessibleObject CreateAccessibilityInstance() => peer ??= new(this);

    private sealed class EditorPeer(CurveEditor editor) : ControlAccessibleObject(editor)
    {
        private readonly Dictionary<long, PointPeer> children = [];
        private bool classifying;

        // Retained logical peers must recheck the live ancestor chain. A custom
        // accessibility getter can throw, detach the owner or reenter this query.
        internal CurveEditor? Editor
        {
            get
            {
                if (classifying || Owner is not CurveEditor { Visible: true, IsDisposed: false, Disposing: false } c ||
                    base.View == AccessibilityView.Hidden) return null;
                classifying = true;
                try
                {
                    var lifetime = new AccessibilityControlLifetime(c);
                    long stamp = c.version;
                    if (base.Parent is { } ancestor &&
                        PlatformAccessibilityPrivacy.HasSensitiveAncestor(PlatformAccessibleObjectAdapter.From(ancestor)!))
                        return null;
                    for (Control? current = c; current != null; current = current.Parent)
                        if (current.AccessibilityView == AccessibilityView.Hidden ||
                            current != c && current.AccessibilityObject.View == AccessibilityView.Hidden) return null;
                    return stamp == c.version && lifetime.IsCurrent && c.Visible ? c : null;
                }
                catch { return null; }
                finally { classifying = false; }
            }
        }

        public override bool IsSensitive => Editor == null;
        public override AccessibilityView View => Editor == null ? AccessibilityView.Hidden : base.View;
        public override Rectangle Bounds => Editor == null ? Rectangle.Empty : base.Bounds;
        public override AccessibleActions SupportedActions => Editor is { Active: true } ? base.SupportedActions : AccessibleActions.None;
        public override bool PerformAction(AccessibleActions action, object? parameter = null)
        {
            if (Editor is not { Active: true } c) return false;
            var lifetime = new AccessibilityControlLifetime(c);
            long stamp = c.version;
            return base.PerformAction(action, parameter) && Editor == c && c.Active && lifetime.IsCurrent && stamp == c.version;
        }
        public override string? Value { get => Editor == null ? null : base.Value; set { if (Editor != null) base.Value = value; } }
        public override string? AutomationId { get => Editor == null ? null : base.AutomationId; set => base.AutomationId = value; }

        internal bool Current(long id, PointPeer child) => children.GetValueOrDefault(id) == child;
        internal void Reconcile(CurveModel model)
        {
            if (children.Count == 0) return;
            var retained = model.Points.Select(p => p.Id).ToHashSet();
            foreach (long id in children.Keys)
                if (!retained.Contains(id)) children.Remove(id);
        }

        private PointPeer Child(long id)
        {
            if (!children.TryGetValue(id, out var child)) children[id] = child = new(this, id);
            return child;
        }

        public override AccessibleControlType ControlType => AccessibleControlType.Group;
        public override string? Name { get => Editor == null ? null : base.Name is { Length: > 0 } name ? name : "Curve editor"; set => base.Name = value; }
        public override int GetChildCount() => Editor is { Visible: true, IsDisposed: false } c ? c.Points.Count : 0;
        public override AccessibleObject? GetChild(int index) =>
            Editor is { } c && index >= 0 && index < c.Points.Count ? Child(c.Points[index].Id) : null;
        public override AccessibleObject? GetSelected() => Editor is { IsDisposed: false, selected: long id } ? Child(id) : null;
        public override AccessibleObject? GetFocused() => Editor is { Selected: true } ? GetSelected() ?? this : null;

        protected override IEnumerable<AccessibleObject> GetAccessibilityChildren()
        {
            if (Editor is not { IsDisposed: false } owner) yield break;
            foreach (var point in owner.Points) yield return Child(point.Id);
        }
    }

    private sealed class PointPeer(EditorPeer parent, long id) : AccessibleObject
    {
        private CurveEditor? Editor => parent.Editor is { } owner && parent.Current(id, this) ? owner : null;
        public override bool IsSensitive => Editor == null;
        public override AccessibilityView View => Editor == null ? AccessibilityView.Hidden : AccessibilityView.Control;
        public override AccessibleObject? Parent => Editor == null ? null : parent;
        public override AccessibleControlType ControlType => AccessibleControlType.Edit;
        public override AccessibleRole Role => AccessibleRole.Text;
        public override string? AutomationId { get => Editor == null ? null : $"curve.point.{id}"; set { } }
        public override string? Name { get => Editor == null ? null : $"Curve point {id}"; set { } }
        public override string? Help => Editor == null ? null : "Set X,Y using decimal points. Increment and decrement change Y.";
        public override Rectangle Bounds
        {
            get
            {
                if (Editor is not { Visible: true } c) return Rectangle.Empty;
                var view = c.View;
                var p = view.Map(c.curve, c.Points[c.curve.Index(id)]);
                if (!view.Contains(p)) return Rectangle.Empty;
                int r = c.LogicalToDeviceUnits(11);
                var center = c.PointToScreen(Point.Round(p));
                return new(center.X - r, center.Y - r, r * 2, r * 2);
            }
        }

        public override AccessibleStates State => Editor is not { } c ? AccessibleStates.Unavailable :
            AccessibleStates.Selectable | AccessibleStates.Focusable |
            (c.Enabled ? 0 : AccessibleStates.Unavailable) | (c.Visible ? 0 : AccessibleStates.Invisible) |
            (Bounds.IsEmpty ? AccessibleStates.Offscreen : 0) |
            (c.selected == id ? AccessibleStates.Selected | (c.Selected ? AccessibleStates.Focused : 0) : 0);

        public override AccessibleObject? Navigate(AccessibleNavigation navdir)
        {
            if (Editor is not { } c) return null;
            int i = c.curve.Index(id);
            return navdir switch
            {
                AccessibleNavigation.Next => parent.GetChild(i + 1),
                AccessibleNavigation.Previous => parent.GetChild(i - 1),
                _ => null
            };
        }

        public override string? Value
        {
            get
            {
                if (Editor is not { } c) return null;
                var p = c.Points[c.curve.Index(id)];
                return FormattableString.Invariant($"{p.X:R},{p.Y:R}");
            }
            set => PerformAction(AccessibleActions.SetValue, value);
        }

        public override AccessibleActions SupportedActions => Editor is { Active: true } ?
            AccessibleActions.Focus | AccessibleActions.Select | AccessibleActions.SetValue |
            AccessibleActions.Increment | AccessibleActions.Decrement : AccessibleActions.None;

        public override bool PerformAction(AccessibleActions action, object? parameter = null)
        {
            if (Editor is not { Active: true } c || action != AccessibleActions.SetValue && parameter != null) return false;
            var lifetime = new AccessibilityControlLifetime(c);
            bool Current() => Editor == c && lifetime.IsCurrent && c.Active && c.selected == id;
            var point = c.Points[c.curve.Index(id)];
            switch (action)
            {
                case AccessibleActions.Focus:
                case AccessibleActions.Select:
                    long stamp = c.version;
                    c.Select();
                    if (!lifetime.IsCurrent || stamp != c.version || !c.Active || !c.Selected || Editor != c) return false;
                    return c.Commit(c.curve, id) && Current() && c.Selected;
                case AccessibleActions.SetValue:
                    if (parameter is not string text || text.Split(',') is not [var a, var b] ||
                        !double.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out double x) ||
                        !double.TryParse(b, NumberStyles.Float, CultureInfo.InvariantCulture, out double y) ||
                        !double.IsFinite(x) || !double.IsFinite(y)) return false;
                    return c.Commit(c.curve.Move(id, x, y), id) && Current();
                case AccessibleActions.Increment:
                case AccessibleActions.Decrement:
                    return c.Nudge(point, 0, action == AccessibleActions.Increment ? 1 : -1) && Current();
                default: return false;
            }
        }
    }
}
