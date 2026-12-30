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
        RefreshSummary();

        void RefreshSummary() => summary.Text = $"{view.GetChoices().Count} visible decisions. Preview only.\nK keeps, U uses, Delete clears.";
    }
}
