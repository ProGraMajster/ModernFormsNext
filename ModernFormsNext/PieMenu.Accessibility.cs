using System.Drawing;
using ModernFormsNext.Accessibility;

namespace ModernFormsNext;

public sealed partial class PieMenu
{
    /// <inheritdoc/>
    protected override AccessibleObject CreateAccessibilityInstance() => new PalettePeer(this);

    private sealed class PalettePeer(PieMenu menu) : ControlAccessibleObject(menu)
    {
        private readonly Dictionary<int, Entry> entries = [];
        private long generation = -1;

        public override AccessibleControlType ControlType => AccessibleControlType.Menu;
        public override AccessibleRole Role => AccessibleRole.MenuPopup;
        public override AccessibleObject? GetFocused() => menu.Focused ? GetSelected() ?? this : null;
        public override AccessibleObject? GetSelected() =>
            GetAccessibilityChildren().OfType<Entry>().FirstOrDefault(child => child.Index == menu.preview);

        public override AccessibleObject? HitTest(int x, int y)
        {
            var bounds = Bounds;
            if (!bounds.Contains(x, y)) return null;
            var size = menu.ScaledSize;
            var local = new Point((int)((long)(x - bounds.Left) * size.Width / bounds.Width),
                (int)((long)(y - bounds.Top) * size.Height / bounds.Height));
            int index = menu.Hit(menu.Display, local);
            return GetAccessibilityChildren().OfType<Entry>().FirstOrDefault(child => child.Index == index) ?? (AccessibleObject)this;
        }

        // UI Automation follows Navigate rather than indexing siblings through the parent.
        internal AccessibleObject? Sibling(Entry source, bool next)
        {
            AccessibleObject? previous = null;
            foreach (var child in GetAccessibilityChildren())
            {
                if (next && previous == source) return child;
                if (!next && child == source) return previous;
                previous = child;
            }
            return null;
        }

        protected override IEnumerable<AccessibleObject> GetAccessibilityChildren()
        {
            if (menu.IsDisposed || !menu.Visible) yield break;
            if (generation != menu.revision)
            {
                entries.Clear();
                generation = menu.revision;
            }
            var view = menu.Display;
            int start = view.List ? view.Top : 0;
            int end = view.List ? Math.Min(menu.Current.Count, start + view.Rows) : menu.Current.Count;
            for (int i = start; i < end; i++)
                if (!menu.LabelBounds(view, i).IsEmpty) yield return Peer(i);
            yield return Peer(Toggle);
            if (view.List)
            {
                yield return Peer(Previous);
                yield return Peer(Next);
            }
            yield return Peer(Return);
        }

        private Entry Peer(int index)
        {
            if (!entries.TryGetValue(index, out var peer))
                entries[index] = peer = new(menu, index, generation);
            return peer;
        }
    }

    private sealed class Entry(PieMenu menu, int index, long generation) : AccessibleObject
    {
        internal int Index => index;
        private bool Live => menu.revision == generation && !menu.IsDisposed && menu.Visible &&
            (index < 0 ? (index is Toggle or Return || menu.Display.List) :
                (index < menu.Current.Count && !menu.LabelBounds(menu.Display, index).IsEmpty));
        private MenuItem? Item => Live && index >= 0 ? menu.Current[index] : null;
        private bool Available => Live && menu.Active && (index < 0
            ? menu.Display.CanUseFooter(index, menu.Current.Count)
            : Item is { Enabled: true } and not MenuSeparatorItem);
        public override AccessibleObject? Parent => Live ? menu.AccessibilityObject : null;
        public override AccessibleRole Role => AccessibleRole.MenuItem;
        public override AccessibleControlType ControlType => AccessibleControlType.MenuItem;
        public override string? Name => Item?.Text ?? (Live ? menu.Caption(menu.Display, index) : string.Empty);
        public override string? Description => Item is { } item
            ? $"{item.ToolTipText} {index + 1} of {menu.Current.Count}{(item.Checked ? ", checked" : "")}{(item.HasItems ? ", submenu" : "")}".Trim()
            : Name;
        public override string? AutomationId => $"PieMenu.{index}";
        public override AccessibleActions SupportedActions => Available ? AccessibleActions.Invoke : AccessibleActions.None;
        public override AccessibleStates State => !Live ? AccessibleStates.Invisible | AccessibleStates.Unavailable :
            (Available ? AccessibleStates.Selectable : AccessibleStates.Unavailable) |
            (Item?.Checked == true ? AccessibleStates.Checked : 0) |
            (Item?.HasItems == true ? AccessibleStates.HasPopup : 0) |
            (menu.preview == index ? AccessibleStates.Selected | (menu.Focused ? AccessibleStates.Focused : 0) : 0);

        public override Rectangle Bounds
        {
            get
            {
                if (!Live) return Rectangle.Empty;
                var rect = menu.LabelBounds(menu.Display, index);
                var a = menu.PointToScreen(rect.Location);
                var b = menu.PointToScreen(new Point(rect.Right, rect.Bottom));
                return Rectangle.FromLTRB(a.X, a.Y, b.X, b.Y);
            }
        }

        public override AccessibleObject? Navigate(AccessibleNavigation navdir) =>
            Parent is PalettePeer palette && navdir is AccessibleNavigation.Next or AccessibleNavigation.Previous
                ? palette.Sibling(this, navdir == AccessibleNavigation.Next) : null;

        public override bool PerformAction(AccessibleActions action, object? parameter = null) =>
            action == AccessibleActions.Invoke && Available && menu.Accept(index);
    }
}
