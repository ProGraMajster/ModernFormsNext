using System.Drawing;
using ModernFormsNext.Documents;
using SkiaSharp;
using Topten.RichTextKit;
using Xunit;

namespace ModernFormsNext.Tests;

public sealed class TextDecorationTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.Epsilon)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(64.01)]
    public void InvalidWidthPreservesBothValues(double invalid)
    {
        using var label = new Label { UnderlineThickness = 1.5, StrikethroughThickness = 2 };
        Assert.Throws<ArgumentOutOfRangeException>(() => label.UnderlineThickness = invalid);
        Assert.Throws<ArgumentOutOfRangeException>(() => label.Style.StrikethroughThickness = invalid);
        Assert.Equal(1.5, label.Style.UnderlineThickness);
        Assert.Equal(2, label.StrikethroughThickness);
    }

    [Fact]
    public void CycleSafeCascadeResolvesEachScalarSeparately()
    {
        var parent = new ControlStyle(null) { UnderlineColor = SKColors.Red, StrikethroughThickness = 4 };
        var child = new ControlStyle(parent) { UnderlineThickness = 2 };
        parent.ParentStyle = child;
        var result = child.ResolveDecorations();
        Assert.Equal(SKColors.Red, result.UnderlineColor);
        Assert.Equal(2, result.UnderlineThickness);
        Assert.Equal(4, result.StrikethroughThickness);
        Assert.Null(result.StrikethroughColor);
    }

    [Theory]
    [InlineData("office e\u0301 漢字 👩‍💻")]
    [InlineData("עברית مرحبا بالعالم")]
    [InlineData("first line\nsecond line")]
    public void DefaultIsNativeAndCustomLinesPreserveGlyphInkAndSelection(string text)
    {
        using var label = new Label {
            Font = new Font("Segoe UI", 24, FontStyle.Underline | FontStyle.Strikeout),
            Text = text, ForeColor = SKColors.Black, LetterSpacing = 0.25, LineHeight = 1.2
        };
        var bounds = new Rectangle(10, 10, 230, 140);
        using var actual = Draw(label, bounds);
        using var reference = new SKBitmap(260, 165);
        reference.Erase(SKColors.Transparent);
        var native = new TextBlock { MaxWidth = bounds.Width, MaxHeight = bounds.Height, Alignment = TextAlignment.Left, EllipsisEnabled = false };
        native.AddText(text, new Style {
            FontFamily = label.CurrentStyle.GetFont().FamilyName, FontSize = 24, TextColor = SKColors.Black,
            LineHeight = 1.2f, LetterSpacing = 0.25f, Underline = UnderlineStyle.Solid, StrikeThrough = StrikeThroughStyle.Solid
        });
        using (var canvas = new SKCanvas(reference))
        {
            canvas.ClipRect(new SKRect(10, 10, 240, 150));
            native.Paint(canvas, new SKPoint(10, 10), new TextPaintOptions {
                Edging = SKFontEdging.SubpixelAntialias, Selection = new TextRange(0, 2), SelectionColor = SKColors.Yellow
            });
        }
        Assert.True(reference.Bytes.SequenceEqual(actual.Bytes));
        var size = label.GetPreferredSize(bounds.Size);
        label.UnderlineColor = SKColors.Red;
        label.StrikethroughColor = SKColors.Blue;
        label.UnderlineThickness = 3;
        label.StrikethroughThickness = 2;
        using var custom = Draw(label, bounds);
        Assert.Equal(size, label.GetPreferredSize(bounds.Size));
        Assert.Contains(SKColors.Red, custom.Pixels);
        Assert.Contains(SKColors.Blue, custom.Pixels);
        Assert.Contains(SKColors.Yellow, custom.Pixels);
        Assert.Contains(SKColors.Black, custom.Pixels);
        for (int y = 0; y < custom.Height; ++y)
        for (int x = 0; x < custom.Width; ++x)
        {
            var pixel = custom.GetPixel(x, y);
            if (!bounds.Contains(x, y)) Assert.Equal(0, pixel.Alpha);
            if (pixel == SKColors.Black) Assert.Equal(pixel, reference.GetPixel(x, y));
        }
    }

    [Fact]
    public void ResourceChangeAndResetReuseEditorLayoutAndRespectSelection()
    {
        using var editor = new TextBox { Text = "selected", Width = 240, Font = new Font("Segoe UI", 24, FontStyle.Underline) };
        var block = editor.document.GetTextBlock();
        editor.Resources["accent"] = SKColors.Red;
        editor.SetResourceReference(nameof(Control.UnderlineColor), "accent");
        Assert.Equal(SKColors.Red, editor.UnderlineColor);
        editor.Resources["accent"] = SKColors.Blue;
        Assert.Equal(SKColors.Blue, editor.UnderlineColor);
        editor.ClearResourceReference(nameof(Control.UnderlineColor));
        Assert.Null(editor.UnderlineColor);
        Assert.Same(block, editor.document.GetTextBlock());
        Assert.Equal("selected", editor.Text);
    }

    [Fact]
    public void WrappedDocumentLinkRetainsGeometryAndRestoresOriginalStyles()
    {
        using var viewer = new DocumentViewer {
            Width = 150, Height = 320,
            Document = new MarkdownParser().Parse("plain [one two three four five six seven eight nine ten](https://example.com) plain"),
            UnderlineColor = SKColors.Red, UnderlineThickness = 2
        };
        var layout = viewer.GetDocumentLayout();
        var block = Assert.Single(layout.Elements.OfType<DocumentTextLayoutElement>()).TextBlock;
        var runs = block.Lines.SelectMany(line => line.Runs).ToArray();
        var styles = runs.Select(r => r.Style).ToArray();
        using var image = new SKBitmap(160, 320);
        image.Erase(SKColors.Transparent);
        using var canvas = new SKCanvas(image);
        canvas.DrawTextBlock(block, Point.Empty, TextSelection.Empty, viewer);
        Assert.Single(layout.Links);
        Assert.True(block.Lines.Count > 1);
        Assert.Same(layout, viewer.GetDocumentLayout());
        for (int i = 0; i < runs.Length; i++) Assert.Same(styles[i], runs[i].Style);
        int painted = 0;
        foreach (var line in block.Lines)
        {
            var linked = line.Runs.Where(r => r.Style.Underline == UnderlineStyle.Solid && r.RunKind == FontRunKind.Normal).ToArray();
            if (linked.Length == 0) continue;
            int red = 0;
            for (int y = (int)Math.Ceiling(line.YCoord); y < line.YCoord + line.Height; y++)
            for (int x = 0; x < image.Width; x++)
                if (image.GetPixel(x, y) == SKColors.Red)
                {
                    Assert.Contains(linked, r => x >= r.XCoord - 1 && x < r.XCoord + r.Width + 1);
                    red++;
                }
            if (red > 0) painted++;
        }
        Assert.True(painted >= 2);
    }

    [Fact]
    public void BrushMaskKeepsExplicitLineColorAndPreviewUsesTheSharedPainter()
    {
        var gradient = new Drawing.LinearGradientBrush { StartPoint = new SKPoint(0, 0), EndPoint = new SKPoint(1, 0) };
        gradient.GradientStops.Add(new Drawing.GradientStop(SKColors.Blue, 0));
        gradient.GradientStops.Add(new Drawing.GradientStop(SKColors.Green, 1));
        using var label = new Label {
            Text = "Print preview", Font = new Font("Segoe UI", 26, FontStyle.Underline),
            TextBrush = gradient, UnderlineColor = SKColors.Red, UnderlineThickness = 3
        };
        using var document = new PrintDocument();
        document.PrintPage += (_, e) => e.Canvas.DrawTextLine(label.Text, new Rectangle(0, 0, 230, 90), label, ContentAlignment.TopLeft);
        using var page = Assert.Single(document.RenderPreviewPages());
        Assert.Contains(SKColors.Red, page.Bitmap.Pixels);
        Assert.Contains(page.Bitmap.Pixels, p => p.Blue > 120 && p.Red < 10);
        label.UnderlineColor = null;
        using var inherited = Assert.Single(document.RenderPreviewPages());
        Assert.DoesNotContain(SKColors.Red, inherited.Bitmap.Pixels);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\u200B")]
    public void EmptyAndZeroWidthTextHaveNoDecoration(string text)
    {
        using var label = new Label { Text = text, Font = new Font("Segoe UI", 24, FontStyle.Underline), UnderlineColor = SKColors.Red };
        using var bitmap = Draw(label, new Rectangle(0, 0, 130, 80));
        Assert.DoesNotContain(SKColors.Red, bitmap.Pixels);
    }

    [Fact]
    public void TrailingSpacesAndSyntheticEllipsisAreExcluded()
    {
        using var label = new Label {
            Font = new Font("Segoe UI", 25, FontStyle.Underline), UnderlineColor = SKColors.Red, UnderlineThickness = 2
        };
        int LastRed(string text, int width)
        {
            using var bitmap = new SKBitmap(320, 90);
            bitmap.Erase(SKColors.Transparent);
            using var canvas = new SKCanvas(bitmap);
            canvas.DrawTextLine(text, new Rectangle(0, 0, width, 80), label, ContentAlignment.TopLeft, ellipsis: true);
            return Enumerable.Range(0, 320).Last(x => Enumerable.Range(0, 90).Any(y => bitmap.GetPixel(x, y) == SKColors.Red));
        }
        Assert.Equal(LastRed("text", 310), LastRed("text     ", 310));
        Assert.InRange(LastRed("far too long for a small label", 110), 15, 102);
    }

    private static SKBitmap Draw(Control label, Rectangle bounds)
    {
        var bitmap = new SKBitmap(260, 165);
        bitmap.Erase(SKColors.Transparent);
        using var canvas = new SKCanvas(bitmap);
        canvas.DrawText(label.Text, bounds, label, ContentAlignment.TopLeft, 0, 2, SKColors.Yellow);
        return bitmap;
    }
}
