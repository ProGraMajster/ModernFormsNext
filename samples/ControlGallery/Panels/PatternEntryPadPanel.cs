using ModernFormsNext;
using SkiaSharp;
using System.Drawing;

namespace ControlGallery.Panels;

/// <summary>Demonstrates a default pad and a numbered exercise without displaying entered sequences.</summary>
public sealed class PatternEntryPadPanel : Panel
{
    /// <summary>Builds two independent exercises with keyboard instructions and an alternative task.</summary>
    public PatternEntryPadPanel()
    {
        AutoScroll = true;
        AddLabel("Drag between dots. Or move with arrows and choose with Space.", 12, 8, 640);
        AddLabel("Enter finishes. Escape cancels. F2 offers another task.", 12, 42, 640);
        AddLabel("Default", 12, 82, 240);
        AddLabel("Choose 3 or more", 276, 82, 300);
        var basic = Controls.Add(new PatternEntryPad { Left = 12, Top = 120, AccessibleName = "Free exercise" });
        var numbered = Controls.Add(new PatternEntryPad
        {
            Left = 276, Top = 120, Width = 320, Columns = 4, MinimumLength = 3,
            ShowNodeNumbers = true, DotDiameter = 40, PathWidth = 6, PathColor = new SKColor(0, 132, 124),
            AllowRepeats = true, ConcealTrace = true, AccessibleName = "Numbered exercise"
        });
        var conceal = Controls.Add(new CheckBox
        {
            Bounds = new Rectangle(276, 368, 320, 42), Text = "Hide numbered trace", Checked = true
        });
        conceal.CheckedChanged += (_, _) => numbered.ConcealTrace = conceal.Checked;
        var reset = Controls.Add(new Button { Text = "Reset both", Bounds = new Rectangle(12, 368, 220, 42) });
        var status = AddLabel("Ready", 12, 422, 580);
        var alternative = Controls.Add(new Button
        {
            Text = "Alternative task • select this button", Bounds = new Rectangle(12, 468, 580, 48)
        });
        alternative.Click += (_, _) => status.Text = "Alternative completed";
        reset.Click += (_, _) => { basic.Reset(); numbered.Reset(); status.Text = "Ready"; };
        foreach (var pad in new[] { basic, numbered })
        {
            pad.PatternCompleted += (_, _) => status.Text = "Exercise completed";
            pad.AlternativeRequested += (_, _) => alternative.Select();
        }
    }

    private Label AddLabel(string text, int x, int y, int width)
        => Controls.Add(new Label { Text = text, Bounds = new Rectangle(x, y, width, 34) });
}
