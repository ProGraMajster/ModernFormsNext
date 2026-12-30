using System.Drawing;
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
    private static readonly (string Text, int[] Ltr, int[] Rtl)[] References =
    {
        (European,
            [0,1,2,3,4,5,6,7,8,14,15,13,12,11,10,9,16,17,18,19,20,21,22,23,24],
            [19,20,21,22,23,24,18,17,16,14,15,13,12,11,10,9,8,7,6,0,1,2,3,4,5]),
        (ArabicIndic,
            [0,1,2,3,4,5,6,7,8,9,10,11,12,33,32,31,30,29,28,27,26,25,24,23,20,21,22,19,18,17,16,15,14,13],
            [33,32,31,30,29,28,27,26,25,24,23,20,21,22,19,18,17,16,15,14,13,12,11,10,0,1,2,3,4,5,6,7,8,9])
    };

    public static IEnumerable<object[]> Paragraphs =>
        References.Select(r => new object[] { r.Text, r.Ltr, r.Rtl });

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

    private static (int Index, float Center, float Width)[] MeasureCells(TextBlock block) =>
        block.FontRuns.SelectMany(run => Enumerable.Range(run.Start, run.Length).Select(i =>
        {
            float a = run.GetXCoordOfCodePointIndex(i);
            float b = run.GetXCoordOfCodePointIndex(i + 1);
            return (Index: i, Center: (a + b) / 2, Width: Math.Abs(a - b));
        })).ToArray();

    private static void CheckPositions(TextBlock block, int[] expected, string text)
    {
        var cells = MeasureCells(block);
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

    public static IEnumerable<object[]> SelectionCases()
    {
        foreach (var reference in References)
            foreach (double scale in new[] { 1d, 1.5d, 2.25d })
                foreach (bool dark in new[] { false, true })
                    yield return [reference.Text, reference.Ltr, scale, dark];
    }

    [Theory]
    [MemberData(nameof(SelectionCases))]
    public void PointerAndKeyboardSelectEmbeddedDigits(string text, int[] order, double scale, bool dark)
    {
        using var host = ModernFormsTestHost.Create();
        ThemeManager.Current.Apply(dark ? BuiltInThemes.Dark : BuiltInThemes.Light);
        using var form = new Form();
        using var box = new TextBox { MultiLine = true, ReadOnly = true, Dock = DockStyle.Fill, Text = text };
        form.Controls.Add(box);
        var window = host.Show(form, new TestViewport(600, 140, scale));
        using var before = window.CaptureRenderedSnapshot();
        var probe = new Probe();
        var block = probe.Block(box);
        var widths = MeasureCells(block).ToDictionary(cell => cell.Index, cell => cell.Width);
        int start = text == European ? 14 : 20;
        int end = text == European ? 16 : 23;
        var origin = probe.Origin(box);
        float left = box.LogicalToDeviceUnits(form.DisplayRectangle.Left) + origin.X
            + order.Take(Array.IndexOf(order, start)).Sum(i => widths[i]);
        float right = left + Enumerable.Range(start, end - start).Sum(i => widths[i]);
        float y = box.LogicalToDeviceUnits(form.DisplayRectangle.Top) + origin.Y + block.Lines[0].Height / 2;
        Point InputPoint(float x) => new((int)Math.Round(x / scale), (int)Math.Round(y / scale));

        foreach (var (anchor, active) in new[] { (start, end), (end, start) })
        {
            box.SelectionStart = anchor;
            box.SelectionEnd = active;
            host.ProcessPendingWork();
            using var after = window.CaptureRenderedSnapshot();
            var columns = Enumerable.Range(0, before.PixelWidth).Where(x =>
                Enumerable.Range(0, before.PixelHeight).Any(row => before.GetPixel(x, row) != after.GetPixel(x, row))).ToArray();
            Assert.NotEmpty(columns);
            Assert.InRange(Math.Abs(columns.First() - left), 0, 2f);
            Assert.InRange(Math.Abs(columns.Last() - right), 0, 2f);
        }

        // Click the first interior digit boundary and extend through the focused control.
        window.Input.Click(InputPoint(left + widths[start]));
        Assert.Equal(start + 1, probe.Cursor(box));
        window.Input.PressKey(Keys.Shift | Keys.Left);
        Assert.Equal((start + 1, start), (box.SelectionStart, box.SelectionEnd));
        Assert.Equal(start, probe.Cursor(box));

        // Stay inside the digit cells to avoid ambiguous caret affinities at bidi edges.
        var first = InputPoint(left + widths[start] / 4);
        var last = InputPoint(right - widths[end - 1] / 4);
        foreach (bool forward in new[] { true, false })
        {
            var from = forward ? first : last;
            var to = forward ? last : first;
            window.Input.PointerDown(from);
            window.Input.Move(to);
            window.Input.PointerUp(to);
            Assert.Equal(forward ? (start, end) : (end, start), (box.SelectionStart, box.SelectionEnd));
            Assert.Equal(forward ? end : start, probe.Cursor(box));
            Assert.Equal(text, box.Text);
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
        public Point Origin(TextBox box) => GetTextOrigin(box);
        public int Cursor(TextBox box) => GetCursorIndex(box);
    }
}
