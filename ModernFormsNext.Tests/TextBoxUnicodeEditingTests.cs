using System.Globalization;
using System.Text;
using Topten.RichTextKit;
using Xunit;

namespace ModernFormsNext.Tests;

public sealed class TextBoxUnicodeEditingTests
{
    [Theory]
    [InlineData(64)]
    [InlineData(99_999)]
    public void RepeatedBackspaceAllocatesOnlyTheEditedStringsAndBoundedOverhead(int caret)
    {
        const int size = 100_000;
        const int edits = 8;
        using var box = new TextBox { Text = new string('a', size) };
        box.document.SetImeSelection(caret, caret);
        Assert.True(box.document.DeleteText(false, false));

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < edits; i++)
            box.document.DeleteText(false, false);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(size - edits - 1, box.Text.Length);
        Assert.Equal(caret - edits - 1, box.document.CursorIndex);
        // Allow one immutable UTF-16 copy and generous fixed overhead for each edit.
        // A second document-sized structure would exceed this even on the first edit.
        Assert.InRange(allocated, 0, edits * (size * sizeof(char) + 4096L));
    }

    [Fact]
    public void BackspaceMatchesFullDocumentSegmentationAtEveryScalarBoundary()
    {
        const string text = "ab\u0600AE\u0301👋🏽👩🏿‍🚀🇵🇱🇫🇷🇦\r\n\r각क्ष你ab\u0301\u0302Z";
        var starts = StringInfo.ParseCombiningCharacters(text);
        using var box = new TextBox { MultiLine = true };
        int caret = 0;
        foreach (Rune rune in text.EnumerateRunes()) {
            caret += rune.Utf16SequenceLength;
            int expected = starts.Last(index => index < caret);
            box.Text = text;
            box.document.SetImeSelection(caret, caret);

            Assert.True(box.document.DeleteText(false, false));

            Assert.Equal(text.Remove(expected, caret - expected), box.Text);
            Assert.Equal(expected, box.document.CursorIndex);
        }
    }

    [Fact]
    public void BackspaceKeepsUnboundedContextForMarksJoinersAndRegionalIndicatorParity()
    {
        string marks = "e" + new string('\u0301', 4096);
        string joined = string.Concat(Enumerable.Repeat("👩‍", 512)) + "🚀";
        string flags = string.Concat(Enumerable.Repeat("🇵🇱", 513));
        foreach (string run in new[] { marks, joined, flags, flags + "🇦" }) {
            string text = "ab" + run + "Z";
            int caret = text.Length - 1;
            int expected = StringInfo.ParseCombiningCharacters(text).Last(index => index < caret);
            Assert.Equal(expected, TextBoxDocument.PreviousTextElementStart(text, caret));
        }
    }

    [Fact]
    public void KeyboardBackspaceRemovesSuccessiveClustersAndStopsAtTheBeginning()
    {
        using var box = new TextBox { MultiLine = true, Text = "e\u0301👋🏽👩‍🚀🇵🇱\r\nZ" };
        int caret = box.Text.Length - 1;
        box.document.SetImeSelection(caret, caret);
        var changes = new List<string>();
        box.TextChanged += (_, _) => changes.Add(box.Text);

        for (int i = 0; i < 6; i++)
            box.RaiseKeyDown(new KeyEventArgs(Keys.Back));

        Assert.Equal(new[] { "e\u0301👋🏽👩‍🚀🇵🇱Z", "e\u0301👋🏽👩‍🚀Z", "e\u0301👋🏽Z", "e\u0301Z", "Z" }, changes);
        Assert.Equal(0, box.document.CursorIndex);
    }

    [Fact]
    public void MarkdownBackspaceIsOneUndoableEdit()
    {
        using var editor = new MarkdownEditor { Markdown = "Ae\u0301Z" };
        editor.Select(3, 0);
        editor.EditorSurface.RaiseKeyDown(new KeyEventArgs(Keys.Back));
        Assert.Equal("AZ", editor.Markdown);
        Assert.Equal(1, editor.SelectionStart);
        editor.Undo();
        Assert.Equal("Ae\u0301Z", editor.Markdown);
        Assert.Equal(3, editor.SelectionStart);
        Assert.False(editor.CanUndo);
    }

    [Fact]
    public void LayoutIndexesRoundTripToUtf16AfterSupplementaryText()
    {
        const string text = "emoji 👋🏽 and composition: 你妇";
        var textBox = new TextBox { Width = 600, Height = 40, Text = text };
        var utf16Index = text.IndexOf('你');
        var expectedCodePointIndex = text[..utf16Index].EnumerateRunes().Count();

        var codePointIndex = textBox.document.GetLayoutCodePointIndex(utf16Index);

        Assert.Equal(expectedCodePointIndex, codePointIndex);
        Assert.Equal(utf16Index, textBox.document.GetUtf16IndexFromLayoutCodePointIndex(codePointIndex));
    }

    [Fact]
    public void CrLfLayoutIndexMapsWholePairToUtf16Boundary()
    {
        const string text = "a\r\nb";
        var textBox = new TextBox { Width = 200, Height = 80, MultiLine = true, Text = text };

        Assert.Equal(2, textBox.document.GetLayoutCodePointIndex(3));
        Assert.Equal(3, textBox.document.GetUtf16IndexFromLayoutCodePointIndex(2));
    }

    [Fact]
    public void ArrowNavigationTreatsCrLfAsSingleCaretStep()
    {
        const string text = "a\r\nb";
        var textBox = new TextBox { Width = 200, Height = 80, MultiLine = true, Text = text };
        textBox.document.SetImeSelection(3, 3);

        Assert.True(textBox.document.MoveCursor(ArrowDirection.Left, select: false, wholeWord: false, end: false));
        Assert.Equal(1, textBox.document.CursorIndex);
        Assert.True(textBox.document.MoveCursor(ArrowDirection.Right, select: false, wholeWord: false, end: false));
        Assert.Equal(3, textBox.document.CursorIndex);
    }

    [Fact]
    public void HitTestingAfterEmojiReturnsUtf16Index()
    {
        const string text = "emoji 👋🏽 and composition: 你妇";
        var textBox = new TextBox { Width = 600, Height = 40, Text = text };
        var expectedUtf16Index = text.IndexOf('你');
        var codePointIndex = textBox.document.GetLayoutCodePointIndex(expectedUtf16Index);
        var block = textBox.document.GetTextBlock();
        var caret = block.GetCaretInfo(new CaretPosition(codePointIndex));

        var actualUtf16Index = textBox.document.GetUtf16IndexFromPosition(
            (int)MathF.Round(caret.CaretXCoord),
            (int)MathF.Round(caret.CaretRectangle.MidY));

        Assert.Equal(expectedUtf16Index, actualUtf16Index);
    }

    [Fact]
    public void SelectionAfterEmojiPaintsAndDeletesOnlyChineseCharacter()
    {
        const string text = "👋🏽你妇";
        var textBox = new TextBox { Width = 300, Height = 40, Text = text };
        var selectionStart = text.IndexOf('你');
        textBox.document.SetImeSelection(selectionStart, selectionStart + 1);

        var layoutSelection = textBox.document.GetTextSelection();

        Assert.Equal(2, layoutSelection.Start);
        Assert.Equal(3, layoutSelection.End);
        Assert.True(textBox.document.DeleteSelection());
        Assert.Equal("👋🏽妇", textBox.Text);
    }

    [Fact]
    public void ReverseSelectionAfterEmojiIsNormalizedForPaintingAndDeletion()
    {
        const string text = "👋🏽你妇";
        var textBox = new TextBox { Width = 300, Height = 40, Text = text };
        var selectionStart = text.IndexOf('你');
        textBox.document.SetImeSelection(text.Length, selectionStart);

        var layoutSelection = textBox.document.GetTextSelection();

        Assert.Equal(2, layoutSelection.Start);
        Assert.Equal(4, layoutSelection.End);
        Assert.True(textBox.document.DeleteSelection());
        Assert.Equal("👋🏽", textBox.Text);
    }

    [Fact]
    public void ArrowNavigationUsesCaretBoundariesInsteadOfUtf16AsListIndex()
    {
        const string text = "A👋🏽你妇";
        var textBox = new TextBox { Width = 300, Height = 40, Text = text };
        textBox.document.SetImeSelection(text.Length, text.Length);

        Assert.True(textBox.document.MoveCursor(ArrowDirection.Left, select: false, wholeWord: false, end: false));
        Assert.Equal(text.IndexOf('妇'), textBox.document.CursorIndex);

        Assert.True(textBox.document.DeleteText(forward: false, wholeWord: false));
        Assert.Equal("A👋🏽妇", textBox.Text);
    }

    [Fact]
    public void ControlEndConvertsTheLastLayoutIndexBackToUtf16()
    {
        const string text = "A👋🏽你妇";
        var textBox = new TextBox { Width = 300, Height = 40, Text = text };

        Assert.True(textBox.document.MoveCursor(
            ArrowDirection.Right,
            select: false,
            wholeWord: true,
            end: true));

        Assert.Equal(text.Length, textBox.document.CursorIndex);
    }

    [Theory]
    [InlineData("AńB", 2)]
    [InlineData("An\u0301B", 3)]
    public void BackspaceDeletesOnlyThePolishGrapheme(string text, int caret)
    {
        var textBox = new TextBox { Width = 200, Height = 40, Text = text };
        textBox.document.SetImeSelection(caret, caret);

        Assert.True(textBox.document.DeleteText(forward: false, wholeWord: false));

        Assert.Equal("AB", textBox.Text);
    }

    [Fact]
    public void PasswordLayoutPreservesOneMaskGlyphPerUtf16Unit()
    {
        var textBox = new TextBox
        {
            Width = 200,
            Height = 40,
            Text = "👋",
            PasswordCharacter = '*'
        };

        Assert.Equal(2, textBox.document.GetLayoutCodePointIndex(textBox.Text.Length));
        Assert.Equal(2, textBox.document.GetUtf16IndexFromLayoutCodePointIndex(2));
    }
}
