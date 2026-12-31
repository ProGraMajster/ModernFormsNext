using System.Collections.ObjectModel;
using ModernFormsNext.Accessibility;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Tests;

public sealed class PipsPagerTests
{
    // The committed event alone would miss a redundant write to the same page.
    // Observe the existing request serial without adding a production testing API.
    [System.Runtime.CompilerServices.UnsafeAccessor(System.Runtime.CompilerServices.UnsafeAccessorKind.Field,
        Name = "explicitSelectionRequest")]
    private static extern ref long RequestSerial(CarouselView source);

    [Fact]
    public void GeometryChangesDuringInvalidationKeepTheCommittedSelectionNotification()
    {
        using var pager = new PipsPager { PageCount = 10 };
        using var surface = new SkiaControlSurface(pager);
        surface.Resize(400, 44);
        var root = pager.AccessibilityObject;
        var events = new List<AccessibleEvents>();
        root.ClientNotification += (_, e) => events.Add(e.EventId);
        int commits = 0;
        pager.SelectedIndexChanged += (_, _) => commits++;
        pager.Invalidated += (_, _) => pager.MaxVisibleIndicators = 3;
        pager.SelectedIndex = 7;
        Assert.Equal(1, commits);
        Assert.Equal(3, root.GetChildCount());
        Assert.Equal(AccessibleEvents.Selection, events.Last());
        Assert.Contains(AccessibleEvents.Reorder, events);
    }

    [Theory]
    [InlineData("resize")]
    [InlineData("maximum")]
    [InlineData("replace")]
    [InlineData("reset")]
    [InlineData("rebind")]
    public void RemovedPeerCannotReturnBetweenEnumerations(string change)
    {
        var items = new ObservableCollection<int>(Enumerable.Range(0, 20));
        using var source = new CarouselView { ItemsSource = items, SelectedIndex = 9 };
        using var other = new CarouselView { ItemsSource = items, SelectedIndex = 9 };
        using var pager = new PipsPager { Carousel = source };
        using var surface = new SkiaControlSurface(pager);
        surface.Resize(400, 44);
        var root = pager.AccessibilityObject;
        var old = root.GetChild(0)!;
        var notifications = new List<AccessibleEvents>();
        root.ClientNotification += (_, e) =>
        {
            if (e.EventId == AccessibleEvents.Reorder) Assert.Null(old.Parent);
            notifications.Add(e.EventId);
        };
        switch (change)
        {
            case "resize": surface.Resize(44, 44); surface.Resize(400, 44); break;
            case "maximum": pager.MaxVisibleIndicators = 1; pager.MaxVisibleIndicators = 7; break;
            case "replace": items[6] = 99; break;
            case "reset": source.RefreshItems(); source.SelectedIndex = 9; break;
            case "rebind": pager.Carousel = other; break;
        }
        Assert.Null(old.Parent);
        Assert.False(old.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(9, pager.SelectedIndex);
        Assert.Contains(AccessibleEvents.Reorder, notifications);
        Assert.NotSame(old, root.GetChild(0));
        if (change == "reset")
            Assert.True(notifications.IndexOf(AccessibleEvents.Reorder) < notifications.IndexOf(AccessibleEvents.Selection));
    }

    [Theory]
    [InlineData(10000, 0, 1)]
    [InlineData(10000, 4999, 4997)]
    [InlineData(10000, 9999, 9994)]
    [InlineData(int.MaxValue, int.MaxValue - 1, 2147483641)]
    [InlineData(int.MaxValue, 1000000000, 999999998)]
    public void FixedOracleBoundsBothPaintAndSemanticWindow(int count, int selected, int firstOrdinal)
    {
        using var pager = new PipsPager { PageCount = count, SelectedIndex = selected };
        using var surface = new SkiaControlSurface(pager);
        surface.Resize(400, 44);
        using var bitmap = new SKBitmap(400, 44);
        using var canvas = new SKCanvas(bitmap);
        var painted = new List<int>();
        pager.IndicatorPresenter = (i, active) =>
        {
            painted.Add(i);
            Assert.Equal(i == selected, active);
            return new(PipShape.Diamond, int.MaxValue, null);
        };
        surface.Render(canvas);
        Assert.Equal(Enumerable.Range(firstOrdinal - 1, 7), painted);
        var root = pager.AccessibilityObject;
        Assert.Equal(7, root.GetChildCount());
        for (int i = 0; i < 7; i++)
        {
            var child = root.GetChild(i)!;
            Assert.Equal(firstOrdinal + i, child.PositionInSet);
            Assert.Equal(count, child.SizeOfSet);
            Assert.Equal($"Page {firstOrdinal + i} of {count}", child.Name);
        }
        Assert.Equal(selected + 1, root.GetSelected()!.PositionInSet);
        var retired = root.GetSelected()!;
        pager.SelectedIndex = selected < 10 ? count - 1 : 0;
        Assert.Null(retired.Parent);
        Assert.False(retired.PerformAction(AccessibleActions.Invoke));
        Assert.Empty(pager.Controls);
    }

    [Fact]
    public void AccessibleWalkIncludesArrowsButUsesLogicalPageOrdinalsInRtl()
    {
        using var pager = new PipsPager { PageCount = int.MaxValue, SelectedIndex = int.MaxValue - 1,
            PreviousButton = PipButtonPolicy.Always, NextButton = PipButtonPolicy.Always,
            RightToLeft = RightToLeft.Yes, MaxVisibleIndicators = 3 };
        using var surface = new SkiaControlSurface(pager);
        surface.Resize(400, 44);
        var first = pager.AccessibilityObject.Navigate(AccessibleNavigation.FirstChild)!;
        var cursor = first;
        Assert.Equal("Previous page", first.Name);
        Assert.Null(first.PositionInSet);
        foreach (int position in new[] { int.MaxValue - 2, int.MaxValue - 1, int.MaxValue })
        {
            var child = cursor.Navigate(AccessibleNavigation.Next)!;
            Assert.Same(cursor, child.Navigate(AccessibleNavigation.Previous));
            Assert.Equal(position, child.PositionInSet);
            Assert.True(child.Bounds.Left < cursor.Bounds.Left);
            cursor = child;
        }
        var last = cursor.Navigate(AccessibleNavigation.Next)!;
        Assert.Equal("Next page", last.Name);
        Assert.Null(last.PositionInSet);
        Assert.Null(last.Navigate(AccessibleNavigation.Next));
    }

    [Fact]
    public void EmptySingleShrinkWrapAndTinyTarget()
    {
        using var pager = new PipsPager { PreviousButton = PipButtonPolicy.Always, NextButton = PipButtonPolicy.Always };
        using var surface = new SkiaControlSurface(pager);
        surface.Resize(400, 44);
        Assert.False(pager.MoveNext());
        Assert.Equal(0, pager.AccessibilityObject.GetChildCount());
        pager.PageCount = 1;
        Assert.Equal(-1, pager.SelectedIndex);
        Assert.True(pager.MoveNext());
        Assert.False(pager.MoveNext());
        Assert.False(pager.MovePrevious());
        Assert.False(pager.AccessibilityObject.GetChild(0)!.PerformAction(AccessibleActions.Invoke));
        pager.Wrap = true;
        Assert.False(pager.MovePrevious());
        pager.PageCount = int.MaxValue;
        Assert.True(pager.MovePrevious());
        Assert.Equal(int.MaxValue - 1, pager.SelectedIndex);
        Assert.True(pager.MoveNext());
        Assert.Equal(0, pager.SelectedIndex);
        pager.SelectedIndex = 20;
        pager.PageCount = 3;
        Assert.Equal(2, pager.SelectedIndex);
        surface.Resize(17, 11);
        Assert.Equal(1, pager.AccessibilityObject.GetChildCount());
        Assert.Equal(new System.Drawing.Size(17, 11), pager.AccessibilityObject.GetSelected()!.Bounds.Size);
        pager.PageCount = 0;
        Assert.Equal(-1, pager.SelectedIndex);
        Assert.Throws<ArgumentOutOfRangeException>(() => pager.MaxVisibleIndicators = 65);
        Assert.Throws<ArgumentOutOfRangeException>(() => pager.SelectedIndex = 0);
    }

    [Fact]
    public void CountOnlyChangesRemapRemovalResetAndRebindStayCanonical()
    {
        var items = new ObservableCollection<int> { 0, 1, 2 };
        using var source = new CarouselView { ItemsSource = items };
        using var pager = new PipsPager { Carousel = source };
        using var surface = new SkiaControlSurface(pager);
        surface.Resize(400, 44);
        pager.Select();
        int changes = 0;
        pager.SelectedIndexChanged += (_, _) => changes++;
        long serial = RequestSerial(source);
        items.Add(3);
        Assert.Equal(4, pager.AccessibilityObject.GetChildCount());
        items.RemoveAt(3);
        Assert.Equal(3, pager.AccessibilityObject.GetChildCount());
        Assert.Equal(0, changes);
        items.Insert(0, 9);
        Assert.Equal(1, pager.SelectedIndex);
        items.RemoveAt(1);
        Assert.Equal(-1, pager.SelectedIndex);
        Assert.True(pager.Focused);
        items.Clear();
        Assert.Equal(0, pager.PageCount);
        Assert.Equal(2, changes);
        Assert.Equal(serial, RequestSerial(source));
        source.ItemsSource = new[] { 1, 2 };
        Assert.Equal(0, pager.SelectedIndex);
        source.RefreshItems();
        Assert.Equal(-1, pager.SelectedIndex);
        pager.Carousel = null;
        source.SelectedIndex = 1;
        Assert.Equal(-1, pager.SelectedIndex);
        using var other = new CarouselView { ItemsSource = new[] { 7 } };
        pager.Carousel = other;
        source.Dispose();
        Assert.Same(other, pager.Carousel);
        Assert.Throws<InvalidOperationException>(() => pager.PageCount = 3);
        other.Dispose();
        Assert.Null(pager.Carousel);
        Assert.Equal((0, -1), (pager.PageCount, pager.SelectedIndex));
    }

    [Fact]
    public void CallbackRedirectAndSourceReplacementNeverEchoRequests()
    {
        using var source = new CarouselView { ItemsSource = new[] { 0, 1, 2 } };
        var trace = new List<int>();
        // Subscribe before the redirecting observer so the trace sees each original commit.
        source.SelectedIndexChanged += (_, _) => trace.Add(source.SelectedIndex);
        using var pager = new PipsPager { Carousel = source };
        pager.SelectedIndexChanged += (_, _) =>
        {
            Assert.Equal(source.SelectedIndex, pager.SelectedIndex);
            pager.SelectedIndex = source.SelectedIndex;
            if (pager.SelectedIndex == 1) pager.SelectedIndex = 2;
            else if (pager.SelectedIndex == 2) source.ItemsSource = new[] { 9 };
        };
        long serial = RequestSerial(source);
        pager.MoveNext();
        // Move, redirect, replace source and select its first page, with no echo.
        Assert.Equal(serial + 4, RequestSerial(source));
        Assert.Equal(new[] { 1, 2, -1, 0 }, trace);
        Assert.Equal((1, 0), (pager.PageCount, pager.SelectedIndex));
        pager.SelectedIndexChanged += (_, _) => pager.Dispose();
        source.SelectedIndex = -1;
        source.SelectedIndex = 0;
        Assert.Null(pager.Carousel);
    }

    [Fact]
    public void OverlayTapSwipeAndAccessibleSelectionUseOneCommitEach()
    {
        using var source = new CarouselView { ShowNavigationButtons = true };
        using var surface = new SkiaControlSurface(source);
        surface.Resize(320, 180);
        source.ItemsSource = Enumerable.Range(0, 10000).ToArray();
        using var pager = new PipsPager { Carousel = source, Width = 400 };
        using var targets = new SkiaControlSurface(pager);
        targets.Resize(400, 44);
        long serial = RequestSerial(source);
        int requests = 0;
        source.SelectedIndexChanged += (_, _) => requests++;
        surface.ProcessPointer(1, ControlSurfacePointerAction.Down, 300, 90);
        surface.ProcessPointer(1, ControlSurfacePointerAction.Up, 300, 90);
        Assert.Equal((1, 1), (pager.SelectedIndex, requests));
        surface.ProcessPointer(2, ControlSurfacePointerAction.Down, 270, 40);
        surface.ProcessPointer(2, ControlSurfacePointerAction.Move, 20, 40);
        surface.ProcessPointer(2, ControlSurfacePointerAction.Up, 20, 40);
        Assert.Equal((2, 2), (pager.SelectedIndex, requests));
        Assert.True(pager.AccessibilityObject.GetChild(4)!.PerformAction(AccessibleActions.Select));
        Assert.Equal((4, 3), (source.SelectedIndex, requests));
        Assert.Equal(serial + 3, RequestSerial(source));
        Assert.InRange(source.GetVirtualizationSnapshot().RealizedContainerCount, 1, 5);
    }

    [Fact]
    public void StaleNotificationCannotRebindAfterAnEarlierObserverRedirects()
    {
        using var first = new CarouselView { ItemsSource = new[] { 1, 2 } };
        using var second = new CarouselView { ItemsSource = new[] { 3, 4, 5 } };
        using var pager = new PipsPager();
        first.SelectedIndexChanged += (_, _) => pager.Carousel = second;
        pager.Carousel = first;
        long before = RequestSerial(second);
        pager.MoveNext();
        Assert.Same(second, pager.Carousel);
        Assert.Equal((3, 0), (pager.PageCount, pager.SelectedIndex));
        Assert.Equal(before, RequestSerial(second));
    }

    [Fact]
    public void PaintCallbackMayReplaceSourceOrDisposeWithoutVisitingStalePages()
    {
        using var pager = new PipsPager { PageCount = 7 };
        using var surface = new SkiaControlSurface(pager);
        surface.Resize(400, 44);
        using var bitmap = new SKBitmap(400, 44);
        using var canvas = new SKCanvas(bitmap);
        int calls = 0;
        pager.IndicatorPresenter = (_, _) => { calls++; pager.PageCount = 1; return default; };
        surface.Render(canvas);
        Assert.Equal(1, calls);
        pager.IndicatorPresenter = (_, _) => { pager.Dispose(); return default; };
        surface.Render(canvas);
        Assert.True(pager.IsDisposed);
    }
}
