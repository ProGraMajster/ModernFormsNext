using Xunit;

namespace ModernFormsNext.Tests;

public sealed class CalendarHeatmapTests
{
    [Fact]
    public void PublicControlIsConstructibleFromToolbox()
    {
        var type = typeof(Control).Assembly.GetType("ModernFormsNext.CalendarHeatmap");
        Assert.NotNull(type);
        using var control = Assert.IsAssignableFrom<Control>(Activator.CreateInstance(type));
        Assert.Empty(control.Controls);
    }

    [Fact]
    public void LeapYearHas366DistinctTargetsAndMondayStartsWeek53()
    {
        using var map = new CalendarHeatmap { Year = 2024, Culture = new("en-GB"), Size = new(1000, 220) };
        using var surface = new SkiaControlSurface(map);
        surface.Resize(1000, 220);
        var monday = map.GetDayBounds(new(2024, 1, 1));
        Assert.Equal(14, monday.Width);
        Assert.Equal(monday.X + 52 * 16, map.GetDayBounds(new(2024, 12, 30)).X);
        Assert.Equal(monday.Y + 3 * 16, map.GetDayBounds(new(2024, 2, 29)).Y);
        for (var d = new DateTime(2024, 1, 1); d.Year == 2024; d = d.AddDays(1))
        {
            var key = DateOnly.FromDateTime(d);
            var r = map.GetDayBounds(key);
            Assert.Equal(key, map.HitTestDate(new(r.Right - 1, r.Bottom - 1)));
            Assert.Null(map.HitTestDate(new(r.Right, r.Top)));
        }
        Assert.Equal(366, map.AccessibilityObject.GetChildCount());
        map.Culture = new("en-US");
        Assert.Equal(monday.Y + 16, map.GetDayBounds(new(2024, 1, 1)).Y);
        map.FirstDayOfWeek = DayOfWeek.Monday;
        Assert.Equal(monday, map.GetDayBounds(new(2024, 1, 1)));
        map.RightToLeft = RightToLeft.Yes;
        Assert.Equal(map.Width - monday.Right, map.GetDayBounds(new(2024, 1, 1)).Left);
        map.Orientation = Orientation.Vertical;
        Assert.Equal(map.Width - monday.Right - 16, map.GetDayBounds(new(2024, 1, 2)).Left);
        Assert.Equal(monday.Y + 16, map.GetDayBounds(new(2024, 1, 8)).Y);
    }

    [Fact]
    public void ExplicitBusinessDaysSurviveDstAndTransactionalFailures()
    {
        using var map = new CalendarHeatmap { Year = 2024, Culture = new("en-US") };
        var day = new DateOnly(2024, 3, 10);
        var before = new DateTimeOffset(2024, 3, 10, 1, 59, 0, TimeSpan.FromHours(-5));
        var after = before.AddMinutes(1).ToOffset(TimeSpan.FromHours(-4));
        Assert.Equal(3, after.Hour);
        map.SetDays([new(DateOnly.FromDateTime(before.Date), 0), new(new(2024, 3, 11), 8)]);
        Assert.Equal(0, map.GetLevel(DateOnly.FromDateTime(after.Date)));
        Assert.Null(map.GetLevel(new(2024, 3, 9)));
        Assert.Contains("No data", map.DescribeDay(new(2024, 3, 9)));
        Assert.EndsWith(" — 0", map.DescribeDay(day));
        Assert.Throws<ArgumentException>(() => map.SetDays([new(day, 2), new(day, 4)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => map.SetDays([new(day, 2), new(new(2024, 3, 11), double.NaN)]));
        Assert.Equal(0, map.GetValue(day));
        map.SetValue(day, 2);
        Assert.Equal(1, map.GetLevel(day));
        double[] bounds = [1, 2, 3];
        map.SetScale(bounds);
        bounds[1] = 1;
        Assert.Throws<ArgumentException>(() => map.SetScale([1, 1, 2]));
        Assert.Throws<ArgumentException>(() => map.SetScale([1, 2, double.PositiveInfinity]));
        Assert.Throws<ArgumentException>(() => map.SetScale(colors: new SkiaSharp.SKColor[4]));
        Assert.Equal(2, map.GetLevel(day));
        map.SetValue(day, null);
        Assert.Null(map.GetValue(day));
    }

    [Fact]
    public void ExtremeRangeRetainsOnlyVisiblePeersAndHandlesCalendarLimits()
    {
        using var map = new CalendarHeatmap { Size = new(144, 110), Culture = new("ar-SA"), FirstDayOfWeek = DayOfWeek.Sunday };
        using var surface = new SkiaControlSurface(map);
        surface.Resize(144, 110);
        var restricted = new System.Globalization.CultureInfo("ar-SA");
        restricted.DateTimeFormat.Calendar = new System.Globalization.UmAlQuraCalendar();
        map.Culture = restricted;
        map.SetRange(DateOnly.MinValue, DateOnly.MaxValue);
        var root = map.AccessibilityObject;
        var first = root.GetChild(0)!;
        Assert.Contains("0001-01-01", first.Name);
        Assert.InRange(root.GetChildCount(), 1, 42);
        map.SelectedDate = DateOnly.MaxValue;
        Assert.NotNull(root.GetSelected());
        Assert.Null(first.Parent);
        Assert.False(map.GetDayBounds(DateOnly.MaxValue).IsEmpty);
        map.SetRange(DateOnly.MaxValue, DateOnly.MaxValue);
        Assert.Equal(1, root.GetChildCount());
        Assert.Throws<ArgumentException>(() => map.SetRange(DateOnly.MaxValue, DateOnly.MinValue));
        map.Size = new(5, 5);
        Assert.Equal(0, root.GetChildCount());
        Assert.Null(map.HitTestDate(new(0, 0)));
        Assert.Equal(DateOnly.MaxValue, map.SelectedDate);
    }

    [Fact]
    public void EveryWeekStartMatchesDailyWalkAcrossYearAndLeapBoundaries()
    {
        using var map = new CalendarHeatmap { ShowMonths = false, ShowWeekdays = false,
            ShowLegend = false, CellSize = 12, CellGap = 3 };
        using var surface = new SkiaControlSurface(map);
        surface.Resize(900, 900);
        var start = new DateOnly(2023, 12, 30);
        var end = new DateOnly(2024, 3, 3);
        map.SetRange(start, end);
        foreach (var first in Enum.GetValues<DayOfWeek>())
        foreach (var orientation in Enum.GetValues<Orientation>())
        foreach (bool rtl in new[] { false, true })
        {
            map.FirstDayOfWeek = first;
            map.Orientation = orientation;
            map.RightToLeft = rtl ? RightToLeft.Yes : RightToLeft.No;
            int week = 0, weekday = 0;
            while (start.AddDays(-weekday).DayOfWeek != first) ++weekday;
            var grid = map.AccessibilityObject.GridProvider!;
            for (var d = start; d <= end; d = d.AddDays(1))
            {
                if (d != start && d.DayOfWeek == first) { ++week; weekday = 0; }
                int column = orientation == Orientation.Horizontal ? week : weekday;
                int row = orientation == Orientation.Horizontal ? weekday : week;
                int x = rtl ? 900 - 12 - 15 * column : 15 * column;
                var box = new System.Drawing.Rectangle(x, row * 15, 12, 12);
                Assert.Equal(box, map.GetDayBounds(d));
                Assert.Equal(d, map.HitTestDate(box.Location));
                Assert.Null(map.HitTestDate(new(box.Right, box.Top)));
                var cell = grid.GetItem(row, rtl ? grid.ColumnCount - column - 1 : column)!;
                Assert.Equal(box, cell.Bounds);
                Assert.Equal(map.DescribeDay(d), cell.Name);
                ++weekday;
            }
        }
    }

    [Fact]
    public void ScaleIncludesOffRangeMaxAndPreservesSubnormalBoundaries()
    {
        using var map = new CalendarHeatmap { Year = 2024, Culture = new("fr-FR"), NoDataText = "Absent" };
        using var surface = new SkiaControlSurface(map);
        surface.Resize(600, 240);
        var root = map.AccessibilityObject;
        var day = map.StartDate;
        var peer = root.GetChild(0)!;
        Assert.Equal("Absent   0", root.Description);
        Assert.EndsWith("Absent", peer.Name);
        map.SelectedDate = day;
        map.SetValue(day, 0);
        Assert.Same(peer, root.GetSelected());
        Assert.EndsWith(" — 0", peer.Name);
        map.SetValue(DateOnly.MaxValue, double.Epsilon * 4);
        for (int i = 1; i <= 4; ++i)
        {
            map.SetValue(day, i * double.Epsilon);
            Assert.Equal(i, map.GetLevel(day));
        }
        map.SetValue(DateOnly.MaxValue, double.MaxValue);
        Assert.Equal(1, map.GetLevel(day));
        Assert.Contains(double.MaxValue.ToString("R", map.Culture), root.Description);
        map.SetValue(day, double.MaxValue / 2);
        Assert.Equal(2, map.GetLevel(day));
        map.SetValue(day, Math.BitIncrement(double.MaxValue / 2));
        Assert.Equal(3, map.GetLevel(day));
        map.SetValue(DateOnly.MaxValue, null);
        Assert.Equal(4, map.GetLevel(day));
        map.SetScale([0.1, 0.25, 0.5]);
        Assert.Equal("Absent   0   (0; 0,1]  (0,1; 0,25]  (0,25; 0,5]  > 0,5", root.Description);
        map.SetDays([]);
        Assert.Same(peer, root.GetSelected());
        Assert.EndsWith("Absent", peer.Name);
    }

    [Fact]
    public void EnumeratingSourceCannotOverwriteNewerChangeOrCommitFailedSequence()
    {
        using var map = new CalendarHeatmap();
        var key = map.StartDate;
        IEnumerable<CalendarHeatmapDay> Source(bool fail)
        {
            yield return new(key, 8);
            map.SetValue(key, fail ? 44 : 42);
            if (fail) throw new FormatException("Invalid input");
        }
        Assert.Throws<InvalidOperationException>(() => map.SetDays(Source(false)));
        Assert.Equal(42, map.GetValue(key));
        Assert.Throws<FormatException>(() => map.SetDays(Source(true)));
        Assert.Equal(44, map.GetValue(key));
    }
}
