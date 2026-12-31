using ModernFormsNext.CodeGeneration.CSharp;
using ModernFormsNext.CodeGeneration.Reverse;
using ModernFormsNext.Designer.Properties;
using ModernFormsNext.Designer.Services;
using ModernFormsNext.Designer.Surface;
using ModernFormsNext.Designing;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed class CurveEditorDesignerTests
{
    [Fact]
    public void ToolboxGridLiteralPreviewAndBothFormatsPreserveKnots()
    {
        const string data = "-1,1,0,1,True;3,-1,0;7,0,0.75;4,1,0";
        var item = Assert.Single(new DesignerToolboxService().GetItems(), i => i.DisplayName == "CurveEditor");
        using var session = new DesignerSession();
        Assert.Equal(typeof(CurveEditor), session.ResolveControlType(item.TypeName));
        var document = new DesignDocument { Namespace = "Example", ClassName = "MainForm", FormName = "mainForm", Size = new(500, 400) };
        var node = new DesignControlNode { TypeName = item.TypeName, Name = "curve", Bounds = new(10, 10, 320, 200) };
        node.Properties["Dock"] = DesignPropertyValue.FromEnum(typeof(DockStyle).FullName!, "None");
        document.Controls.Add(node);
        session.OpenDocument(document, "Curve.mfdesign");
        session.SelectNode(node);
        var properties = new DesignerPropertyGridState(session).Properties;
        Assert.DoesNotContain(properties, p => p.Name is "Curve" or "Points" or "SelectedPoint" or "Histogram");
        Assert.True(Assert.Single(properties, p => p.Name == "CurveData").TryCommit(data, out var error), error);
        Assert.True(Assert.Single(properties, p => p.Name == "Interpolation").TryCommit("Smooth", out error), error);
        var serializer = DesignDocumentSerializer.Default;
        var saved = serializer.Deserialize(serializer.Serialize(session.Document));
        var generator = new CSharpDesignerGenerator();
        var result = generator.Generate(saved);
        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Validation.Errors));
        Assert.Contains(data, result.Code);
        var parsed = new CSharpDesignerParser().Parse(result.Code);
        Assert.True(parsed.Success, string.Join(Environment.NewLine, parsed.Diagnostics.Select(d => d.Message)));
        Assert.Equal(result.Code, generator.Generate(parsed.Document!).Code);
        using var preview = new CurveEditor();
        DesignerPreviewControl.Prepare(preview);
        var errors = new List<string>();
        DesignerSurfaceRenderer.ApplyPreviewProperties(preview, saved.Controls.Single(), errors, includeLayout: false);
        Assert.Empty(errors);
        Assert.Equal(data, preview.CurveData);
        Assert.Equal(CurveInterpolation.Smooth, preview.Interpolation);
        Assert.Equal(.75, preview.Evaluate(0));
        using var bitmap = new SKBitmap(320, 200);
        using var canvas = new SKCanvas(bitmap);
        Assert.True(RuntimeControlPainter.TryPaint(new PaintEventArgs(bitmap.Info, canvas, 1), preview,
            preview.Size, new(0, 0, 320, 200), out _, out error), error);
    }
}
