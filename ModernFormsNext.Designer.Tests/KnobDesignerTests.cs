using System.Drawing;
using ModernFormsNext.CodeGeneration.CSharp;
using ModernFormsNext.CodeGeneration.Reverse;
using ModernFormsNext.Designer.Properties;
using ModernFormsNext.Designer.Services;
using ModernFormsNext.Designer.Surface;
using ModernFormsNext.Designing;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed class KnobDesignerTests
{
    [Theory]
    [InlineData("-150", "-110", "-121.1234567890123456789012345")]
    [InlineData("120", "180", "123.1234567890123456789012345")]
    public void ToolboxPropertyGridCodeAndInertPreviewPreserveDecimalRange(string minimum, string maximum, string value)
    {
        var item = Assert.Single(new DesignerToolboxService().GetItems(), i => i.TypeName == nameof(Knob));
        var document = new DesignDocument { Namespace = "Example", ClassName = "MainForm",
            FormName = "mainForm", Size = new DesignSize(400, 400) };
        var node = new DesignControlNode { Name = "gain", TypeName = item.TypeName, Bounds = new(12, 12, 150, 150) };
        document.Controls.Add(node);
        using var session = new DesignerSession();
        session.OpenDocument(document, "Knob.mfdesign");
        session.SelectNode(node);
        void Set(string name, string text)
        {
            var property = Assert.Single(new DesignerPropertyGridState(session).Properties, p => p.Name == name);
            Assert.True(property.TryCommit(text, out var error), error);
        }
        Set("Value", value);
        Set("Minimum", minimum);
        Set("Maximum", maximum);
        Set("SmallChange", "0.125");
        Set("SweepAngle", "120");
        Set("StartAngle", "-60.5");
        Set("KnobStyle", "Dial");
        Set("ShowTicks", "True");
        var serializer = DesignDocumentSerializer.Default;
        var reopened = serializer.Deserialize(serializer.Serialize(session.Document));
        var generated = new CSharpDesignerGenerator().Generate(reopened);
        Assert.True(generated.Succeeded, string.Join(Environment.NewLine, generated.Validation.Errors));
        Assert.Contains(value + "m", generated.Code);
        Assert.True(generated.Code.IndexOf(".Maximum =", StringComparison.Ordinal) < generated.Code.IndexOf(".Value =", StringComparison.Ordinal));
        Assert.True(generated.Code.IndexOf(".Minimum =", StringComparison.Ordinal) < generated.Code.IndexOf(".Value =", StringComparison.Ordinal));
        ShapeDesignerTests.AssertGeneratedCodeCompiles(generated.Code);
        var parsed = new CSharpDesignerParser().Parse(generated.Code);
        Assert.True(parsed.Success, string.Join(Environment.NewLine, parsed.Diagnostics.Select(d => d.Message)));
        var restored = Assert.Single(parsed.Document!.Controls);
        restored.Events.Add(nameof(Knob.ValueChanged), "ApplicationCallbackMustNotRun");
        using var preview = new Knob { Size = new(150, 150) };
        DesignerPreviewControl.Prepare(preview);
        var errors = new List<string>();
        DesignerSurfaceRenderer.ApplyPreviewProperties(preview, restored, errors, includeLayout: false);
        Assert.Empty(errors);
        Assert.True(preview.Site!.DesignMode);
        Assert.Equal(decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture), preview.Value);
        Assert.Equal(.125m, preview.SmallChange);
        Assert.Equal(299.5, preview.StartAngle);
        Assert.Equal(120, preview.SweepAngle);
        Assert.Equal(KnobStyle.Dial, preview.KnobStyle);
        Assert.True(preview.ShowTicks);
        var info = new SKImageInfo(150, 150);
        using var bitmap = new SKBitmap(info);
        using var canvas = new SKCanvas(bitmap);
        Assert.True(RuntimeControlPainter.TryPaint(new PaintEventArgs(info, canvas, 1), preview,
            preview.Size, preview.ClientRectangle, out _, out var error), error);
    }
}
