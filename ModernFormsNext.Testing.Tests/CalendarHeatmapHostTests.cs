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
}
