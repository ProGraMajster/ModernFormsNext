using ControlGallery.Panels;
using ModernFormsNext.WindowKit.Backend.Android.Accessibility;
using ModernFormsNext.WindowKit.Backend.Android.Windowing;
using ModernFormsNext.WindowKit.Input;
using ModernFormsNext.WindowKit.Platform;
using ModernFormsNext.WindowKit.Platform.Accessibility;
using SkiaSharp;

namespace ModernFormsNext.WindowKit.Backend.Android.Tests;

public sealed partial class AndroidWindowingContractTests
{
    private sealed class TimelineSettings(PlatformAccessibilityPreferences preferences) : DefaultPlatformSettings
    {
        public override PlatformColorValues GetColorValues() => preferences.ColorValues!;
    }

    [Theory]
    [InlineData(1, 1f, 0f, false)]
    [InlineData(2.625, 1.5f, 1f, true)]
    public void TimelineScrubberGalleryMountedOnAndroidWindowRoutesTouchAndSemantics(double density, float textScale, float contrast, bool dark)
    {
        using var f = new Fixture();
        var preferences = AndroidAccessibilityPreferences.Create(true, textScale, contrast, dark);
        using var settings = AvaloniaGlobals.PushServiceForTesting<IPlatformSettings>(new TimelineSettings(preferences));
        using var form = new Form();
        var page = form.Controls.Add(new TimelineScrubberPanel { Dock = DockStyle.Fill });
        var c = page.Controls.OfType<TimelineScrubber>().Single();
        c.Style.FontSize = (int)(14 * preferences.TextScale!.Value);
        c.Style.BackgroundColor = dark ? SKColors.Black : SKColors.White;
        c.Style.ForegroundColor = dark ? SKColors.White : SKColors.Black;
        c.Markers = [new("cue", TimeSpan.FromSeconds(30), "Cue", SKColors.Magenta)];
        form.Show();
        var window = Assert.IsType<AndroidWindowImpl>(form.window);
        f.Host.Geometry(window, new(480, 420), density);
        f.Host.Activate(window);
        Assert.Equal(density, window.RenderScaling);
        Assert.Equal((int)(14 * textScale), c.Style.GetFontSize());
        var input = (IWindowSurfaceInput)window.InputRoot!;
        int seeks = 0;
        c.SeekRequested += (_, _) => seeks++;
        input.Pointer(1, WindowSurfacePointerAction.Down, new(112, 64));
        Assert.True(c.Focused && c.Capture);
        input.Pointer(1, WindowSurfacePointerAction.Move, new(212, 64));
        input.Pointer(1, WindowSurfacePointerAction.Up, new(212, 64));
        Assert.InRange(c.Position.TotalSeconds, 59.7, 60.3);
        input.Pointer(2, WindowSurfacePointerAction.Down, new(112, 64));
        input.Pointer(2, WindowSurfacePointerAction.Cancel, new(112, 64));
        Assert.False(c.Capture);
        input.Pointer(3, WindowSurfacePointerAction.Down, new(112, 64));
        input.Pointer(4, WindowSurfacePointerAction.Down, new(212, 64));
        input.Pointer(4, WindowSurfacePointerAction.Move, new(312, 64));
        input.Pointer(4, WindowSurfacePointerAction.Up, new(312, 64));
        input.Pointer(3, WindowSurfacePointerAction.Up, new(112, 64));
        Assert.InRange((c.VisibleEnd - c.VisibleStart).TotalSeconds, 59.5, 60.5);
        Assert.False(c.Capture);
        Assert.Equal(1, seeks);
        c.SetViewport(c.Minimum, c.Maximum);
        var host = (IPlatformAccessibilityHost)window.InputRoot!;
        using var session = new AndroidAccessibilitySession(host);
        session.Attach();
        var node = host.AccessibilityRoot!.GetChild(0)!.GetChild(0)!;
        Assert.Equal("timeline.seek", node.GetAutomationId());
        Assert.NotEqual(AndroidAccessibilitySession.InvalidId, session.Register(node));
        Assert.Contains(AndroidAccessibilityMapper.ActionSetProgress, AndroidAccessibilityMapper.Actions(node));
        Assert.True(AndroidAccessibilityMapper.PerformAction(node, AndroidAccessibilityMapper.ActionSetProgress, 300000000d));
        Assert.Equal(TimeSpan.FromSeconds(30), c.Position);
        Assert.Equal(2, seeks);
        page.Advance();
        Assert.Equal(TimeSpan.FromMilliseconds(30100), c.Position);
        Assert.Equal(2, seeks);
        var info = new SKImageInfo(c.ScaledWidth, c.ScaledHeight);
        using var bitmap = new SKBitmap(info);
        using var canvas = new SKCanvas(bitmap);
        c.RaisePaint(new PaintEventArgs(info, canvas, density));
        // One quarter of the 364-unit track, after its 18-unit inset.
        var marker = bitmap.GetPixel((int)Math.Round(109 * density), (int)Math.Round(29 * density));
        Assert.Equal(contrast > 0 ? SKColors.White : SKColors.Magenta, marker);
    }
}
