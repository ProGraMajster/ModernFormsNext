using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.WindowKit.Platform.Accessibility;

namespace ModernFormsNext;

public partial class CalendarView
{
    /// <inheritdoc/>
    protected override AccessibleObject CreateAccessibilityInstance() => new CalendarAccessibleObject(this);

    private sealed class CalendarAccessibleObject(CalendarView calendar) : ControlAccessibleObject(calendar), IAccessibleSelectedItems
    {
        private readonly Dictionary<int, CalendarPartAccessibleObject> parts = [];
        private long observedVersion = -1;
        private bool checkingPrivacy;
        private AccessibleObject[]? selection;
        private CalendarGridProvider? provider;
        // Popup disposal retires its input/tree ownership but need not dispose every child.
        // A retained provider belongs to this exact picker session, not merely a live control.
        internal CalendarView? Calendar => Owner is CalendarView { IsDisposed: false, Disposing: false } value
            && value.owner?.IsCurrentCalendar(value) != false ? value : null;
        public override bool IsSensitive
        {
            get
            {
                if (Calendar is not { } current) return true;
                if (checkingPrivacy) return true;
                checkingPrivacy = true;
                try
                {
                    // A popup has a separate semantic root. For an inline calendar start
                    // with the real parent to avoid recursively querying this same peer.
                    var lifetime = new AccessibilityControlLifetime((Control?)current.owner ?? current);
                    long version = current.calendarViewVersion;
                    var ancestor = PlatformAccessibleObjectAdapter.From(current.owner?.AccessibilityObject ?? Parent);
                    bool sensitive = ancestor != null && PlatformAccessibilityPrivacy.HasSensitiveAncestor(ancestor);
                    return sensitive || !lifetime.IsCurrent || !ReferenceEquals(Calendar, current)
                        || current.calendarViewVersion != version;
                }
                catch { return true; }
                finally { checkingPrivacy = false; }
            }
        }
        internal CalendarView? ReadableCalendar
        {
            get
            {
                var current = Calendar;
                return current is not null && !IsSensitive && ReferenceEquals(Calendar, current) ? current : null;
            }
        }
        public override AccessibleControlType ControlType => AccessibleControlType.Calendar;
        public override AccessibleStates State => Calendar?.SelectionMode == CalendarSelectionMode.Multiple
            ? base.State | AccessibleStates.MultiSelectable : base.State;
        public override AccessibleRole Role => AccessibleRole.Table;
        public override string? Name { get => ReadableCalendar is { } current ? current.AccessibleName ?? current.owner?.AccessibleName ?? "Calendar" : null; set { if (Calendar is { } owner) owner.AccessibleName = value; } }
        public override string? Value { get => ReadableCalendar is { } owner ? string.Join(", ", owner.SelectedPeriods.Select(owner.FormatPeriod)) : null; set { } }
        public override AccessibleGridProvider? GridProvider => ReadableCalendar is not null ? provider ??= new(this) : null;
        private void RefreshPeers()
        {
            Calendar!.UpdateLayoutRects();
            if (observedVersion != Calendar!.calendarViewVersion)
            {
                // Only current presentation peers are cached (at most 54). Retained peers carry
                // their captured date/view identity and become inert, never reused for another date.
                observedVersion = Calendar.calendarViewVersion;
                parts.Clear();
                selection = null;
            }
        }

        public IReadOnlyList<AccessibleObject> GetSelectedItems()
        {
            if (ReadableCalendar is not { } owner) return [];
            RefreshPeers();
            // Materialize only on a selection query. An off-page result must never
            // borrow a grid coordinate from the currently displayed month.
            if (selection != null) return selection;
            var result = new AccessibleObject[owner.SelectedPeriods.Count];
            for (int i = 0; i < result.Length; i++)
            {
                var period = owner.SelectedPeriods[i];
                int index = owner.cells.IndexOf(period);
                result[i] = index >= 0 ? Part(12 + index) : new OffPageSelection(this, period, observedVersion);
            }
            return selection = result;
        }

        internal CalendarPartAccessibleObject Part(int kind)
        {
            RefreshPeers();
            if (!parts.TryGetValue(kind, out var part)) parts.Add(kind, part = new(this, kind, observedVersion));
            return part;
        }
        public override int GetChildCount() => Calendar is null || View == AccessibilityView.Hidden ? 0
            : Calendar?.viewMode == CalendarUnit.Day ? 54 : 4 + Calendar!.CellCount;
        public override AccessibleObject? GetChild(int index)
        {
            if (index < 0 || index >= GetChildCount()) return null;
            return Part(Calendar?.viewMode == CalendarUnit.Day || index < 4 ? index : index + 8);
        }
        public override AccessibleObject? GetSelected()
        {
            if (ReadableCalendar is not { } owner) return null;
            for (int i = 0; i < owner.CellCount; i++)
                if (owner.IsSelected(i)) return Part(12 + i);
            return null;
        }
        public override AccessibleObject? GetFocused()
        {
            if (Calendar is not { IsDisposed: false, Focused: true } owner) return null;
            return owner.FocusedCell >= 0 ? Part(12 + owner.FocusedCell) : this;
        }
        public override AccessibleObject? HitTest(int x, int y)
        {
            for (int i = GetChildCount() - 1; i >= 0; --i)
                if (GetChild(i)?.HitTest(x, y) is { } hit) return hit;
            return base.HitTest(x, y);
        }
    }

    private sealed class OffPageSelection(CalendarAccessibleObject root, CalendarPeriod item, long version) : AccessibleObject
    {
        private CalendarView? Current => root.ReadableCalendar is { } view && view.calendarViewVersion == version ? view : null;
        public override AccessibleObject? Parent => Current != null ? root : null;
        public override AccessibleControlType ControlType => AccessibleControlType.DataItem;
        public override AccessibleRole Role => AccessibleRole.Cell;
        public override bool IsSensitive => root.IsSensitive;
        public override string? Name { get => Current?.FormatPeriod(item); set { } }
        public override AccessibleStates State => Current is { } view
            ? AccessibleStates.Offscreen | AccessibleStates.Selected | AccessibleStates.Selectable
                | (view.CanInteract ? AccessibleStates.None : AccessibleStates.Unavailable)
            : AccessibleStates.Unavailable | AccessibleStates.Invisible | AccessibleStates.Offscreen;
        public override AccessibleActions SupportedActions => Current is { CanInteract: true } ? AccessibleActions.Select : AccessibleActions.None;
        public override bool PerformAction(AccessibleActions action, object? parameter = null)
        {
            if (action != AccessibleActions.Select || parameter != null || Current is not { CanInteract: true, notifying: false } view)
                return false;
            view.SetSelection([item.Start]);
            return true;
        }
        public override void Select(AccessibleSelection flags)
        {
            if (flags == AccessibleSelection.TakeSelection) PerformAction(AccessibleActions.Select);
            else if (flags == AccessibleSelection.RemoveSelection && Current is { CanInteract: true, notifying: false, mode: CalendarSelectionMode.Multiple } view)
                view.RefreshPolicy(view.SelectedPeriods.Except([item]));
        }
    }

    private sealed class CalendarGridProvider(CalendarAccessibleObject root) : AccessibleGridProvider
    {
        public override int RowCount => root.ReadableCalendar is not { } owner ? 0 : owner.viewMode == CalendarUnit.Day ? 6 : (owner.CellCount + 3) / 4;
        public override int ColumnCount => root.ReadableCalendar is not { } owner ? 0 : owner.viewMode == CalendarUnit.Day ? 7 : 4;
        public override bool IsTable => root.ReadableCalendar?.viewMode == CalendarUnit.Day;
        public override AccessibleObject? GetItem(int row, int column)
        {
            if (root.ReadableCalendar is not { } owner) return null;
            int rows = owner.viewMode == CalendarUnit.Day ? 6 : (owner.CellCount + 3) / 4;
            int columns = owner.viewMode == CalendarUnit.Day ? 7 : 4;
            return row >= 0 && column >= 0 && row < rows && column < columns && row * columns + column < owner.CellCount
                ? root.Part(12 + row * columns + column) : null;
        }
        public override IReadOnlyList<AccessibleObject> GetColumnHeaders()
            => root.ReadableCalendar?.viewMode != CalendarUnit.Day ? []
                : Enumerable.Range(5, 7).Select(i => (AccessibleObject)root.Part(i)).ToArray();
    }

    private sealed class CalendarPartAccessibleObject(CalendarAccessibleObject root, int kind, long version) : AccessibleObject
    {
        private CalendarView? Calendar => root.Calendar;
        private bool Attached => Calendar is { IsDisposed: false } owner && owner.calendarViewVersion == version;
        private bool IsCell => kind >= 12;
        private bool IsHeader => kind is >= 5 and < 12;
        private bool Available => Attached && Calendar!.CanInteract && root.View != AccessibilityView.Hidden
            && (Calendar.owner != null || root.ReadableCalendar != null) && Attached;
        public override AccessibleObject? Parent => Attached ? root : null;
        public override AccessibilityView View => Attached ? root.View : AccessibilityView.Hidden;
        public override bool IsSensitive => root.IsSensitive;
        public override AccessibleControlType ControlType => IsCell ? AccessibleControlType.DataItem : IsHeader ? AccessibleControlType.HeaderItem : AccessibleControlType.Button;
        public override AccessibleRole Role => IsCell ? AccessibleRole.Cell : IsHeader ? AccessibleRole.ColumnHeader : AccessibleRole.PushButton;
        public override string? Name
        {
            get
            {
                if (!Attached || root.ReadableCalendar is not { } owner || !Attached) return null;
                if (IsCell) return owner.Cell(kind - 12) is { } item ? owner.FormatPeriod(item) : null;
                if (IsHeader) return owner.Culture.DateTimeFormat.GetDayName((DayOfWeek)(((int)owner.WeekStart + kind - 5) % 7));
                return kind switch { 0 => "Previous", 1 => "Next", 2 => owner.MonthLabel, 3 => owner.YearLabel, _ => "Today" };
            }
            set { }
        }
        public override Rectangle Bounds
        {
            get
            {
                if (!Attached || Calendar is not { Visible: true } owner) return Rectangle.Empty;
                var bounds = IsCell ? (owner.viewMode == CalendarUnit.Day ? owner.DayCellRectangles
                    : owner.viewMode == CalendarUnit.Month ? owner.MonthCellRectangles : owner.YearCellRectangles)[kind - 12]
                    : IsHeader ? owner.DayHeaderRectangle(kind - 5) : kind switch
                    { 0 => owner.PreviousButtonRectangle, 1 => owner.NextButtonRectangle, 2 => owner.MonthTitleRectangle, 3 => owner.YearTitleRectangle, _ => owner.TodayButtonRectangle };
                return CalendarAccessibleGeometry.ToScreen(owner, bounds);
            }
        }
        public override AccessibleGridCellInfo? GridCell
        {
            get
            {
                if (!Attached || !IsCell || root.ReadableCalendar is not { } owner || !Attached) return null;
                int columns = owner.viewMode == CalendarUnit.Day ? 7 : 4;
                return new(root, (kind - 12) / columns, (kind - 12) % columns,
                    columnHeaders: owner.viewMode == CalendarUnit.Day ? [root.Part(5 + (kind - 12) % 7)] : null);
            }
        }
        public override AccessibleStates State
        {
            get
            {
                if (!Attached || Calendar is not { } owner) return AccessibleStates.Unavailable | AccessibleStates.Invisible | AccessibleStates.Offscreen;
                var state = root.State & ~(AccessibleStates.Focused | AccessibleStates.Focusable);
                if (Bounds.IsEmpty) state |= AccessibleStates.Offscreen;
                if (IsCell)
                {
                    if (!Attached || owner.Cell(kind - 12) is not { } item || !owner.Supported(item.Start.ToDateTime(TimeOnly.MinValue)))
                        return state | AccessibleStates.Unavailable | AccessibleStates.Invisible | AccessibleStates.Offscreen;
                    if (owner.CanActivateCell(kind - 12)) state |= AccessibleStates.Selectable | AccessibleStates.Focusable;
                    if (root.ReadableCalendar != null && Attached && owner.IsSelected(kind - 12)) state |= AccessibleStates.Selected;
                    if (ReferenceEquals(root.GetFocused(), this)) state |= AccessibleStates.Focused;
                    if (!owner.CanActivateCell(kind - 12)) state |= AccessibleStates.Unavailable;
                }
                if (!IsHeader && SupportedActions == 0) state |= AccessibleStates.Unavailable;
                return Attached ? state : AccessibleStates.Unavailable | AccessibleStates.Invisible | AccessibleStates.Offscreen;
            }
        }
        public override AccessibleActions SupportedActions => !Available || IsHeader ? AccessibleActions.None : IsCell
            ? Calendar!.CanActivateCell(kind - 12) ? AccessibleActions.Select | AccessibleActions.Invoke | AccessibleActions.Focus : AccessibleActions.None
            : kind switch
            {
                0 when Calendar!.CanNavigate(-1) => AccessibleActions.Invoke,
                1 when Calendar!.CanNavigate(1) => AccessibleActions.Invoke,
                2 when Calendar!.viewMode == CalendarUnit.Day => AccessibleActions.Invoke,
                3 when Calendar!.viewMode != CalendarUnit.Year => AccessibleActions.Invoke,
                4 when Calendar!.viewMode == CalendarUnit.Day => AccessibleActions.Invoke,
                _ => AccessibleActions.None
            };
        public override bool PerformAction(AccessibleActions action, object? parameter = null)
        {
            if (parameter is not null || action == 0 || (((int)action & ((int)action - 1)) != 0) || (SupportedActions & action) == 0) return false;
            if (!Attached || Calendar is not { } owner || owner.notifying) return false;
            if (IsCell && action != AccessibleActions.Focus && (root.ReadableCalendar == null || !Attached)) return false;
            if (IsCell)
            {
                if (action != AccessibleActions.Focus)
                    return owner.ActivateCell(kind - 12, action == AccessibleActions.Select
                        ? AccessibleSelection.TakeSelection : AccessibleSelection.None);
                var lifetime = new AccessibilityControlLifetime(owner);
                owner.Select();
                if (!lifetime.IsCurrent || !Available) return false;
                owner.FocusCell(kind - 12);
                NotifyClients(AccessibleEvents.Focus);
                return true;
            }
            switch (kind)
            {
                case 0: return owner.NavigateCalendar(-1);
                case 1: return owner.NavigateCalendar(1);
                case 2: owner.ShowCalendarView(CalendarUnit.Month); return true;
                case 3: owner.ShowCalendarView(CalendarUnit.Year); return true;
                case 4: owner.GoToToday(); return true;
                default: return false;
            }
        }
        public override void DoDefaultAction() => PerformAction(AccessibleActions.Invoke);
        public override void Select(AccessibleSelection flags)
        {
            if ((flags & AccessibleSelection.TakeFocus) != 0 && !PerformAction(AccessibleActions.Focus)) return;
            if (!IsCell || !Available || root.ReadableCalendar is not { } owner || !Attached) return;
            var operation = flags & ~AccessibleSelection.TakeFocus;
            if (operation == AccessibleSelection.TakeSelection) PerformAction(AccessibleActions.Select);
            else if (operation is AccessibleSelection.AddSelection or AccessibleSelection.RemoveSelection
                && owner.mode == CalendarSelectionMode.Multiple && owner.viewMode == owner.unit)
                owner.ActivateCell(kind - 12, operation);
        }
        public override AccessibleObject? Navigate(AccessibleNavigation direction) => CalendarAccessibleGeometry.Navigate(this, direction);
    }
}
