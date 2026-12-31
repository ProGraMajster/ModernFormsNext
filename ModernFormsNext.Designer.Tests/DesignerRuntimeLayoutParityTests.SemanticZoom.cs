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
    public void SemanticZoomRoundTripsConfigurationWithoutSerializingRuntimeSlots()
    {
        var document = BasicDocument();
        var node = Node("zoom", nameof(SemanticZoom), 20, 25, 360, 220);
        document.Controls.Add(node);
        using var session = new DesignerSession();
        session.LoadDocument(document);
        session.SelectNode(node);
        var grid = new DesignerPropertyGridState(session);
        Commit(grid, "DefaultView", "Overview");
        Commit(grid, "TransitionDuration", "180");
        Commit(grid, "DetailButtonText", "Szczegóły");
        Commit(grid, "OverviewButtonText", "Przegląd");
        Assert.DoesNotContain(grid.Properties, p => p.Name is "Overview" or "Detail" or "ActiveView");
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"zoom-{Guid.NewGuid():N}.mfdesign");
        try
        {
            DesignDocumentSerializer.Default.Save(path, document);
            var reopened = DesignDocumentSerializer.Default.Load(path);
            var generated = new CSharpDesignerGenerator().Generate(reopened);
            Assert.True(generated.Succeeded);
            Assert.DoesNotContain("ItemsSource", generated.Code);
            Assert.DoesNotContain("new CollectionView", generated.Code);
            var parsed = new CSharpDesignerParser().Parse(generated.Code, new CSharpDesignerParseOptions
            {
                RootKind = reopened.RootKind, NamespaceOverride = reopened.Namespace, ClassNameOverride = reopened.ClassName
            });
            Assert.True(parsed.Success, string.Join(Environment.NewLine, parsed.Diagnostics));
            using var root = CompileAndCreateGeneratedRoot(parsed.Document!);
            var zoom = Assert.IsType<SemanticZoom>(Assert.Single(Assert.IsAssignableFrom<Control>(root.Instance).Controls));
            Assert.Equal(SemanticZoomView.Overview, zoom.DefaultView);
            Assert.Equal(zoom.DefaultView, zoom.ActiveView);
            Assert.Equal(180, zoom.TransitionDuration);
            Assert.Equal("Szczegóły", zoom.DetailButtonText);
            Assert.Equal("Przegląd", zoom.OverviewButtonText);
            Assert.NotSame(zoom.Detail, zoom.Overview);
            Assert.Empty(zoom.Controls);
            foreach (var slot in new[] { zoom.Detail, zoom.Overview })
            {
                Assert.Same(zoom, slot.Parent);
                Assert.Null(slot.ItemsSource);
                Assert.Null(slot.DataTemplate);
            }
        }
        finally { File.Delete(path); }
    }
}
