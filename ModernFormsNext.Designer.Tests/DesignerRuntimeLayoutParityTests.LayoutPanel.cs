using System.Drawing;
using ModernFormsNext.CodeGeneration.CSharp;
using ModernFormsNext.CodeGeneration.Reverse;
using ModernFormsNext.Designer.Surface;
using ModernFormsNext.Designing;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed partial class DesignerRuntimeLayoutParityTests
{
    [Fact]
    public void LayoutPanelRoundTripsSequentialChildrenAndIgnoresRuntimeStrategyInPreview()
    {
        var document = BasicDocument();
        var node = Node("tiles", "LayoutPanel", 0, 0, 220, 120);
        node.Properties["Spacing"] = DesignPropertyValue.FromInt32(9);
        node.Children.Add(Node("first", "Panel", 17, 21, 60, 20));
        node.Children.Add(Node("second", "Panel", 12, 14, 50, 30));
        document.Controls.Add(node);

        using var generated = CompileAndCreateGeneratedRoot(document);
        var root = Assert.IsAssignableFrom<Control>(generated.Instance);
        var panel = Assert.IsType<LayoutPanel>(Assert.Single(root.Controls));
        VerifyStack(panel);
        var source = new CSharpDesignerGenerator().Generate(document);
        Assert.True(source.Succeeded);
        Assert.DoesNotContain("Strategy", source.Code);
        var parsed = new CSharpDesignerParser().Parse(source.Code, new CSharpDesignerParseOptions {
            RootKind = document.RootKind, NamespaceOverride = document.Namespace, ClassNameOverride = document.ClassName
        });
        Assert.True(parsed.Success);
        var roundTrip = Assert.Single(parsed.Document!.Controls);
        roundTrip.Properties["Strategy"] = DesignPropertyValue.FromString("Untrusted.ApplicationLayout, Application");
        using var preview = DesignerPagePreview.TryCreate(roundTrip, new Size(220, 120), out string? error);
        Assert.Null(error);
        Assert.NotNull(preview);
        VerifyStack(Assert.IsType<LayoutPanel>(preview.Root));

        static void VerifyStack(LayoutPanel panel)
        {
            Assert.Null(panel.Strategy);
            Assert.Equal(9, panel.Spacing);
            Assert.Equal(2, panel.Controls.Count);
            Assert.Equal(new Rectangle(0, 0, 60, 20), panel.Controls[0].Bounds);
            Assert.Equal(new Rectangle(0, 29, 50, 30), panel.Controls[1].Bounds);
            Assert.All(panel.Controls, child => Assert.Same(panel, child.Parent));
        }
    }
}
