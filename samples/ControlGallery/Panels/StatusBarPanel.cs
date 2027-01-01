using ModernFormsNext;

namespace ControlGallery.Panels;

/// <summary>Resize to collapse the lower-priority details. Activate zoom to advance the activity.</summary>
public class StatusBarPanel : Panel
{
    /// <summary>Creates the status item example with a keyboard-accessible zoom action.</summary>
    public StatusBarPanel()
    {
        Controls.Add(new Label {
            Dock = DockStyle.Top, Height = 60,
            Text = "Resize to move details into More. Click zoom or use the arrow keys and Enter."
        });
        var bar = Controls.Add(new StatusBar { Text = "Ready", AccessibleName = "Document status" });
        bar.Items.Add(new("state") { Text = "Ready", Priority = 100, MinimumWidth = 55 });
        var activity = new StatusBarItem("activity") {
            Text = "Indexing", Progress = 35, Alignment = StatusBarAlignment.Center,
            MinimumWidth = 90, Width = 140, Stretch = true, MaximumWidth = 200, Priority = 60
        };
        bar.Items.Add(activity);
        bar.Items.Add(new("branch") {
            Text = "main", ToolTipText = "Current branch", Alignment = StatusBarAlignment.End,
            MinimumWidth = 58, Priority = 20
        });
        bar.Items.Add(new("encoding") {
            Text = "UTF-8", Alignment = StatusBarAlignment.End, MinimumWidth = 60, Priority = 10
        });
        var zoom = new StatusBarItem("zoom") {
            Text = "100%", ToolTipText = "Cycle zoom", Alignment = StatusBarAlignment.End,
            MinimumWidth = 58, Priority = 80
        };
        int percent = 100;
        zoom.Command = new DelegateCommand(() => {
            percent = percent == 200 ? 100 : percent + 25;
            zoom.Text = $"{percent}%";
            activity.Progress = (activity.Progress + 10) % 101;
        });
        bar.Items.Add(zoom);
    }
}
