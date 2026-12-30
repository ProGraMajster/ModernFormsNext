using System;
using ModernFormsNext;
using SkiaSharp;

namespace ControlGallery.Panels;

/// <summary>Steps through simulated numerical metrics. No device or media source is used.</summary>
public sealed class AudioLevelMeterPanel : Panel
{
    private readonly AudioLevelMeter levels;
    private readonly AudioLevelMeter spectrum;
    private int step;

    /// <summary>Creates a default meter and an independently configured spectrum.</summary>
    public AudioLevelMeterPanel()
    {
        Controls.Add(new Label { Text = "Simulated levels and bands (no device)", Left = 12, Top = 8, Width = 360 });
        levels = Controls.Add(new AudioLevelMeter { Left = 12, Top = 40, AccessibleName = "Simulated levels" });
        spectrum = Controls.Add(new AudioLevelMeter
        {
            Left = 12, Top = 100, Width = 320, Height = 120, AccessibleName = "Simulated spectrum",
            MirroredSpectrum = true, Orientation = Orientation.Vertical, Logarithmic = true,
            LevelColor = SKColors.Teal, WarningColor = SKColors.Gold, SegmentSpacing = 2, RefreshRate = 30
        });
        levels.Reset("Left", "Right");
        spectrum.Reset("Left", "Right");
        var next = Controls.Add(new Button { Left = 12, Top = 232, Width = 100, Text = "Next reading" });
        next.Click += (_, _) => Next();
        var pause = Controls.Add(new Button { Left = 120, Top = 232, Text = "Pause" });
        pause.Click += (_, _) =>
        {
            levels.Paused = spectrum.Paused = !levels.Paused;
            pause.Text = levels.Paused ? "Resume" : "Pause";
            next.Enabled = !levels.Paused;
        };
        var reset = Controls.Add(new Button { Left = 208, Top = 232, Text = "Reset" });
        reset.Click += (_, _) =>
        {
            levels.Reset();
            spectrum.Reset();
            step = 0;
        };
        var log = Controls.Add(new CheckBox { Left = 12, Top = 270, Width = 180, Text = "Logarithmic bands", Checked = true });
        log.CheckedChanged += (_, _) => spectrum.Logarithmic = log.Checked;
        var rotate = Controls.Add(new Button { Left = 200, Top = 270, Width = 130, Text = "Rotate spectrum" });
        rotate.Click += (_, _) => spectrum.Orientation = spectrum.Orientation == Orientation.Vertical
            ? Orientation.Horizontal : Orientation.Vertical;
        Next();
    }

    private void Next()
    {
        int phase = step % 4;
        TimeSpan time = TimeSpan.FromMilliseconds(100L * step++);
        ReadOnlySpan<float> pair = [phase == 1 ? 1f : .25f, .2f * phase];
        Span<float> bands = stackalloc float[16];
        for (int i = 0; i < bands.Length; i++)
            bands[i] = ((i * 7 + phase * 3) % 17) / 16f;
        levels.TrySubmit(levels.StreamToken, time, pair);
        spectrum.TrySubmit(spectrum.StreamToken, time, pair, bands);
    }
}
