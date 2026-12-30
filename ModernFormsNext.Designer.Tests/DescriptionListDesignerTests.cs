using ModernFormsNext.CodeGeneration.CSharp;
using ModernFormsNext.CodeGeneration.Reverse;
using ModernFormsNext.Designer.Services;
using ModernFormsNext.Designer.Surface;
using ModernFormsNext.Designing;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed class DescriptionListDesignerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PersistedScalarsGenerateParseAndPreviewInEitherAuthoringOrder(bool reverse)
    {
        var tool = Assert.Single(new DesignerToolboxService().GetItems(), i => i.DisplayName == "DescriptionList");
        using var session = new DesignerSession();
        Assert.Equal(typeof(DescriptionList), session.ResolveControlType(tool.TypeName));
        var document = new DesignDocument { Namespace = "Example", ClassName = "MainView", FormName = "MainView", Size = new(760, 400) };
        var node = new DesignControlNode { Name = "details", TypeName = tool.TypeName, Bounds = new(12, 10, 640, 350) };
        var properties = new Dictionary<string, DesignPropertyValue>
        {
            ["Dock"] = DesignPropertyValue.FromEnum(typeof(DockStyle).FullName!, "None"),
            ["Columns"] = DesignPropertyValue.FromInt32(2),
            ["MinimumColumnWidth"] = DesignPropertyValue.FromInt32(240),
            ["Stacked"] = DesignPropertyValue.FromBoolean(true),
            ["LabelPercent"] = DesignPropertyValue.FromInt32(37),
            ["ShowBorder"] = DesignPropertyValue.FromBoolean(true),
            ["ShowSeparators"] = DesignPropertyValue.FromBoolean(true),
            ["ShowColon"] = DesignPropertyValue.FromBoolean(true),
            ["Gap"] = DesignPropertyValue.FromInt32(12),
            ["Title"] = DesignPropertyValue.FromString("Archive"),
            ["ValueAlignment"] = DesignPropertyValue.FromEnum(typeof(ContentAlignment).FullName!, "TopRight")
        };
        foreach (var pair in reverse ? properties.Reverse() : properties.AsEnumerable())
            node.Properties.Add(pair.Key, pair.Value);
        document.Controls.Add(node);
        var serializer = DesignDocumentSerializer.Default;
        var saved = serializer.Serialize(document);
        var reopened = serializer.Deserialize(saved);
        var generator = new CSharpDesignerGenerator();
        var generated = generator.Generate(reopened);
        Assert.True(generated.Succeeded, string.Join(Environment.NewLine, generated.Validation.Errors));
        Assert.DoesNotContain(".Culture =", generated.Code);
        var parsed = new CSharpDesignerParser().Parse(generated.Code);
        Assert.True(parsed.Success, string.Join(Environment.NewLine, parsed.Diagnostics.Select(d => d.Message)));
        var recovered = Assert.Single(parsed.Document!.Controls);
        Assert.Empty(recovered.Children);
        foreach (var pair in properties)
            Assert.Equal(pair.Value.Value, recovered.Properties[pair.Key].Value);
        Assert.Equal(generated.Code, generator.Generate(parsed.Document).Code);
        using var preview = new DescriptionList();
        var errors = new List<string>();
        DesignerSurfaceRenderer.ApplyPreviewProperties(preview, recovered, errors, includeLayout: false);
        Assert.Empty(errors);
        Assert.Equal(("Archive", 2, 240, 37, 12), (preview.Title, preview.Columns, preview.MinimumColumnWidth, preview.LabelPercent, preview.Gap));
        Assert.True(preview.ShowBorder && preview.ShowColon && preview.ShowSeparators && preview.Stacked);
        Assert.Equal(ContentAlignment.TopRight, preview.ValueAlignment);
        Assert.Empty(preview.GetFields());
    }
}
