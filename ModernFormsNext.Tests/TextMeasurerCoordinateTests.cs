using System.Drawing;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Tests;

public sealed class TextMeasurerCoordinateTests : IDisposable
{
    private readonly SKTypeface font = SKTypeface.FromFamilyName("Segoe UI");

    private const int FontSize = 20;
    private const string Lines = "ABCDE\nVWXYZ";
    private static readonly Rectangle Field = new(37, 40, 320, 180);

    public void Dispose() => font.Dispose();

    [Theory]
    [InlineData(ContentAlignment.TopLeft)]
    [InlineData(ContentAlignment.MiddleCenter)]
    [InlineData(ContentAlignment.BottomRight)]
    public void MovingBoundsTranslatesEachCaretExactlyOnce(ContentAlignment alignment)
    {
        var original = new Rectangle(Point.Empty, Field.Size);
        foreach (int index in new[] { 0, 2, 7, 9, Lines.Length })
        {
            var expected = Caret(Lines, original, original.Size, alignment, index);
            Assert.True(expected.Height > 0);
            foreach (var shift in new[] { Field.Location, new Point(-31, -23) })
            {
                var moved = new Rectangle(shift, original.Size);
                var translated = expected;
                translated.Offset(shift);
                Assert.Equal(translated, Caret(Lines, moved, moved.Size, alignment, index));
            }
        }
    }

    [Theory]
    [InlineData(ContentAlignment.TopCenter)]
    [InlineData(ContentAlignment.TopLeft)]
    [InlineData(ContentAlignment.TopRight)]
    [InlineData(ContentAlignment.MiddleLeft)]
    [InlineData(ContentAlignment.MiddleCenter)]
    [InlineData(ContentAlignment.MiddleRight)]
    [InlineData(ContentAlignment.BottomLeft)]
    [InlineData(ContentAlignment.BottomCenter)]
    [InlineData(ContentAlignment.BottomRight)]
    public void MultipleLinesRoundTripInClientCoordinates(ContentAlignment alignment)
    {
        Assert.True(Caret(Lines, Field, Field.Size, alignment, 7).Top >
                    Caret(Lines, Field, Field.Size, alignment, 1).Top);
        foreach (int index in new[] { 1, 3, 7, 9 })
            AssertRoundTrip(Lines, Field, Field.Size, alignment, index);
    }

    [Fact]
    public void NarrowerMaximumWrapsEvenWhenBoundsHaveRoom()
    {
        const string text = "MMMM MMMM MMMM";
        int width = (int)Math.Ceiling(TextMeasurer.MeasureText("MMMM ", font, FontSize).Width) + 2;
        var narrow = new Size(width, int.MaxValue);
        var bounds = new Rectangle(Point.Empty, new Size(600, 240));
        var natural = AssertRoundTrip(text, bounds, TextMeasurer.MaxSize, ContentAlignment.TopLeft, 11);
        var wrapped = AssertRoundTrip(text, bounds, narrow, ContentAlignment.TopLeft, 11);
        Assert.True(wrapped.Top > natural.Top);
        Assert.Equal(bounds.Top, natural.Top);
    }

    [Fact]
    public void HorizontalAlignmentUsesShapingWidthEvenOutsideBounds()
    {
        var small = new Rectangle(20, 30, 60, 100);
        var right = AssertRoundTrip("ABCD", small, Field.Size, ContentAlignment.TopRight, 2);
        Assert.True(right.X > small.Right);
        var unlimited = AssertRoundTrip("ABCD", small, TextMeasurer.MaxSize, ContentAlignment.TopRight, 2);
        Assert.InRange(unlimited.X, small.Left, small.Right);
    }

    [Fact]
    public void ZeroHeightRemovesLinesWhileUnlimitedHeightRetainsThem()
    {
        var flat = new Size(Field.Width, 0);
        var point = new Point(Field.Left + 20, Field.Bottom);
        Assert.Equal(Rectangle.Empty, Caret(Lines, Field, flat, ContentAlignment.TopLeft, 7));
        var hit = TextMeasurer.HitTest(Lines, Field, font, FontSize, flat, ContentAlignment.TopLeft, point);
        Assert.Equal(0, hit.ClosestCodePointIndex);

        var unlimited = new Size(Field.Width, int.MaxValue);
        var second = AssertRoundTrip(Lines, Field, unlimited, ContentAlignment.TopLeft, 7);
        Assert.True(second.Y > Field.Top);
    }

    [Fact]
    public void ZeroWidthIsAFiniteWrappingConstraint()
    {
        var maximum = new Size(0, int.MaxValue);
        var wrapped = AssertRoundTrip("ABCD", Field, maximum, ContentAlignment.TopLeft, 2);
        Assert.True(wrapped.Top > Field.Top);
    }

    [Fact]
    public void MissingArgumentsHaveExplicitContracts()
    {
        Assert.Throws<ArgumentNullException>(() => TextMeasurer.GetCursorLocation(Lines, Field,
            null!, FontSize, Field.Size, ContentAlignment.TopLeft, 0));
        Assert.Throws<ArgumentNullException>(() => TextMeasurer.HitTest(Lines, Field,
            null!, FontSize, Field.Size, ContentAlignment.TopLeft, Field.Location));
        Assert.Throws<ArgumentNullException>(() => TextMeasurer.HitTest(null!, Field,
            font, FontSize, Field.Size, ContentAlignment.TopLeft, Field.Location));
    }

    [Fact]
    public void EmptyTextKeepsItsFallbackCaretAtTheFieldOrigin()
    {
        var empty = Caret("", Field, Field.Size, ContentAlignment.TopLeft, 0);
        Assert.Equal(empty, Caret(null!, Field, Field.Size, ContentAlignment.TopLeft, 0));
        Assert.Equal(Field.Location, empty.Location);
        Assert.True(empty.Height > 0);
    }

    [Fact]
    public void SingleLineOverflowPreservesNaturalAdvancesAndDoesNotWrap()
    {
        var narrow = new Size(10, Field.Height);
        const string text = "MMMMMMMM";
        var actual = AssertRoundTrip(text, Field, narrow, ContentAlignment.BottomRight, 6, 1);
        var expected = AssertRoundTrip(text, Field, TextMeasurer.MaxSize, ContentAlignment.BottomRight, 6, 1);
        Assert.Equal(expected, actual);
        Assert.True(actual.X > Field.X + narrow.Width);
    }

    [Fact]
    public void OriginAlignedSingleLineKeepsItsStartEndAndInvalidIndexBehavior()
    {
        var bounds = new Rectangle(Point.Empty, Field.Size);
        const string text = "ABCD";
        var first = AssertRoundTrip(text, bounds, bounds.Size, ContentAlignment.TopLeft, 0);
        var last = AssertRoundTrip(text, bounds, bounds.Size, ContentAlignment.TopLeft, text.Length);
        Assert.Equal(Point.Empty, first.Location);
        Assert.True(last.Left > first.Left);
        Assert.Equal(Rectangle.Empty, Caret(text, bounds, bounds.Size, ContentAlignment.TopLeft, -1));
        Assert.Equal(Rectangle.Empty, Caret(text, bounds, bounds.Size, ContentAlignment.TopLeft, text.Length + 1));
    }

    [Theory]
    [InlineData("אבגד", 2)]
    [InlineData("    ", 3)]
    [InlineData("😀ABC", 2)]
    public void DistinctCodePointStopsSurviveAlignment(string text, int index) =>
        AssertRoundTrip(text, Field, Field.Size, ContentAlignment.MiddleRight, index);

    private Rectangle Caret(string text, Rectangle bounds, Size maximum, ContentAlignment alignment, int index,
        int? maxLines = null) =>
        TextMeasurer.GetCursorLocation(text, bounds, font, FontSize, maximum, alignment, index, maxLines);

    private Rectangle AssertRoundTrip(string text, Rectangle bounds, Size maximum,
        ContentAlignment alignment, int index, int? maxLines = null)
    {
        var caret = Caret(text, bounds, maximum, alignment, index, maxLines);
        Assert.True(caret.Height > 0);
        var top = TextMeasurer.HitTest(text, bounds, font, FontSize, maximum, alignment, caret.Location, maxLines);
        Assert.Equal(index, top.ClosestCodePointIndex);
        var point = new Point(caret.Left, caret.Top + caret.Height / 2);
        var hit = TextMeasurer.HitTest(text, bounds, font, FontSize, maximum, alignment, point, maxLines);
        Assert.Equal(index, hit.ClosestCodePointIndex);
        return caret;
    }
}
