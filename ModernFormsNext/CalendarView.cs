using System;
using ModernFormsNext.Accessibility;
using System.Drawing;
using ModernFormsNext.Renderers;

namespace ModernFormsNext
{
    /// <summary>
    /// Displays a navigable calendar with independent focus, day decorations and typed selections.
    /// </summary>
    /// <remarks>Use on the UI thread. Bounds intersect the assigned calendar. A period containing
    /// an excluded day cannot be committed. Reentrant selection and policy writes throw
    /// <see cref="InvalidOperationException"/> during selection notification.</remarks>
    /// <example><code>var booking = new CalendarView { SelectionMode = CalendarSelectionMode.Multiple };</code></example>
    public partial class CalendarView : Control
    {
        private const int HeaderHeight = 30;
        private const int DayHeaderHeight = 22;
        private const int CellWidth = 30;
        private const int CellHeight = 28;
        private const int PaddingSize = 8;
        private const int WeekRows = 6;
        private const int FooterHeight = 28;

        private readonly DateTimePicker? owner;

        private Rectangle prevButtonRect;
        private Rectangle nextButtonRect;
        private Rectangle monthTitleRect;
        private Rectangle yearTitleRect;
        private Rectangle todayButtonRect;

        private Rectangle[] dayCellRects = Array.Empty<Rectangle> ();
        private Rectangle[] monthCellRects = Array.Empty<Rectangle> ();
        private Rectangle[] yearCellRects = Array.Empty<Rectangle> ();

        private Rectangle hoveredRect = Rectangle.Empty;

        private DateTime minDate = DateTime.MinValue;
        private DateTime maxDate = DateTime.MaxValue.Date;
        private CalendarUnit viewMode;
        private Size layoutSize;
        private SizeF layoutScale;
        private bool mirrored;
        private long gestureVersion;
        private (long Version, int Id, Rectangle Cell, AccessibilityControlLifetime Lifetime)? press;

        /// <summary>Creates an inline calendar focused on today with no selection.</summary>
        public CalendarView() : this(null) { }

        internal CalendarView(DateTimePicker? picker)
        {
            owner = picker;
            SetControlBehavior (ControlBehaviors.Selectable, true);
            SetControlBehavior (ControlBehaviors.Hoverable, true);

            TabStop = true;
            Size = new Size (
                PaddingSize * 2 + CellWidth * 7,
                PaddingSize * 2 + HeaderHeight + DayHeaderHeight + CellHeight * WeekRows + FooterHeight);

            DisplayDate = DateTime.Today;
        }

        /// <summary>Gets the unit displayed by the grid, which can be coarser than the selection unit.</summary>
        [System.ComponentModel.Browsable(false)]
        public CalendarUnit DisplayUnit => viewMode;

        internal Rectangle PreviousButtonRectangle { get { UpdateLayoutRects(); return prevButtonRect; } }
        internal Rectangle NextButtonRectangle { get { UpdateLayoutRects(); return nextButtonRect; } }
        internal Rectangle MonthTitleRectangle { get { UpdateLayoutRects(); return monthTitleRect; } }
        internal Rectangle YearTitleRectangle { get { UpdateLayoutRects(); return yearTitleRect; } }
        internal Rectangle TodayButtonRectangle { get { UpdateLayoutRects(); return todayButtonRect; } }

        internal Rectangle[] DayCellRectangles { get { UpdateLayoutRects(); return dayCellRects; } }
        internal Rectangle[] MonthCellRectangles { get { UpdateLayoutRects(); return monthCellRects; } }
        internal Rectangle[] YearCellRectangles { get { UpdateLayoutRects(); return yearCellRects; } }

        internal Rectangle HoveredRectangle => hoveredRect;

        internal DayOfWeek WeekStart => firstDay ?? culture.DateTimeFormat.FirstDayOfWeek;

        /// <inheritdoc/>
        protected override void OnParentChanged(EventArgs e)
        {
            ++calendarViewVersion;
            press = null;
            base.OnParentChanged(e);
        }

        /// <inheritdoc/>
        protected override void OnEnabledChanged(EventArgs e)
        {
            ++calendarViewVersion;
            press = null;
            base.OnEnabledChanged(e);
        }

        /// <inheritdoc/>
        protected override void OnLostFocus(EventArgs e)
        {
            press = null;
            base.OnLostFocus(e);
        }

        /// <inheritdoc/>
        protected override void OnResize (EventArgs e)
        {
            UpdateLayoutRects ();
            base.OnResize (e);
        }

        /// <inheritdoc/>
        protected override void OnMouseMove (MouseEventArgs e)
        {
            base.OnMouseMove (e);
            UpdateLayoutRects();

            var newHover = HitTestInteractiveRectangle (e.Location);
            if (hoveredRect != newHover) {
                hoveredRect = newHover;
                Invalidate ();
            }
        }

        /// <inheritdoc/>
        protected override void OnMouseLeave (EventArgs e)
        {
            base.OnMouseLeave (e);

            if (hoveredRect != Rectangle.Empty) {
                hoveredRect = Rectangle.Empty;
                Invalidate ();
            }
        }

        internal override long PointerTargetVersion
        {
            get { UpdateLayoutRects(); return calendarViewVersion; }
        }

        internal override void OnPointerCaptureReleased()
        {
            ++gestureVersion;
            press = null;
        }

        internal override void CancelPointerInteraction(int? pointerId = null)
        {
            if (pointerId is null || press?.Id == pointerId)
            {
                ++gestureVersion;
                press = null;
            }
            base.CancelPointerInteraction(pointerId);
        }

        /// <inheritdoc/>
        protected override void OnMouseDown (MouseEventArgs e)
        {
            UpdateLayoutRects();
            var version = ++gestureVersion;
            var pageVersion = calendarViewVersion;
            var cell = HitTestInteractiveRectangle(e.Location);
            var lifetime = new AccessibilityControlLifetime(this);
            bool competing = press is { } previous && previous.Id != e.PointerId;
            press = null;
            base.OnMouseDown(e);
            if (competing || !Capture) return;
            if (e.Button != MouseButtons.Left || cell.IsEmpty || !CanInteract || !lifetime.IsCurrent) return;
            UpdateLayoutRects();
            if (version != gestureVersion || pageVersion != calendarViewVersion || !lifetime.IsCurrent || !CanInteract) return;
            if (owner != null) HandleCalendarPointer(e);
            else press = (pageVersion, e.PointerId, cell, lifetime);
        }

        /// <inheritdoc/>
        protected override void OnClick(MouseEventArgs e)
        {
            var pending = press;
            long version = gestureVersion;
            press = null;
            base.OnClick(e);
            UpdateLayoutRects();
            if (Capture && version == gestureVersion && pending is { } start && start.Version == calendarViewVersion && start.Id == e.PointerId
                && start.Lifetime.IsCurrent && start.Cell.Contains(e.Location)) HandleCalendarPointer(e);
        }

        /// <inheritdoc/>
        protected override void OnRightToLeftChanged(EventArgs e)
        {
            UpdateLayoutRects();
            base.OnRightToLeftChanged(e);
        }

        /// <inheritdoc/>
        protected override void OnKeyDown(KeyEventArgs e)
        {
            long version = calendarViewVersion;
            base.OnKeyDown(e);
            if (version == calendarViewVersion) HandleCalendarKey(e);
        }

        /// <inheritdoc/>
        protected override void OnPaint (PaintEventArgs e)
        {
            base.OnPaint (e);
            UpdateLayoutRects();
            RenderManager.Render (this, e);
        }

        internal DateTime GetFirstVisibleDate() => DateOnly.FromDayNumber(Math.Max(0, firstDayNumber)).ToDateTime(TimeOnly.MinValue);

        internal bool HasGridSpace => Width >= 100 && Height >= 144;

        internal Rectangle DayHeaderRectangle(int column)
            => HasGridSpace ? GridRect(column, 7, PaddingSize + HeaderHeight, DayHeaderHeight) : Rectangle.Empty;

        private Rectangle GridRect(int column, int columns, int y, int height)
        {
            if (mirrored) column = columns - 1 - column;
            int width = Math.Max(0, Width - 2 * PaddingSize);
            int x = PaddingSize + column * width / columns;
            int right = PaddingSize + (column + 1) * width / columns;
            return ScaleCalendarRectangle(new(x, y, right - x, height));
        }

        private void UpdateLayoutRects()
        {
            bool rtl = RightToLeft == RightToLeft.Yes;
            int count = viewMode == CalendarUnit.Month ? cells.Count : 12;
            if (layoutSize == Size && layoutScale == ScaleFactor && mirrored == rtl
                && dayCellRects.Length != 0 && monthCellRects.Length == count) return;
            layoutSize = Size;
            layoutScale = ScaleFactor;
            mirrored = rtl;
            ++calendarViewVersion;
            press = null;
            // During docking a host can briefly offer zero or negative content
            // space. Never let navigation targets overlap the grid or each other.
            if (!HasGridSpace)
            {
                prevButtonRect = nextButtonRect = monthTitleRect = yearTitleRect = todayButtonRect = Rectangle.Empty;
                dayCellRects = new Rectangle[42];
                monthCellRects = new Rectangle[count];
                yearCellRects = new Rectangle[12];
                return;
            }
            var left = ScaleCalendarRectangle(new(PaddingSize, PaddingSize, 24, HeaderHeight));
            var right = ScaleCalendarRectangle(new(Width - PaddingSize - 24, PaddingSize, 24, HeaderHeight));
            (prevButtonRect, nextButtonRect) = rtl ? (right, left) : (left, right);
            int half = Math.Max(0, Width / 2 - 36);
            monthTitleRect = ScaleCalendarRectangle(new(36, PaddingSize, half, HeaderHeight));
            yearTitleRect = ScaleCalendarRectangle(new(36 + half, PaddingSize, half, HeaderHeight));
            todayButtonRect = ScaleCalendarRectangle(new(PaddingSize, Height - PaddingSize - FooterHeight + 2,
                Math.Max(0, Width - PaddingSize * 2), FooterHeight - 4));

            Rectangle[] Grid(int length, int columns, int top, int bottom)
            {
                int rows = (length + columns - 1) / columns;
                int height = Math.Max(0, Height - top - bottom);
                var result = new Rectangle[length];
                for (int i = 0; i < length; i++)
                {
                    int row = i / columns;
                    int y = row * height / rows;
                    result[i] = GridRect(i % columns, columns, top + y, (row + 1) * height / rows - y);
                }
                return result;
            }
            dayCellRects = Grid(42, 7, PaddingSize + HeaderHeight + DayHeaderHeight, PaddingSize + FooterHeight);
            monthCellRects = Grid(count, 4, PaddingSize + HeaderHeight + 8, PaddingSize);
            yearCellRects = Grid(12, 4, PaddingSize + HeaderHeight + 8, PaddingSize);
        }

        private Rectangle HitTestInteractiveRectangle (Point point)
        {
            if (prevButtonRect.Contains (point))
                return prevButtonRect;

            if (nextButtonRect.Contains (point))
                return nextButtonRect;

            if (monthTitleRect.Contains (point))
                return monthTitleRect;

            if (yearTitleRect.Contains (point))
                return yearTitleRect;

            if (viewMode == CalendarUnit.Day) {
                if (todayButtonRect.Contains (point))
                    return todayButtonRect;

                foreach (var rect in dayCellRects)
                    if (rect.Contains (point))
                        return rect;
            } else if (viewMode == CalendarUnit.Month) {
                foreach (var rect in monthCellRects)
                    if (rect.Contains (point))
                        return rect;
            } else {
                foreach (var rect in yearCellRects)
                    if (rect.Contains (point))
                        return rect;
            }

            return Rectangle.Empty;
        }

    }
}
