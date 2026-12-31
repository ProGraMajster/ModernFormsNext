using System.Drawing;
using System.Runtime.CompilerServices;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Drawing;
using SkiaSharp;
using Xunit;
using Rect = ModernFormsNext.WindowKit.Rect;

namespace ModernFormsNext.Testing.Tests;

public sealed class PipsPagerLifetimeTests
{
    [Theory]
    [InlineData("selection", 1d)]
    [InlineData("geometry", 2.25d)]
    [InlineData("move", 2.25d)]
    [InlineData("dispose", 1d)]
    [InlineData("replacement", 2.25d)]
    public void PresenterRedirectNeverDrawsHalfAnOldWindowAndRetainedDamageMatchesFullPaint(string mutation, double scale)
    {
        using var host = ModernFormsTestHost.Create();
        using var carousel = new CarouselView { ItemsSource = Enumerable.Range(0, 20).ToArray(), SelectedIndex = 8 };
        var root = new Panel();
        var pager = root.Controls.Add(new PipsPager { Carousel = carousel, Spacing = 0, Bounds = new(10, 10, 220, 44) });
        var window = host.Show(root, new TestViewport(440, 200, scale));
        window.LayoutUntilStable();
        using var surface = new HighDpiRegressionTests.PersistentSurface(window);
        surface.PaintFull();
        window.Backend.ConsumePendingInvalidations();
        var old = new SolidColorBrush(SKColors.Magenta);
        var current = new SolidColorBrush(SKColors.Green);
        int calls = 0;
        pager.IndicatorPresenter = (_, _) =>
        {
            if (++calls == 3)
            {
                switch (mutation)
                {
                    case "selection": pager.SelectedIndex = 15; break;
                    case "geometry": pager.MaxVisibleIndicators = 3; break;
                    case "move": pager.Location = new Point(110, 86); break;
                    case "dispose": pager.Dispose(); break;
                    case "replacement": carousel.ItemsSource = new[] { 20, 21, 22 }; break;
                }
            }
            return new(PipShape.Square, 16, calls <= 3 ? old : current);
        };

        var damage = Assert.IsType<Rect>(window.Backend.PendingInvalidationRegion);
        window.Backend.ConsumePendingInvalidations();
        surface.Paint(damage);
        Assert.Equal(3, calls);
        Assert.NotEqual(SKColors.Magenta, surface.Bitmap.GetPixel((int)(32 * scale), (int)(32 * scale)));
        if (mutation != "dispose")
        {
            surface.Paint(Assert.IsType<Rect>(window.Backend.PendingInvalidationRegion));
            Assert.True(calls > 3);
            Assert.Equal(SKColors.Green, surface.Bitmap.GetPixel((int)((pager.Left + 110) * scale), (int)((pager.Top + 22) * scale)));
        }
        var retained = surface.Bitmap.Bytes;
        root.Invalidate();
        if (mutation != "dispose") pager.Invalidate();
        surface.PaintFull();
        Assert.Equal(surface.Bitmap.Bytes, retained);
    }

    [Fact]
    public void RetainedBrushSourceAndPeerDoNotKeepDisposedPagerOrCallbackAlive()
    {
        using var source = new CarouselView { ItemsSource = new[] { 1, 2 } };
        var brush = new SolidColorBrush(SKColors.Blue);
        var (peer, owner, payload) = CreateDisposed(source, brush);
        source.MoveNext();
        brush.Color = SKColors.Red;
        for (int pass = 0; pass < 3; pass++) { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); }
        Assert.False(owner.IsAlive);
        Assert.False(payload.IsAlive);
        Assert.Null(peer.Parent);
        Assert.False(peer.PerformAction(AccessibleActions.Invoke));
        GC.KeepAlive(peer);
        GC.KeepAlive(brush);
        GC.KeepAlive(source);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (AccessibleObject Peer, WeakReference Owner, WeakReference Payload) CreateDisposed(
        CarouselView source, SolidColorBrush brush)
    {
        using var host = ModernFormsTestHost.Create();
        var payload = new SolidColorBrush(SKColors.Red);
        var pager = new PipsPager { Carousel = source, IndicatorBrush = brush, SelectedIndicatorBrush = brush,
            IndicatorPresenter = (_, _) => new(PipShape.Square, 10, payload) };
        var window = host.Show(pager, 400, 60);
        using var frame = window.CaptureRenderedSnapshot();
        var peer = pager.AccessibilityObject.GetChild(0)!;
        pager.Dispose();
        return (peer, new(pager), new(payload));
    }
}
