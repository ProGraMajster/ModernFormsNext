using System.Drawing;
using System.Globalization;
using ModernFormsNext.Accessibility;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class DateTimePickerPopupTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(1.75)]
    [InlineData(2)]
    [InlineData(2.25)]
    [InlineData(2.5)]
    public void TodayCaptionTracksCalendarCultureAndFitsThePopup(double scale)
    {
        var original = CultureInfo.CurrentCulture;
        var ui = CultureInfo.CurrentUICulture;
        using var host = ModernFormsTestHost.Create();
        var previousFont = Theme.UIFont;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("pl-PL");
            // Some headless hosts resolve the default emoji family to a face without Latin glyphs.
            Theme.UIFont = Theme.CreateTypefaceOrDefault(OperatingSystem.IsWindows() ? "Segoe UI" : "DejaVu Sans",
                SKFontStyleWeight.Normal, SKFontStyleSlant.Upright);
            using var picker = new DateTimePicker();
            var panel = new Panel();
            panel.Controls.Add(picker);
            var window = host.Show(panel, new TestViewport(600, 500, scale));
            window.Input.Focus(picker);
            window.Input.PressKey(Keys.F4);
            var popup = Assert.IsType<TestPopupHost>(window.ActivePopup);
            var calendar = Assert.IsType<DateTimePickerCalendar>(Assert.Single(popup.Window.Controls));
            var today = calendar.AccessibilityObject.GetChild(4)!;

            foreach (var (culture, caption) in new[] { ("en-US", "Today"), ("pl-PL", "Dzisiaj"),
                ("de-AT", "Heute"), ("pl", "Dzisiaj"), ("fr-FR", "Today"), ("", "Today") })
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
                calendar.Invalidate();
                using var snapshot = popup.CaptureRenderedSnapshot();
                Assert.Equal(scale, snapshot.RenderScale);
                AssertCaption(snapshot, calendar, caption);
                Assert.Equal(caption, today.Name);
            }
        }
        finally
        {
            Theme.UIFont = previousFont;
            CultureInfo.CurrentCulture = original;
            CultureInfo.CurrentUICulture = ui;
        }
    }

    private static void AssertCaption(RenderedSnapshot snapshot, DateTimePickerCalendar calendar, string caption)
    {
        // Rasterize the expected word with the host font instead of relying on machine-specific golden images.
        var bounds = calendar.TodayButtonRectangle;
        Assert.True(new Rectangle(0, 0, snapshot.PixelWidth, snapshot.PixelHeight).Contains(bounds));
        using var font = new SKFont(calendar.CurrentStyle.Font ?? Theme.UIFont,
            (calendar.CurrentStyle.FontSize ?? Theme.FontSize) * calendar.ScaleFactor.Height);
        using var paint = new SKPaint { IsAntialias = true, Color = calendar.CurrentStyle.ForegroundColor ?? SKColors.Black };
        using var expected = new SKBitmap(bounds.Width, bounds.Height);
        using var canvas = new SKCanvas(expected);
        var background = snapshot.GetPixel(bounds.Left + 2, bounds.Top + 2);
        canvas.Clear(background);
        float x = (bounds.Width - font.MeasureText(caption)) / 2;
        float y = (bounds.Height - font.Metrics.Descent - font.Metrics.Ascent) / 2;
        canvas.DrawText(caption, x, y, SKTextAlign.Left, font, paint);

        int ink = 0;
        for (int row = 1; row < bounds.Height - 1; row++)
        for (int col = 1; col < bounds.Width - 1; col++)
        {
            var pixel = expected.GetPixel(col, row);
            var actual = snapshot.GetPixel(bounds.Left + col, bounds.Top + row);
            Assert.True(pixel == actual, $"Expected '{caption}' at {snapshot.RenderScale}x. Pixel ({col}, {row}) was {actual} instead of {pixel}.");
            if (pixel == background) continue;
            Assert.InRange(col, 2, bounds.Width - 3);
            Assert.InRange(row, 2, bounds.Height - 3);
            ink++;
        }
        Assert.True(ink > 0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TodayMovesFocusAndEnterCommitsOnce(bool accessible)
    {
        using var host = ModernFormsTestHost.Create();
        var original = DateTime.Today.AddMonths(-2).AddHours(13);
        using var picker = new DateTimePicker { Value = original };
        if (accessible) picker.MaxDate = DateTime.Today.AddDays(-2).AddHours(18);
        var panel = new Panel();
        panel.Controls.Add(picker);
        var window = host.Show(panel, 600, 500);
        int changes = 0;
        picker.ValueChanged += (_, _) => changes++;
        window.Input.Focus(picker);
        window.Input.PressKey(Keys.F4);
        var popup = Assert.IsType<TestPopupHost>(window.ActivePopup);
        using var image = popup.CaptureRenderedSnapshot();
        var calendar = Assert.IsType<DateTimePickerCalendar>(Assert.Single(popup.Window.Controls));
        var button = calendar.TodayButtonRectangle;
        if (accessible)
            Assert.True(calendar.AccessibilityObject.GetChild(4)!.PerformAction(AccessibleActions.Invoke));
        else
            popup.Input.Click(new Point(button.Left + button.Width / 2, button.Top + button.Height / 2));

        var target = accessible ? picker.MaxDate.Date : DateTime.Today;
        Assert.Equal(target, calendar.FocusedDate);
        Assert.Equal(original, picker.Value);
        Assert.Equal(0, changes);
        Assert.True(popup.IsVisible);
        popup.Input.PressKey(Keys.Return);
        Assert.Equal(target + original.TimeOfDay, picker.Value);
        Assert.Equal(1, changes);
        Assert.True(popup.IsClosed);
    }
}
