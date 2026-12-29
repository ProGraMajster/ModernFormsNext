using System.Collections;
using SkiaSharp;
using Xunit;
using Pair = System.Collections.Generic.KeyValuePair<string, SkiaSharp.SKBitmap>;

namespace ModernFormsNext.Testing.Tests;

public sealed class ImageCollectionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EnumerationReturnsStoredPairsInInsertionOrder(bool populated)
    {
        using var list = new ImageList();
        using var source = new SKBitmap(32, 32);
        IDictionary<string, SKBitmap> dictionary = list.Images;
        Pair[] expected = [];
        if (populated)
        {
            dictionary.Add("z", source);
            dictionary.Add("a", source);
            expected = [new("z", dictionary["z"]), new("a", dictionary["a"])];
        }

        List<Pair> actual = [];
        foreach (var pair in list.Images)
            actual.Add(pair);
        Assert.Equal(expected, actual);

        using var iterator = dictionary.GetEnumerator();
        foreach (var pair in expected)
        {
            Assert.True(iterator.MoveNext());
            Assert.Equal(pair, iterator.Current);
        }
        Assert.False(iterator.MoveNext());

        actual.Clear();
        foreach (object item in (IEnumerable)dictionary)
            actual.Add(Assert.IsType<Pair>(item));
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void MutationInvalidatesNewAndActiveEnumerators()
    {
        using var list = new ImageList();
        using var source = new SKBitmap(32, 32);
        list.Images.Add("first", source);
        using var fresh = list.Images.GetEnumerator();
        var active = ((IEnumerable)list.Images).GetEnumerator();
        Assert.True(active.MoveNext());
        list.Images.Add("second", source);
        Assert.Throws<InvalidOperationException>(() => fresh.MoveNext());
        Assert.Throws<InvalidOperationException>(() => active.MoveNext());
    }

    [Fact]
    public void CopyToRespectsOffsetAndExactFit()
    {
        using var list = new ImageList();
        using var source = new SKBitmap(32, 32);
        IDictionary<string, SKBitmap> dictionary = list.Images;
        Pair guard = new("guard", source);
        Pair[] destination = [guard, guard, guard, guard];
        dictionary.CopyTo([], 0);
        dictionary.CopyTo(destination, destination.Length);
        dictionary.Add("z", source);
        dictionary.Add("a", source);
        Pair first = new("z", dictionary["z"]);
        Pair second = new("a", dictionary["a"]);
        dictionary.CopyTo(destination, 1);
        Assert.Equal(new[] { guard, first, second, guard }, destination);
        dictionary.CopyTo(destination, 2);
        Assert.Equal(new[] { guard, first, first, second }, destination);
    }

    [Fact]
    public void CopyToValidatesBeforeWriting()
    {
        using var list = new ImageList();
        using var source = new SKBitmap(32, 32);
        IDictionary<string, SKBitmap> dictionary = list.Images;
        Assert.Throws<ArgumentNullException>("array", () => dictionary.CopyTo(null!, 0));
        Assert.Throws<ArgumentOutOfRangeException>("arrayIndex", () => dictionary.CopyTo([], -1));
        Assert.Throws<ArgumentOutOfRangeException>("arrayIndex", () => dictionary.CopyTo([], int.MaxValue));
        dictionary.Add("z", source);
        dictionary.Add("a", source);
        var destination = new Pair[2];
        Assert.Throws<ArgumentException>(() => dictionary.CopyTo(destination, 1));
        Assert.Throws<ArgumentException>(() => dictionary.CopyTo(destination, 2));
        Assert.Equal(new Pair[2], destination);
    }

    [Theory]
    [InlineData(32)]
    [InlineData(16)]
    public void OnlyStoredPairMatchesAndRemovalDisposesOnlyTheCopy(int size)
    {
        using var source = new SKBitmap(size, size);
        source.Erase(SKColors.Crimson);
        using var list = new ImageList();
        IDictionary<string, SKBitmap> dictionary = list.Images;
        Pair original = new("icon", source);
        dictionary.Add(original);
        var stored = dictionary["icon"];
        Assert.NotSame(source, stored);
        Assert.Equal(32, stored.Width);
        Pair match = new("icon", stored);
        Assert.True(dictionary.Contains(match));
        Assert.False(dictionary.Contains(original));
        Assert.False(dictionary.Contains(new Pair("other", stored)));
        Assert.False(dictionary.Remove(new Pair("other", stored)));
        Assert.True(dictionary.Remove(match));
        Assert.Equal(IntPtr.Zero, stored.Handle);
        Assert.False(dictionary.ContainsKey("icon"));
        Assert.False(dictionary.Remove(match));
        Assert.Equal(SKColors.Crimson, source.GetPixel(0, 0));
    }

    [Fact]
    public void CopiedPairCannotRemoveReplacementUnderSameKey()
    {
        using var source = new SKBitmap(32, 32);
        using var list = new ImageList();
        IDictionary<string, SKBitmap> dictionary = list.Images;
        dictionary.Add("icon", source);
        var snapshot = new Pair[1];
        dictionary.CopyTo(snapshot, 0);
        var replacement = new SKBitmap(16, 16);
        dictionary["icon"] = replacement;
        Assert.Equal(IntPtr.Zero, snapshot[0].Value.Handle);
        using var iterator = dictionary.GetEnumerator();
        Assert.False(dictionary.Contains(snapshot[0]));
        Assert.False(dictionary.Remove(snapshot[0]));
        Assert.True(iterator.MoveNext());
        Assert.Same(replacement, iterator.Current.Value);
        Assert.NotEqual(IntPtr.Zero, replacement.Handle);
        dictionary.Clear();
        Assert.Equal(IntPtr.Zero, replacement.Handle);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MismatchedRemovalPreservesImageForButton(bool byKey)
    {
        using var list = new ImageList();
        using var host = ModernFormsTestHost.Create();
        using var source = new SKBitmap(32, 32);
        source.Erase(SKColors.Crimson);
        IDictionary<string, SKBitmap> dictionary = list.Images;
        dictionary.Add("icon", source);
        var stored = dictionary["icon"];
        Assert.False(dictionary.Remove(new Pair("icon", source)));
        Assert.Same(stored, dictionary["icon"]);
        Assert.NotEqual(IntPtr.Zero, stored.Handle);
        source.Erase(SKColors.Blue);

        var button = new Button { ImageList = list, ImageAlign = ContentAlignment.MiddleCenter };
        if (byKey)
            button.ImageKey = "icon";
        else
            button.ImageIndex = 0;
        var window = host.Show(button, new TestViewport(120, 80, 1));
        using var frame = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Crimson, frame.GetPixel(60, 40));
    }
}
