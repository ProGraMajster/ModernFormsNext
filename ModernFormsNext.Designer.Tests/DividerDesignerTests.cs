using System.ComponentModel;
using ModernFormsNext.CodeGeneration.CSharp;
using ModernFormsNext.CodeGeneration.Reverse;
using ModernFormsNext.Designer.Services;
using ModernFormsNext.Designer.Surface;
using ModernFormsNext.Designing;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed class DividerDesignerTests
{
    [Fact]
    public void ToolboxPreviewAndGeneratedSourceRoundTripOnlyScalarState()
    {
        var item = Assert.Single(new DesignerToolboxService().GetItems(), i => i.DisplayName == nameof(Divider));
        using var session = new DesignerSession();
        Assert.Equal(typeof(Divider), session.ResolveControlType(item.TypeName));
        var reader = new DesignMetadataReader();
        foreach (string name in new[] { "Content", "Image", "RuleBrush" })
        {
            var descriptor = TypeDescriptor.GetProperties(typeof(Divider))[name]!;
            Assert.False(descriptor.IsBrowsable);
            Assert.Equal(DesignerSerializationVisibility.Hidden, descriptor.SerializationVisibility);
            Assert.False(reader.ReadProperty(typeof(Divider).GetProperty(name)!).Serialize);
        }
        var document = new DesignDocument { Namespace = "Settings", ClassName = "MainView", FormName = "MainView", Size = new(400, 300) };
        var node = new DesignControlNode { Name = "section", TypeName = item.TypeName, Bounds = new(4, 8, 300, 42) };
        var values = new Dictionary<string, object>
        {
            ["Alignment"] = DividerAlignment.Far, ["DashStyle"] = DividerDashStyle.Dot, ["Gap"] = 10,
            ["Inset"] = 5, ["Offset"] = .375, ["Thickness"] = 1.5, ["Orientation"] = Orientation.Vertical,
            ["DesiredLength"] = 280, ["Wrap"] = true, ["Text"] = "Network", ["AutoSize"] = true
        };
        foreach (var pair in values)
        {
            var metadata = reader.ReadProperty(typeof(Divider).GetProperty(pair.Key)!);
            Assert.True(metadata.Serialize, pair.Key);
            node.Properties[pair.Key] = DesignPropertyValue.FromObject(pair.Value);
        }
        // Preserve the explicit dock selection before canonical property sorting.
        node.Properties["Dock"] = DesignPropertyValue.FromObject(DockStyle.None);
        document.Controls.Add(node);
        var reopened = DesignDocumentSerializer.Default.Deserialize(DesignDocumentSerializer.Default.Serialize(document));
        using var preview = DesignerPagePreview.TryCreate(reopened.Controls[0], new(300, 42), out var error);
        Assert.Null(error);
        Assert.NotNull(preview);
        var generator = new CSharpDesignerGenerator();
        var result = generator.Generate(reopened);
        Assert.True(result.Succeeded);
        foreach (string name in values.Keys) Assert.Contains("." + name + " = ", result.Code);
        var parsed = new CSharpDesignerParser().Parse(result.Code);
        Assert.True(parsed.Success, string.Join(", ", parsed.Diagnostics.Select(d => d.Message)));
        Assert.Equal(result.Code, generator.Generate(parsed.Document!).Code);
    }
}
