using ModernFormsNext.Animations;
using ModernFormsNext.WindowKit.Backend.Android.Accessibility;
using ModernFormsNext.WindowKit.Backend.Android.Windowing;
using ModernFormsNext.WindowKit.Platform;
using ModernFormsNext.WindowKit.Platform.Accessibility;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Android.Tests;

public sealed partial class AndroidWindowingContractTests
{
    [Fact]
    public void MarqueeOnActivityWindowRetiresOnHostLossAndKeepsOneAccessibleValue()
    {
        using var f = new Fixture();
        using var form = new Form();
        var status = form.Controls.Add(new Marquee
        {
            Bounds = new(0, 0, 120, 40), Text = "Platform four • Regional departure at 10:45", Speed = 100
        });
        int Active() => AnimationScheduler.Default.GetDiagnostics().ActiveAnimationCount;
        Assert.Equal(0, Active());
        form.Show();
        var window = Assert.IsType<AndroidWindowImpl>(form.window);
        f.Host.Geometry(window, new(320, 240), 2);
        Assert.Equal(240, status.ScaledWidth);
        var previous = ThemeManager.Current.ActiveTheme!;
        var scale = ThemeManager.Current.ActiveSnapshot!.TextScale;
        try
        {
            var preferences = AndroidAccessibilityPreferences.Create(true, 1.5f, 0, true);
            Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Dark,
                new ThemeApplyOptions { TextScale = preferences.TextScale!.Value }).Success);
            Assert.Equal(21, status.CurrentStyle.GetFontSize());
            Assert.Equal(1, Active());
            var host = Assert.IsAssignableFrom<IPlatformAccessibilityHost>(window.InputRoot);
            using var session = new AndroidAccessibilitySession(host);
            session.Attach();
            var node = host.AccessibilityRoot!.GetChild(0)!;
            int id = session.Register(node);
            Assert.Equal(status.Text, node.Value);
            session.DrainEvents();
            int paints = 0;
            status.Invalidated += (_, _) => paints++;
            for (int i = 0; i < 80; i++) f.Loop.Advance();
            Assert.True(paints > 1);
            Assert.Empty(session.DrainEvents());
            f.Platform.Detach(f.Host, f.Generation);
            Assert.False(window.Attached);
            Assert.Equal(0, Active());
            var replacement = new Host();
            f.Platform.Attach(replacement);
            replacement.Geometry(window, new(320, 240), 2);
            replacement.Activate(window);
            Assert.Equal(1, Active());
            Assert.True(session.Perform(id, AndroidAccessibilityMapper.ActionFocus, null, true));
            Assert.Equal(0, Active());
            var input = (IWindowSurfaceInput)window.InputRoot!;
            float translation = 0;
            status.Content = new MarqueeContent(new(240, 40), canvas => translation = canvas.TotalMatrix.TransX);
            input.Pointer(3, WindowSurfacePointerAction.Down, new(100, 12));
            input.Pointer(3, WindowSurfacePointerAction.Move, new(40, 12));
            input.Pointer(3, WindowSurfacePointerAction.Up, new(40, 12));
            using var bitmap = new SKBitmap(240, 80);
            using var canvas = new SKCanvas(bitmap);
            status.RaisePaint(new PaintEventArgs(bitmap.Info, canvas, 2));
            Assert.Equal(-120f, translation);
            Assert.Same(node, session.Find(id));
            Assert.Equal(status.Text, node.Value);
            form.Close();
            Assert.Equal(0, Active());
        }
        finally
        {
            Assert.True(ThemeManager.Current.Apply(previous, new ThemeApplyOptions { TextScale = scale }).Success);
        }
    }
}
