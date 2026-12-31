using ModernFormsNext.CodeGeneration.CSharp;
using ModernFormsNext.CodeGeneration.Reverse;
using ModernFormsNext.Designing;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed class ColorPickerDesignerTests
{
    [Fact]
    public void ScalarPropertiesSurviveSerializationGenerationAndReverseParsing()
    {
        var node = new DesignControlNode { Name = "picker", TypeName = nameof(ColorPicker) };
        node.Properties[nameof(ColorPicker.UseHueRing)] = DesignPropertyValue.FromBoolean(true);
        node.Properties[nameof(ColorPicker.ShowHexPrefix)] = DesignPropertyValue.FromBoolean(false);
        node.Properties[nameof(ColorPicker.Spacing)] = DesignPropertyValue.FromInt32(8);
        var document = new DesignDocument
        {
            Namespace = "ColorTests", ClassName = "MainForm", FormName = "MainForm", Controls = { node }
        };
        var serializer = DesignDocumentSerializer.Default;
        var generated = new CSharpDesignerGenerator().Generate(serializer.Deserialize(serializer.Serialize(document)));
        Assert.True(generated.Succeeded, string.Join(Environment.NewLine, generated.Validation.Errors));
        var parsed = new CSharpDesignerParser().Parse(generated.Code);
        Assert.True(parsed.Success, string.Join(Environment.NewLine, parsed.Diagnostics.Select(d => d.Message)));
        var result = Assert.Single(parsed.Document!.Controls);
        Assert.EndsWith("ColorPicker", result.TypeName);
        foreach (var pair in node.Properties)
            Assert.Equal(pair.Value.Value, result.Properties[pair.Key].Value);
        Assert.DoesNotContain("PreviewContent", generated.Code);
        Assert.DoesNotContain("ActionContent", generated.Code);
    }
}
