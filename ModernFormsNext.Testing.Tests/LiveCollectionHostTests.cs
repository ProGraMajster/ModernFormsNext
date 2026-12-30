using ModernFormsNext.WindowKit.Input;
using ModernFormsNext.Virtualization;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class LiveCollectionHostTests
{
    [Theory]
    [InlineData(1d)]
    [InlineData(2.25d)]
    public void KeyboardSelectionFollowsTheRenderedRowAcrossSortAndClear(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        using var view = new LiveCollectionView<string, string>(["Zulu", "Alpha", "Bravo"], x => x);
        var list = new CollectionView { ItemsSource = view, ItemTemplate = new ColorRows(view), ItemSize = new(240, 48) };
        using var window = host.Show(list, new TestViewport(320, 240, scale));
        Assert.True(window.Input.Focus(list));
        window.Input.KeyDown(Keys.Home);
        window.Input.KeyUp(Keys.Home);
        Assert.Equal("Zulu", list.SelectedItem);
        using var before = window.CaptureRenderedSnapshot();
        view.SetSort(LiveSort<string>.By(x => x, comparer: StringComparer.Ordinal));
        host.LayoutUntilStable();
        Assert.Equal(2, list.SelectedIndex);
        Assert.Equal("Zulu", list.AccessibilityObject.GetSelected()!.Name);
        using var sorted = window.CaptureRenderedSnapshot();
        int x = (int)(100 * scale);
        Assert.Equal(SKColors.Red, before.GetPixel(x, (int)(24 * scale)));
        Assert.Equal(SKColors.Blue, sorted.GetPixel(x, (int)(24 * scale)));
        Assert.Equal(SKColors.Red, sorted.GetPixel(x, (int)(120 * scale)));
        view.SetSort();
        host.LayoutUntilStable();
        Assert.Equal(0, list.SelectedIndex);
        Assert.Equal("Zulu", list.SelectedItem);
    }

    private sealed class ColorRows(IReadOnlyList<string> rows) : IItemContainerFactory<Control>
    {
        public Control CreateContainer() => new Panel { TabStop = true };
        public void PrepareContainer(Control container, int index)
        {
            container.AccessibleName = rows[index];
            container.Style.BackgroundColor = rows[index] == "Zulu" ? SKColors.Red : SKColors.Blue;
        }
        public void ClearContainer(Control container, int previousIndex) => container.AccessibleName = string.Empty;
        public void DiscardContainer(Control container) => container.Dispose();
    }
}
