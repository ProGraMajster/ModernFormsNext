using ModernFormsNext;

namespace ControlGallery.Panels;

/// <summary>Shows four cards with real content, settings and independent actions.</summary>
public sealed class CardPanel : FlowLayoutPanel
{
    /// <summary>Builds a wrapping gallery of display and command cards.</summary>
    public CardPanel()
    {
        AutoScroll = true;
        Padding = new Padding(10);
        var article = AddCard("Field notes", "Article · 4 min read");
        article.Controls.Add(new Label
        {
            Dock = DockStyle.Fill, Multiline = true,
            Text = "How street trees cool a city during a summer heatwave."
        });

        var settings = AddCard("Notifications", "Choose delivery options");
        settings.Controls.Add(new CheckBox { Dock = DockStyle.Top, Text = "Weekly digest", Checked = true });

        var statistic = AddCard("Active projects", "This month");
        statistic.Variant = CardVariant.Elevated;
        var count = statistic.Controls.Add(new Label { Dock = DockStyle.Fill, Text = "128" });
        count.Style.FontSize = 32;

        var task = AddCard("Release checklist", "Press here to select");
        task.Interactive = true;
        task.Command = new DelegateCommand(() =>
        {
            task.IsSelected = !task.IsSelected;
            task.Subtitle = task.IsSelected ? "Selected" : "Press here to select";
        });
        var action = task.Controls.Add(new Button { Dock = DockStyle.Bottom, Text = "Mark complete" });
        action.Click += (_, _) => action.Text = "Completed";
    }

    private Card AddCard(string title, string subtitle) =>
        Controls.Add(new Card { Text = title, Subtitle = subtitle, Margin = new Padding(10), Height = 190 });
}
