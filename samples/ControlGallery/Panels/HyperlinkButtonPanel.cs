using ModernFormsNext;

namespace ControlGallery.Panels;

/// <summary>Demonstrates internal routing and cancelable navigation without launching a browser.</summary>
public sealed class HyperlinkButtonPanel : Panel
{
    /// <summary>Creates a command target and a separate application-controlled HTTPS preview.</summary>
    public HyperlinkButtonPanel()
    {
        AutoScroll = true;
        var page = Controls.Add(new Label { Bounds = new(20, 20, 440, 46), Text = "Page: Home" });
        var navigate = new RoutedCommand("Gallery.Navigate");
        page.CommandBindings.Add(new CommandBinding(navigate,
            (_, e) => { page.Text = $"Page: {e.Parameter}"; e.Handled = true; },
            (_, e) => e.CanExecute = e.Parameter is string));
        Controls.Add(new HyperlinkButton
        {
            Text = "Show help", Image = ImageLoader.Get("button.png"), Bounds = new(20, 76, 195, 50),
            Command = navigate, CommandTarget = page, CommandParameter = "Help"
        });
        Controls.Add(new HyperlinkButton
        {
            Text = "Go home", Bounds = new(225, 76, 195, 50),
            Command = navigate, CommandTarget = page, CommandParameter = "Home"
        });

        var veto = Controls.Add(new CheckBox { Text = "Cancel navigation", Bounds = new(20, 154, 360, 48) });
        var status = Controls.Add(new Label
        {
            Text = "Preview only. No browser will open.", Bounds = new(20, 278, 490, 90), Multiline = true
        });
        int previews = 0;
        var preview = Controls.Add(new HyperlinkButton
        {
            Text = "Preview documentation", Bounds = new(20, 212, 360, 52),
            LinkBehavior = LinkBehavior.HoverUnderline, FocusInset = 3,
            Destination = "https://example.org/docs",
            NavigationOpener = uri =>
            {
                if (uri.Host != "example.org") return false;
                status.Text = $"Preview {++previews}: {uri.AbsoluteUri}";
                return true;
            }
        });
        preview.Navigating += (_, e) =>
        {
            if (!veto.Checked) return;
            e.Cancel = true;
            status.Text = "Navigation canceled.";
        };
    }
}
