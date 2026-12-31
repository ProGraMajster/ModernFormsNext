using ModernFormsNext.CodeGeneration.CSharp;
using ModernFormsNext.CodeGeneration.Reverse;
using ModernFormsNext.Designer.Properties;
using ModernFormsNext.Designing;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed partial class DesignerRuntimeLayoutParityTests
{
    [Fact]
    public void TableTracksRoundTripThroughDocumentGeneratedSourceAndLivePreview()
    {
        var document = TableDocument();
        document.RootKind = DesignRootKind.UserControl;
        var table = document.Controls[0];
        table.Children.RemoveAt(3);
        table.Children[2].Properties["TableColumnSpan"] = DesignPropertyValue.FromInt32(2);
        table.Properties["ColumnStyles"] = DesignPropertyValue.FromString("Absolute,200,70,90;Percent,1,10,*");
        table.Properties["RowStyles"] = DesignPropertyValue.FromString("AutoSize,17,40,40;Percent,1,20,100");
        var serializer = DesignDocumentSerializer.Default;
        var reopened = serializer.Deserialize(serializer.Serialize(document));
        var source = new CSharpDesignerGenerator().Generate(reopened);
        Assert.True(source.Succeeded, string.Join(", ", source.Validation.Errors));
        var parsed = new CSharpDesignerParser().Parse(source.Code, new CSharpDesignerParseOptions {
            RootKind = document.RootKind, NamespaceOverride = document.Namespace, ClassNameOverride = document.ClassName
        });
        Assert.True(parsed.Success, string.Join(", ", parsed.Diagnostics.Select(d => d.Message)));
        var roundTrip = Assert.IsType<DesignDocument>(parsed.Document);
        foreach (string key in new[] { "ColumnStyles", "RowStyles" })
            Assert.Equal(table.Properties[key].Value, roundTrip.Controls[0].Properties[key].Value);
        Assert.Equal(2, roundTrip.Controls[0].Children[2].Properties["TableColumnSpan"].Value);
        using var generated = CompileAndCreateGeneratedRoot(roundTrip);
        var runtime = Assert.IsType<TableLayoutPanel>(Assert.IsAssignableFrom<UserControl>(generated.Instance).Controls[0]);
        Assert.Equal((200f, 70f, (float?)90), (runtime.ColumnStyles[0].Width, runtime.ColumnStyles[0].MinWidth, runtime.ColumnStyles[0].MaxWidth));
        Assert.Null(runtime.ColumnStyles[1].MaxWidth);
        Assert.Equal(17, runtime.RowStyles[0].Height);
        Assert.Equal(90, runtime.GetColumnWidths()[0]);
        Assert.Equal(40, runtime.GetRowHeights()[0]);
        DesignerRuntimeLayoutParityHarness.AssertParity("table-tracks", reopened, generated.Instance);
    }

    [Fact]
    public void TableTracksGridValidatesAtomicEditsUndoResetAndInheritedOwnership()
    {
        using var session = DesignerGroupTestModel.Create(out _, out _);
        var table = session.Document.Controls.AddNode("TableLayoutPanel", "table", new(0, 0, 300, 100));
        session.SelectNode(table);
        var grid = new DesignerPropertyGridState(session);
        bool Edit(string value)
        {
            grid.SelectRow(new DesignerPropertyGridRow(Assert.Single(grid.Properties, p => p.Name == "ColumnStyles")));
            grid.BeginEditing();
            grid.UpdateEditingText(value);
            return grid.CommitEditing();
        }
        Assert.True(Edit("Percent,1,60,80"));
        Assert.True(Edit("Percent,1,0,20"));
        Assert.Equal("Percent,1,0,20", table.Properties["ColumnStyles"].Value);
        Assert.True(session.Transactions.Undo());
        Assert.Equal("Percent,1,60,80", table.Properties["ColumnStyles"].Value);
        Assert.True(Edit(""));
        Assert.False(table.Properties.ContainsKey("ColumnStyles"));
        Assert.False(Edit("Percent,1,50,20"));
        Assert.False(table.Properties.ContainsKey("ColumnStyles"));
        table.InheritedFrom = "BaseForm";
        var inherited = new DesignerPropertyGridState(session);
        foreach (string key in new[] { "ColumnStyles", "RowStyles" })
            Assert.True(Assert.Single(inherited.Properties, p => p.Name == key).IsReadOnly);
    }
}
