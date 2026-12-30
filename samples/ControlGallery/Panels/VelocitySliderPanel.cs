using System;
using ModernFormsNext;

namespace ControlGallery.Panels;

/// <summary>Demonstrates a default scroll request and a customized timeline preview without media dependencies.</summary>
public sealed class VelocitySliderPanel : Panel
{
    internal readonly Panel List;
    internal readonly VelocitySlider ScrollRate;
    internal readonly VelocitySlider PreviewRate;
    internal readonly ProgressBar Timeline;

    /// <summary>Creates two independent examples. Hold an arrow or drag away from the center.</summary>
    public VelocitySliderPanel()
    {
        AutoScroll = true;
        Controls.Add(new Label { Text = "Hold right to scroll down, left to go back.", Bounds = new(16, 12, 420, 32) });
        List = Controls.Add(new Panel { AutoScroll = true, Bounds = new(16, 50, 320, 144) });
        for (int i = 0; i < 40; i++)
            List.Controls.Add(new Label { Bounds = new(6, i * 32, 220, 30), Text = $"Chapter {i + 1}" });
        ScrollRate = Controls.Add(new VelocitySlider { AccessibleName = "Chapter scroll speed", Bounds = new(16, 200, 320, 48) });
        ScrollRate.Repeat += VelocityAdapters.Scroll(List.VerticalScrollProperties, 260);

        var caption = Controls.Add(new Label { Bounds = new(16, 270, 400, 32), Text = "Preview at 60 of 120 seconds" });
        Timeline = Controls.Add(new ProgressBar { Bounds = new(16, 306, 320, 22), Maximum = 120, Value = 60 });
        PreviewRate = Controls.Add(new VelocitySlider
        {
            AccessibleName = "Preview speed", Bounds = new(16, 340, 320, 48),
            DeadZone = .2, ResponseExponent = 2, Step = .05, KeyboardStep = .25,
            PositiveColor = Theme.AccentColor2, AnimateReturn = false
        });
        double seconds = 60;
        PreviewRate.Repeat += VelocityAdapters.SeekPreview(delta =>
        {
            seconds = Math.Clamp(seconds + delta.TotalSeconds, 0, 120);
            int next = (int)Math.Round(seconds);
            if (next == Timeline.Value) return;
            Timeline.Value = next;
            caption.Text = $"Preview at {next} of 120 seconds";
        }, 30);
    }
}
