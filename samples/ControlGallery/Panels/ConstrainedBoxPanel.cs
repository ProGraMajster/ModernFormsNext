using ModernFormsNext;
using System.Drawing;

namespace ControlGallery.Panels;

/// <summary>Shows the same button with default, video and square layout constraints.</summary>
public sealed class ConstrainedBoxPanel : Panel
{
    /// <summary>Creates a resizable preview and controls for changing its geometry.</summary>
    public ConstrainedBoxPanel()
    {
        var preview = new Button { Text = "Activate preview", AccessibleName = "Activate preview",
            AccessibleAutomationId = "preview", Margin = new Padding(4) };
        var box = Controls.Add(new ConstrainedBox { Dock = DockStyle.Fill, Padding = new Padding(12),
            Content = preview, AccessibleName = "Preview area" });
        var status = Controls.Add(new Label { Dock = DockStyle.Bottom, Height = 40, AccessibleName = "Preview bounds" });
        var bar = Controls.Add(new FlowLayoutPanel { Dock = DockStyle.Top, Height = 80 });
        var video = bar.Controls.Add(new Button { Text = "16:9", Width = 90 });
        var square = bar.Controls.Add(new Button { Text = "Square", Width = 90 });
        var reset = bar.Controls.Add(new Button { Text = "Reset", Width = 90 });
        int count = 0;
        void Report()
        {
            Rectangle bounds = box.ContentRectangle;
            status.Text = $"At ({bounds.X}, {bounds.Y})   {bounds.Width} × {bounds.Height} logical pixels   Activations {count}";
        }
        preview.Click += (_, _) => { count++; Report(); };
        preview.LocationChanged += (_, _) => Report();
        preview.SizeChanged += (_, _) => Report();
        video.Click += (_, _) => {
            box.ResetConstraints();
            box.AspectRatio = new Size(16, 9);
            box.SizeIncrement = new Size(32, 18);
        };
        square.Click += (_, _) => {
            box.ResetConstraints();
            box.AspectRatio = new Size(1, 1);
            box.WidthScale = .75;
            box.ContentAlignment = ModernFormsNext.ContentAlignment.MiddleRight;
        };
        reset.Click += (_, _) => box.ResetConstraints();
        Report();
    }
}
