using System.Drawing;
using ModernFormsNext.WindowKit.Backend.Android.Accessibility;
using ModernFormsNext.WindowKit.Platform.Accessibility;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Android.Tests;

public sealed class AndroidConstrainedBoxTests
{
    [Fact]
    public void ScaledTextAndAppearanceKeepTouchAndVirtualButtonInSync()
    {
        using var box = new ConstrainedBox { AspectRatio = new(16, 9), Size = new(200, 90) };
        var child = box.Controls.Add(new Button { Text = "Open", Margin = Padding.Empty });
        using var surface = new SkiaControlSurface(box);
        using var session = new AndroidAccessibilitySession((IPlatformAccessibilityHost)surface);
        session.Attach();
        var root = ((IPlatformAccessibilityHost)surface).AccessibilityRoot!;
        int id = Assert.Single(session.Children(root));
        int clicks = 0;
        child.Click += (_, _) => clicks++;
        using var bitmap = new SKBitmap(450, 203);
        using var canvas = new SKCanvas(bitmap);
        foreach (bool dark in new[] { false, true }) {
            var preferences = AndroidAccessibilityPreferences.Create(true, dark ? 1.5f : 1f, null, dark);
            child.Style.FontSize = (int)(16 * preferences.TextScale!.Value);
            child.Style.BackgroundColor = AndroidAppearanceMode.GetColorScheme(dark ? 0x23 : 0x13) == PlatformColorScheme.Dark
                ? SKColors.Navy : SKColors.AliceBlue;
            surface.Resize(200, 90);
            surface.Render(canvas, 2.25);
            Assert.Equal(dark ? 24 : 16, child.Style.GetFontSize());
            Assert.Equal(new Rectangle(20, 0, 160, 90), child.Bounds);
            Assert.Equal(id, Assert.Single(session.Children(root)));
            Assert.Equal(child.Bounds, child.AccessibilityObject.Bounds);
            int before = clicks;
            void Tap(int x)
            {
                surface.ProcessPointer(ControlSurfacePointerAction.Down, x, 45);
                surface.ProcessPointer(ControlSurfacePointerAction.Up, x, 45);
            }
            Tap(10);
            Assert.Equal(before, clicks);
            Tap(100);
            Assert.Equal(before + 1, clicks);
            Assert.Same(child, surface.SelectedControl);
            Assert.True(session.Perform(id, AndroidAccessibilityMapper.ActionClick, null, true));
            Assert.Equal(before + 2, clicks);
        }
    }
}
