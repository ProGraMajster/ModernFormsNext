using ControlGallery.Panels;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class TableTrackGalleryTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(1.75)]
    [InlineData(2)]
    [InlineData(2.25)]
    public void MountedGalleryRendersCappedCellsAndMirrorsOnClick(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        using var table = new TableLayoutPanelPanel();
        using var window = host.Show(table, new TestViewport(600, 400, scale));
        Assert.Equal(new[] { 220, 380 }, table.GetColumnWidths());
        Assert.Equal(80, table.GetRowHeights()[0]);
        var first = Assert.IsType<Panel>(table.GetControlFromPosition(0, 0));
        Assert.Equal(208, first.Width);
        var toggle = Assert.Single(first.Controls.OfType<Button>());
        using var image = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.LightPink, image.GetPixel((int)(230 * scale), (int)(15 * scale)));
        window.Input.Click(toggle);
        host.LayoutUntilStable();
        Assert.Equal(RightToLeft.Yes, table.RightToLeft);
        Assert.Equal(389, first.Left);
        using var mirrored = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.LightPink, mirrored.GetPixel((int)(15 * scale), (int)(15 * scale)));
        window.Resize(320, 250);
        host.LayoutUntilStable();
        Assert.Equal(new[] { 160, 160 }, table.GetColumnWidths());
        Assert.Equal(60, table.GetRowHeights()[0]);
        Assert.Same(table.GetControlFromPosition(0, 4), table.GetControlFromPosition(1, 4));
    }
}
