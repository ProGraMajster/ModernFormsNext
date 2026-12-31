using System;
using System.Globalization;
using System.Linq;
using ModernFormsNext;

namespace ControlGallery.Panels;

/// <summary>Interactive year of synthetic daily visit counts, including gaps and recorded zeros.</summary>
public sealed class CalendarHeatmapPanel : Panel
{
    /// <summary>Builds the sample without opening files or contacting any service.</summary>
    public CalendarHeatmapPanel()
    {
        var map = Controls.Add(new CalendarHeatmap {
            Year = 2024, AccessibleName = "Daily visits", AccessibleAutomationId = "gallery.heatmap",
            Bounds = new(12, 42, 920, 196), Culture = CultureInfo.GetCultureInfo("en-GB")
        });
        var title = Controls.Add(new Label { Text = "Daily visits  /  2024", Bounds = new(12, 8, 360, 28) });
        var status = Controls.Add(new Label { Bounds = new(12, 242, 600, 32), AccessibleAutomationId = "gallery.date" });
        map.SetDays(Enumerable.Range(0, 366).Where(i => i % 11 != 0)
            .Select(i => new CalendarHeatmapDay(new DateOnly(2024, 1, 1).AddDays(i), (i * 7 + 6) % 13)));
        map.SetScale([3, 6, 9]);
        void Describe() => status.Text = map.DescribeDay(map.SelectedDate ?? map.FocusedDate);
        map.SelectedDateChanged += (_, _) => Describe();
        map.DateActivated += (_, _) => Describe();
        Describe();
        var locale = Controls.Add(new Button { Text = "English / Polski", Bounds = new(12, 282, 160, 34) });
        locale.Click += (_, _) =>
        {
            bool polish = map.Culture.Name != "pl-PL";
            map.Culture = CultureInfo.GetCultureInfo(polish ? "pl-PL" : "en-GB");
            map.NoDataText = polish ? "Brak danych" : "No data";
            title.Text = polish ? "Dzienne wizyty  /  2024" : "Daily visits  /  2024";
            Describe();
        };
        var update = Controls.Add(new Button { Text = "+1 visit", Bounds = new(180, 282, 112, 34) });
        update.Click += (_, _) =>
        {
            var day = map.SelectedDate ?? map.FocusedDate;
            map.SetValue(day, (map.GetValue(day) ?? 0) + 1);
            Describe();
        };
        var mirror = Controls.Add(new Button { Text = "RTL", Bounds = new(300, 282, 72, 34) });
        mirror.Click += (_, _) => map.RightToLeft = map.RightToLeft == RightToLeft.Yes ? RightToLeft.No : RightToLeft.Yes;
        Controls.Add(new Label { Bounds = new(12, 330, 770, 34),
            Text = "Arrows move by day or week. Page Up / Down moves a page. Enter selects a date." });
        void Fit() => map.Width = Math.Max(1, ClientSize.Width - 24);
        Resize += (_, _) => Fit();
        Fit();
    }
}
