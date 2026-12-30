using System.Collections.ObjectModel;
using System.Drawing;
using ModernFormsNext.Accessibility;
using Xunit;
using Xunit.Abstractions;

namespace ModernFormsNext.Tests;

public sealed class JustifiedLayoutTests(ITestOutputHelper output)
{
    private sealed class VisibleView : CollectionView
    {
        public override bool Visible { get => true; set => base.Visible = value; }
    }

    private static CollectionView Create(int width, int height, double?[] ratios)
        => new()
        {
            Size = new(width, height), ItemsLayout = ItemsLayout.Justified,
            JustifiedOptions = new(i => ratios[i], 100, 60, 150, 5),
            ItemsSource = ratios
        };

    [Fact]
    public void MixedRowUsesExactSharedEdgesAndFinalPortraitDoesNotStretch()
    {
        using var view = Create(360, 300, [0.5, 2, 1, 0.5]);
        Assert.Equal(new Rectangle(0, 0, 50, 100), view.GetItemContainer(0)!.Bounds);
        Assert.Equal(new Rectangle(55, 0, 200, 100), view.GetItemContainer(1)!.Bounds);
        Assert.Equal(new Rectangle(260, 0, 100, 100), view.GetItemContainer(2)!.Bounds);
        Assert.Equal(new Rectangle(0, 105, 50, 100), view.GetItemContainer(3)!.Bounds);
    }

    [Fact]
    public void MissingOrUnsafeMetadataUsesSquaresAndNarrowViewportsStayFinite()
    {
        using var view = Create(100, 1500, [null, double.NaN, double.NegativeInfinity, double.PositiveInfinity,
            double.MaxValue, double.Epsilon, -2, 0]);
        foreach (var cell in view.Controls.Cast<Control>()) Assert.Equal(new Size(100, 100), cell.Size);
        view.Width = 1;
        Assert.Equal(new Size(1, 1), view.GetItemContainer(0)!.Size);
        view.Width = 0;
        Assert.Equal(0, view.RealizedRange.Count);
        view.Width = 320;
        Assert.NotNull(view.GetItemContainer(0));
    }

    [Fact]
    public void RandomRowsPreserveSourceProportionsSpacingAndViewportAcrossResizes()
    {
        var random = new Random(619);
        var ratios = Enumerable.Range(0, 137).Select(_ => (double?)(0.25 + random.NextDouble() * 3)).ToArray();
        using var view = Create(320, 30000, ratios);
        foreach (int width in new[] { 320, 1024, 215, 815, 76, 512, 320 })
        {
            view.Width = width;
            Rectangle prior = default;
            for (int i = 0; i < ratios.Length; i++)
            {
                var cell = view.GetItemContainer(i)!.Bounds;
                Assert.InRange(cell.Right, 1, width);
                Assert.InRange(cell.Height, 1, 150);
                double ratio = ratios[i]!.Value;
                // Two rounded horizontal edges and half a pixel of height uncertainty.
                Assert.InRange(Math.Abs(cell.Width - cell.Height * ratio), 0, 1 + ratio / 2);
                if (cell.Left == 0) Assert.Equal(i == 0 ? 0 : prior.Bottom + 5, cell.Top);
                else
                {
                    Assert.Equal(prior.Right + 5, cell.Left);
                    Assert.Equal(prior.Top, cell.Top);
                    Assert.Equal(prior.Height, cell.Height);
                }
                prior = cell;
            }
        }
    }

    [Fact]
    public void ScrollbarThatShortensAnImageDoesNotOscillate()
    {
        using var view = Create(100, 95, [1]);
        Assert.Equal(85, view.GetItemContainer(0)!.Height);
        long packed = view.GetVirtualizationSnapshot().PackedItemCount;
        for (int i = 0; i < 20; i++) view.PerformLayout();
        Assert.Equal(packed, view.GetVirtualizationSnapshot().PackedItemCount);
        view.Height = 100;
        Assert.Equal(100, view.GetItemContainer(0)!.Height);
    }

    [Fact]
    public void ScrollRevealAndAccessibleSelectionReuseOneMetadataIndex()
    {
        const int count = 100_003;
        int calls = 0;
        using var view = new VisibleView
        {
            Size = new(320, 460), ItemsLayout = ItemsLayout.Justified,
            JustifiedOptions = new(i => { calls++; return i % 2 == 0 ? 0.5 : 2; }),
            ItemsSource = Enumerable.Range(0, count).ToArray()
        };
        var initial = view.GetVirtualizationSnapshot();
        Assert.Equal(count, calls);
        Assert.InRange(initial.PackedItemCount, count, 2L * count);
        var peer = view.AccessibilityObject.GetChild(90_000)!;
        Assert.True(peer.Bounds.IsEmpty);
        Assert.True(peer.PerformAction(AccessibleActions.Select));
        Assert.True(peer.PerformAction(AccessibleActions.ScrollIntoView));
        Assert.False(peer.Bounds.IsEmpty);
        int peak = 0;
        for (int i = 0; i < 200; i++)
        {
            int index = i * 7919 % count;
            view.ScrollToItem(index);
            view.PerformLayout();
            var cell = view.GetItemContainer(index)!;
            Assert.InRange(cell.Top, 0, view.Height - cell.Height);
            peak = Math.Max(peak, view.Controls.Count);
        }
        var final = view.GetVirtualizationSnapshot();
        output.WriteLine($"reads={calls}, packed={final.PackedItemCount}, passes={final.LayoutPassCount}, peak={peak}, live={final.RealizedContainerCount}, created={final.CreatedContainerCount}");
        Assert.Equal(count, calls);
        Assert.Equal(calls, final.AspectRatioReadCount);
        Assert.Equal(initial.PackedItemCount, final.PackedItemCount);
        Assert.InRange(peak, 1, 16);
        Assert.InRange(final.CreatedContainerCount, 1, 16);
        Assert.Same(peer, view.AccessibilityObject.GetSelected());
        view.Width = 1024;
        Assert.Equal(count, calls);
        Assert.True(view.GetVirtualizationSnapshot().PackedItemCount > final.PackedItemCount);
    }

    [Fact]
    public void LateRatiosAndIndexedChangesKeepLeadingOccurrenceAndOffset()
    {
        var data = new ObservableCollection<double>(Enumerable.Repeat(1d, 500));
        bool corrected = false;
        using var view = new CollectionView
        {
            Size = new(320, 300), CacheItemCount = 0, ItemsLayout = ItemsLayout.Justified,
            JustifiedOptions = new(i => corrected && i < 100 ? 2 : data[i]), ItemsSource = data
        };
        view.ScrollToItem(250);
        int index = view.RealizedRange.StartIndex;
        view.SelectedIndex = index;
        int top = view.GetItemContainer(index)!.Top;
        Assert.InRange(top, -90, -1);
        corrected = true;
        view.InvalidateAspectRatios();
        Assert.Equal(top, view.GetItemContainer(index)!.Top);
        data.Insert(0, 0.5);
        Assert.Equal(index + 1, view.SelectedIndex);
        Assert.Equal(top, view.GetItemContainer(index + 1)!.Top);
        // Repacking can place another occurrence to the left of the selection.
        int leader = view.RealizedRange.StartIndex;
        data.Move(0, 490);
        Assert.Equal(index, view.SelectedIndex);
        Assert.Equal(top, view.GetItemContainer(leader - 1)!.Top);
        leader = view.RealizedRange.StartIndex;
        view.Width = 620;
        Assert.Equal(top, view.GetItemContainer(leader)!.Top);
        data.Clear();
        Assert.Empty(view.Controls.Cast<Control>());
    }

    [Fact]
    public void ZeroWidthWhileScrolledRestoresTheSameOccurrenceOnRecovery()
    {
        using var view = Create(320, 300, Enumerable.Repeat<double?>(1, 500).ToArray());
        view.CacheItemCount = 0;
        view.ScrollToItem(250);
        int leader = view.RealizedRange.StartIndex;
        int top = view.GetItemContainer(leader)!.Top;
        Assert.True(leader > 200);
        view.Width = 0;
        view.PerformLayout();
        Assert.Equal(0, view.RealizedRange.Count);
        view.Width = 320;
        Assert.Equal(leader, view.RealizedRange.StartIndex);
        Assert.Equal(top, view.GetItemContainer(leader)!.Top);
    }

    [Fact]
    public void ReentrantProviderReplacementStopsBeforeStaleIndex()
    {
        using var view = new CollectionView { Size = new(320, 250), ItemsLayout = ItemsLayout.Justified };
        bool replace = true;
        view.JustifiedOptions = new(i =>
        {
            if (replace)
            {
                replace = false;
                view.ItemsSource = new[] { "replacement" };
            }
            Assert.Equal(0, i);
            return 2;
        });
        view.ItemsSource = new int[100];
        Assert.Equal(1, view.ItemCount);
        Assert.Equal("replacement", view.GetItemContainer(0)!.Text);
    }

    [Fact]
    public void PlainSourceShrinkDuringLookupIsReconciledBeforeNextRead()
    {
        var source = new List<int> { 1, 2, 3 };
        using var view = new CollectionView { Size = new(320, 250), ItemsLayout = ItemsLayout.Justified };
        view.JustifiedOptions = new(i =>
        {
            if (source.Count > 1) source.RemoveRange(1, 2);
            return source[i];
        });
        view.ItemsSource = source;
        Assert.Equal(1, view.ItemCount);
        Assert.Equal(1, view.RealizedRange.Count);
    }

    [Fact]
    public void IncompatibleSettingsFailBeforeMutationAndLegacyModesIgnoreRatios()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new JustifiedLayoutOptions(spacing: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new JustifiedLayoutOptions(minimumHeight: 121));
        Assert.Throws<ArgumentOutOfRangeException>(() => new JustifiedLayoutOptions(maximumHeight: 119));
        using var view = Create(320, 300, [2, 1]);
        Assert.Throws<InvalidOperationException>(() => view.VariableItemSize = true);
        Assert.Throws<InvalidOperationException>(() => view.ItemOrientation = Orientation.Horizontal);
        view.ItemsLayout = ItemsLayout.Stack;
        view.JustifiedOptions = new(_ => throw new InvalidOperationException());
        Assert.Equal(32, view.GetItemContainer(1)!.Top);
        view.ItemsLayout = ItemsLayout.Wrap;
        Assert.Equal(160, view.GetItemContainer(1)!.Left);
    }
}
