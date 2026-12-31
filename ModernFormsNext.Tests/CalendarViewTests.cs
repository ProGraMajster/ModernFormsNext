using System.Globalization;
using ModernFormsNext.Accessibility;
using Xunit;

namespace ModernFormsNext.Tests;

[Collection(AccessibilitySemanticCollection.Name)]
public sealed class CalendarViewTests
{
    private sealed class KeyboardCalendar : CalendarView
    {
        internal void Press(Keys key)
        {
            var args = new KeyEventArgs(key);
            OnKeyDown(args);
            Assert.True(args.Handled);
        }
    }

    [Fact]
    public void AccessibleSelectionDistinguishesReplaceAddRemoveAndToggle()
    {
        using var view = new CalendarView {
            Culture = CultureInfo.GetCultureInfo("en-US"), DisplayDate = new(2024, 2, 1),
            SelectionMode = CalendarSelectionMode.Multiple
        };
        using var surface = new SkiaControlSurface(view);
        var grid = view.AccessibilityObject.GridProvider!;
        AccessibleObject Leap() => grid.GetItem(4, 4)!;
        Assert.True(Leap().PerformAction(AccessibleActions.Select));
        Assert.True(Leap().PerformAction(AccessibleActions.Select));
        Assert.Equal(new DateOnly(2024, 2, 29), Assert.Single(view.SelectedPeriods).Start);
        grid.GetItem(4, 3)!.Select(AccessibleSelection.AddSelection);
        Assert.Equal(2, view.SelectedPeriods.Count);
        Leap().Select(AccessibleSelection.AddSelection);
        Assert.Equal(2, view.SelectedPeriods.Count);
        Leap().Select(AccessibleSelection.RemoveSelection);
        Leap().Select(AccessibleSelection.RemoveSelection);
        Assert.Equal(new DateOnly(2024, 2, 28), Assert.Single(view.SelectedPeriods).Start);
        Assert.True(Leap().PerformAction(AccessibleActions.Invoke));
        Assert.Equal(2, view.SelectedPeriods.Count);
        Leap().Select(AccessibleSelection.TakeSelection);
        Assert.Equal(new DateOnly(2024, 2, 29), Assert.Single(view.SelectedPeriods).Start);
    }

    [Fact]
    public void LeapDayAndYearBoundaryFocusRemainIndependentOfSelection()
    {
        using var view = new KeyboardCalendar {
            Culture = CultureInfo.GetCultureInfo("en-US"), SelectionMode = CalendarSelectionMode.Multiple,
            MinDate = new(2023, 12, 31), MaxDate = new(2024, 3, 1), DisplayDate = new(2023, 12, 31)
        };
        using var surface = new SkiaControlSurface(view);
        view.Press(Keys.Return);
        view.Press(Keys.Right);
        Assert.Equal(new DateTime(2024, 1, 1), view.DisplayDate);
        Assert.Equal(new DateOnly(2023, 12, 31), Assert.Single(view.SelectedPeriods).Start);
        view.Press(Keys.PageDown);
        view.Press(Keys.End);
        Assert.Equal(new DateTime(2024, 2, 29), view.DisplayDate);
        view.Press(Keys.Space);
        Assert.Equal("Thursday, February 29, 2024", view.AccessibilityObject.GetSelected()!.Name);
        view.RightToLeft = RightToLeft.Yes;
        Assert.True(view.DayCellRectangles[0].Left > view.DayCellRectangles[1].Left);
        view.Press(Keys.Left);
        view.Press(Keys.Left);
        Assert.Equal(new DateTime(2024, 3, 1), view.DisplayDate);
        view.Press(Keys.Space);
        Assert.Equal(3, view.SelectedPeriods.Count);
        view.MinDate = new(2024, 2, 29, 12, 0, 0);
        Assert.Equal(2, view.SelectedPeriods.Count);
        view.SelectionMode = CalendarSelectionMode.Single;
        Assert.Equal(new DateOnly(2024, 2, 29), Assert.Single(view.SelectedPeriods).Start);
        view.SelectionMode = CalendarSelectionMode.None;
        view.Press(Keys.Space);
        Assert.Empty(view.SelectedPeriods);
    }

    [Fact]
    public void PeriodNavigationDoesNotCommitAndPartialPeriodsAreUnavailable()
    {
        using var view = new KeyboardCalendar {
            Culture = CultureInfo.GetCultureInfo("en-US"), SelectionUnit = CalendarUnit.Month,
            DisplayDate = new(2024, 2, 15), MinDate = new(2023, 6, 10)
        };
        using var surface = new SkiaControlSurface(view);
        int events = 0;
        view.SelectionChanged += (_, _) => events++;
        var root = view.AccessibilityObject;
        var february = root.GridProvider!.GetItem(0, 1)!;
        Assert.Equal("February 2024", february.Name);
        view.Press(Keys.Control | Keys.Up);
        Assert.False(february.PerformAction(AccessibleActions.Select));
        view.Press(Keys.Escape);
        Assert.Equal(0, events);
        view.Press(Keys.Return);
        Assert.Equal(1, events);
        Assert.Equal(new CalendarPeriod(CalendarUnit.Month, new(2024, 2, 1), new(2024, 2, 29)), Assert.Single(view.SelectedPeriods));
        view.SetBlackoutDates([new(2024, 2, 12)]);
        Assert.Empty(view.SelectedPeriods);
        Assert.False(root.GridProvider.GetItem(0, 1)!.PerformAction(AccessibleActions.Invoke));
        view.SelectionUnit = CalendarUnit.Year;
        view.DisplayDate = new(2023, 9, 1);
        view.Press(Keys.Return);
        Assert.Empty(view.SelectedPeriods);
        view.SetSelection([new(2025, 8, 11)]);
        Assert.Equal(new CalendarPeriod(CalendarUnit.Year, new(2025, 1, 1), new(2025, 12, 31)), Assert.Single(view.SelectedPeriods));
        view.SetSelection([]);
        Assert.Empty(view.SelectedPeriods);
    }

    [Fact]
    public void BlackoutBatchAndObserverFailureLeaveAConsistentRecoverableSelection()
    {
        using var view = new CalendarView { SelectionMode = CalendarSelectionMode.Multiple };
        DateOnly a = new(2024, 1, 31), b = new(2024, 2, 29), c = new(2024, 3, 1);
        view.SetSelection([a, b, c, a]);
        int changes = 0;
        void Fail(object? sender, CalendarSelectionChangedEventArgs args)
        {
            changes++;
            Assert.Equal(new[] { a, c }, args.Removed.Select(p => p.Start));
            Assert.Empty(args.Added);
            Assert.Throws<InvalidOperationException>(() => view.SetSelection([]));
            throw new ApplicationException();
        }
        view.SelectionChanged += Fail;
        Assert.Throws<ApplicationException>(() => view.SetBlackoutDates([a, c]));
        Assert.Equal(1, changes);
        Assert.Equal(b, Assert.Single(view.SelectedPeriods).Start);
        view.SelectionChanged -= Fail;
        Assert.Throws<ArgumentException>(() => view.SetSelection([b, c]));
        Assert.Equal(b, Assert.Single(view.SelectedPeriods).Start);
        view.SetSelection([]);
        Assert.Empty(view.SelectedPeriods);
    }

    [Fact]
    public void HebrewLeapMonthAndJapaneseEraBoundariesUseCivilDateOracles()
    {
        var hebrew = new CultureInfo("he-IL");
        hebrew.DateTimeFormat.Calendar = new HebrewCalendar();
        using var view = new CalendarView { Culture = hebrew, SelectionUnit = CalendarUnit.Month };
        using var surface = new SkiaControlSurface(view);
        view.SetSelection([new(2024, 2, 25)]);
        Assert.Equal(new CalendarPeriod(CalendarUnit.Month, new(2024, 2, 10), new(2024, 3, 10)), Assert.Single(view.SelectedPeriods));
        var provider = view.AccessibilityObject.GridProvider!;
        Assert.Equal(4, provider.RowCount);
        var elul = provider.GetItem(3, 0)!;
        Assert.True(elul.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(new DateOnly(2024, 9, 4), Assert.Single(view.SelectedPeriods).Start);
        var japanese = new CultureInfo("ja-JP");
        japanese.DateTimeFormat.Calendar = new JapaneseCalendar();
        view.Culture = japanese;
        Assert.Null(elul.Parent);
        Assert.Empty(view.SelectedPeriods);
        view.SelectionUnit = CalendarUnit.Year;
        view.SetSelection([new(2019, 4, 30)]);
        Assert.Equal(new CalendarPeriod(CalendarUnit.Year, new(2019, 1, 1), new(2019, 4, 30)), Assert.Single(view.SelectedPeriods));
        view.SetSelection([new(2019, 5, 1)]);
        Assert.Equal(new CalendarPeriod(CalendarUnit.Year, new(2019, 5, 1), new(2019, 12, 31)), Assert.Single(view.SelectedPeriods));
        Assert.Contains("令和", view.FormatPeriod(view.SelectedPeriods[0]));
    }

    [Fact]
    public void BoundedGridHandlesExtremesAndHiddenAdjacentDays()
    {
        using var view = new KeyboardCalendar { Culture = CultureInfo.InvariantCulture, FirstDayOfWeek = DayOfWeek.Sunday };
        using var surface = new SkiaControlSurface(view);
        view.DisplayDate = DateTime.MinValue;
        view.Press(Keys.Left);
        Assert.Equal(DateTime.MinValue, view.DisplayDate);
        view.DisplayDate = DateTime.MaxValue;
        view.Press(Keys.Right);
        Assert.Equal(DateTime.MaxValue.Date, view.DisplayDate);
        view.MinDate = new(9999, 1, 1);
        var arabic = new CultureInfo("ar-SA");
        arabic.DateTimeFormat.Calendar = new UmAlQuraCalendar();
        Assert.Throws<ArgumentException>(() => view.Culture = arabic);
        view.MinDate = DateTime.MinValue;
        view.DisplayDate = new(2024, 2, 1);
        var root = view.AccessibilityObject;
        view.AllowAdjacentDays = false;
        var previous = root.GridProvider!.GetItem(0, 0)!;
        Assert.False(previous.PerformAction(AccessibleActions.Select));
        view.ShowAdjacentDays = false;
        Assert.Null(root.GridProvider.GetItem(0, 0)!.Name);
        for (int i = 0; i < 120; i++) view.Press(Keys.PageDown);
        Assert.Equal(54, root.GetChildCount());
        Assert.Null(previous.Parent);
        Assert.Empty(view.Controls);
    }
}
