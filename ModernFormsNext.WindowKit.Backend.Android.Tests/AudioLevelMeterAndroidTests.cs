using ModernFormsNext.Accessibility;
using ModernFormsNext.Testing;
using ModernFormsNext.WindowKit.Backend.Android.Accessibility;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Android.Tests;

[Collection(AndroidTextInputUiCollection.Name)]
public sealed class AudioLevelMeterAndroidTests
{
    [Fact]
    public void ScaledSurfaceMapsNamedReadOnlyClippingWithoutEditActions()
    {
        using var host = ModernFormsTestHost.Create();
        using var meter = new AudioLevelMeter { AccessibleName = "Channels", LevelColor = SKColors.Blue, Gradient = false };
        using var surface = new SkiaControlSurface(meter);
        using var session = new AndroidAccessibilitySession(surface);
        session.Attach();
        surface.Resize(180, 80);
        var preferences = AndroidAccessibilityPreferences.Create(true, 1.5f, null, true);
        var manager = ThemeManager.Current;
        var original = manager.ActiveTheme ?? BuiltInThemes.Light;
        double scale = manager.ActiveSnapshot?.TextScale ?? 1;
        try
        {
            Assert.True(manager.Apply(BuiltInThemes.Dark, new ThemeApplyOptions { TextScale = preferences.TextScale!.Value }).Success);
            Assert.Equal(1.5, manager.ActiveSnapshot!.TextScale);
            long stream = meter.Reset("L", "R");
            Assert.True(meter.TrySubmit(stream, TimeSpan.Zero, [1f, 0f]));
            host.Dispatcher.Drain();
            using var bitmap = new SKBitmap(180, 80);
            using var canvas = new SKCanvas(bitmap);
            surface.Render(canvas);
            canvas.Flush();
            Assert.Equal(SKColors.Blue, bitmap.GetPixel(80, 20));
            Assert.Equal(Theme.ControlMidColor, bitmap.GetPixel(80, 60));
            var node = PlatformAccessibleObjectAdapter.From(meter.AccessibilityObject)!;
            var info = AndroidAccessibilityMapper.Read(node);
            Assert.Equal("Channels", info.Label);
            Assert.Equal("L 100% CLIP, R 0%", info.StateDescription);
            Assert.False(info.Editable);
            Assert.False(info.Focusable);
            Assert.DoesNotContain(AndroidAccessibilityMapper.ActionSetText, AndroidAccessibilityMapper.Actions(node));
            Assert.NotEmpty(session.DrainEvents());
        }
        finally
        {
            manager.Apply(original, new ThemeApplyOptions { TextScale = scale });
        }
    }
}
