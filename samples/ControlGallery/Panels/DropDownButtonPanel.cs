using System.Globalization;
using ModernFormsNext;

namespace ControlGallery.Panels;

/// <summary>Demonstrates two presentations of the same menu without a default action.</summary>
public sealed class DropDownButtonPanel : Panel
{
    private readonly ContextMenu channels = new();

    public DropDownButtonPanel()
    {
        var names = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName switch
        {
            "pl" => ("Wyślij", "Wyślij przez"),
            "de" => ("Senden", "Senden über"),
            _ => ("Send", "Send via")
        };
        var text = Controls.Add(new DropDownButton {
            Bounds = new(20, 20, 180, 48), Text = names.Item1, AccessibleName = names.Item1,
            AccessibleAutomationId = "send.text", DropDownMenu = channels });
        text.Style.FontSize = 20;
        var icon = Controls.Add(new DropDownButton {
            Bounds = new(220, 20, 54, 48), Image = ImageLoader.Get("mail.png"), ShowChevron = false,
            AccessibleName = names.Item2, AccessibleAutomationId = "send.icon", DropDownMenu = channels });
        var cancel = Controls.Add(new CheckBox { Text = "Cancel opening", Bounds = new(20, 92, 220, 32) });
        var theme = Controls.Add(new Button {
            Text = "Switch theme", AccessibleAutomationId = "send.theme", Bounds = new(20, 140, 180, 34) });
        theme.Click += (_, _) => Theme.SetBuiltInTheme(ThemeManager.Current.ActiveTheme?.Id == BuiltInThemes.DarkThemeId
            ? BuiltInTheme.Light : BuiltInTheme.Dark);
        var status = Controls.Add(new Label {
            Bounds = new(20, 196, 340, 40), Text = "Choose a channel", AccessibleAutomationId = "send.status" });
        int count = 0;
        foreach (var channel in new[] { "Email", "Chat" })
            channels.Items.Add(new MenuItem(channel) {
                Command = new DelegateCommand(() => status.Text = $"Sent via {channel} ({++count})") });
        foreach (var button in new[] { text, icon })
            button.DropDownOpening += (_, e) =>
            {
                e.Cancel = cancel.Checked;
                if (e.Cancel) status.Text = "Opening canceled";
            };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) channels.Dispose();
        base.Dispose(disposing);
    }
}
