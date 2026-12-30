using ModernFormsNext;
using ModernFormsNext.Drawing;
using SkiaSharp;

namespace ControlGallery.Panels;

/// <summary>Demonstrates default hairlines, styled section headings and hosted actions.</summary>
public sealed class DividerPanel : Panel
{
    /// <summary>Creates an interactive settings section using per-instance rule styles.</summary>
    public DividerPanel()
    {
        Controls.Add(new Divider { Location = new(16, 8), AccessibleAutomationId = "divider.plain" });
        var heading = Controls.Add(new Divider
        {
            Text = "Network", Bounds = new(16, 40, 300, 44), AccessibleAutomationId = "divider.heading",
            RuleBrush = new SolidColorBrush(new SKColor(39, 142, 160)), Thickness = 2,
            Gap = 10, DashStyle = DividerDashStyle.Dash, Offset = .25
        });
        Controls.Add(new Divider
        {
            Orientation = Orientation.Vertical, Bounds = new(324, 8, 36, 156),
            Inset = 8, DashStyle = DividerDashStyle.Dot
        });
        var toggle = new Button { Text = "Mirror heading", Size = new(152, 40), AccessibleAutomationId = "divider.toggle" };
        Controls.Add(new Divider { Bounds = new(16, 96, 300, 60), Content = toggle, AccessibleName = "Direction" });
        toggle.Click += (_, _) =>
        {
            bool mirrored = heading.RightToLeft != RightToLeft.Yes;
            heading.RightToLeft = mirrored ? RightToLeft.Yes : RightToLeft.No;
            toggle.Text = mirrored ? "Restore heading" : "Mirror heading";
        };
    }
}
