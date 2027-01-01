using ModernFormsNext;

namespace ControlGallery.Panels;

/// <summary>Six independently scrollable workspace lists with a resize and reset toolbar.</summary>
public sealed class WorkspaceSelectorPanel : Panel
{
    /// <summary>Builds the gallery's live workspace example using the normal page host.</summary>
    public WorkspaceSelectorPanel()
    {
        var selector = new WorkspaceSelector();
        Controls.Add(new PageHost { Page = selector, Dock = DockStyle.Fill });
        var actions = Controls.Add(new FlowLayoutPanel { Dock = DockStyle.Top, Height = 52, AutoScroll = true, WrapContents = false });
        var status = Controls.Add(new Label { Dock = DockStyle.Bottom, Height = 36 });
        foreach (var title in new[] { "Mail", "Calendar", "Contacts", "Tasks", "Notes", "Archive" })
        {
            var body = new Panel();
            var list = body.Controls.Add(new ListBox { Dock = DockStyle.Fill, AccessibleName = title + " items" });
            var detail = body.Controls.Add(new Label { Dock = DockStyle.Top, Height = 36 });
            for (int i = 1; i <= 40; i++) list.Items.Add($"{title} item {i}");
            list.SelectedIndexChanged += (_, _) => detail.Text = $"Selected in {title} — {list.SelectedItem}";
            list.SelectedIndex = 0;
            selector.Pages.Add(new ContentPage { Title = title, Content = body });
        }
        selector.ConfigureShortcut(selector.Pages[3], separator: true);
        selector.ConfigureShortcut(selector.Pages[5], header: "Archive folders");
        void Status(string reason) => status.Text =
            $"{reason} · {selector.SelectedPage?.Title} · {selector.DisplayedShortcutCount} large shortcuts";
        selector.SelectedPageChanged += (_, _) => Status("Selected");
        selector.WorkspaceActivated += (_, _) => Status("Activated");
        selector.VisibleShortcutCountChanged += (_, _) => Status("Resized");
        selector.Resize += (_, _) => Status("Layout");
        void Action(string label, System.Action action)
        {
            var button = actions.Controls.Add(new Button { Text = label, Width = 110, Height = 40 });
            button.Click += (_, _) => action();
        }
        Action("Two large", () => { selector.ShortcutHeight = 48; selector.VisibleShortcutCount = 2; });
        Action("All six", () => selector.VisibleShortcutCount = 6);
        Action("More…", selector.ShowOverflow);
        Action("Reset", () => { selector.ResetShortcutHeight(); selector.ResetVisibleShortcutCount(); });
        Action("Mirror", () => selector.FlowDirection = selector.FlowDirection == FlowDirection.LeftToRight
            ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
        Status("Defaults");
    }
}
