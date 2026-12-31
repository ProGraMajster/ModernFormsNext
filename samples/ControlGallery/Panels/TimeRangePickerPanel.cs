using ModernFormsNext;

namespace ControlGallery.Panels;

/// <summary>Shows default, constrained and popup local time ranges side by side in one workflow.</summary>
public sealed class TimeRangePickerPanel : BasePanel
{
    /// <summary>Creates three independent editors and a committed-value readout.</summary>
    public TimeRangePickerPanel()
    {
        Controls.Add(new Label { Bounds = new(12, 8, 650, 30), Text = "Default · Space enables a time, F6 changes ends, Enter applies, Escape cancels." });
        var standard = Controls.Add(new TimeRangePicker { Location = new(12, 40), AccessibleName = "Default hours" });
        Controls.Add(new Label { Bounds = new(12, 210, 630, 30), Text = "Quiet hours · both times required, maximum twelve hours" });
        var quiet = Controls.Add(new TimeRangePicker {
            Bounds = new(12, 244, 320, 234), AccessibleName = "Quiet hours",
            CultureName = "en-GB", Format = "HH:mm:ss", StepSeconds = 30,
            StartPrompt = "Mute", EndPrompt = "Resume", Separator = "to",
            Rules = new() { AllowOpenEnds = false, MaximumLength = System.TimeSpan.FromHours(12) },
            Value = new(new(22, 0), new(6, 0))
        });
        var preset = Controls.Add(new Button { Bounds = new(350, 274, 184, 44), Text = "Stage 23:00 – 07:00" });
        preset.Click += (_, _) => quiet.ApplyPreset(new(new(23, 0), new(7, 0)));
        var popup = Controls.Add(new TimeRangePicker { Bounds = new(12, 492, 440, 48),
            AccessibleName = "Popup hours", PopupMode = true, CultureName = "en-US",
            Format = "hh:mm tt", Value = new(new(9, 0), new(17, 0)) });
        var status = Controls.Add(new Label { Bounds = new(12, 552, 640, 36), Text = "Apply a range to see the committed pair." });
        foreach (var picker in new[] { standard, quiet, popup })
            picker.ValueChanged += (_, _) => status.Text = $"{picker.AccessibleName} · {picker.Start:HH:mm:ss} – {picker.End:HH:mm:ss}";
    }
}
