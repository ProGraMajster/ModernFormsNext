using ModernFormsNext.Testing;
using ModernFormsNext.WindowKit.Backend.Android.Accessibility;
using ModernFormsNext.WindowKit.Platform;
using ModernFormsNext.WindowKit.Platform.Accessibility;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Android.Tests;

[Collection(AndroidTextInputUiCollection.Name)]
public sealed class AndroidMarqueeTests
{
    [Fact]
    public void ScaledSurfaceProjectsOneStableStatusAcrossThemeMotionAndTouch()
    {
        using var host = ModernFormsTestHost.Create();
        using var status = new Marquee { Text = "Gdańsk • Departure from platform four at 10:45", Speed = 100 };
        using var surface = new SkiaControlSurface(status);
        using var session = new AndroidAccessibilitySession(surface);
        surface.Resize(160, 48);
        session.Attach();
        using var pixels = new SKBitmap(320, 96);
        using var canvas = new SKCanvas(pixels);
        canvas.Scale(2);
        byte[] Render()
        {
            surface.Render(canvas, 2);
            canvas.Flush();
            return pixels.Bytes;
        }
        var node = ((IPlatformAccessibilityHost)surface).AccessibilityRoot!;
        int id = session.Register(node);
        Assert.Empty(session.Children(node));
        Assert.Equal(status.Text, node.Value);
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Light).Success);
        var first = Render();
        var settings = AndroidAccessibilityPreferences.Create(true, 1.5f, 0, true);
        Assert.Equal(PlatformThemeVariant.Dark, settings.ColorValues!.ThemeVariant);
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Dark,
            new ThemeApplyOptions { TextScale = settings.TextScale!.Value }).Success);
        Assert.Equal(21, Theme.FontSize);
        status.Invalidate();
        var dark = Render();
        Assert.False(first.SequenceEqual(dark));
        session.DrainEvents();
        host.Clock.Advance(TimeSpan.FromMilliseconds(400));
        Assert.False(dark.SequenceEqual(Render()));
        Assert.Empty(session.DrainEvents());
        Assert.True(session.Perform(id, AndroidAccessibilityMapper.ActionAccessibilityFocus, null, true));
        Assert.True(session.Perform(id, AndroidAccessibilityMapper.ActionFocus, null, true));
        Assert.True(status.Focused);
        surface.ProcessPointer(8, ControlSurfacePointerAction.Down, 120, 20);
        surface.ProcessPointer(8, ControlSurfacePointerAction.Move, 40, 20);
        surface.ProcessPointer(8, ControlSurfacePointerAction.Up, 40, 20);
        var dragged = Render();
        surface.ProcessKeyDown(Keys.Home);
        surface.ProcessKeyUp(Keys.Home);
        var home = Render();
        Assert.False(dragged.SequenceEqual(home));
        host.Clock.Advance(TimeSpan.FromSeconds(5));
        Assert.True(home.SequenceEqual(Render()));
        Assert.Same(node, session.Find(id));
        Assert.Equal(status.Text, node.Value);
    }
}
