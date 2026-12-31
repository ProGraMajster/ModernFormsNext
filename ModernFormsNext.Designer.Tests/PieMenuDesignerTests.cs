using ModernFormsNext.CodeGeneration.CSharp;
using ModernFormsNext.CodeGeneration.Reverse;
using ModernFormsNext.Designer.Services;
using ModernFormsNext.Designer.Surface;
using ModernFormsNext.Designing;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed class PieMenuDesignerTests
{
    [Fact]
    public void PieMenuScalarPropertiesSurvivePreviewGenerationAndReopen()
    {
        Assert.Contains(new DesignerToolboxService().GetItems(), item => item.TypeName == nameof(PieMenu));
        var document = new DesignDocument { Namespace = "Tools", ClassName = "Palette", FormName = "Palette", Size = new(460, 400) };
        var node = new DesignControlNode { Name = "tools", TypeName = nameof(PieMenu), Bounds = new(0, 0, 280, 320) };
        node.Properties[nameof(Control.Dock)] = DesignPropertyValue.FromEnum(typeof(DockStyle).FullName!, "None");
        node.Properties[nameof(PieMenu.InnerRadius)] = DesignPropertyValue.FromInt32(32);
        node.Properties[nameof(PieMenu.OuterRadius)] = DesignPropertyValue.FromInt32(110);
        node.Properties[nameof(PieMenu.StartAngle)] = DesignPropertyValue.FromDouble(15.5);
        node.Properties[nameof(PieMenu.SweepAngle)] = DesignPropertyValue.FromDouble(260.5);
        node.Properties[nameof(PieMenu.GapAngle)] = DesignPropertyValue.FromDouble(3.5);
        node.Properties[nameof(PieMenu.ListMode)] = DesignPropertyValue.FromBoolean(true);
        document.Controls.Add(node);
        var saved = DesignDocumentSerializer.Default.Serialize(document);
        var reopened = DesignDocumentSerializer.Default.Deserialize(saved);
        using var preview = DesignerPagePreview.TryCreate(reopened.Controls[0], new(280, 320), out var error);
        Assert.Null(error);
        var menu = Assert.IsType<PieMenu>(preview!.Root);
        Assert.Equal((32, 110, 15.5, 260.5, 3.5, true),
            (menu.InnerRadius, menu.OuterRadius, menu.StartAngle, menu.SweepAngle, menu.GapAngle, menu.ListMode));
        Assert.Empty(menu.Items);
        var generated = new CSharpDesignerGenerator().Generate(reopened);
        Assert.True(generated.Succeeded);
        foreach (string key in node.Properties.Keys.Where(k => k != "Dock"))
            Assert.Contains("." + key + " =", generated.Code);
        Assert.DoesNotContain(".Items", generated.Code);
        var parsed = new CSharpDesignerParser().Parse(generated.Code);
        Assert.True(parsed.Success, string.Join(", ", parsed.Diagnostics.Select(d => d.Message)));
        Assert.Equal(generated.Code, new CSharpDesignerGenerator().Generate(parsed.Document!).Code);
    }
}
