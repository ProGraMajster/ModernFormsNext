using ModernFormsNext;

namespace ControlGallery.Panels;

/// <summary>Demonstrates a full palette and a weighted partial palette with independent settings.</summary>
public sealed class PieMenuPanel : Panel
{
    /// <summary>Creates both menus and their keyboard-accessible reopen buttons.</summary>
    public PieMenuPanel()
    {
        var status = Controls.Add(new Label { Left = 12, Top = 8, Width = 590, Height = 32,
            Text = "Drag to a tool and release. F2 switches views. Escape goes back." });
        AddPalette(12, "Default ring", new PieMenu());
        AddPalette(308, "Weighted arc", new PieMenu
        {
            InnerRadius = 40, OuterRadius = 116, StartAngle = 135, SweepAngle = 270, GapAngle = 5
        });

        void AddPalette(int left, string name, PieMenu palette)
        {
            var show = Controls.Add(new Button { Left = left, Top = 46, Width = 280, Height = 36, Text = "Open " + name });
            palette.Left = left;
            palette.Top = 90;
            palette.AccessibleName = name;
            Controls.Add(palette);
            show.Click += (_, _) => palette.Open(new(140, 140));
            var brush = palette.Items.Add(new PieMenuItem { Text = "Brush", Weight = left == 12 ? 1 : 2, Checked = true });
            var colors = palette.Items.Add("Color", ImageLoader.Get("swatches.png"));
            colors.Items.Add("Indigo", onClick: (_, _) => Choose("Indigo"));
            colors.Items.Add("Amber", onClick: (_, _) => Choose("Amber"));
            var eraser = palette.Items.Add("Erase");
            palette.Items.Add("Paste").Enabled = false;
            brush.Command = new DelegateCommand(_ => Choose("Brush"));
            eraser.Command = new DelegateCommand(_ => Choose("Erase"));

            void Choose(string tool) => status.Text = $"{name} selected {tool}. Use Open to try again.";
        }
    }
}
