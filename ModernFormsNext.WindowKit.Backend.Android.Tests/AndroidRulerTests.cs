using ModernFormsNext.WindowKit.Platform.Accessibility;
using ModernFormsNext.WindowKit.Backend.Android.Accessibility;
using ModernFormsNext.WindowKit.Backend.Android.Rendering;
using SkiaSharp;
using Xunit;
using static ModernFormsNext.WindowKit.Backend.Android.Accessibility.AndroidAccessibilityMapper;

namespace ModernFormsNext.WindowKit.Backend.Android.Tests;

public sealed class AndroidRulerTests
{
    [Theory]
    [InlineData(1f)]
    [InlineData(2.25f)]
    public void DensityTouchCancelAndSessionActionsShareOneReading(float density)
    {
        using var panel = new Panel { AutoScroll = true };
        var ruler = panel.Controls.Add(new Ruler { AccessibleName = "Measurement", Bounds = new(0, 0, 180, 56),
            Zoom = 2, MinorInterval = 2, SnapToTicks = true });
        var preferences = AndroidAccessibilityPreferences.Create(true, 1.5f, 0, false);
        ruler.Style.FontSize = (int)(14 * preferences.TextScale!.Value);
        var child = panel.Controls.Add(new Label { Bounds = new(400, 120, 60, 20) });
        using var surface = new SkiaControlSurface(panel);
        surface.Resize(200, 100);
        using var session = new AndroidAccessibilitySession(surface);
        session.Attach();
        var root = session.Root!;
        int id = session.Children(root).Single(i => session.Find(i)?.GetRangeValue() is not null);
        Assert.True(session.Find(id)!.GetRangeValue()!.Value.IsReadOnly);
        Assert.False(session.Perform(id, ActionSetProgress, 14d, true));
        ruler.Editable = true;
        Assert.True(session.Perform(id, ActionSetProgress, 14d, true));
        Assert.Equal(14, ruler.Value);
        void Send(ControlSurfacePointerAction action, float x)
            => surface.ProcessPointer(7, action, (int)AndroidDensityConverter.ToLogical(x, density), 24);
        Send(ControlSurfacePointerAction.Down, 120 * density);
        Assert.Equal(60, ruler.Value);
        Send(ControlSurfacePointerAction.Move, 72 * density);
        Assert.Equal(36, ruler.Value);
        Assert.Equal(400, child.Left);
        Send(ControlSurfacePointerAction.Cancel, 72 * density);
        Send(ControlSurfacePointerAction.Move, 48 * density);
        Assert.False(ruler.Capture);
        Assert.Equal(36, ruler.Value);
        surface.ProcessKeyDown(Keys.Right);
        surface.ProcessKeyUp(Keys.Right);
        Assert.Equal(38, ruler.Value);
        using var bitmap = new SKBitmap((int)(200 * density), (int)(100 * density));
        using var canvas = new SKCanvas(bitmap);
        canvas.Scale(density);
        surface.Render(canvas, density);
        canvas.Flush();
        Assert.Equal(Theme.AccentColor, bitmap.GetPixel((int)(76 * density), (int)(5 * density)));
        Assert.Equal(38, session.Find(id)!.GetRangeValue()!.Value.Value);
    }
}
