using System.Drawing;
using ModernFormsNext.Designer.Properties;
using ModernFormsNext.Designer.Services;
using ModernFormsNext.Designer.Surface;
using ModernFormsNext.Designing;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed partial class DesignerRuntimeLayoutParityTests
{
    [Fact]
    public void DotMatrixGridRoundTripsThroughGeneratedSourceAndRuntimePreview()
    {
        Assert.Contains(new DesignerToolboxService().GetItems(), item => item.TypeName == nameof(DotMatrixDisplay));
        var document = BasicDocument();
        var node = Node("readout", nameof(DotMatrixDisplay), 10, 10, 220, 80);
        document.Controls.Add(node);
        using var session = new DesignerSession();
        session.LoadDocument(document);
        session.SelectNode(node);
        var grid = new DesignerPropertyGridState(session);
        Assert.DoesNotContain(grid.Properties, p => p.Name is "GlyphProvider" or "Resolution" or "Palette" or "MatrixBounds");
        Commit(grid, "Text", "-2.5");
        Commit(grid, "FixedCells", "5");
        Commit(grid, "DotDiameter", "4");
        Commit(grid, "DotSpacing", "2");
        Commit(grid, "DotScale", "2");
        Commit(grid, "DotShape", "Square");
        Commit(grid, "ScalePolicy", "Device");
        Commit(grid, "TextAlign", "MiddleRight");
        Commit(grid, "Glow", "True");
        Commit(grid, "ShowInactiveDots", "False");
        Commit(grid, "HighContrast", "True");
        var serializer = DesignDocumentSerializer.Default;
        var restored = serializer.Deserialize(serializer.Serialize(document));
        using var runtime = CompileAndCreateGeneratedRoot(restored);
        var readout = Assert.IsType<DotMatrixDisplay>(Assert.Single(Assert.IsAssignableFrom<Control>(runtime.Instance).Controls));
        Assert.Equal("-2.5", readout.Text);
        Assert.Equal((5, 4, 2, 2f), (readout.FixedCells, readout.DotDiameter, readout.DotSpacing, readout.DotScale));
        Assert.Equal((DotMatrixShape.Square, DotMatrixScaling.Device, ContentAlignment.MiddleRight),
            (readout.DotShape, readout.ScalePolicy, readout.TextAlign));
        Assert.True(readout.Glow && readout.HighContrast && !readout.ShowInactiveDots);
        using var bitmap = new SKBitmap(220, 80);
        using var canvas = new SKCanvas(bitmap);
        Assert.True(RuntimeControlPainter.TryPaint(new PaintEventArgs(bitmap.Info, canvas, 1), readout,
            new Size(220, 80), new Rectangle(0, 0, 220, 80), out var diagnostics, out var error), error);
        Assert.True(diagnostics.VisibleSampleCount > 0);
        Assert.True(readout.IsClipped);
    }
}
