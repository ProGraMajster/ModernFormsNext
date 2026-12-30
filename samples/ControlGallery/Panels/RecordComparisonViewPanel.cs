using System;
using ModernFormsNext;

namespace ControlGallery.Panels;

/// <summary>Previews archive metadata changes without writing any records.</summary>
public sealed class RecordComparisonViewPanel : BasePanel
{
    /// <summary>Creates a filterable review with a summary of explicit decisions.</summary>
    public RecordComparisonViewPanel()
    {
        var view = Controls.Add(new RecordComparisonView { Dock = DockStyle.Fill, AccessibleName = "Metadata import" });
        var summary = Controls.Add(new Label { Dock = DockStyle.Bottom, Height = 52, Multiline = true });
        var filter = Controls.Add(new CheckBox { Dock = DockStyle.Top, Height = 48, Text = "Changed fields only" });
        view.SetRows([
            new("title", "Title", new RecordDisplayValue("Station"), new RecordDisplayValue("Central Station"), RecordChangeKind.Modified, true),
            new("date", "Date", null, new RecordDisplayValue("1928"), RecordChangeKind.Added, true),
            new("tags", "Tags", new RecordDisplayValue(null), new RecordDisplayValue(""), RecordChangeKind.Modified, true),
            new("format", "Format", new RecordDisplayValue("Photo"), new RecordDisplayValue("Photo"), RecordChangeKind.Unchanged)
        ]);
        filter.CheckedChanged += (_, _) => { view.ChangedOnly = filter.Checked; RefreshSummary(); };
        view.ChoicesChanged += (_, _) => RefreshSummary();
        summary.Resize += MeasureSummary;
        summary.TextChanged += MeasureSummary;
        summary.DpiChanged += MeasureSummary;
        Theme.ThemeChanged += MeasureSummary;
        summary.Disposed += (_, _) => Theme.ThemeChanged -= MeasureSummary;
        RefreshSummary();

        void MeasureSummary(object? sender, EventArgs args)
        {
            if (summary.Parent is null) return;
            int width = summary.ClientRectangle.Width;
            if (width <= 0) return;
            var measured = TextMeasurer.MeasureText(summary.Text, summary, new(width, int.MaxValue));
            summary.Height = Math.Max(48, (int)Math.Ceiling(measured.Height / summary.Scaling) + 8);
        }

        void RefreshSummary() => summary.Text = $"{view.GetChoices().Count} visible decisions. Preview only.\nK keeps, U uses, Delete clears.";
    }
}
