using System.Drawing;
using ModernFormsNext.Accessibility;

namespace ModernFormsNext;

public sealed partial class CalendarHeatmap
{
    /// <inheritdoc/>
    protected override AccessibleObject CreateAccessibilityInstance() => new CalendarPeer(this);

    private sealed class CalendarPeer(CalendarHeatmap owner) : ControlAccessibleObject(owner)
    {
        private DayGrid? snapshot;
        private readonly List<DayPeer> children = [];
        private Dictionary<DateOnly, DayPeer> peers = [];
        private Provider? provider;
        internal CalendarHeatmap? Live => Owner is CalendarHeatmap { IsDisposed: false, Disposing: false } map
            && View != AccessibilityView.Hidden && !IsSensitive ? map : null;

        internal DayGrid Current
        {
            get
            {
                DayGrid grid = Live?.Grid ?? default;
                if (snapshot == grid) return grid;
                // Keep overlapping dates stable, but retire peers leaving the viewport.
                snapshot = grid;
                children.Clear();
                Dictionary<DateOnly, DayPeer> next = [];
                for (int week = 0; week < grid.Weeks; ++week)
                for (int day = 0; day < grid.Days; ++day)
                {
                    int n = grid.Origin + 7 * week + day;
                    if (n < grid.Start || n > grid.End) continue;
                    var date = DateOnly.FromDayNumber(n);
                    if (!peers.TryGetValue(date, out var peer)) peer = new(this, date);
                    next.Add(date, peer);
                    children.Add(peer);
                }
                peers = next;
                return grid;
            }
        }

        internal DayPeer? Find(DateOnly? date)
        {
            _ = Current;
            return date is { } d ? peers.GetValueOrDefault(d) : null;
        }

        public override AccessibleControlType ControlType => AccessibleControlType.Calendar;
        public override AccessibleRole Role => AccessibleRole.Table;
        public override string? Description => Live is { } map
            ? string.IsNullOrWhiteSpace(map.AccessibleDescription) ? map.LegendText : map.AccessibleDescription + " — " + map.LegendText
            : null;
        public override AccessibleGridProvider? GridProvider => Live is null ? null : provider ??= new(this);
        public override int GetChildCount() { _ = Current; return children.Count; }
        public override AccessibleObject? GetChild(int index) => (uint)index < GetChildCount() ? children[index] : null;
        public override AccessibleObject? GetFocused() => Live is { Focused: true } map ? Find(map.cursor) : null;
        public override AccessibleObject? GetSelected() => Find(Live?.selected);
        public override AccessibleObject? HitTest(int x, int y)
        {
            _ = Current;
            foreach (var child in children)
                if (child.Bounds.Contains(x, y)) return child;
            return base.HitTest(x, y);
        }
    }

    private sealed class Provider(CalendarPeer root) : AccessibleGridProvider
    {
        public override int ColumnCount => root.Current.Columns;
        public override int RowCount => root.Current.Rows;
        public override AccessibleObject? GetItem(int row, int column) => root.Find(root.Current.At(column, row));
    }

    private sealed class DayPeer(CalendarPeer root, DateOnly date) : AccessibleObject
    {
        private CalendarHeatmap? Map => root.Find(date) == this ? root.Live : null;
        public override AccessibleObject? Parent => Map is null ? null : root;
        public override AccessibleControlType ControlType => AccessibleControlType.DataItem;
        public override AccessibleRole Role => AccessibleRole.Cell;
        public override bool IsSensitive => root.IsSensitive;
        public override AccessibilityView View => Map is null ? AccessibilityView.Hidden : root.View;
        public override string? Name { get => Map?.DescribeDay(date); set { } }
        public override Rectangle Bounds => Map is { Visible: true } map
            ? CalendarAccessibleGeometry.ToScreen(map, map.GetDayBounds(date)) : Rectangle.Empty;
        public override AccessibleGridCellInfo? GridCell
        {
            get
            {
                if (Map is null) return null;
                var grid = root.Current;
                int n = date.DayNumber - grid.Origin;
                int column = grid.Across ? n / 7 : n % 7;
                return new(root, grid.Across ? n % 7 : n / 7, grid.Rtl ? grid.Columns - 1 - column : column);
            }
        }
        public override AccessibleStates State
        {
            get
            {
                if (Map is not { } map) return AccessibleStates.Unavailable | AccessibleStates.Offscreen | AccessibleStates.Invisible;
                var state = (root.State & ~AccessibleStates.Focused) | AccessibleStates.Selectable | AccessibleStates.Focusable;
                if (map.Focused && map.cursor == date) state |= AccessibleStates.Focused;
                if (map.selected == date) state |= AccessibleStates.Selected;
                return state;
            }
        }
        public override AccessibleActions SupportedActions => Map is { Interactive: true }
            ? AccessibleActions.Select | AccessibleActions.Invoke | AccessibleActions.Focus : AccessibleActions.None;
        public override bool PerformAction(AccessibleActions action, object? parameter = null)
        {
            if (parameter is not null || Map is not { Interactive: true } map) return false;
            if (action is AccessibleActions.Select or AccessibleActions.Invoke)
                return map.Activate(date, action == AccessibleActions.Invoke);
            if (action != AccessibleActions.Focus) return false;
            var lifetime = new AccessibilityControlLifetime(map);
            long token = map.revision;
            map.Select();
            if (!lifetime.IsCurrent || Map != map || !map.Interactive || !map.Focused || token != map.revision) return false;
            map.MoveCursor(date.DayNumber);
            return lifetime.IsCurrent && Map == map && map.Focused && map.cursor == date && map.revision == token + 1;
        }
        public override void DoDefaultAction() => PerformAction(AccessibleActions.Invoke);
        public override void Select(AccessibleSelection flags) => PerformAction((flags & AccessibleSelection.TakeFocus) != 0
            ? AccessibleActions.Focus : AccessibleActions.Select);
        public override AccessibleObject? Navigate(AccessibleNavigation direction) => CalendarAccessibleGeometry.Navigate(this, direction);
    }
}
