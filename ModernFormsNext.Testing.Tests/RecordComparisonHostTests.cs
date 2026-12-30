using System.Drawing;
using ControlGallery.Panels;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class RecordComparisonHostTests
{
    private static RecordComparisonRow Row(string key) => new(key, key,
        new RecordDisplayValue("Station"), new RecordDisplayValue("Central"), RecordChangeKind.Modified, true);

    [Theory]
    [InlineData(1.5)]
    [InlineData(2.0)]
    public void TouchTargetsAndPaintedColumnsAdaptToLargeTextAndResize(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var review = new RecordComparisonView();
        review.SetRows([Row("Title")]);
        var window = host.Show(review, new TestViewport(320, 580, scale));
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Dark, new ThemeApplyOptions { TextScale = scale }).Success);
        host.LayoutUntilStable();
        var list = Assert.Single(review.Controls.OfType<CollectionView>());
        var item = list.AccessibilityObject.GetChild(0)!;
        var keep = item.GetChild(0)!.Bounds;
        var use = item.GetChild(1)!.Bounds;
        Assert.True(use.Height >= 48 * scale && keep.Width >= 48 * scale);
        Assert.True(keep.Right < use.Left && use.Right <= 320 * scale);
        int height = list.ItemSize.Height;
        var tap = new Point(230, height - 32);
        host.Input.Touch(5, ControlSurfacePointerAction.Down, tap);
        host.Input.Touch(5, ControlSurfacePointerAction.Up, tap);
        Assert.Equal(RecordChoice.Use, review.GetChoices()["Title"]);
        using var narrow = window.CaptureRenderedSnapshot();
        window.Resize(980, 580);
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Light, new ThemeApplyOptions { TextScale = scale }).Success);
        host.LayoutUntilStable();
        Assert.True(list.ItemSize.Height < height);
        using var wide = window.CaptureRenderedSnapshot();
        Assert.True(Ink(narrow, 2, 140, 4, height - 123) >= 6);
        Assert.Equal(0, Ink(narrow, 245, 290, 4, height - 123));
        Assert.True(Ink(wide, 485, 700, 4, list.ItemSize.Height - 123) >= 2);
        Assert.NotEqual(narrow.GetPixel(3, 3), wide.GetPixel(3, 3));

        // Count separate horizontal bands of glyphs independently of font or theme color.
        static int Ink(RenderedSnapshot image, int x1, int x2, int y1, int y2)
        {
            int bands = 0;
            bool previous = false;
            double scale = image.RenderScale;
            for (int y = (int)(y1 * scale); y < y2 * scale; y++)
            {
                bool ink = false;
                for (int x = (int)((x1 + 5) * scale); x < x2 * scale; x++)
                    if (image.GetPixel(x, y) != image.GetPixel((int)((x1 + 1) * scale), y)) { ink = true; break; }
                if (ink && !previous) bands++;
                previous = ink;
            }
            return bands;
        }
    }

    [Fact]
    public void GalleryFilterAndKeyboardReviewUseActualSample()
    {
        using var host = ModernFormsTestHost.Create();
        var gallery = new RecordComparisonViewPanel();
        host.Show(gallery, 820, 600);
        host.LayoutUntilStable();
        var review = Assert.Single(gallery.Controls.OfType<RecordComparisonView>());
        var list = Assert.Single(review.Controls.OfType<CollectionView>());
        var filter = Assert.Single(gallery.Controls.OfType<CheckBox>());
        Assert.Equal(4, list.ItemCount);
        host.Input.Click(filter);
        Assert.Equal(3, list.ItemCount);
        host.Input.Tab();
        Assert.True(list.Focused);
        host.Input.PressKey(Keys.Home);
        Assert.True(list.GetItemContainer(0)!.Focused);
        host.Input.PressKey(Keys.U);
        host.Input.PressKey(Keys.Down);
        host.Input.PressKey(Keys.K);
        Assert.Equal(RecordChoice.Use, review.GetChoices()["title"]);
        Assert.Equal(RecordChoice.Keep, review.GetChoices()["date"]);
        Assert.StartsWith("2 visible decisions", Assert.Single(gallery.Controls.OfType<Label>()).Text);
        host.Input.PressKey(Keys.Delete);
        Assert.Equal("title", Assert.Single(review.GetChoices()).Key);
    }

    [Fact]
    public void NarrowGalleryKeepsTheDecisionSummaryAndShortcutsVisible()
    {
        using var host = ModernFormsTestHost.Create();
        var gallery = new RecordComparisonViewPanel();
        var window = host.Show(gallery, new TestViewport(920, 780, 1.5));
        window.Resize(320, 800);
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Dark, new ThemeApplyOptions { TextScale = 2 }).Success);
        host.LayoutUntilStable();
        var summary = Assert.Single(gallery.Controls.OfType<Label>());
        var review = Assert.Single(gallery.Controls.OfType<RecordComparisonView>());
        Assert.Contains("Delete", summary.Text);
        var text = TextMeasurer.MeasureText(summary.Text, summary, new Size(summary.ClientRectangle.Width, int.MaxValue));
        Assert.True(text.Height <= summary.ClientRectangle.Height);
        Assert.True(review.Bottom <= summary.Top && summary.Bottom <= gallery.Height);
        Assert.True(review.Height >= Assert.Single(review.Controls.OfType<CollectionView>()).ItemSize.Height);
    }

    [Fact]
    public void PopupDismissalAndTouchCancellationRetireTheOriginalHit()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var combo = root.Controls.Add(new ComboBox { Bounds = new(0, 0, 140, 32) });
        combo.Items.Add("Source");
        var review = root.Controls.Add(new RecordComparisonView { Bounds = new(0, 50, 320, 450) });
        review.SetRows(Enumerable.Range(0, 500).Select(i => Row(i.ToString())));
        var window = host.Show(root, 330, 510);
        var list = Assert.Single(review.Controls.OfType<CollectionView>());
        var point = new Point(230, 50 + list.ItemSize.Height - 32);
        host.Input.Click(combo);
        Assert.True(combo.DroppedDown);
        window.ActivePopup!.Window.VisibleChanged += (_, _) => list.ScrollToItem(499);
        host.Input.Click(point);
        Assert.False(combo.DroppedDown);
        Assert.True(list.RealizedRange.Contains(499));
        Assert.Empty(review.GetChoices());
        list.ScrollToItem(0);
        host.Input.Touch(7, ControlSurfacePointerAction.Down, point);
        host.Input.Touch(7, ControlSurfacePointerAction.Cancel, point);
        host.Input.Touch(7, ControlSurfacePointerAction.Up, point);
        Assert.Empty(review.GetChoices());
    }

    [Fact]
    public void RecycledCaptureAndReentrantSelectionCannotRedirectAnAction()
    {
        using var host = ModernFormsTestHost.Create();
        var review = new RecordComparisonView();
        review.SetRows(Enumerable.Range(0, 500).Select(i => Row(i.ToString())));
        host.Show(review, 320, 480);
        host.LayoutUntilStable();
        var list = Assert.Single(review.Controls.OfType<CollectionView>());
        var point = new Point(70, list.ItemSize.Height - 32);
        host.Input.PointerDown(point);
        Assert.True(list.GetItemContainer(0)!.Capture);
        list.ScrollToItem(499);
        host.Input.PointerUp(point);
        Assert.Empty(review.GetChoices());
        list.ScrollToItem(0);
        list.SelectedIndex = -1;
        list.SelectedIndexChanged += Replace;
        host.Input.Click(point);
        Assert.Equal(1, list.ItemCount);
        Assert.Empty(review.GetChoices());
        int calls = 0;
        review.ChoicesChanged += (_, _) => calls++;
        host.Input.Click(point);
        host.Input.Click(point);
        Assert.Equal(1, calls);
        Assert.Equal(RecordChoice.Keep, review.GetChoices()["replacement"]);

        void Replace(object? sender, EventArgs args)
        {
            list.SelectedIndexChanged -= Replace;
            review.SetRows([Row("replacement")]);
        }
    }
}
