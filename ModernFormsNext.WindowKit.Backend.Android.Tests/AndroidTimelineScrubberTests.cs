using ModernFormsNext.WindowKit.Platform.Accessibility;
using SkiaSharp;
using Xunit;
using static ModernFormsNext.WindowKit.Backend.Android.Accessibility.AndroidAccessibilityMapper;

namespace ModernFormsNext.WindowKit.Backend.Android.Tests;

public sealed class AndroidTimelineScrubberTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2.625)]
    public void DensityPreservesTouchSeekAndAccessibleRange(double density)
    {
        using var ruler = new TimelineScrubber { Size = new(400, 104), AccessibleName = "Offset" };
        using var surface = new SkiaControlSurface(ruler);
        surface.Resize(400, 104);
        using var bitmap = new SKBitmap((int)(400 * density), (int)(104 * density));
        using var canvas = new SKCanvas(bitmap);
        canvas.Scale((float)density);
        int seeks = 0;
        ruler.SeekRequested += (_, _) => seeks++;
        surface.ProcessPointer(8, ControlSurfacePointerAction.Down, 18, 50);
        surface.ProcessPointer(8, ControlSurfacePointerAction.Move, 200, 50);
        surface.ProcessPointer(8, ControlSurfacePointerAction.Up, 200, 50);
        Assert.Equal(TimeSpan.FromSeconds(30), ruler.Position);
        surface.Render(canvas, density);
        Assert.NotEqual(bitmap.GetPixel((int)(200 * density), (int)(40 * density)),
            bitmap.GetPixel((int)(80 * density), (int)(40 * density)));
        var node = ((IPlatformAccessibilityHost)surface).AccessibilityRoot!;
        Assert.Contains(ActionSetProgress, Actions(node));
        Assert.True(PerformAction(node, ActionSetProgress, 10_000_000d));
        Assert.Equal(TimeSpan.FromSeconds(1), ruler.Position);
        Assert.Equal(2, seeks);
        surface.ProcessPointer(9, ControlSurfacePointerAction.Down, 250, 50);
        surface.ProcessPointer(9, ControlSurfacePointerAction.Cancel, 250, 50);
        Assert.False(ruler.Capture);
        Assert.Equal(2, seeks);
    }

    [Theory]
    [InlineData(1, 2, 3)]
    [InlineData(2, 1, 3)]
    [InlineData(3, 2, 1)]
    public void ThirdContactRetiresPinchAndNextSingleTouchCanSeek(int first, int second, int last)
    {
        using var ruler = new TimelineScrubber { Size = new(400, 104) };
        using var surface = new SkiaControlSurface(ruler);
        surface.Resize(400, 104);
        int seeks = 0, canceled = 0;
        ruler.SeekRequested += (_, _) => seeks++;
        ruler.DragEnded += (_, e) => { if (e.Canceled) canceled++; };
        for (int i = 1; i <= 3; i++) surface.ProcessPointer(i, ControlSurfacePointerAction.Down, i * 90, 50);
        foreach (int id in new[] { first, second, last }) surface.ProcessPointer(id, ControlSurfacePointerAction.Up, id * 90, 50);
        Assert.Equal(0, surface.ActivePointerCount);
        Assert.False(ruler.Capture);
        Assert.Equal(1, canceled);
        Assert.Equal(0, seeks);
        surface.ProcessPointer(4, ControlSurfacePointerAction.Down, 200, 50);
        surface.ProcessPointer(4, ControlSurfacePointerAction.Up, 200, 50);
        Assert.Equal(TimeSpan.FromSeconds(30), ruler.Position);
        Assert.False(ruler.Capture);
        Assert.Equal(1, seeks);
    }
}
