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

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public void NonbindingLimitPreservesOtherAxisIncludingLegacyExpansion(bool columns, bool mixed)
    {
        using var host = ModernFormsTestHost.Create();
        using var plain = MakeTable();
        using var limited = MakeTable();
        using var left = host.Show(plain, 400, 220);
        using var right = host.Show(limited, 400, 220);
        if (columns) limited.ColumnStyles[0].MinWidth = 1;
        else limited.RowStyles[0].MinHeight = 1;
        foreach (int width in new[] { 400, 240, 320 })
        {
            left.Resize(width, 220);
            right.Resize(width, 220);
            host.LayoutUntilStable();
            // Verify that the control experiment kept the opposite geometry fixed.
            Assert.Equal(plain.GetColumnWidths(), limited.GetColumnWidths());
            Assert.Equal(plain.GetRowHeights(), limited.GetRowHeights());
            Assert.Equal(plain.Controls.Cast<Control>().Select(c => c.Bounds),
                limited.Controls.Cast<Control>().Select(c => c.Bounds));
            if (columns) Assert.Equal(plain.PreferredSize.Height, limited.PreferredSize.Height);
            else Assert.Equal(plain.PreferredSize.Width, limited.PreferredSize.Width);
        }

        TableLayoutPanel MakeTable()
        {
            var table = new TableLayoutPanel { ColumnCount = mixed ? 3 : 1, RowCount = mixed ? 3 : 1 };
            table.ColumnStyles.Add(new ColumnStyle(!mixed && columns ? SizeType.Percent : SizeType.Absolute, 70));
            table.RowStyles.Add(new RowStyle(!mixed && !columns ? SizeType.Percent : SizeType.Absolute, 42));
            table.Controls.Add(new Panel { Dock = DockStyle.Fill, Margin = new Padding(2) }, 0, 0);
            if (mixed)
            {
                table.ColumnStyles.Add(new ColumnStyle());
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 1));
                table.RowStyles.Add(new RowStyle());
                table.RowStyles.Add(new RowStyle(SizeType.Percent, 1));
                table.Controls.Add(new Control { Size = new(106, 30), Margin = Padding.Empty }, 1, 1);
                var label = new Wrap { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(3) };
                table.Controls.Add(label, 1, 2);
                table.SetColumnSpan(label, 2);
            }
            return table;
        }
    }

    private sealed class Wrap : Control
    {
        public override System.Drawing.Size GetPreferredSize(System.Drawing.Size proposedSize)
            => new(100, proposedSize.Width is > 0 and < 200 ? 48 : 24);
    }
}
