using ModernFormsNext;
using ModernFormsNext.Animations;

namespace ControlGallery.Panels;

/// <summary>Demonstrates two directions and independent header and body interaction.</summary>
public sealed class ExpanderPanel : Panel
{
    /// <summary>Builds a settings editor and a notification section with live alignment.</summary>
    public ExpanderPanel()
    {
        AutoScroll = true;
        var editor = new TextBox { Text = "Work", Width = 200, Height = 50, AccessibleName = "Profile name" };
        var reset = new Button { Text = "Reset profile", Width = 240, Height = 50 };
        reset.Click += (_, _) => editor.Text = "Work";
        var profile = Controls.Add(new Expander
        {
            Text = "Profile", Header = reset, Content = editor, IsExpanded = true,
            Left = 12, Top = 12, Width = 360, Height = 170, Padding = new Padding(8)
        });
        var alerts = Controls.Add(new Expander
        {
            Text = "Notifications", Direction = ExpandDirection.Up, ToggleOnRight = true,
            Left = 12, Top = 190, Width = 360, Height = 170, Padding = new Padding(8),
            ContentFactory = () => new CheckBox { Text = "Email alerts", Width = 220, Height = 50 },
            IsExpanded = true
        });
        alerts.ToggleButton.Style.Border.Width = 0;
        var align = Controls.Add(new Button { Text = "Change alignment", Left = 20, Top = 370, Width = 320, Height = 50 });
        align.Click += (_, _) =>
        {
            bool end = profile.ContentAlignment == ContentAlignment.TopLeft;
            profile.ContentAlignment = alerts.ContentAlignment = end ? ContentAlignment.BottomRight : ContentAlignment.TopLeft;
            profile.HeaderAlignment = alerts.HeaderAlignment = end ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft;
        };
        LayoutTransition = new LayoutTransition { ApplyToDescendants = true };
    }
}
