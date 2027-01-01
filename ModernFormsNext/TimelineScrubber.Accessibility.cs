using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using ModernFormsNext.Accessibility;

namespace ModernFormsNext;

public sealed partial class TimelineScrubber
{
    /// <summary>Gets or sets the localized accessible label for the lower trim handle.</summary>
    [Localizable(true), DefaultValue("Trim start")]
    public string SelectionStartAccessibleName { get; set; } = "Trim start";

    /// <summary>Gets or sets the localized accessible label for the upper trim handle.</summary>
    [Localizable(true), DefaultValue("Trim end")]
    public string SelectionEndAccessibleName { get; set; } = "Trim end";

    /// <summary>Gets or sets the localized name of the previous marker action.</summary>
    [Localizable(true), DefaultValue("Previous marker")]
    public string PreviousMarkerAccessibleName { get; set; } = "Previous marker";

    /// <summary>Gets or sets the localized name of the next marker action.</summary>
    [Localizable(true), DefaultValue("Next marker")]
    public string NextMarkerAccessibleName { get; set; } = "Next marker";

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
            if ((TimelinePeer.Actions(this, part) & action) == 0) return false;
            StepPart(part, action == AccessibleActions.Increment ? 1 : -1);
            return true;
        }
        if (action != AccessibleActions.SetValue) return false;
        long requested;
        if (parameter is string text && TimeSpan.TryParseExact(text, "c", CultureInfo.InvariantCulture, out var absolute))
            requested = absolute.Ticks;
        else if (parameter is int or long)
        {
            Int128 exact = (Int128)minimum + Convert.ToInt64(parameter, CultureInfo.InvariantCulture);
            if (exact < minimum || exact > maximum) return false;
            requested = (long)exact;
        }
        else if (parameter is double or float)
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
        internal TimelineScrubber? Source
        {
            get
            {
                if (Owner is not TimelineScrubber c) return null;
                if (c.CanExpose()) return c;
                // Do not revive a previously held action after a privacy boundary.
                if (children.Any(child => child != null))
                {
                    c.peerVersion++;
                    Array.Clear(children);
                }
                return null;
            }
        }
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
        public override string? Description
        {
            get
            {
                if (Source is not { } c) return null;
                string? part = c.active switch
                {
                    TimelinePart.Start => c.SelectionStartAccessibleName,
                    TimelinePart.End => c.SelectionEndAccessibleName,
                    _ => null
                };
                return $"{base.Description} {c.SelectedMarker?.Label ?? c.SelectedMarker?.Id} {part}".Trim();
            }
        }
        public override AccessibleActions SupportedActions => Source is { Ready: true } c
            ? (c.CanSelect ? AccessibleActions.Focus : 0) | Actions(c, TimelinePart.Position) : AccessibleActions.None;
        internal static AccessibleActions Actions(TimelineScrubber c, TimelinePart part)
        {
            if (c.Range(part).IsReadOnly) return AccessibleActions.None;
            long value = c.ValueFor(part);
            return AccessibleActions.SetValue |
                (value < (part == TimelinePart.Start ? c.end : c.maximum) ? AccessibleActions.Increment : 0) |
                (value > (part == TimelinePart.End ? c.start : c.minimum) ? AccessibleActions.Decrement : 0);
        }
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
                // Prev/next are semantic commands. Neither owns a physical marker region.
                if (slot >= 2) return Rectangle.Empty;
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
            get => Current is not { } c ? null : slot switch
            {
                0 => c.SelectionStartAccessibleName,
                1 => c.SelectionEndAccessibleName,
                2 => c.PreviousMarkerAccessibleName,
                _ => c.NextMarkerAccessibleName
            };
            set { }
        }
        public override string? Value
        {
            get => slot < 2 && Current is { } c ? At(c.ValueFor(Part)).ToString("c", CultureInfo.InvariantCulture) : null;
            set => PerformAction(AccessibleActions.SetValue, value);
        }
        public override AccessibleRangeValue? RangeValue => slot < 2 ? Current?.Range(Part) : null;
        public override AccessibleActions SupportedActions
        {
            get
            {
                if (Current is not { Ready: true, drag: null } c) return AccessibleActions.None;
                if (slot < 2) return TimelinePeer.Actions(c, Part);
                return c.NavigationTarget(slot == 2 ? -1 : 1) < 0 ? AccessibleActions.None : AccessibleActions.Invoke;
            }
        }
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
