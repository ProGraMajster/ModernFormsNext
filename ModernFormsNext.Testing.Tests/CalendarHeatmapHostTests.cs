using System.Drawing;
using ControlGallery.Panels;
using ModernFormsNext.Accessibility;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class CalendarHeatmapHostTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2.25)]
    public void GalleryRendersAndRoutesPointerKeyboardAndSemanticSelection(double scale)
    {
        using var host = ModernFormsTestHost.Create(new(1000, 420, scale));
        var gallery = new CalendarHeatmapPanel { Dock = DockStyle.Fill };
        var window = host.Show(gallery);
        var map = gallery.Controls.OfType<CalendarHeatmap>().Single();
        using var initial = window.CaptureRenderedSnapshot();
        var root = map.AccessibilityObject;
        Assert.Equal(366, root.GetChildCount());
        var peer = root.GetChild(1)!;
        Assert.EndsWith(" — 0", peer.Name);
        Assert.EndsWith("No data", root.GetChild(0)!.Name);
        var bounds = map.GetDayBounds(new(2024, 1, 2));
        Assert.Equal((int)Math.Round(14 * scale, MidpointRounding.AwayFromZero), bounds.Width);
        var point = new Point(map.Left + (int)((bounds.X + bounds.Width / 2) / scale),
            map.Top + (int)((bounds.Y + bounds.Height / 2) / scale));
        int count = 0;
        map.DateActivated += (_, _) => ++count;
        host.Input.Click(point);
        Assert.Equal(new DateOnly(2024, 1, 2), map.SelectedDate);
        Assert.Equal(1, count);
        Assert.Equal(map.SelectedDate, map.HoveredDate);
        Assert.True(map.Focused);
        Assert.Same(peer, root.GetFocused());
        map.SetValue(new(2024, 1, 2), 42);
        Assert.Same(peer, root.GetSelected());
        Assert.EndsWith(" — 42", peer.Name);
        host.Input.PressKey(Keys.Right);
        Assert.Equal(new DateOnly(2024, 1, 9), map.FocusedDate);
        map.RightToLeft = RightToLeft.Yes;
        host.Input.PressKey(Keys.Left);
        host.Input.PressKey(Keys.Return);
        Assert.Equal(new DateOnly(2024, 1, 16), map.SelectedDate);
        Assert.Equal(2, count);
        host.Input.Click(gallery.Controls.OfType<Button>().First());
        Assert.Equal("pl-PL", map.Culture.Name);
        Assert.Equal(new DateOnly(2024, 1, 16), map.SelectedDate);
        Assert.EndsWith("Brak danych", root.GetChild(0)!.Name);
        window.Resize(310, 420);
        window.LayoutUntilStable();
        Assert.InRange(root.GetChildCount(), 1, 150);
        host.Input.Focus(map);
        host.Input.PressKey(Keys.End);
        Assert.Equal(new DateOnly(2024, 12, 31), map.FocusedDate);
        Assert.NotNull(root.GetFocused());
        Assert.True(root.GetFocused()!.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(map.FocusedDate, map.SelectedDate);
        Assert.Null(peer.Parent);
        Assert.False(peer.PerformAction(AccessibleActions.Invoke));
    }

    [Fact]
    public void PartialUpdateMatchesFullPaintAndHighContrastUsesShape()
    {
        using var host = ModernFormsTestHost.Create();
        var map = new CalendarHeatmap { Year = 2024, FirstDayOfWeek = DayOfWeek.Monday,
            CellSize = 20, ShowMonths = false, ShowWeekdays = false, Dock = DockStyle.Fill };
        map.SetScale([1, 2, 3], [SKColors.Red, SKColors.Green, SKColors.Blue, SKColors.Purple]);
        var window = host.Show(map);
        using var initial = window.CaptureRenderedSnapshot();
        map.SetValue(new(2024, 1, 1), 1);
        using var partial = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Red, partial.GetPixel(10, 10));
        Assert.NotEqual(initial.GetPixel(10, 10), partial.GetPixel(10, 10));
        map.Invalidate();
        using var full = window.CaptureRenderedSnapshot();
        Assert.Equal(partial.CopyPixels(), full.CopyPixels());
        host.Services.Settings.SetPreferences(new PlatformColorValues { ContrastPreference = ColorContrastPreference.High,
            BackgroundColor = Color.Black, ForegroundColor = Color.White }, 1.5);
        map.SetValue(new(2024, 1, 2), 4);
        map.Invalidate();
        using var contrast = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Black, contrast.GetPixel(10, 4));
        Assert.Equal(SKColors.White, contrast.GetPixel(10, 18));
        Assert.Equal(SKColors.White, contrast.GetPixel(10, 26));
    }

    [Fact]
    public void ClippedSingleDayRepaintMatchesFreshSurfaceAndPreservesNeighbors()
    {
        using var map = new CalendarHeatmap { Year = 2024, FirstDayOfWeek = DayOfWeek.Monday,
            ShowMonths = false, ShowWeekdays = false, CellSize = 20 };
        using var surface = new SkiaControlSurface(map);
        surface.Resize(300, 200);
        map.SetScale([1, 2, 3]);
        using var partial = new SKBitmap(300, 200);
        using var full = new SKBitmap(300, 200);
        using var canvas = new SKCanvas(partial);
        using var reference = new SKCanvas(full);
        surface.Render(canvas);
        SKColor before = partial.GetPixel(10, 32);
        map.SetValue(new(2024, 1, 2), 3);
        canvas.ClipRect(new SKRect(0, 22, 20, 42));
        surface.Render(canvas);
        surface.Render(reference);
        Assert.NotEqual(before, partial.GetPixel(10, 32));
        Assert.Equal(full.Bytes, partial.Bytes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NestedSelectionOrDisposalCancelsOuterInvocation(bool dispose)
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new Panel { Dock = DockStyle.Fill };
        var map = panel.Controls.Add(new CalendarHeatmap { Year = 2024 });
        host.Show(panel);
        var peer = map.AccessibilityObject.GetChild(0)!;
        int invoked = 0;
        map.DateActivated += (_, _) => ++invoked;
        map.SelectedDateChanged += (_, _) =>
        {
            if (dispose) map.Dispose();
            else map.SelectedDate = new(2024, 1, 3);
        };
        Assert.False(peer.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(0, invoked);
        if (dispose) Assert.Null(peer.Name);
        else Assert.Equal(new DateOnly(2024, 1, 3), map.SelectedDate);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void CaptionsAnchorFebruaryInJanuary29WeekWithScaledFont(bool rtl, bool vertical)
    {
        using var host = ModernFormsTestHost.Create();
        var map = new CalendarHeatmap { Year = 2024, Culture = new("en-GB"), CellSize = 20, CellGap = 2,
            ShowWeekdays = false, FirstDayOfWeek = DayOfWeek.Monday, Dock = DockStyle.Fill,
            Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal,
            RightToLeft = rtl ? RightToLeft.Yes : RightToLeft.No };
        var window = host.Show(map, 700, 400);
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Light, new ThemeApplyOptions { TextScale = 1.5 }).Success);
        map.BackColor = SKColors.White;
        map.ForeColor = SKColors.Black;
        using var image = window.CaptureRenderedSnapshot();
        Assert.Equal(21, map.Grid.Font);
        Assert.Equal(4 * 22, vertical ? map.GetDayBounds(new(2024, 2, 1)).Y :
            rtl ? 700 - map.GetDayBounds(new(2024, 2, 1)).Right : map.GetDayBounds(new(2024, 2, 1)).Left);
        bool Ink(int from, int to)
        {
            for (int along = from; along < to; ++along)
            for (int across = 0; across < (vertical ? 84 : 42); ++across)
            {
                int x = vertical ? across : along;
                int y = vertical ? along : across;
                if (image.GetPixel(rtl ? 699 - x : x, y).Red < 160) return true;
            }
            return false;
        }
        Assert.True(Ink(88, 110));
        Assert.False(Ink(58, 76));
        var arabic = new System.Globalization.CultureInfo("ar-SA");
        arabic.DateTimeFormat.Calendar = new System.Globalization.UmAlQuraCalendar();
        map.Culture = arabic;
        Assert.DoesNotContain(map.MonthName(new(2024, 2, 1)), arabic.DateTimeFormat.AbbreviatedMonthNames);
        window.Resize(vertical ? 115 : 300, vertical ? 300 : 68);
        using var sparse = window.CaptureRenderedSnapshot();
        Assert.Equal(1, map.Grid.Days);
        Assert.Equal(map.StartDate, map.HitTestDate(map.GetDayBounds(map.StartDate).Location));
    }

    [Theory]
    [InlineData("replace")]
    [InlineData("hide")]
    [InlineData("dispose")]
    [InlineData("reparent")]
    [InlineData("throw")]
    public void MountedInvalidationCannotPublishStaleData(string action)
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new Panel { Dock = DockStyle.Fill };
        var other = panel.Controls.Add(new Panel { Top = 250 });
        var map = panel.Controls.Add(new CalendarHeatmap { Year = 2024 });
        host.Show(panel);
        map.SetScale([1, 2, 3]);
        var root = map.AccessibilityObject;
        int events = 0;
        root.ClientNotification += (_, e) => { if (e.EventId == AccessibleEvents.ValueChange) ++events; };
        bool fired = false;
        map.Invalidated += (_, _) =>
        {
            if (fired) return;
            fired = true;
            switch (action)
            {
                case "replace": map.SetDays([new(map.StartDate, 42)]); break;
                case "hide": map.Hide(); break;
                case "dispose": map.Dispose(); break;
                case "reparent": map.Parent = other; break;
                case "throw": throw new FormatException("Observer failed");
            }
        };
        if (action == "throw") Assert.Throws<FormatException>(() => map.SetValue(map.StartDate, 1));
        else map.SetValue(map.StartDate, 1);
        Assert.True(fired);
        Assert.Equal(action == "replace" ? 1 : 0, events);
        if (!map.IsDisposed) Assert.Equal(action == "replace" ? 42 : 1, map.GetValue(map.StartDate));
    }

    [Fact]
    public void InvalidatedReentryCancelsStaleFocusSelectionAndActivation()
    {
        using var host = ModernFormsTestHost.Create();
        var map = new CalendarHeatmap { Year = 2024, Dock = DockStyle.Fill };
        host.Show(map, 320, 200);
        host.Input.Focus(map);
        var events = new List<AccessibleEvents>();
        var root = map.AccessibilityObject;
        root.ClientNotification += (_, e) => events.Add(e.EventId);
        int selections = 0, activations = 0;
        map.SelectedDateChanged += (_, _) => ++selections;
        map.DateActivated += (_, _) => ++activations;
        Action? callback = () => map.Year = 2025;
        map.Invalidated += (_, _) =>
        {
            var current = callback;
            callback = null;
            current?.Invoke();
        };
        Assert.False(root.GetChild(0)!.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(0, selections);
        Assert.Equal(0, activations);
        Assert.Equal(2025, map.Year);
        Assert.DoesNotContain(AccessibleEvents.Selection, events);
        events.Clear();
        callback = () => map.Year = 2026;
        host.Input.PressKey(Keys.End);
        Assert.Equal(new DateOnly(2026, 1, 1), map.FocusedDate);
        Assert.DoesNotContain(AccessibleEvents.Focus, events);
        Assert.Single(events, id => id == AccessibleEvents.Reorder);
        events.Clear();
        callback = () => map.SelectedDate = new(2026, 3, 1);
        map.CellSize = 18;
        Assert.DoesNotContain(AccessibleEvents.Reorder, events);
        Assert.Equal(1, selections);
    }

    [Fact]
    public void HoverRetiresWhenInvalidationHidesOrThrows()
    {
        using var host = ModernFormsTestHost.Create();
        var map = new CalendarHeatmap { Year = 2024, Dock = DockStyle.Fill };
        host.Show(map);
        var bounds = map.GetDayBounds(map.StartDate);
        var point = new Point(bounds.X + 3, bounds.Y + 3);
        bool throwing = true;
        map.Invalidated += (_, _) =>
        {
            if (map.HoveredDate is null) return;
            if (throwing) throw new FormatException("Interrupted hover");
            map.Hide();
        };
        Assert.Throws<FormatException>(() => host.Input.Move(point));
        Assert.Null(map.HoveredDate);
        throwing = false;
        host.Input.Move(new Point(point.X + 1, point.Y));
        Assert.False(map.Visible);
        Assert.Null(map.HoveredDate);
    }

    [Fact]
    public void HighContrastLegendRendersIntervalsAndTracksOffscreenMaximum()
    {
        using var host = ModernFormsTestHost.Create();
        host.Services.Settings.SetPreferences(new PlatformColorValues {
            ContrastPreference = ColorContrastPreference.High, BackgroundColor = Color.Black, ForegroundColor = Color.White });
        var map = new CalendarHeatmap { Year = 2024, Culture = new("en-US"), Dock = DockStyle.Fill };
        var window = host.Show(map, 950, 260);
        using var empty = window.CaptureRenderedSnapshot();
        map.SetValue(DateOnly.MaxValue, 120);
        using var auto = window.CaptureRenderedSnapshot();
        Assert.EndsWith("× 120", map.AccessibilityObject.Description);
        int Pixels(RenderedSnapshot image, int left, int right)
        {
            int count = 0;
            for (int x = left; x < right; x++)
            for (int y = 232; y < 260; y++)
                if (image.GetPixel(x, y).Red > 160) ++count;
            return count;
        }
        Assert.True(Pixels(empty, 0, 135) > 10);
        Assert.Equal(0, Pixels(empty, 245, 900));
        Assert.True(Pixels(auto, 245, 900) > 40);
        map.SetScale([1, 2, 4]);
        using var custom = window.CaptureRenderedSnapshot();
        Assert.True(Pixels(custom, 245, 900) > 40);
        Assert.DoesNotContain("120", map.AccessibilityObject.Description);
        Assert.EndsWith("> 4", map.AccessibilityObject.Description);
        map.RightToLeft = RightToLeft.Yes;
        using var rtl = window.CaptureRenderedSnapshot();
        Assert.True(Pixels(rtl, 30, 705) > 40);
    }

    [Fact]
    public void SurfaceSourceReplacementDuringFullRefreshNotifiesOnce()
    {
        using var map = new CalendarHeatmap { Year = 2024 };
        using var surface = new SkiaControlSurface(map);
        surface.Resize(600, 230);
        var root = map.AccessibilityObject;
        var peer = root.GetChild(0)!;
        int updates = 0;
        root.ClientNotification += (_, e) => { if (e.EventId == AccessibleEvents.ValueChange) ++updates; };
        bool nested = false;
        surface.Invalidated += (_, _) =>
        {
            if (nested) return;
            nested = true;
            map.SetValue(map.StartDate, 91);
        };
        map.SetDays([new(map.StartDate, 12)]);
        Assert.True(nested);
        Assert.Equal(1, updates);
        Assert.Same(peer, root.GetChild(0));
        Assert.EndsWith(" — 91", peer.Name);
    }
}
