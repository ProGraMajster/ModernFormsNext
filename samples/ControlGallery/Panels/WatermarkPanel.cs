using ModernFormsNext;
using SkiaSharp;

namespace ControlGallery.Panels;

/// <summary>Demonstrates local watermark defaults and an independently scrolling preview.</summary>
public sealed class WatermarkPanel : Panel
{
    /// <summary>Creates two editable previews with live placement and visibility controls.</summary>
    public WatermarkPanel()
    {
        var defaults = Controls.Add(new Panel { Bounds = new(12, 12, 400, 120), Watermark = new() });
        defaults.Controls.Add(new TextBox { Bounds = new(16, 40, 300, 32), Text = "Edit through the default watermark" });
        var preview = Controls.Add(new Panel { Bounds = new(12, 152, 400, 220), AutoScroll = true });
        var custom = new WatermarkLayer {
            SecondaryText = "LOCAL PREVIEW", Rotation = -12, Opacity = .38f,
            TileSize = new(200, 96), Gap = new(12, 16), ScrollWithContent = true,
            Painter = static (canvas, bounds) => {
                using var ink = new SKPaint { Color = SKColors.SteelBlue, IsAntialias = true };
                canvas.DrawCircle(26, bounds.MidY, 10, ink);
            }
        };
        preview.Watermark = custom;
        var action = preview.Controls.Add(new Button { Bounds = new(16, 16, 208, 36), Text = "Count clicks" });
        int clicks = 0;
        action.Click += (_, _) => action.Text = $"Clicks: {++clicks}";
        preview.Controls.Add(new TextBox { Bounds = new(16, 90, 280, 32), Text = "Scroll down to the last line" });
        preview.Controls.Add(new Label { Bounds = new(16, 480, 300, 30), Text = "End of the preview" });
        var mode = Controls.Add(new Button { Bounds = new(12, 388, 190, 36), Text = "Pin to viewport" });
        mode.Click += (_, _) => {
            custom = custom with { ScrollWithContent = !custom.ScrollWithContent };
            mode.Text = custom.ScrollWithContent ? "Pin to viewport" : "Move with content";
            if (preview.Watermark is not null) preview.Watermark = custom;
        };
        var toggle = Controls.Add(new Button { Bounds = new(216, 388, 196, 36), Text = "Hide annotation" });
        toggle.Click += (_, _) => {
            preview.Watermark = preview.Watermark is null ? custom : null;
            toggle.Text = preview.Watermark is null ? "Show annotation" : "Hide annotation";
        };
    }
}
