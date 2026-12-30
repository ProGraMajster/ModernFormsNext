using ModernFormsNext.WindowKit.Backend.Android.Accessibility;
using ModernFormsNext.WindowKit.Platform;
using ModernFormsNext.WindowKit.Platform.Accessibility;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Android.Tests;

[Collection(AndroidTextInputUiCollection.Name)]
public sealed class AndroidTimeDisplayTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2.25f, 1.5f)]
    public void ScaledWindowlessCountdownFollowsHostPaletteAndRejectsEdits(float density, float textScale)
    {
        using var display = new CountdownView { ShowSeconds = true, Separator = ":", Presentation = TimePresentation.Flip };
        using var surface = new SkiaControlSurface(display);
        surface.Resize(320, 80);
        using var bitmap = new SKBitmap((int)(320 * density), (int)(80 * density));
        using var canvas = new SKCanvas(bitmap);
        canvas.Scale(density);
        var root = ((IPlatformAccessibilityHost)surface).AccessibilityRoot!;
        foreach (bool dark in new[] { false, true })
        {
            var preferences = AndroidAccessibilityPreferences.Create(true, textScale, 0, dark);
            bool night = preferences.ColorValues!.ThemeVariant == PlatformThemeVariant.Dark;
            display.Style.FontSize = (int)(16 * preferences.TextScale!.Value);
            display.Style.BackgroundColor = night ? SKColors.Black : SKColors.White;
            display.Style.ForegroundColor = night ? SKColors.White : SKColors.Black;
            display.Invalidate();
            surface.Render(canvas, density);
            canvas.Flush();
            Assert.Equal(dark ? SKColors.Black : SKColors.White, bitmap.GetPixel(4, 4));
            Assert.Contains(dark ? SKColors.White : SKColors.Black, bitmap.Pixels);
            var node = AndroidAccessibilityMapper.Read(root);
            Assert.Equal("android.widget.TextView", node.ClassName);
            Assert.Equal("00:00:00", node.Text);
            Assert.False(node.Editable);
            Assert.DoesNotContain(AndroidAccessibilityMapper.ActionSetText, AndroidAccessibilityMapper.Actions(root));
            Assert.False(AndroidAccessibilityMapper.PerformAction(root, AndroidAccessibilityMapper.ActionSetText, "01:00:00"));
            Assert.Equal("00:00:00", display.DisplayText);
        }
    }
}
