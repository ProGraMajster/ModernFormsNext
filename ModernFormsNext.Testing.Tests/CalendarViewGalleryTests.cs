using ControlGallery.Panels;
using ModernFormsNext.Accessibility;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class CalendarViewGalleryTests
{
    [Fact]
    public void FocusCallbackCannotRetargetThePressToAnotherMonth()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var button = root.Controls.Add(new Button { Bounds = new(245, 10, 100, 32) });
        var calendar = root.Controls.Add(new CalendarView {
            Culture = System.Globalization.CultureInfo.GetCultureInfo("en-US"), DisplayDate = new(2024, 2, 1)
        });
        var window = host.Show(root, 400, 300);
        button.Select();
        calendar.GotFocus += (_, _) => calendar.DisplayDate = new(2024, 3, 1);
        window.Input.Click(new System.Drawing.Point(143, 186));
        Assert.Equal(new DateTime(2024, 3, 1), calendar.DisplayDate);
        Assert.Empty(calendar.SelectedPeriods);
        window.Input.Click(new System.Drawing.Point(143, 186));
        Assert.Equal(new DateOnly(2024, 3, 28), Assert.Single(calendar.SelectedPeriods).Start);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2.25)]
    public void BookingAndPopupUseIndependentSelectionsAndStableGestures(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new CalendarViewPanel();
        using var font = SkiaSharp.SKTypeface.FromFamilyName(OperatingSystem.IsLinux() ? "DejaVu Sans" : "Segoe UI");
        foreach (Control control in panel.Controls) control.Style.Font = font;
        var window = host.Show(panel, new TestViewport(680, 420, scale));
        window.LayoutUntilStable();
        var view = panel.Controls.OfType<CalendarView>().Single();
        var picker = panel.Controls.OfType<DateTimePicker>().Single();
        view.Culture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
        view.Style.FontSize = 18;
        view.GoToToday();
        var today = DateOnly.FromDateTime(DateTime.Today);
        Assert.Throws<ArgumentException>(() => view.SetSelection([today.AddDays(1)]));
        int position = (int)new DateOnly(today.Year, today.Month, 1).DayOfWeek + today.Day - 1;
        int x = (int)((24 + position % 7 * 44) * scale);
        int y = (int)((104 + position / 7 * 214 / 6) * scale);
        using (var current = window.CaptureRenderedSnapshot())
        {
            // Sample the inside of the outline away from the text and grid lines.
            Assert.Equal(Theme.AccentColor, current.GetPixel(x + (int)(10 * scale), y + (int)(2 * scale)));
        }
        view.DisplayDate = new(2024, 2, 1);
        using var frame = window.CaptureRenderedSnapshot();
        Assert.Equal((int)(680 * scale), frame.PixelWidth);
        // February starts on Thursday. The last Thursday lies in row five.
        var day = new System.Drawing.Point(16 + 8 + 4 * 44 + 22, 44 + 60 + 4 * 35 + 17);
        window.Input.PointerDown(day);
        view.DisplayDate = new(2024, 3, 1);
        window.Input.PointerUp(day);
        Assert.Empty(view.SelectedPeriods);
        view.DisplayDate = new(2024, 2, 1);
        window.Input.Click(day);
        Assert.Equal(new DateOnly(2024, 2, 29), Assert.Single(view.SelectedPeriods).Start);
        window.Input.PressKey(Keys.Right);
        Assert.Equal(new DateTime(2024, 3, 1), view.DisplayDate);
        window.Input.PressKey(Keys.Space);
        Assert.Equal(2, view.SelectedPeriods.Count);
        picker.Select();
        picker.Value = new DateTime(2024, 2, 28, 17, 31, 23).AddTicks(77);
        var original = picker.Value;
        Assert.True(picker.AccessibilityObject.PerformAction(AccessibleActions.Expand));
        var popup = Assert.Single(window.Popups);
        popup.Input.PressKey(Keys.Right);
        popup.Input.PressKey(Keys.Escape);
        Assert.Equal(original, picker.Value);
        Assert.True(popup.IsClosed);
        Assert.True(picker.Focused);
        Assert.True(picker.AccessibilityObject.PerformAction(AccessibleActions.Expand));
        var reopened = Assert.Single(window.Popups);
        reopened.Input.PressKey(Keys.Right);
        reopened.Input.PressKey(Keys.Return);
        Assert.True(reopened.IsClosed);
        Assert.Equal(original.AddDays(1), picker.Value);
        Assert.Equal(original.AddDays(1).ToString("yyyy-MM-dd HH:mm"), picker.Text);
        Assert.True(picker.Focused);
        Assert.Equal(2, view.SelectedPeriods.Count);
    }
}
