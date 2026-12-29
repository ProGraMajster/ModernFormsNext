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
    public void DropDownButtonRoundTripsPresentationWithoutRuntimeMenuOrBitmap()
    {
        Assert.Single(new DesignerToolboxService().GetItems(), entry => entry.TypeName == nameof(DropDownButton));
        var document = BasicDocument();
        var node = Node("send", nameof(DropDownButton), 20, 25, 200, 36);
        document.Controls.Add(node);
        using var session = new DesignerSession();
        session.LoadDocument(document);
        session.SelectNode(node);
        var grid = new DesignerPropertyGridState(session);
        Commit(grid, "Text", "Send");
        Commit(grid, "AccessibleName", "Wyślij");
        Commit(grid, "ContentAlignment", "MiddleRight");
        Commit(grid, "ShowChevron", "False");
        Commit(grid, "ChevronAtStart", "True");
        Commit(grid, "MatchButtonWidth", "False");
        Commit(grid, "OpenAbove", "True");
        Commit(grid, "DropDownOffset", "4, 6");
        Assert.DoesNotContain(grid.Properties, p => p.Name is "DropDownMenu" or "IsDropDownOpen" or "Image" or "StyleOpen");
        var reopened = DesignDocumentSerializer.Default.Deserialize(DesignDocumentSerializer.Default.Serialize(document));
        var generated = new CSharpDesignerGenerator().Generate(reopened);
        Assert.True(generated.Succeeded, string.Join(Environment.NewLine, generated.Validation.Errors));
        var parsed = new CSharpDesignerParser().Parse(generated.Code, new CSharpDesignerParseOptions
        { RootKind = reopened.RootKind, NamespaceOverride = reopened.Namespace, ClassNameOverride = reopened.ClassName });
        Assert.True(parsed.Success, string.Join(Environment.NewLine, parsed.Diagnostics));
        using var runtime = CompileAndCreateGeneratedRoot(parsed.Document!);
        var button = Assert.IsType<DropDownButton>(Assert.Single(Assert.IsAssignableFrom<Control>(runtime.Instance).Controls));
        Assert.Equal("Send", button.Text);
        Assert.Equal("Wyślij", button.AccessibleName);
        Assert.Equal(ContentAlignment.MiddleRight, button.ContentAlignment);
        Assert.False(button.ShowChevron);
        Assert.True(button.ChevronAtStart);
        Assert.False(button.MatchButtonWidth);
        Assert.True(button.OpenAbove);
        Assert.Equal(new System.Drawing.Point(4, 6), button.DropDownOffset);
        Assert.Null(button.Image);
        Assert.Null(button.DropDownMenu);
        Assert.False(button.IsDropDownOpen);
    }
}
