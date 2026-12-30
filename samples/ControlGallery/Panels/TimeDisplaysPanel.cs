using System;
using System.Globalization;
using ModernFormsNext;
using SkiaSharp;

namespace ControlGallery.Panels;

/// <summary>Compares a local clock with a UTC clock and a controllable countdown.</summary>
public sealed class TimeDisplaysPanel : Panel
{
    /// <summary>Builds the interactive gallery using the system time source.</summary>
    public TimeDisplaysPanel() : this(TimeProvider.System) { }

    internal TimeDisplaysPanel(TimeProvider source)
    {
        Controls.Add(new Label { Bounds = new(16, 12, 460, 28), Text = "Local time   /   24 hours" });
        Controls.Add(new ClockView(source) { Bounds = new(16, 40, 360, 54), AccessibleName = "Local time" });
        Controls.Add(new Label { Bounds = new(16, 104, 460, 28), Text = "UTC   /   12 hours with seconds" });
        Controls.Add(new ClockView(source)
        {
            Bounds = new(16, 132, 360, 54), TimeZone = TimeZoneInfo.Utc, Use24Hour = false,
            Culture = CultureInfo.GetCultureInfo("en-US"), ShowSeconds = true, Presentation = TimePresentation.Flip,
            DigitWidth = 26, CardColor = SKColors.MidnightBlue, DigitColor = SKColors.White, AccessibleName = "UTC"
        });
        var status = Controls.Add(new Label { Bounds = new(16, 196, 460, 28), Text = "Countdown" });
        var timer = Controls.Add(new CountdownView(source)
        {
            Bounds = new(16, 224, 360, 54), Presentation = TimePresentation.Segmented,
            ShowSeconds = true, DigitWidth = 24, AccessibleName = "Time remaining", AnnounceCompletion = true
        });
        timer.Completed += (_, _) => status.Text = "Finished";
        Add(16, 290, "Interval", () => { status.Text = "30 second interval"; timer.Start(TimeSpan.FromSeconds(30)); });
        Add(142, 290, "Deadline", () => { status.Text = "UTC deadline in 15 seconds"; timer.StartUntil(source.GetUtcNow().AddSeconds(15)); });
        Add(268, 290, "Pause", timer.Pause);
        Add(16, 338, "Resume", timer.Resume);
        Add(142, 338, "Restart", () => { status.Text = "Restarted"; timer.Restart(); });
        Add(268, 338, "Stop", () => { timer.Stop(); status.Text = "Stopped"; });
        Add(16, 386, "Style", () => timer.Presentation = (TimePresentation)(((int)timer.Presentation + 1) % 3));
        Add(142, 386, "Motion", () => timer.MotionEnabled = !timer.MotionEnabled);
        void Add(int x, int y, string text, Action action)
        {
            var button = Controls.Add(new Button { Bounds = new(x, y, 116, 38), Text = text });
            button.Click += (_, _) => action();
        }
    }
}
