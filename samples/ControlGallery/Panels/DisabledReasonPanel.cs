using ModernFormsNext;

namespace ControlGallery.Panels;

/// <summary>Shows inline and compact help outside a disabled date group.</summary>
public sealed class DisabledReasonPanel : Panel
{
    /// <summary>Creates an interactive demonstration with independent help buttons.</summary>
    public DisabledReasonPanel()
    {
        var save = Controls.Add(new Button { Text = "Save", Enabled = false, Bounds = new(12, 12, 208, 40) });
        Controls.Add(new DisabledReasonPresenter {
            Target = save, Reason = "Select a row", Bounds = new(12, 60, 208, 44)
        });
        var dates = Controls.Add(new Panel { Enabled = false, Bounds = new(12, 120, 208, 44) });
        var date = dates.Controls.Add(new DateTimePicker { AccessibleName = "Due date", Dock = DockStyle.Fill });
        Controls.Add(new DisabledReasonPresenter {
            Target = date, Reason = "Choose a project.", IndicatorText = "Why no date?",
            Details = "Dates belong to a project.", IncludeInherited = true, Bounds = new(12, 172, 208, 44)
        });
        var toggle = Controls.Add(new CheckBox { Text = "Row and project selected", Bounds = new(12, 232, 228, 44) });
        toggle.CheckedChanged += (_, _) => save.Enabled = dates.Enabled = toggle.Checked;
    }
}
