using ModernFormsNext.WindowKit;
using ModernFormsNext.WindowKit.Input.Platform;
using Topten.RichTextKit;
using Xunit;

namespace ModernFormsNext.Tests;

public sealed class TextBoxBidiTests
{
    [Theory]
    [InlineData(9, 16, "שלום 34")]
    [InlineData(16, 9, "שלום 34")]
    [InlineData(14, 16, "34")]
    [InlineData(16, 14, "34")]
    [InlineData(20, 23, "٤٥٦")]
    [InlineData(23, 20, "٤٥٦")]
    public void CopyPreservesLogicalOrder(int start, int end, string expected)
    {
        var clipboard = new ClipboardTestService.InMemoryClipboard();
        using var scope = AvaloniaGlobals.PushServiceForTesting<IClipboard>(clipboard);
        string text = expected == "٤٥٦" ? "Zażółć 123 | שלום | ٤٥٦ | عالم (1)" : "MTD 12 | שלום 34 | OK (1)";
        using var box = new TextBox { ReadOnly = true, MultiLine = true, Text = text };
        box.SelectionStart = start;
        box.SelectionEnd = end;
        box.Copy();
        Assert.Equal(expected, clipboard.Text);
        Assert.Equal(text, box.Text);
    }

    [Theory]
    [InlineData(TextDirection.LTR, "A אב 34 Z 12 B")]
    [InlineData(TextDirection.RTL, "A אב 34 Z 12 B")]
    public void DirectionalStyleActsAsAnIsolate(TextDirection direction, string text)
    {
        var block = new TextBlock();
        block.AddText("A ", new Style());
        block.AddText("אב 34 Z", new Style { TextDirection = direction });
        block.AddText(" 12 B", new Style());
        // FriBidi with LRI/RLI and PDI around the styled span, excluding the controls.
        int[] expected = direction == TextDirection.LTR
            ? [0, 1, 5, 6, 4, 3, 2, 7, 8, 9, 10, 11, 12, 13]
            : [0, 1, 8, 7, 5, 6, 4, 3, 2, 9, 10, 11, 12, 13];
        Assert.Equal(text.Select(c => (int)c), block.FontRuns.SelectMany(run => run.CodePoints.ToArray()));
        Assert.Equal(expected, block.FontRuns.OrderBy(r => r.XCoord).SelectMany(r => r.Clusters.ToArray()));
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r")]
    [InlineData("\u2029")]
    public void ParagraphsResolveNumbersIndependently(string separator)
    {
        var block = new TextBlock();
        block.AddText("A אב 34" + separator + "שלום 12 A", new Style());
        Assert.Equal(2, block.LineCount);
        var second = block.Lines[1].Runs.OrderBy(r => r.XCoord).SelectMany(r => r.Clusters.ToArray());
        Assert.Equal(new[] { 13, 14, 12, 11, 10, 9, 8, 15, 16 }, second);
    }

    [Fact]
    public void LayoutPreservesSupplementaryScalarsAndReplacesOnlyUnpairedSurrogates()
    {
        var block = new TextBlock();
        block.AddText("\U00020000\U000E0067\U000E007F\ud800A\udc00B", new Style());
        Assert.Equal(new[] { 0x20000, 0xE0067, 0xE007F, 0xFFFD, 65, 0xFFFD, 66 },
            block.FontRuns.SelectMany(run => run.CodePoints.ToArray()));
    }

    [Fact]
    public void JoinerKeepsHebrewInOneDirectionalSpan()
    {
        var block = new TextBlock();
        block.AddText("A אב\u200Dגד 34", new Style());
        var word = block.FontRuns.Where(r => r.Start < 7 && r.End > 2).ToArray();
        Assert.NotEmpty(word);
        Assert.All(word, run => Assert.Equal(TextDirection.RTL, run.Direction));
        Assert.Equal(0x200D, block.FontRuns.SelectMany(r => r.CodePoints.ToArray()).ElementAt(4));
    }
}
