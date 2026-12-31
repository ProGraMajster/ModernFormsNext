using ModernFormsNext.WindowKit.Backend.Android.Accessibility;
using ModernFormsNext.WindowKit.Platform.Accessibility;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Android.Tests;

public sealed class CalendarHeatmapAndroidTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2.25)]
    public void DensityTransformPreservesTapCancelAndAccessibleInvocation(double density)
    {
        using var map = new CalendarHeatmap { Year = 2024, FirstDayOfWeek = DayOfWeek.Monday,
            ShowMonths = false, ShowWeekdays = false, CellSize = 32 };
        using var surface = new SkiaControlSurface(map);
        surface.Resize(320, 320);
        using var bitmap = new SKBitmap((int)(320 * density), (int)(320 * density));
        using var canvas = new SKCanvas(bitmap);
        canvas.Scale((float)density);
        map.SetValue(new(2024, 1, 1), 4);
        map.SetScale(colors: [SKColors.Red, SKColors.Green, SKColors.Blue, SKColors.Purple]);
        surface.Render(canvas, density);
        Assert.Equal(SKColors.Purple, bitmap.GetPixel((int)(16 * density), (int)(16 * density)));
        surface.ProcessPointer(5, ControlSurfacePointerAction.Down, 16, 16);
        surface.ProcessPointer(5, ControlSurfacePointerAction.Cancel, 16, 16);
        Assert.Null(map.SelectedDate);
        surface.ProcessPointer(6, ControlSurfacePointerAction.Down, 16, 50);
        surface.ProcessPointer(6, ControlSurfacePointerAction.Up, 16, 50);
        Assert.Equal(new DateOnly(2024, 1, 2), map.SelectedDate);
        Assert.Equal(0, surface.ActivePointerCount);
        var root = ((IPlatformAccessibilityHost)surface).AccessibilityRoot!;
        var cell = ((IPlatformAccessibilityGrid)root).GetGridItem(0, 0)!;
        Assert.EndsWith(" — 4", cell.Name);
        Assert.True(AndroidAccessibilityMapper.PerformAction(cell, AndroidAccessibilityMapper.ActionClick, null));
        Assert.Equal(new DateOnly(2024, 1, 1), map.SelectedDate);
        map.BackColor = SKColors.Black;
        map.ForeColor = SKColors.White;
        surface.Render(canvas, density);
        Assert.Equal(SKColors.Black, bitmap.GetPixel((int)(300 * density), (int)(300 * density)));
        Assert.Equal(new DateOnly(2024, 1, 1), map.SelectedDate);
        map.Enabled = false;
        Assert.False(AndroidAccessibilityMapper.PerformAction(cell, AndroidAccessibilityMapper.ActionClick, null));
    }
}
