using ModernFormsNext.CodeGeneration.CSharp;
using ModernFormsNext.CodeGeneration.Reverse;
using ModernFormsNext.Designer.Properties;
using ModernFormsNext.Designer.Services;
using ModernFormsNext.Designing;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed partial class DesignerRuntimeLayoutParityTests
{
    [Fact]
    public void MapViewScalarsRoundTripWithoutProviderOrLocations()
    {
        using var session = new DesignerSession();
        var document = BasicDocument();
        var node = Node("places", nameof(MapView), 10, 15, 400, 300);
        document.Controls.Add(node);
        session.LoadDocument(document);
        session.SelectNode(node);
        var grid = new DesignerPropertyGridState(session);
        Assert.DoesNotContain(grid.Properties, p => p.Name is "Provider" or "Markers" or "SelectedMarkerId" or "Center");
        var maximum = Assert.Single(grid.Properties, p => p.Name == "MaximumZoom");
        grid.SelectRow(new DesignerPropertyGridRow(maximum));
        Assert.False(grid.CommitSelectedValue("23"));
        Assert.False(session.Transactions.CanUndo);
        Commit(grid, "MaximumZoom", "15");
        Commit(grid, "MinimumZoom", "1");
        Commit(grid, "Zoom", "7");
        Commit(grid, "PanLatitudeLimit", "75");
        Commit(grid, "MapStyle", "Dark");
        var reopened = DesignDocumentSerializer.Default.Deserialize(DesignDocumentSerializer.Default.Serialize(document));
        var generated = new CSharpDesignerGenerator().Generate(reopened);
        Assert.True(generated.Succeeded, string.Join(Environment.NewLine, generated.Validation.Errors));
        var parsed = new CSharpDesignerParser().Parse(generated.Code, new CSharpDesignerParseOptions
        { RootKind = reopened.RootKind, NamespaceOverride = reopened.Namespace, ClassNameOverride = reopened.ClassName });
        Assert.True(parsed.Success, string.Join(Environment.NewLine, parsed.Diagnostics));
        using var runtime = CompileAndCreateGeneratedRoot(parsed.Document!);
        var map = Assert.IsType<MapView>(Assert.Single(Assert.IsAssignableFrom<Control>(runtime.Instance).Controls));
        Assert.Equal((1d, 7d, 15d, 75d), (map.MinimumZoom, map.Zoom, map.MaximumZoom, map.PanLatitudeLimit));
        Assert.Equal(MapStyle.Dark, map.MapStyle);
        Assert.Null(map.Provider);
        Assert.Empty(map.Markers);
    }
}
