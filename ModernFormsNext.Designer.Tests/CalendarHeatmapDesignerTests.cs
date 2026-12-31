using System.ComponentModel;
using ModernFormsNext.CodeGeneration.CSharp;
using ModernFormsNext.CodeGeneration.Reverse;
using ModernFormsNext.Designer.Services;
using ModernFormsNext.Designer.Surface;
using ModernFormsNext.Designing;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed class CalendarHeatmapDesignerTests
{
    [Fact]
    public void ToolboxPreviewAndLiteralRoundTripAreBounded()
    {
        var item = Assert.Single(new DesignerToolboxService().GetItems(), x => x.TypeName == nameof(CalendarHeatmap));
        using var session = new DesignerSession();
        Assert.Equal(typeof(CalendarHeatmap), session.ResolveControlType(item.TypeName));
        var props = TypeDescriptor.GetProperties(typeof(CalendarHeatmap));
        Assert.True(props["CellSize"]!.IsBrowsable);
        Assert.False(props["SelectedDate"]!.IsBrowsable);
        var document = new DesignDocument { Namespace = "Activity", ClassName = "MainView", FormName = "MainView", Size = new(960, 300) };
        var node = new DesignControlNode { Name = "heatmap", TypeName = item.TypeName, Bounds = new(0, 0, 920, 200) };
        node.Properties["Dock"] = DesignPropertyValue.FromEnum(typeof(DockStyle).FullName!, "None");
        node.Properties["Year"] = DesignPropertyValue.FromInt32(2024);
        node.Properties["CellSize"] = DesignPropertyValue.FromInt32(12);
        node.Properties["CellGap"] = DesignPropertyValue.FromInt32(1);
        node.Properties["NoDataText"] = DesignPropertyValue.FromString("No sample");
        document.Controls.Add(node);
        var serializer = DesignDocumentSerializer.Default;
        var json = serializer.Serialize(document);
        var reopened = serializer.Deserialize(json);
        using var preview = DesignerPagePreview.TryCreate(reopened.Controls[0], new(920, 200), out var error);
        Assert.Null(error);
        Assert.NotNull(preview);
        var control = Assert.IsType<CalendarHeatmap>(preview.Root);
        Assert.Equal(2024, control.Year);
        Assert.Equal(12, control.CellSize);
        Assert.Empty(control.Controls);
        Assert.Null(control.GetValue(new(2024, 2, 29)));
        Assert.Equal(json, serializer.Serialize(reopened));
        var generator = new CSharpDesignerGenerator();
        var generated = generator.Generate(reopened);
        Assert.True(generated.Succeeded);
        Assert.Contains(".Year = 2024", generated.Code);
        Assert.Contains(".NoDataText = \"No sample\"", generated.Code);
        var parsed = new CSharpDesignerParser().Parse(generated.Code);
        Assert.True(parsed.Success);
        Assert.Equal(generated.Code, generator.Generate(parsed.Document!).Code);
        node.Properties["CellSize"] = DesignPropertyValue.FromInt32(int.MaxValue);
        Assert.Null(DesignerPagePreview.TryCreate(node, new(920, 200), out error));
        Assert.Contains("CellSize", error);
    }
}
