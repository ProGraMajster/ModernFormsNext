using ModernFormsNext;
using SkiaSharp;

namespace ControlGallery.Panels;

/// <summary>Interactive filters with independent close, required choices and an overflow switch.</summary>
public sealed class ChipPanel : BasePanel
{
    /// <summary>Creates the default tag and two customizable groups.</summary>
    public ChipPanel()
    {
        Controls.Add(new Chip { Text = "Inbox", Bounds = new(12, 12, 112, 40) });
        var status = Controls.Add(new Label { Bounds = new(12, 290, 560, 60), Text = "Choose filters or remove a tag with × or Delete." });
        var filters = Controls.Add(new ChipGroup { Bounds = new(12, 72, 430, 146), Multiple = true, RovingFocus = true });
        foreach (string text in new[] { "Open", "Assigned to me", "Last seven days", "Needs a response" })
        {
            var chip = filters.Controls.Add(new Chip { Key = text, Text = text, Kind = ChipKind.Filter, Removable = true });
            chip.StyleChecked.BackgroundColor = SKColors.DarkSlateBlue;
            chip.CheckedChanged += (_, _) => status.Text = "Filters: " + string.Join(", ", filters.SelectedKeys);
            chip.RemovalRequested += (_, _) => status.Text = "Removed " + chip.Text;
        }
        var choices = Controls.Add(new ChipGroup { Bounds = new(12, 224, 430, 60), SelectionRequired = true, Spacing = 12 });
        foreach (string text in new[] { "Newest", "Oldest" })
            choices.Controls.Add(new Chip { Text = text, Kind = ChipKind.Choice });
        Controls.Add(new Chip
        {
            Text = "Wrap / scroll", Kind = ChipKind.Action, Bounds = new(140, 12, 164, 40),
            Command = new DelegateCommand(() =>
            {
                filters.WrapContents = !filters.WrapContents;
                status.Text = filters.WrapContents ? "Wrapped" : "Horizontal scrolling";
            })
        });
    }
}
