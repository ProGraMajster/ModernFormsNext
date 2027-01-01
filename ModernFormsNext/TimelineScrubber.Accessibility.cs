using System.Drawing;
using System.Globalization;
using ModernFormsNext.Accessibility;

namespace ModernFormsNext;

public sealed partial class TimelineScrubber
{
    /// <inheritdoc/>
    protected override AccessibleObject CreateAccessibilityInstance() => new TimelinePeer(this);

    private bool CanExpose()
    {
        if (!Visible || IsDisposed || Disposing || AccessibilityView == AccessibilityView.Hidden || FindWindow()?.InputBindingsClosed == true)
            return false;
        try
        {
            int depth = 0;
            for (Control? ancestor = Parent; ancestor != null; ancestor = ancestor.Parent)
            {
                if (++depth > 512 || ancestor.IsDisposed || ancestor.Disposing) return false;
                var peer = ancestor.AccessibilityObject;
                if (peer.IsSensitive || peer.View == AccessibilityView.Hidden || (peer.State & AccessibleStates.Protected) != 0)
                    return false;
            }
            return true;
        }
        catch (Exception) { return false; } // A custom ancestor that cannot report privacy is not safe to expose.
    }

    private AccessibleRangeValue Range(TimelinePart part)
    {
        long low = part == TimelinePart.End ? start : minimum;
        long high = part == TimelinePart.Start ? end : maximum;
        // Relative ticks retain single-tick precision in a short range near either Int64 limit.
        double Offset(long ticks) => (double)((Int128)ticks - minimum);
        return new(Offset(ValueFor(part)), Offset(low), Offset(high), Step,
            (double)Int128.Max(Step, Geometry.Length / 10), !Ready || drag != null || low == high);
    }

    private bool Act(TimelinePart part, AccessibleActions action, object? parameter)
    {
        if (!CanExpose() || !Ready || drag != null || Range(part).IsReadOnly) return false;
        if (action is AccessibleActions.Increment or AccessibleActions.Decrement && parameter == null)
        {
            StepPart(part, action == AccessibleActions.Increment ? 1 : -1);
            return true;
        }
        if (action != AccessibleActions.SetValue) return false;
        long requested;
        if (parameter is string text && TimeSpan.TryParseExact(text, "c", CultureInfo.InvariantCulture, out var absolute))
            requested = absolute.Ticks;
        else if (parameter is double or float or int or long)
        {
            double offset = Convert.ToDouble(parameter, CultureInfo.InvariantCulture);
            var range = Range(part);
            if (!double.IsFinite(offset) || offset < range.Minimum || offset > range.Maximum) return false;
            requested = offset == range.Maximum ? (part == TimelinePart.Start ? end : maximum)
                : offset == range.Minimum ? (part == TimelinePart.End ? start : minimum)
                : Clamp(minimum + (Int128)Math.Round(offset), minimum, maximum);
        }
        else return false;
        if (requested < minimum || requested > maximum || Limit(part, requested) != requested) return false;
        Edit(part, requested);
        return true;
    }

    private sealed class TimelinePeer(TimelineScrubber owner) : ControlAccessibleObject(owner)
    {
        internal TimelineScrubber? Source => Owner is TimelineScrubber c && c.CanExpose() ? c : null;
        public override AccessibleControlType ControlType => AccessibleControlType.Slider;
        public override AccessibleRole Role => AccessibleRole.Slider;
        public override bool IsSensitive => Source == null;
        public override AccessibilityView View => Source == null ? AccessibilityView.Hidden : base.View;
        public override string? Name { get => Source == null ? null : base.Name; set => base.Name = value; }
        public override AccessibleRangeValue? RangeValue => Source?.Range(TimelinePart.Position);
        public override string? Value
        {
            get => Source?.Position.ToString("c", CultureInfo.InvariantCulture);
            set => PerformAction(AccessibleActions.SetValue, value);
        }
        public override string? Description => Source is { } c
            ? $"{base.Description} {c.SelectedMarker?.Label ?? c.SelectedMarker?.Id} {c.active}. Ctrl+Left/Right: markers." : null;
        public override AccessibleActions SupportedActions => Source is { Ready: true } c
            ? (c.CanSelect ? AccessibleActions.Focus : 0) | Actions(c, TimelinePart.Position) : AccessibleActions.None;
        internal static AccessibleActions Actions(TimelineScrubber c, TimelinePart part) => c.Range(part).IsReadOnly
            ? AccessibleActions.None : AccessibleActions.Increment | AccessibleActions.Decrement | AccessibleActions.SetValue;
        public override bool PerformAction(AccessibleActions action, object? parameter = null)
            => Source is { } c && (action == AccessibleActions.Focus ? base.PerformAction(action, parameter)
                : c.Act(TimelinePart.Position, action, parameter));

        // Keep the semantic tree bounded even for millions of points. Previous and next
        // refer to the current selection, including distinct IDs at the same timestamp.
        private readonly PartPeer?[] children = new PartPeer?[4];
        public override int GetChildCount() => Source is { } c ? (c.selection ? 2 : 0) + (c.Bound(c.minimum) < c.Bound(c.maximum, true) ? 2 : 0) : 0;
        public override AccessibleObject? HitTest(int x, int y)
        {
            if (Source == null || !Bounds.Contains(x, y)) return null;
            for (int i = 0; i < GetChildCount(); i++)
                if (GetChild(i)?.HitTest(x, y) is { } hit) return hit;
            return this;
        }
        public override AccessibleObject? GetChild(int index)
        {
            if (Source is not { } c || index < 0 || index >= GetChildCount()) return null;
            int slot = index + (c.selection ? 0 : 2);
            if (children[slot]?.Current == null) children[slot] = new PartPeer(this, c, slot);
            return children[slot];
        }
    }

    private sealed class PartPeer(TimelinePeer root, TimelineScrubber source, int slot) : AccessibleObject
    {
        private readonly long version = source.peerVersion;
        private readonly long tree = source.AccessibilityTreeVersion;
        private TimelinePart Part => slot == 0 ? TimelinePart.Start : TimelinePart.End;
        internal TimelineScrubber? Current => root.Source is { } c && c.peerVersion == version && c.AccessibilityTreeVersion == tree ? c : null;
        public override AccessibleObject? Parent => Current == null ? null : root;
        public override AccessibleObject? Navigate(AccessibleNavigation direction) => CalendarAccessibleGeometry.Navigate(this, direction);
        public override AccessibleStates State => Current == null ? AccessibleStates.Unavailable | AccessibleStates.Invisible
            : (root.State & ~(AccessibleStates.Focused | AccessibleStates.Focusable)) |
                (SupportedActions == AccessibleActions.None ? AccessibleStates.Unavailable : 0);
        public override Rectangle Bounds
        {
            get
            {
                if (Current is not { } c) return Rectangle.Empty;
                if (slot >= 2)
                {
                    int half = c.ScaledWidth / 2;
                    int x = (slot == 2) != c.Geometry.Reverse ? 0 : half;
                    return CalendarAccessibleGeometry.ToScreen(c, new(x, c.ScaledHeight / 4, half, c.ScaledHeight / 5));
                }
                long value = c.Display(Part);
                if (value < c.left || value > c.right) return Rectangle.Empty;
                int radius = c.LogicalToDeviceUnits(14);
                int y = (int)(c.ScaledHeight * (slot == 0 ? 3L : 4L) / 5);
                return CalendarAccessibleGeometry.ToScreen(c,
                    new(c.Geometry.Pixel(value) - radius, y, radius * 2, c.ScaledHeight / 5));
            }
        }
        public override bool IsSensitive => Current == null;
        public override AccessibilityView View => Current == null ? AccessibilityView.Hidden : AccessibilityView.Control;
        public override AccessibleControlType ControlType => slot < 2 ? AccessibleControlType.Slider : AccessibleControlType.Button;
        public override AccessibleRole Role => slot < 2 ? AccessibleRole.Slider : AccessibleRole.PushButton;
        public override string? Name
        {
            get => Current == null ? null : slot switch { 0 => "Trim start", 1 => "Trim end", 2 => "Previous marker", _ => "Next marker" };
            set { }
        }
        public override string? Value
        {
            get => slot < 2 && Current is { } c ? At(c.ValueFor(Part)).ToString("c", CultureInfo.InvariantCulture) : null;
            set => PerformAction(AccessibleActions.SetValue, value);
        }
        public override AccessibleRangeValue? RangeValue => slot < 2 ? Current?.Range(Part) : null;
        public override AccessibleActions SupportedActions => Current is { Ready: true, drag: null } c
            ? slot < 2 ? TimelinePeer.Actions(c, Part) : AccessibleActions.Invoke : AccessibleActions.None;
        public override bool PerformAction(AccessibleActions action, object? parameter = null)
        {
            if (Current is not { Ready: true, drag: null } c) return false;
            if (slot < 2) return c.Act(Part, action, parameter);
            if (action != AccessibleActions.Invoke || parameter != null) return false;
            return c.Navigate(slot == 2 ? -1 : 1);
        }
    }

    private long peerVersion;
}
