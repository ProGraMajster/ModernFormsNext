using System;
using System.Collections.ObjectModel;
using ModernFormsNext;

namespace ControlGallery.Panels;

/// <summary>Shows default and customized descriptions for one synthetic media record.</summary>
public sealed class DescriptionListPanel : Panel
{
    private readonly ObservableCollection<DescriptionField> fields;
    private readonly DescriptionList defaults;
    internal DescriptionList Details { get; }

    /// <summary>Creates a live example. Activate Update to replace duration and remove the missing credit.</summary>
    public DescriptionListPanel()
    {
        defaults = Controls.Add(new DescriptionList());
        defaults.SetFields(new("Format", "Format", "Opus"), new("Channels", "Channels", 2));
        Details = Controls.Add(new DescriptionList
        {
            Title = "Media details", Columns = 2, MinimumColumnWidth = 245,
            ShowBorder = true, ShowSeparators = true, ShowColon = true, Gap = 10,
            LabelPercent = 35, AutoScroll = true, AccessibleAutomationId = "media.details"
        });
        fields =
        [
            new("duration", "Duration", 72.5m)
            {
                Formatter = (v, culture) => ((decimal)v).ToString("F1", culture) + " s",
                ActionText = "Update", Action = new DelegateCommand(Update)
            },
            new("status", "Status", "Ready") { ContentFactory = CreateChip },
            new("credit", "Credit", null),
            new("source", "Source", "https://example.invalid/media/recordings/2026/track-001/abcdefghijklmnopqrstuvwxyz0123456789.opus")
                { AllowCopy = true },
            new("notes", "Description", "A stereo field recording from the coast. Resize the window to compare layouts.")
                { Span = 2 }
        ];
        Details.Bind(fields, item => item);
        Layout += (_, _) => ArrangeLists();
        ArrangeLists();
    }

    private void ArrangeLists()
    {
        int width = Math.Max(1, Width - 24);
        int height = defaults.GetPreferredSize(new(width, 0)).Height;
        defaults.SetBounds(12, 8, width, height);
        Details.SetBounds(12, height + 20, width, Math.Max(1, Height - height - 32));
    }

    private void Update()
    {
        fields[0] = fields[0] with { Value = (decimal)fields[0].Value! + 1 };
        if (fields[2].Key == "credit") fields.RemoveAt(2);
    }

    private static Control CreateChip()
    {
        var chip = new Label { TextAlign = ContentAlignment.MiddleCenter, Multiline = true };
        chip.Style.Border.Width = 1;
        chip.Style.Border.Radius = 10;
        return chip;
    }
}
