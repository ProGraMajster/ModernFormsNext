using System.Globalization;
using ModernFormsNext;
using SkiaSharp;

namespace ControlGallery.Panels;

/// <summary>Shows a default reading alongside an interactive, customized counter.</summary>
public sealed class DotMatrixPanel : Panel
{
    /// <summary>Builds the two independent displays and a manual increment button.</summary>
    public DotMatrixPanel()
    {
        Controls.Add(new DotMatrixDisplay { Bounds = new(20, 20, 320, 50), Text = "-12.5 °C" });
        var counter = Controls.Add(new DotMatrixDisplay {
            Bounds = new(20, 90, 320, 65), Text = "★ 0000", FixedCells = 8,
            DotShape = DotMatrixShape.Square, DotDiameter = 4, DotSpacing = 2,
            TextAlign = ContentAlignment.MiddleRight, BackColor = SKColors.Black,
            Palette = new(SKColors.Cyan, new SKColor(25, 55, 60)), GlyphProvider = new Star()
        });
        int count = 0;
        var button = Controls.Add(new Button { Bounds = new(20, 175, 150, 36), Text = "Increment" });
        button.Click += (_, _) => {
            count = (count + 1) % 10000;
            counter.Text = "★ " + count.ToString("D4", CultureInfo.InvariantCulture);
        };
    }

    private sealed class Star : IDotMatrixGlyphProvider
    {
        public string? GetGlyph(string element, DotMatrixResolution resolution) =>
            element == "★" && resolution is { Columns: 5, Rows: 7 }
                ? "00100" + "00100" + "11111" + "01110" + "01110" + "10001" + "00000"
                : null;
    }
}
