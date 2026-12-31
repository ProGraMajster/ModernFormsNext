using ModernFormsNext;

namespace ControlGallery.Panels;

/// <summary>Interactive opacity transfer function with a normalized background histogram.</summary>
public sealed class CurveEditorPanel : Panel
{
    /// <summary>Creates the same example used by the native input smoke test.</summary>
    public CurveEditorPanel()
    {
        Editor = Controls.Add(new CurveEditor {
            AccessibleName = "Opacity transfer", AccessibleAutomationId = "gallery.opacity",
            Left = 12, Top = 12, Width = 276, Height = 168,
            Curve = new CurveModel([new(1, 0, 0), new(3, .5, .5), new(2, 1, 1)],
                interpolation: CurveInterpolation.Smooth),
            SnapY = .05,
            Histogram = [.1, .25, .55, .7, .48, .33, .5, .8, .9, .62, .34, .2]
        });
        var mode = Controls.Add(new CheckBox { Left = 12, Top = 184, Width = 110, Text = "Smooth", Checked = true });
        mode.CheckedChanged += (_, _) => Editor.Interpolation = mode.Checked ? CurveInterpolation.Smooth : CurveInterpolation.Linear;
        var grid = Controls.Add(new CheckBox { Left = 148, Top = 184, Width = 110, Text = "Grid", Checked = true });
        grid.CheckedChanged += (_, _) => Editor.ShowGrid = grid.Checked;
        var readout = Controls.Add(new Label { Left = 12, Top = 218, Width = 288, Height = 26 });
        void RefreshPoint() => readout.Text = Editor.SelectedPoint is { } p
            ? $"Point {p.Id}    X {p.X:0.###}    Opacity {p.Y:P0}" : "No point selected";
        Editor.CurveChanged += (_, _) => RefreshPoint();
        Editor.SelectedPointChanged += (_, _) => RefreshPoint();
        RefreshPoint();
        Controls.Add(new Label { Left = 12, Top = 246, Width = 520, Height = 26, Text = "Click to add, drag to edit, right-click to remove. Esc cancels." });
        Controls.Add(new Label { Left = 12, Top = 274, Width = 520, Height = 26, Text = "Page Up/Down selects a point. Use arrows, Insert or Delete to edit." });
    }

    /// <summary>Gets the editable curve owned by this panel.</summary>
    public CurveEditor Editor { get; }
}
