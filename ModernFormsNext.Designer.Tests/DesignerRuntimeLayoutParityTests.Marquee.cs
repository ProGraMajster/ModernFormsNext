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
    public void MarqueeGridRoundTripsThroughDocumentGeneratedSourceAndRuntime()
    {
        var document = BasicDocument();
        var node = Node("status", nameof(Marquee), 12, 20, 240, 48);
        document.Controls.Add(node);
        using var session = new DesignerSession();
        session.LoadDocument(document);
        session.SelectNode(node);
        var grid = new DesignerPropertyGridState(session);
        Assert.DoesNotContain(grid.Properties, p => p.Name == "Content");
        Commit(grid, "Mode", "Bounce");
        Commit(grid, "Orientation", "Vertical");
        Commit(grid, "Reverse", "True");
        Commit(grid, "AlwaysScroll", "True");
        Commit(grid, "Duration", "1250");
        Commit(grid, "Speed", "77");
        Commit(grid, "LeadPause", "120");
        Commit(grid, "EndPause", "350");
        Commit(grid, "RepeatCount", "2");
        Commit(grid, "Gap", "16");
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"marquee-{Guid.NewGuid():N}.mfdesign");
        try
        {
            DesignDocumentSerializer.Default.Save(path, document);
            var reopened = DesignDocumentSerializer.Default.Load(path);
            var generated = new CSharpDesignerGenerator().Generate(reopened);
            Assert.True(generated.Succeeded);
            var parsed = new CSharpDesignerParser().Parse(generated.Code, new CSharpDesignerParseOptions
            {
                RootKind = reopened.RootKind, NamespaceOverride = reopened.Namespace, ClassNameOverride = reopened.ClassName
            });
            Assert.True(parsed.Success, string.Join(Environment.NewLine, parsed.Diagnostics));
            using var generatedRoot = CompileAndCreateGeneratedRoot(parsed.Document!);
            var root = Assert.IsAssignableFrom<Control>(generatedRoot.Instance);
            var m = Assert.IsType<Marquee>(Assert.Single(root.Controls));
            Assert.Equal(MarqueeMode.Bounce, m.Mode);
            Assert.Equal(Orientation.Vertical, m.Orientation);
            Assert.True(m.Reverse);
            Assert.True(m.AlwaysScroll);
            Assert.Equal(1250, m.Duration);
            Assert.Equal(77, m.Speed);
            Assert.Equal(120, m.LeadPause);
            Assert.Equal(350, m.EndPause);
            Assert.Equal(2, m.RepeatCount);
            Assert.Equal(16, m.Gap);
            Assert.Null(m.Content);
        }
        finally { File.Delete(path); }
    }
}
