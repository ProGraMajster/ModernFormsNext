using System.Drawing;
using ModernFormsNext.CodeGeneration.CSharp;
using ModernFormsNext.CodeGeneration.Reverse;
using ModernFormsNext.Designer.Services;
using ModernFormsNext.Designer.Surface;
using ModernFormsNext.Designing;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed class ExpanderDesignerTests
{
    [Fact]
    public void ExpanderRoundTripsScalarSettingsWithoutRuntimeChildrenOrFactory()
    {
        Assert.Contains(new DesignerToolboxService().GetItems(), item => item.TypeName == nameof(Expander));
        foreach (string name in new[] { "Header", "Content", "ContentFactory", "ToggleButton" })
        {
            var metadata = new DesignMetadataReader().ReadProperty(typeof(Expander).GetProperty(name)!);
            Assert.True(metadata.IsHidden);
            Assert.False(metadata.Serialize);
        }

        var document = new DesignDocument { Namespace = "Example", ClassName = "MainView", FormName = "MainView", Size = new(420, 300) };
        var node = new DesignControlNode { Name = "section", TypeName = nameof(Expander), Bounds = new(0, 0, 360, 180) };
        node.Properties["Dock"] = DesignPropertyValue.FromEnum(typeof(DockStyle).FullName!, "Top");
        node.Properties["Text"] = DesignPropertyValue.FromString("Profile");
        node.Properties["Direction"] = DesignPropertyValue.FromEnum(typeof(ExpandDirection).FullName!, "Up");
        node.Properties["HeaderAlignment"] = DesignPropertyValue.FromEnum(typeof(ContentAlignment).FullName!, "MiddleRight");
        node.Properties["ContentAlignment"] = DesignPropertyValue.FromEnum(typeof(ContentAlignment).FullName!, "BottomRight");
        node.Properties["IsExpanded"] = DesignPropertyValue.FromBoolean(true);
        node.Properties["ToggleOnRight"] = DesignPropertyValue.FromBoolean(true);
        node.Properties["Spacing"] = DesignPropertyValue.FromInt32(12);
        node.Properties["ToggleSize"] = DesignPropertyValue.FromInt32(48);
        document.Controls.Add(node);
        var saved = DesignDocumentSerializer.Default.Serialize(document);
        var reopened = DesignDocumentSerializer.Default.Deserialize(saved);
        using var preview = DesignerPagePreview.TryCreate(reopened.Controls[0], new Size(360, 180), out var error);
        Assert.Null(error);
        Assert.NotNull(preview);
        var section = Assert.IsType<Expander>(preview.Root);
        Assert.True(section.IsExpanded);
        Assert.Equal(ExpandDirection.Up, section.Direction);
        Assert.Equal(ContentAlignment.BottomRight, section.ContentAlignment);
        Assert.Null(section.Content);
        Assert.Null(section.ContentFactory);
        Assert.Empty(reopened.Controls[0].Children);
        Assert.Equal(saved, DesignDocumentSerializer.Default.Serialize(reopened));
        var result = new CSharpDesignerGenerator().Generate(reopened);
        Assert.True(result.Succeeded);
        foreach (string property in node.Properties.Keys) Assert.Contains("." + property + " =", result.Code);
        Assert.DoesNotContain("ContentFactory", result.Code);
        Assert.DoesNotContain("ToggleButton", result.Code);
        var parsed = new CSharpDesignerParser().Parse(result.Code);
        Assert.True(parsed.Success, string.Join("; ", parsed.Diagnostics.Select(d => d.Message)));
        Assert.Equal(result.Code, new CSharpDesignerGenerator().Generate(parsed.Document!).Code);
    }
}
