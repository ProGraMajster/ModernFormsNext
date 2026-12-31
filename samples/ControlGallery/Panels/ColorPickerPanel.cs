using ModernFormsNext;
using SkiaSharp;

namespace ControlGallery.Panels;

/// <summary>Previews a local accent and applies it to the Gallery only on commit.</summary>
public sealed class ColorPickerPanel : Panel
{
    /// <summary>Creates inline, compact and modal editors for the same theme accent.</summary>
    public ColorPickerPanel()
    {
        var sample = new Label { Text = "Accent preview", AutoSize = false };
        var inline = new ColorPicker
        {
            Dock = DockStyle.Fill, Value = Theme.AccentColor, DefaultColor = Theme.AccentColor,
            ShowDefault = true, UseHueRing = true, PreviewContent = sample
        };
        inline.AddPresets("Accent", ("Ocean", SKColors.Teal), ("Plum", SKColors.Purple), ("Amber", SKColors.Orange));
        var compact = new ColorPicker { Compact = true, Dock = DockStyle.Top, Height = 44, Value = inline.Value };
        var modal = new Button { Text = "Edit accent in ColorDialog", Dock = DockStyle.Top, Height = 44 };
        Controls.Add(inline);
        Controls.Add(compact);
        Controls.Add(modal);

        void ShowPreview(SKColor color)
        {
            sample.BackColor = color;
            sample.ForeColor = color.Green > 145 ? SKColors.Black : SKColors.White;
        }

        void Apply(SKColor color)
        {
            Theme.AccentColor = color;
            if (inline.Value != color || inline.PreviewValue != color) inline.Value = color;
            if (compact.Value != color || compact.PreviewValue != color) compact.Value = color;
            ShowPreview(color);
        }

        ShowPreview(Theme.AccentColor);
        inline.PreviewChanged += (_, _) => ShowPreview(inline.PreviewValue!.Value);
        inline.Committed += (_, _) => Apply(inline.Value!.Value);
        compact.Committed += (_, _) => Apply(compact.Value!.Value);
        modal.Click += async (_, _) =>
        {
            if (FindForm() is not { } owner) return;
            var dialog = new ColorDialog { Color = Theme.AccentColor };
            if (await dialog.ShowDialog(owner) == DialogResult.OK && FindForm() == owner)
                Apply(dialog.Color);
        };
    }
}
