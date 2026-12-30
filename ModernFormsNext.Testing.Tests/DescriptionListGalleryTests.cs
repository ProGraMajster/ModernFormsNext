using System.Globalization;
using ControlGallery.Panels;
using ModernFormsNext.Accessibility;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class DescriptionListGalleryTests
{
    [Theory]
    [InlineData(1d)]
    [InlineData(2.25d)]
    public void GalleryReflowsWithoutRecreatingFocusOrReorderingPeers(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var gallery = new DescriptionListPanel();
        var window = host.Show(gallery, new TestViewport(780, 810, scale));
        var list = gallery.Details;
        list.Culture = CultureInfo.GetCultureInfo("de-DE");
        window.LayoutUntilStable();
        var fields = list.GetFields();
        Assert.Equal("72,5 s", fields[0].Value.Text);
        Assert.Equal("Ready", fields[1].Value.Text);
        Assert.Equal("—", fields[2].Value.Text);
        Assert.Equal(fields[0].Label.Top, fields[1].Label.Top);
        Assert.Equal(fields[0].Label.Left, fields[4].Label.Left);
        Assert.Equal(fields[1].Value.Right, fields[4].Value.Right);
        Assert.Equal(AccessibleControlType.Header, list.AccessibilityObject.GetChild(0)!.ControlType);
        var update = list.Controls.OfType<Button>().Single(b => b.Text == "Update");
        Assert.True(window.Input.Focus(update));
        var order = list.Controls.ToArray();
        foreach (int width in new[] { 330, 780 })
        {
            window.Resize(width, 810);
            window.LayoutUntilStable();
            Assert.Same(update, window.FocusedControl);
            Assert.Equal(order, list.Controls.ToArray());
            Assert.Equal(width == 330, fields[1].Label.Top > fields[0].Label.Top);
            Assert.Equal(order.Select(c => c.AccessibilityObject.Name),
                Enumerable.Range(0, order.Length).Select(i => list.AccessibilityObject.GetChild(i)!.Name));
            Assert.All(order, c => Assert.InRange(c.Right, 1, list.Width));
            using var image = window.CaptureRenderedSnapshot();
            Assert.Equal((int)(width * scale), image.PixelWidth);
        }
        window.Input.PressKey(Keys.Space);
        Assert.Equal("73,5 s", fields[0].Value.Text);
        Assert.True(fields[2].Value.IsDisposed);
        Assert.Same(fields[1].Value, list.GetFields()[1].Value);
        Assert.Same(update, window.FocusedControl);
        window.Input.Click(update);
        Assert.Equal("74,5 s", fields[0].Value.Text);
        Assert.Equal(new[] { "duration", "status", "source", "notes" }, list.GetFields().Select(p => p.Key));
    }

    [Fact]
    public void PressedActionCannotCrossARebindAndFocusSurvives()
    {
        using var host = ModernFormsTestHost.Create();
        var list = new DescriptionList();
        var called = new List<object?>();
        var field = new DescriptionField("id", "Id", 1) { Action = new DelegateCommand(called.Add) };
        list.SetFields(field);
        var window = host.Show(list, 400, 300);
        var action = Assert.Single(list.Controls.OfType<Button>());
        var point = new System.Drawing.Point(action.Left + 10, action.Top + 10);
        window.Input.PointerDown(point);
        list.SetFields(field with { Value = 2 });
        window.Input.PointerUp(point);
        Assert.Empty(called);
        Assert.Same(action, window.FocusedControl);
        window.Input.KeyDown(Keys.Space);
        list.SetFields(field with { Value = 3 });
        window.Input.KeyUp(Keys.Space);
        Assert.Empty(called);
        window.Input.Click(action);
        Assert.Equal(3, Assert.Single(called));
    }

    [Fact]
    public void LargeTextCompactRtlRetainsFocusedFactoryAndDrawsBorrowedIconAndOutline()
    {
        using var host = ModernFormsTestHost.Create();
        using var icon = new SKBitmap(12, 12);
        icon.Erase(SKColors.Magenta);
        var list = new DescriptionList { ShowBorder = true, ShowSeparators = true, Stacked = true, Gap = 12,
            RightToLeft = RightToLeft.Yes, ShowColon = true, ValueAlignment = ContentAlignment.TopRight };
        var field = new DescriptionField("chip", "State", "Ready") { ContentFactory = () => new Button(), Icon = icon };
        list.SetFields(field, new("url", "Link", new string('x', 96)));
        var window = host.Show(list, new TestViewport(290, 720, 2.25));
        var fields = list.GetFields();
        Assert.True(window.Input.Focus(fields[0].Value));
        var before = fields[1].Value.Height;
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Dark, new ThemeApplyOptions { TextScale = 1.5 }).Success);
        window.LayoutUntilStable();
        Assert.True(fields[1].Value.Height > before);
        Assert.Equal(ContentAlignment.TopRight, ((Label)fields[1].Value).TextAlign);
        Assert.Equal("State:", fields[0].Label.Text);
        Assert.True(fields[0].Value.Bottom < fields[1].Label.Top);
        var preferred = list.GetPreferredSize(new(290, 0));
        Assert.Equal(fields[1].Value.Bottom + 2, preferred.Height);
        using var image = window.CaptureRenderedSnapshot();
        var label = fields[0].Label.ScaledBounds;
        Assert.Contains(Enumerable.Range(label.Left, label.Width),
            x => Enumerable.Range(label.Top, label.Height).Any(y => image.GetPixel(x, y) == SKColors.Magenta));
        var value = fields[1].Value.ScaledBounds;
        // The lower lines must contain actual ink, independently of the measured height.
        var background = image.GetPixel(value.Left + 1, value.Top + 1);
        Assert.Contains(Enumerable.Range(value.Top + value.Height / 2, value.Height / 2),
            y => Enumerable.Range(value.Left + 4, value.Width - 8).Any(x => image.GetPixel(x, y) != background));
        int separator = list.LogicalToDeviceUnits(fields[0].Value.Bottom + 6);
        Assert.NotEqual(image.GetPixel(20, separator - 5), image.GetPixel(20, separator));
        Assert.NotEqual(image.GetPixel(10, separator - 5), image.GetPixel(0, separator - 5));
        int moves = 0;
        fields[0].Value.SizeChanged += (_, _) => moves++;
        for (int i = 0; i < 10; i++) list.PerformLayout();
        Assert.Equal(0, moves);
        list.SetFields(field with { Value = "Complete" });
        Assert.Same(fields[0].Value, window.FocusedControl);
        Assert.Equal("Complete", fields[0].Value.Text);
        Assert.True(fields[1].Value.IsDisposed);
    }
}
