using ModernFormsNext;

namespace ControlGallery.Panels;

public class NavigationPanePanel : Panel
{
    public NavigationPanePanel ()
    {
        var pane = Controls.Add (new NavigationPane { AccessibleName = "Folders" });
        var status = Controls.Add (new Label { Left = 70, Top = 12, Width = 300 });
        var remove = Controls.Add (new Button { Text = "Remove selected", Left = 70, Top = 50, Width = 170 });
        var reset = Controls.Add (new Button { Text = "Reset folders", Left = 70, Top = 90, Width = 170 });

        pane.SelectedItemChanged += (_, _) => {
            status.Text = pane.SelectedItem?.Tag as string ?? "No selection";
            remove.Enabled = pane.SelectedItem is not null;
        };
        remove.Click += (_, _) => {
            if (pane.SelectedIndex >= 0)
                pane.Items.RemoveAt (pane.SelectedIndex);
        };
        reset.Click += (_, _) => ResetFolders ();

        void ResetFolders ()
        {
            pane.Items.Clear ();
            pane.Items.Add (new NavigationPaneItem (ImageLoader.Get ("folder.png")) { Tag = "Folder" });
            pane.Items.Add (new NavigationPaneItem (ImageLoader.Get ("folder-add.png")) { Tag = "New folder" });
            pane.Items.Add (new NavigationPaneItem (ImageLoader.Get ("folder-closed.png")) { Tag = "Closed folder" });
            pane.Items.Add (new NavigationPaneItem (ImageLoader.Get ("folder-up.png")) { Tag = "Parent folder", Enabled = false });
        }

        ResetFolders ();
    }
}
