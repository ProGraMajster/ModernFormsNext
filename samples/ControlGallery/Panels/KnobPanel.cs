using ModernFormsNext;

namespace ControlGallery.Panels;

/// <summary>Compares continuous and stepped rotary input with a keyboard alternative.</summary>
public sealed class KnobPanel : Panel
{
    /// <summary>Creates two independent controls with live and committed value labels.</summary>
    public KnobPanel()
    {
        Controls.Add(new Label { Left = 16, Top = 12, Width = 420, Height = 32,
            Text = "Drag around the center or use arrows, +/−, Home and End." });
        AddExample(16, KnobStyle.Arc, "Continuous");
        AddExample(204, KnobStyle.Dial, "Half steps");
    }

    private void AddExample(int left, KnobStyle style, string caption)
    {
        Controls.Add(new Label { Left = left, Top = 52, Width = 164, Text = caption });
        var knob = Controls.Add(new Knob {
            Left = left, Top = 84, Width = 144, Height = 144, KnobStyle = style,
            StartAngle = 300, SweepAngle = 120, Maximum = 120, Value = 59,
            SmallChange = .5m, ShowTicks = style == KnobStyle.Dial, SnapToSteps = style == KnobStyle.Dial,
            AccessibleName = caption, AccessibleAutomationId = "gallery.knob." + style
        });
        var status = Controls.Add(new Label { Left = left, Top = 240, Width = 170, Text = "Ready" });
        knob.ValueChanged += (_, _) => status.Text = $"Value {knob.Value:0.##}";
        knob.ValueCommitted += (_, _) => status.Text = $"Committed {knob.Value:0.##}";
    }
}
