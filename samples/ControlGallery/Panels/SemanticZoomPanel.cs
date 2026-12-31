using ModernFormsNext;
using System;
using System.Linq;

namespace ControlGallery.Panels;

/// <summary>Shows two independent indexes with different key types and row templates.</summary>
public sealed class SemanticZoomPanel : BasePanel
{
    private readonly SemanticZoom contacts = new() { AccessibleAutomationId = "zoom.contacts", AccessibleName = "Contacts" };
    private readonly SemanticZoom archive = new() { AccessibleAutomationId = "zoom.archive", AccessibleName = "Archive" };

    /// <summary>Creates an alphabetical directory and a year index. Activate a group to open its first record.</summary>
    public SemanticZoomPanel()
    {
        Controls.Add(contacts);
        Controls.Add(archive);
        Controls.Add(new Label
        {
            Dock = DockStyle.Top, Height = 60, Multiline = true,
            Text = "Contacts and archive   •   Ctrl+PageUp opens the index. Select a letter or year and press Enter to return."
        });
        string[] names = { "Ada", "Alice", "Ben", "Clara", "Drew", "Eva", "Frank", "Grace", "Hugo", "Iris", "Jo", "Kai", "Lena", "Mira", "Noah", "Olivia", "Pia", "Quinn", "Ravi", "Sam", "Tom", "Uma", "Vera", "Will", "Xia", "Yara", "Zoe" };
        var letters = names.Select(name => name[0]).Distinct().ToArray();
        var first = letters.ToDictionary(letter => letter, letter => Array.FindIndex(names, name => name[0] == letter));
        contacts.Detail.ItemsSource = names;
        contacts.Overview.ItemsSource = letters;
        contacts.Overview.ItemsLayout = ItemsLayout.Wrap;
        contacts.Overview.ItemSize = new(64, 48);
        contacts.Overview.DataTemplate = DataTemplate.Create<char, Label>(
            () => new Label { TextAlign = ContentAlignment.MiddleCenter },
            (row, letter) => row.Text = row.AccessibleName = $"Letter {letter}");
        contacts.SetMapping<string, char>(i => names[i], i => letters[i],
            (name, _) => new(new SemanticZoomTarget<char>(name[0] - 'A', name[0])),
            (letter, _) => new(new SemanticZoomTarget<string>(first[letter], names[first[letter]])));

        var years = Enumerable.Range(2000, 26).ToArray();
        var files = Enumerable.Range(0, years.Length * 12).Select(i => new DateTime(2000 + i / 12, i % 12 + 1, 1)).ToArray();
        archive.Detail.ItemsSource = files;
        archive.Detail.DataTemplate = DataTemplate.Create<DateTime, Label>(
            () => new Label { TextAlign = ContentAlignment.MiddleRight },
            (row, date) => row.Text = row.AccessibleName = $"Report {date:yyyy-MM}");
        archive.Overview.ItemsSource = years;
        archive.Overview.DataTemplate = DataTemplate.Create<int, Panel>(() =>
        {
            var panel = new Panel();
            panel.Controls.Add(new Label { Dock = DockStyle.Fill });
            return panel;
        }, (panel, year) => panel.Controls[0].Text = panel.AccessibleName = $"Year {year}");
        archive.SetMapping<DateTime, int>(i => files[i], i => years[i],
            (date, _) => new(new SemanticZoomTarget<int>(date.Year - 2000, date.Year)),
            (year, _) => new(new SemanticZoomTarget<DateTime>((year - 2000) * 12, new(year, 1, 1))));
        foreach (var view in new[] { contacts, archive })
        {
            view.Detail.ItemSize = new(200, 44);
            view.Detail.SelectedIndex = 0;
            view.TransitionDuration = 140;
        }
        archive.Overview.ItemSize = new(200, 44);
    }

    /// <inheritdoc/>
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (archive is null || contacts is null) return;
        int half = Width / 2;
        contacts.SetBounds(0, 60, half, Math.Max(0, Height - 60));
        archive.SetBounds(half, 60, Width - half, Math.Max(0, Height - 60));
    }
}
