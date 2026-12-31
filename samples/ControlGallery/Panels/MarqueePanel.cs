using ModernFormsNext;
using SkiaSharp;

namespace ControlGallery.Panels;

/// <summary>Shows default text motion, a finite bounce and a borrowed visual.</summary>
public sealed class MarqueePanel : BasePanel
{
    /// <summary>Creates a narrow status display with a separate stationary reading area.</summary>
    public MarqueePanel()
    {
        var status = Controls.Add(new Marquee
        {
            Bounds = new(16, 16, 240, 40), AccessibleAutomationId = "marquee.status",
            Text = "Platform 4 • Regional train to Gdańsk departs at 10:45"
        });
        Controls.Add(new Marquee
        {
            Bounds = new(16, 68, 240, 40), Text = "次の停車駅 • Next stop • Następny przystanek",
            Mode = MarqueeMode.Bounce, Duration = 2200, EndPause = 800, RepeatCount = 3
        });
        Controls.Add(new Marquee
        {
            Bounds = new(16, 120, 240, 40), Text = "Six stops on the blue line",
            Content = new MarqueeContent(new(420, 40), canvas =>
            {
                using var paint = new SKPaint { Color = SKColors.DodgerBlue, IsAntialias = true, StrokeWidth = 3 };
                canvas.DrawLine(10, 20, 410, 20, paint);
                for (int x = 10; x <= 410; x += 80) canvas.DrawCircle(x, 20, 8, paint);
            })
        });
        var reading = Controls.Add(new Label { AccessibleAutomationId = "marquee.reading", Bounds = new(16, 224, 340, 120), Multiline = true,
            Text = "First line controls. Focus to pause. Use arrows, Home, End or drag to read." });
        var play = Controls.Add(new Button { Bounds = new(16, 172, 84, 36), Text = "Play", AccessibleAutomationId = "marquee.play" });
        var read = Controls.Add(new Button { Bounds = new(108, 172, 120, 36), Text = "Read in place", AccessibleAutomationId = "marquee.read" });
        var flip = Controls.Add(new Button { Bounds = new(236, 172, 100, 36), Text = "Reverse", AccessibleAutomationId = "marquee.reverse" });
        play.Click += (_, _) => status.Play();
        read.Click += (_, _) => { status.Stop(); reading.Text = status.Text; };
        flip.Click += (_, _) => status.Reverse = !status.Reverse;
    }
}
