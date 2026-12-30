using ModernFormsNext.Renderers;
using Topten.RichTextKit;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class TextBoxBidiTests
{
    private const string European = "MTD 12 | שלום 34 | OK (1)";
    private const string ArabicIndic = "Zażółć 123 | שלום | ٤٥٦ | عالم (1)";

    // FriBidi 1.0.16 fribidi_log2vis visual-to-logical maps. Both paragraphs
    // start with strong Latin text, so Auto has the same reference as LTR.
    public static TheoryData<string, int[], int[]> Paragraphs => new()
    {
        { European,
            [0,1,2,3,4,5,6,7,8,14,15,13,12,11,10,9,16,17,18,19,20,21,22,23,24],
            [19,20,21,22,23,24,18,17,16,14,15,13,12,11,10,9,8,7,6,0,1,2,3,4,5] },
        { ArabicIndic,
            [0,1,2,3,4,5,6,7,8,9,10,11,12,33,32,31,30,29,28,27,26,25,24,23,20,21,22,19,18,17,16,15,14,13],
            [33,32,31,30,29,28,27,26,25,24,23,20,21,22,19,18,17,16,15,14,13,12,11,10,0,1,2,3,4,5,6,7,8,9] }
    };

    [Theory]
    [MemberData(nameof(Paragraphs))]
    public void EmbeddedNumbersFollowParagraphLevels(string text, int[] ltr, int[] rtl)
    {
        using var host = ModernFormsTestHost.Create();
        using var form = new Form();
        using var box = new TextBox { MultiLine = true, ReadOnly = true, Dock = DockStyle.Fill };
        form.Controls.Add(box);
        var window = host.Show(form, 800, 600);
        box.Text = text;
        host.ProcessPendingWork();
        using var frame = window.CaptureRenderedSnapshot();
        var block = new Probe().Block(box);
        Assert.Equal(TextDirection.Auto, block.BaseDirection);
        foreach (var direction in new[] { TextDirection.Auto, TextDirection.LTR, TextDirection.RTL })
        {
            var expected = direction == TextDirection.RTL ? rtl : ltr;
            var raw = new TextBlock { BaseDirection = direction, MaxWidth = 780 };
            raw.AddText(text, CreateStyle());
            CheckPositions(raw, expected, text);
            // Exercise explicit directions on the same block the renderer uses.
            if (direction != TextDirection.Auto)
                block.BaseDirection = direction;
            CheckPositions(block, expected, text);
        }
        Assert.Equal(text, box.Text);
    }

    private static void CheckPositions(TextBlock block, int[] expected, string text)
    {
        var cells = block.FontRuns.SelectMany(run => Enumerable.Range(run.Start, run.Length).Select(i =>
        {
            float a = run.GetXCoordOfCodePointIndex(i);
            float b = run.GetXCoordOfCodePointIndex(i + 1);
            return (Index: i, Center: (a + b) / 2, Width: Math.Abs(a - b));
        })).ToArray();
        Assert.Equal(expected, cells.OrderBy(cell => cell.Center).Select(cell => cell.Index));

        // Use measured advances in reference order, independent of run placement.
        // Probe interior boundaries where there is only one visual caret.
        var widths = cells.ToDictionary(cell => cell.Index, cell => cell.Width);
        int[] boundaries = text == European ? [10, 11, 12, 15] : [14, 15, 16, 21, 22];
        foreach (int index in boundaries)
        {
            int slot = Array.IndexOf(expected, index);
            bool backwards = expected[slot + 1] == index - 1;
            float x = block.FontRuns.Min(run => run.XCoord) + expected.Take(slot + (backwards ? 1 : 0)).Sum(i => widths[i]);
            var caret = block.GetCaretInfo(new CaretPosition(index));
            Assert.InRange(Math.Abs(caret.CaretXCoord - x), 0, 0.05f);
            Assert.Equal(index, block.HitTest(x, caret.CaretRectangle.MidY).ClosestCodePointIndex);
        }
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(1.5, false)]
    [InlineData(1.5, true)]
    [InlineData(2.25, false)]
    [InlineData(2.25, true)]
    public void EmbeddedNumberSelectionPaintsLeftOfHebrew(double scale, bool dark)
    {
        using var host = ModernFormsTestHost.Create();
        ThemeManager.Current.Apply(dark ? BuiltInThemes.Dark : BuiltInThemes.Light);
        using var form = new Form();
        using var box = new TextBox { MultiLine = true, ReadOnly = true, Dock = DockStyle.Fill, Text = European };
        form.Controls.Add(box);
        var window = host.Show(form, new TestViewport(600, 140, scale));
        using var before = window.CaptureRenderedSnapshot();
        var probe = new Probe();
        var block = probe.Block(box);
        var prefix = block.FontRuns.Single(r => r.Start < 9 && r.End >= 9);
        var digits = block.FontRuns.Single(r => r.Start <= 14 && r.End >= 16);
        float left = box.LogicalToDeviceUnits(form.DisplayRectangle.Left) + probe.OriginX(box) + prefix.GetXCoordOfCodePointIndex(9);
        float right = left + digits.GetXCoordOfCodePointIndex(16) - digits.GetXCoordOfCodePointIndex(14);
        foreach (var (start, end) in new[] { (14, 16), (16, 14) })
        {
            box.SelectionStart = start;
            box.SelectionEnd = end;
            host.ProcessPendingWork();
            using var after = window.CaptureRenderedSnapshot();
            var columns = Enumerable.Range(0, before.PixelWidth).Where(x =>
                Enumerable.Range(0, before.PixelHeight).Any(y => before.GetPixel(x, y) != after.GetPixel(x, y))).ToArray();
            Assert.NotEmpty(columns);
            Assert.InRange(Math.Abs(columns.First() - left), 0, 2f);
            Assert.InRange(Math.Abs(columns.Last() - right), 0, 2f);
            Assert.Equal(European, box.Text);
        }
    }

    [Fact]
    public void EmbeddedNumbersReorderWithinWrappedLines()
    {
        using var host = ModernFormsTestHost.Create();
        const string text = "A אב 12 B אב 34 C אב 56 D";
        using var box = new TextBox { MultiLine = true, ReadOnly = true, Text = text };
        var window = host.Show(box, 800, 240);
        var block = new Probe().Block(box);
        window.Resize((int)(block.MeasuredWidth * 0.55), 240);
        using var frame = window.CaptureRenderedSnapshot();
        block = new Probe().Block(box);
        Assert.True(block.LineCount >= 2);
        foreach (int start in new[] { 2, 18 })
        {
            var hebrew = block.FontRuns.Single(run => run.Start <= start && run.End > start);
            var digits = block.FontRuns.Single(run => run.Start <= start + 3 && run.End > start + 3);
            Assert.Same(hebrew.Line, digits.Line);
            Assert.True(digits.XCoord < hebrew.XCoord);
        }
        Assert.Equal(text, box.Text);
    }

    private static Style CreateStyle() => new() { FontFamily = "Consolas", FontSize = 14 };

    private sealed class Probe : TextBoxRenderer
    {
        public TextBlock Block(TextBox box) => GetTextBlock(box);
        public int OriginX(TextBox box) => GetTextOrigin(box).X;
    }
}
