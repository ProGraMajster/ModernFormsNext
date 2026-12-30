using System.Drawing;
using ModernFormsNext.Accessibility;

namespace ModernFormsNext;

public sealed partial class PatternEntryPad
{
    /// <inheritdoc/>
    protected override AccessibleObject CreateAccessibilityInstance() => new PadPeer(this);

    // A fixed action tree is independent of the trail, its length and the keyboard
    // cursor. Neither native selection patterns nor value queries expose input.
    private sealed class PadPeer(PatternEntryPad pad) : ControlAccessibleObject(pad)
    {
        private readonly ActionPeer?[] peers = new ActionPeer[67];
        internal AccessibleObject Child(int i) => peers[i] ??= new ActionPeer(this, i);
        public override AccessibleControlType ControlType => AccessibleControlType.Group;
        public override string? Value { get => null; set { } }

        protected override IEnumerable<AccessibleObject> GetAccessibilityChildren()
        {
            if (Owner is not PatternEntryPad { IsDisposed: false, Visible: true } owner) yield break;
            for (int i = 0; i < peers.Length; i++)
                if (owner.HasAction(i)) yield return Child(i);
        }
    }

    private const int FinishAction = 64, CancelAction = 65, AlternativeAction = 66;
    private bool HasAction(int id) => Available(id) || id is FinishAction or CancelAction ||
        (id == AlternativeAction && alternativeRequested != null);

    private sealed class ActionPeer(PadPeer parent, int id) : AccessibleObject
    {
        private PatternEntryPad? Target => parent.Owner is PatternEntryPad { IsDisposed: false, Disposing: false,
            Visible: true, AccessibilityView: not AccessibilityView.Hidden } owner && owner.HasAction(id) ? owner : null;

        public override AccessibleObject? Parent => Target == null ? null : parent;
        public override AccessibleControlType ControlType => AccessibleControlType.Button;
        public override AccessibleRole Role => AccessibleRole.PushButton;
        public override string? Name
        {
            get => id switch
            {
                FinishAction => "Complete exercise",
                CancelAction => "Cancel exercise",
                AlternativeAction => "Alternative exercise",
                _ => $"Node {id + 1}"
            };
            set { }
        }

        public override AccessibleStates State => Target switch
        {
            null => AccessibleStates.Invisible,
            { Enabled: false } => AccessibleStates.Unavailable,
            _ => AccessibleStates.None
        };

        public override Rectangle Bounds
        {
            get
            {
                if (Target is not { } pad) return Rectangle.Empty;
                var bounds = parent.Bounds;
                if (id >= FinishAction) return bounds;
                int w = bounds.Width / pad.columns, h = bounds.Height / pad.rows;
                return new Rectangle(bounds.X + id % pad.columns * w, bounds.Y + id / pad.columns * h, w, h);
            }
        }

        // Nonvisual commands use the group bounds for navigation. They must
        // never mask the physical nodes during screen-reader touch exploration.
        public override AccessibleObject? HitTest(int x, int y)
            => id < FinishAction ? base.HitTest(x, y) : null;

        public override AccessibleActions SupportedActions => Target is { Enabled: true }
            ? AccessibleActions.Invoke : AccessibleActions.None;

        public override bool PerformAction(AccessibleActions action, object? parameter = null)
        {
            if (action != AccessibleActions.Invoke || Target is not { Enabled: true } pad) return false;
            var lifetime = new AccessibilityControlLifetime(pad);
            int version = pad.revision;
            pad.Select();
            if (!lifetime.IsCurrent || !pad.Ready || Target != pad || version != pad.revision) return false;
            switch (id)
            {
                case FinishAction: return pad.HandleKey(Keys.Enter);
                case CancelAction: return pad.HandleKey(Keys.Escape);
                case AlternativeAction: return pad.HandleKey(Keys.F2);
                default:
                    if (pad.pointer != null) return false;
                    pad.Choose(id);
                    return true;
            }
        }

        public override void DoDefaultAction() => PerformAction(AccessibleActions.Invoke);

        public override AccessibleObject? Navigate(AccessibleNavigation navdir)
        {
            if (Target is not { } pad || navdir is not (AccessibleNavigation.Next or AccessibleNavigation.Previous))
                return null;
            int step = navdir == AccessibleNavigation.Next ? 1 : -1;
            for (int i = id + step; i is >= 0 and <= AlternativeAction; i += step)
                if (pad.HasAction(i)) return parent.Child(i);
            return null;
        }
    }
}
