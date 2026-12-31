using System.Drawing;
using ModernFormsNext.Accessibility;

namespace ModernFormsNext;

public sealed partial class PipsPager
{
    private readonly Dictionary<int, PagePeer> peers = new();

    private long peerGeneration;

    private void RetirePeers(Window window)
    {
        // A source edit can replace a page at precisely the same index. Retire the whole
        // bounded projection before any observer can transfer an action to that new page.
        if (peerGeneration != SourceGeneration)
        {
            peers.Clear();
            peerGeneration = SourceGeneration;
        }
        foreach (int page in peers.Keys)
            if (window.Slot(page) < 0) peers.Remove(page);
    }

    /// <inheritdoc/>
    protected override AccessibleObject CreateAccessibilityInstance() => new PagerPeer(this);

    private sealed class PagerPeer(PipsPager owner) : ControlAccessibleObject(owner)
    {
        public override AccessibleRole Role => AccessibleRole.List;
        public override AccessibleControlType ControlType => AccessibleControlType.List;

        protected override IEnumerable<AccessibleObject> GetAccessibilityChildren()
        {
            if (Owner is not PipsPager { IsDisposed: false } pager) yield break;
            var window = pager.Measure();
            pager.RetirePeers(window);
            for (int slot = 0; slot < window.Slots; slot++)
            {
                int page = window.Page(slot);
                if (!pager.peers.TryGetValue(page, out var peer))
                    pager.peers.Add(page, peer = new PagePeer(this, page));
                yield return peer;
            }
            foreach (var child in base.GetAccessibilityChildren()) yield return child;
        }

        public override AccessibleObject? GetSelected() => Owner is PipsPager { IsDisposed: false } pager &&
            pager.SelectedIndex >= 0 ? GetChild(pager.Measure().Slot(pager.SelectedIndex)) : null;
    }

    private sealed class PagePeer(PagerPeer parent, int page) : AccessibleObject
    {
        private PipsPager? Pager => parent.Owner is PipsPager { IsDisposed: false, Disposing: false } p &&
            p.peerGeneration == p.SourceGeneration && p.peers.TryGetValue(page, out var live) && live == this && p.Measure().Slot(page) >= 0 ? p : null;
        public override AccessibleObject? Parent => Pager is null ? null : parent;
        public override AccessibleObject? Navigate(AccessibleNavigation direction)
        {
            // Native fragment clients start at FirstChild and walk logical siblings. Include
            // arrows in that traversal but keep their positions out of the logical page set.
            if (direction is not (AccessibleNavigation.Next or AccessibleNavigation.Previous) ||
                Pager is not { } pager) return null;
            int slot = pager.Measure().Slot(page);
            return parent.GetChild(slot + (direction == AccessibleNavigation.Next ? 1 : -1));
        }

        public override AccessibleRole Role => page < 0 ? AccessibleRole.PushButton : AccessibleRole.ListItem;
        public override AccessibleControlType ControlType => page < 0 ? AccessibleControlType.Button : AccessibleControlType.ListItem;
        public override int? PositionInSet => page >= 0 && Pager is not null ? page + 1 : null;
        public override int? SizeOfSet => page >= 0 ? Pager?.PageCount : null;
        public override string? Name
        {
            get => Pager is not { } p ? null : page switch
            {
                Back => "Previous page",
                Forward => "Next page",
                _ => $"Page {page + 1} of {p.PageCount}"
            };
            set { }
        }

        public override Rectangle Bounds
        {
            get
            {
                if (Pager is not { Visible: true } p) return Rectangle.Empty;
                var window = p.Measure();
                var cell = window.Bounds(window.Slot(page));
                Point a = p.PointToScreen(cell.Location), b = p.PointToScreen(new(cell.Right, cell.Bottom));
                Point c = p.PointToScreen(new(cell.Left, cell.Bottom)), d = p.PointToScreen(new(cell.Right, cell.Top));
                return Rectangle.FromLTRB(Math.Min(Math.Min(a.X, b.X), Math.Min(c.X, d.X)),
                    Math.Min(Math.Min(a.Y, b.Y), Math.Min(c.Y, d.Y)), Math.Max(Math.Max(a.X, b.X), Math.Max(c.X, d.X)),
                    Math.Max(Math.Max(a.Y, b.Y), Math.Max(c.Y, d.Y)));
            }
        }

        public override AccessibleStates State
        {
            get
            {
                if (Pager is not { Visible: true } p) return AccessibleStates.Offscreen | AccessibleStates.Unavailable;
                var state = page >= 0 ? AccessibleStates.Selectable : AccessibleStates.None;
                if (page == p.SelectedIndex) state |= AccessibleStates.Selected;
                if (!p.Enabled || page < 0 && !p.CanStep(page == Forward)) state |= AccessibleStates.Unavailable;
                return state;
            }
        }

        public override AccessibleActions SupportedActions => Pager is null ? AccessibleActions.None :
            page < 0 ? AccessibleActions.Invoke : AccessibleActions.Invoke | AccessibleActions.Select;
        public override string DefaultAction => page < 0 ? "Navigate" : "Select";
        public override void DoDefaultAction() => PerformAction(AccessibleActions.Invoke);
        public override bool PerformAction(AccessibleActions action, object? parameter = null) =>
            (action == AccessibleActions.Invoke || action == AccessibleActions.Select && page >= 0) &&
            Pager is { } p && p.Activate(page);
    }
}
