using ModernFormsNext.Accessibility;
using ModernFormsNext.Drawing;
using ModernFormsNext.WindowKit.Backend.Android.Accessibility;
using ModernFormsNext.WindowKit.Backend.Android.Rendering;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;

namespace ModernFormsNext.WindowKit.Backend.Android.Tests;

[Collection(AndroidTextInputUiCollection.Name)]
public sealed class AndroidWatermarkTests
{
    [Fact]
    public void ScaledSurfaceRetainsTouchAndVirtualIdsWhileThemeAndTextChange()
    {
        using var root = new Panel { BackColor = SKColors.White };
        var action = root.Controls.Add(new Button { Text = "Act", Bounds = new(10, 10, 100, 40) });
        int clicks = 0;
        action.Click += (_, _) => clicks++;
        using var surface = new SkiaControlSurface(root);
        using var session = new AndroidAccessibilitySession(surface);
        session.Attach();
        surface.Resize(240, 160);
        using var bitmap = new SKBitmap(540, 360);
        using var canvas = new SKCanvas(bitmap);
        canvas.Scale(2.25f);
        void Render() { surface.Render(canvas, 2.25); canvas.Flush(); }
        void Tap()
        {
            foreach (var native in new[] { AndroidMotionEventAction.Down, AndroidMotionEventAction.Up }) {
                var plan = AndroidMotionEventPlan.Create(native, 1, 0);
                surface.ProcessPointer(17, plan.PointerAction == AndroidPointerAction.Down
                    ? ControlSurfacePointerAction.Down : ControlSurfacePointerAction.Up, 40, 30);
            }
        }
        Render();
        Tap();
        Assert.Equal(1, clicks);
        var peer = PlatformAccessibleObjectAdapter.From(root.AccessibilityObject)!;
        int id = Assert.Single(session.Children(peer));
        Assert.Same(PlatformAccessibleObjectAdapter.From(action.AccessibilityObject), session.Find(id));
        session.DrainEvents();
        var brush = new SolidColorBrush(SKColors.Red);
        int builds = 0;
        root.Watermark = new WatermarkLayer {
            TileSize = new(240, 160), Repeat = false, Rotation = 0, Opacity = 1, TextBrush = brush,
            FontSize = 18, SecondaryText = "PREVIEW", Painter = (_, _) => builds++
        };
        Render();
        int small = CountInk(red: true);
        Assert.True(small > 50);
        var settings = AndroidAccessibilityPreferences.Create(true, 1.5f, .5f, true);
        Assert.Equal(PlatformThemeVariant.Dark, settings.ColorValues!.ThemeVariant);
        root.Watermark = root.Watermark with { FontSize = (float)(18 * settings.TextScale!.Value) };
        Render();
        Assert.True(CountInk(red: true) > small);
        brush.Color = SKColors.Blue;
        Render();
        Assert.Equal(0, CountInk(red: true));
        Assert.True(CountInk(red: false) > small);
        var previous = Theme.ForegroundColor;
        try {
            Theme.ForegroundColor = SKColors.Magenta;
            Render();
            Assert.Equal(4, builds);
        }
        finally { Theme.ForegroundColor = previous; }
        Render();
        session.DrainEvents();
        for (int frame = 0; frame < 5; frame++) { root.Invalidate(); Render(); }
        Assert.Equal(5, builds);
        Assert.Empty(session.DrainEvents());
        Assert.Equal(id, Assert.Single(session.Children(peer)));
        Tap();
        Assert.Equal(2, clicks);
        Assert.Same(action, surface.SelectedControl);
        Assert.True(session.Perform(id, AndroidAccessibilityMapper.ActionClick, null, true));
        Assert.Equal(3, clicks);

        int CountInk(bool red)
        {
            int count = 0;
            for (int y = 122; y < bitmap.Height; y++)
                for (int x = 0; x < bitmap.Width; x++) {
                    var pixel = bitmap.GetPixel(x, y);
                    if (red ? pixel.Red > pixel.Blue + 80 : pixel.Blue > pixel.Red + 80) count++;
                }
            return count;
        }
    }
}
