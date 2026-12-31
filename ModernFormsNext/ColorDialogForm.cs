using System.Drawing;
using SkiaSharp;

namespace ModernFormsNext;

internal class ColorDialogForm : Form
{
    private readonly ColorPicker picker;
    public SKColor SelectedColor => picker.Value!.Value;

    public ColorDialogForm(SKColor initialColor)
    {
        Text = "Select Color";
        ClientSize = new Size(760, 520);
        StartPosition = FormStartPosition.CenterParent;
        Resizeable = AllowMaximize = AllowMinimize = false;
        picker = Controls.Add(new ColorPicker { Modal = true, Value = initialColor, Bounds = new(8, 8, 744, 448) });
        var hsl = new Label { Bounds = new(16, 464, 510, 44), AutoSize = false };
        Controls.Add(hsl);
        void UpdateReadout()
        {
            ColorHelper.ToHsl(picker.PreviewValue!.Value, out float h, out float s, out float l);
            hsl.Text = $"HSL  {h:0.##}°  {s:P1}  {l:P1}";
        }
        picker.PreviewChanged += (_, _) => UpdateReadout();
        UpdateReadout();
        var ok = Controls.Add(new Button { Text = "OK", Bounds = new(540, 464, 96, 44) });
        var cancel = Controls.Add(new Button { Text = "Cancel", Bounds = new(644, 464, 96, 44) });
        ok.Click += (_, _) =>
        {
            picker.Commit();
            DialogResult = DialogResult.OK;
            Close();
        };
        cancel.Click += (_, _) =>
        {
            picker.Cancel();
            DialogResult = DialogResult.Cancel;
            Close();
        };
    }
}
