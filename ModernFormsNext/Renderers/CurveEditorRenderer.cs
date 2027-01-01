namespace ModernFormsNext.Renderers;

internal sealed class CurveEditorRenderer : Renderer<CurveEditor>
{
    protected override void Render(CurveEditor control, PaintEventArgs e) => control.DrawCurve(e);
}
