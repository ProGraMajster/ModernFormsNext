using System.Drawing;
using ModernFormsNext.Accessibility;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class RecordComparisonDetailsTests
{
    private static DocumentViewer Viewer(RecordComparisonView review)
        => Assert.Single(Assert.Single(review.Controls.OfType<Panel>()).Controls.OfType<DocumentViewer>());

    [Fact]
    public void OffscreenDetailCannotSurviveReentrantSourceReplacement()
    {
        using var host = ModernFormsTestHost.Create();
        var review = new RecordComparisonView();
        var row = new RecordComparisonRow("title", "Title", null, new RecordDisplayValue("original"), RecordChangeKind.Added);
        review.SetRows(Enumerable.Range(0, 10_000).Select(i => row with { Key = i.ToString() }));
        host.Show(review, 320, 540);
        var list = Assert.Single(review.Controls.OfType<CollectionView>());
        var action = list.AccessibilityObject.GetChild(9999)!.GetChild(0)!;
        Assert.True(action.Bounds.IsEmpty);
        list.VisibleChanged += (_, _) =>
        {
            if (!list.Visible)
                review.SetRows([row with { Key = "9999", After = new RecordDisplayValue("replacement") }]);
        };
        Assert.False(action.PerformAction(AccessibleActions.Invoke));
        Assert.True(list.Visible);
        Assert.Same(list, Assert.Single(review.Controls.Cast<Control>()));
        Assert.Contains("replacement", list.AccessibilityObject.GetChild(0)!.Name);
        Assert.True(list.GetVirtualizationSnapshot().CreatedContainerCount <= 12);
        Assert.Empty(review.GetChoices(true));
    }

    [Fact]
    public void KeyboardAndTouchRevealDifferingTailsAtDoubleTextAndDpiWithoutChoosing()
    {
        using var host = ModernFormsTestHost.Create();
        var review = new RecordComparisonView();
        string prefix = new string('m', 200) + "\nsecond line\n";
        var row = new RecordComparisonRow("title", new string('L', 120) + " label end",
            new RecordDisplayValue(prefix + "OLD"), new RecordDisplayValue(prefix + "NEW"), RecordChangeKind.Modified, true);
        review.SetRows([row]);
        var window = host.Show(review, new TestViewport(320, 540, 2));
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Dark, new ThemeApplyOptions { TextScale = 2 }).Success);
        host.LayoutUntilStable();
        var list = Assert.Single(review.Controls.OfType<CollectionView>());
        list.Select();
        host.Input.PressKey(Keys.Home);
        host.Input.PressKey(Keys.Enter);
        host.LayoutUntilStable();
        var viewer = Viewer(review);
        Assert.True(viewer.Focused);
        Assert.False(list.Visible);
        Assert.Contains(row.Label, viewer.AccessibilityObject.Name);
        var map = viewer.GetDocumentLayout().TextMap;
        Assert.Contains(prefix + "OLD", map.Text);
        Assert.Contains(prefix + "NEW", map.Text);
        Assert.All(map.Elements, element => Assert.True(element.TextBlock.MeasuredWidth <= viewer.ClientRectangle.Width));
        host.Input.PressKey(Keys.PageDown);
        Assert.True(viewer.VerticalScrollBar.Value > 0);
        host.Input.PressKey(Keys.End);
        Assert.Equal(viewer.VerticalScrollBar.Maximum, viewer.VerticalScrollBar.Value);
        using var first = window.CaptureRenderedSnapshot();
        host.Input.PressKey(Keys.Escape);
        Assert.True(list.GetItemContainer(0)!.Focused);
        Assert.Empty(review.GetChoices());

        // Only the last three glyphs change. A different last-page raster proves they
        // are actually presented, independently of the semantic text and layout map.
        review.SetRows([row with { After = new RecordDisplayValue(prefix + "OLD") }]);
        var point = new Point(150, list.ItemSize.Height - 92);
        Tap(point);
        host.LayoutUntilStable();
        viewer = Viewer(review);
        var bar = viewer.VerticalScrollBar;
        viewer.GetDocumentLayout();
        for (int i = 0; i < 60 && bar.Value < bar.Maximum; i++)
        {
            int previous = bar.Value;
            Tap(new(285, 25));
            Assert.True(bar.Value > previous);
        }
        Assert.True(bar.Maximum > 0 && bar.Value == bar.Maximum);
        using var second = window.CaptureRenderedSnapshot();
        int changed = 0;
        for (int y = first.PixelHeight - 125; y < first.PixelHeight - 15; y++)
            for (int x = 20; x < first.PixelWidth - 60; x++)
                if (first.GetPixel(x, y) != second.GetPixel(x, y)) changed++;
        Assert.True(changed > 20);
        Tap(new(160, 25));
        Assert.True(list.Visible);
        Assert.Empty(review.GetChoices());

        void Tap(Point location)
        {
            host.Input.Touch(3, ControlSurfacePointerAction.Down, location);
            host.Input.Touch(3, ControlSurfacePointerAction.Up, location);
        }
    }

    [Fact]
    public void LiteralMarkersAndWhitespaceRemainDistinctAndOldDetailsRetireOnReplacement()
    {
        using var host = ModernFormsTestHost.Create();
        var review = new RecordComparisonView();
        var row = new RecordComparisonRow("tags", "Tags", new RecordDisplayValue("(null)"),
            new RecordDisplayValue("  "), RecordChangeKind.Modified);
        review.SetRows([row]);
        host.Show(review, 320, 540);
        var list = Assert.Single(review.Controls.OfType<CollectionView>());
        var original = list.AccessibilityObject.GetChild(0)!.GetChild(0)!;
        Assert.Equal("Details", original.Name);
        host.Input.Click(new Point(150, list.ItemSize.Height - 80));
        var viewer = Viewer(review);
        Assert.Contains("Before: Text [6]\n(null)", viewer.AccessibilityObject.Name);
        Assert.Contains("After: Text [2]\n  ", viewer.AccessibilityObject.Name);
        Assert.Contains("Text [6]\n(null)", viewer.GetDocumentLayout().TextMap.Text);
        review.SetRows([row with { Before = new RecordDisplayValue(null), After = new RecordDisplayValue("") }]);
        Assert.True(viewer.IsDisposed);
        Assert.True(list.Visible);
        Assert.False(original.PerformAction(AccessibleActions.Invoke));
        Assert.True(list.AccessibilityObject.GetChild(0)!.GetChild(0)!.PerformAction(AccessibleActions.Invoke));
        var replacement = Viewer(review);
        Assert.Contains("Before: (null)", replacement.AccessibilityObject.Name);
        Assert.Contains("After: (empty)", replacement.AccessibilityObject.Name);
        review.ChangedOnly = true;
        Assert.True(replacement.IsDisposed);
        review.SetRows([row with { Before = null, After = new RecordDisplayValue("(missing)") }]);
        Assert.True(list.AccessibilityObject.GetChild(0)!.GetChild(0)!.PerformAction(AccessibleActions.Invoke));
        var text = Viewer(review).GetDocumentLayout().TextMap.Text;
        Assert.Contains("Before: (missing)", text);
        Assert.Contains("After: Text [9]\n(missing)", text);
        Assert.Empty(review.GetChoices(true));
    }
}
