using ModernFormsNext.CodeGeneration.CSharp;
using ModernFormsNext.CodeGeneration.Reverse;
using ModernFormsNext.Designer.Properties;
using ModernFormsNext.Designer.Services;
using ModernFormsNext.Designer.Surface;
using ModernFormsNext.Designing;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed partial class DesignerRuntimeLayoutParityTests
{
    [Theory]
    [InlineData(nameof(Chip))]
    [InlineData(nameof(ChipGroup))]
    public void ChipScalarsRoundTripThroughGridGeneratedSourceAndPreview(string type)
    {
        var document = BasicDocument();
        var node = Node("tags", type, 12, 18, 260, 66);
        document.Controls.Add(node);
        using var session = new DesignerSession();
        session.LoadDocument(document);
        session.SelectNode(node);
        var grid = new DesignerPropertyGridState(session);
        Assert.DoesNotContain(grid.Properties, p => p.Name is "ItemsSource" or "Command" or "Icon" or "Content" or "SelectedKeys" or "Key");
        if (type == nameof(Chip))
        {
            Commit(grid, "Text", "Assigned");
            Commit(grid, "Kind", "Filter");
            Commit(grid, "Removable", "True");
            Commit(grid, "HasError", "True");
        }
        else
        {
            Commit(grid, "Multiple", "True");
            Commit(grid, "RovingFocus", "True");
            Commit(grid, "Spacing", "11");
            Commit(grid, "SelectionRequired", "True");
        }
        var reopened = DesignDocumentSerializer.Default.Deserialize(DesignDocumentSerializer.Default.Serialize(document));
        var generated = new CSharpDesignerGenerator().Generate(reopened);
        Assert.True(generated.Succeeded, string.Join(Environment.NewLine, generated.Validation.Errors));
        var parsed = new CSharpDesignerParser().Parse(generated.Code, new CSharpDesignerParseOptions
        { RootKind = reopened.RootKind, NamespaceOverride = reopened.Namespace, ClassNameOverride = reopened.ClassName });
        Assert.True(parsed.Success, string.Join(Environment.NewLine, parsed.Diagnostics));
        using var runtime = CompileAndCreateGeneratedRoot(parsed.Document!);
        var control = Assert.Single(Assert.IsAssignableFrom<Control>(runtime.Instance).Controls);
        if (type == nameof(Chip))
        {
            var chip = Assert.IsType<Chip>(control);
            Assert.Equal(("Assigned", ChipKind.Filter, true, true), (chip.Text, chip.Kind, chip.Removable, chip.HasError));
            Assert.Null(chip.Command);
        }
        else
        {
            var group = Assert.IsType<ChipGroup>(control);
            Assert.Equal((true, true, 11, true), (group.Multiple, group.RovingFocus, group.Spacing, group.SelectionRequired));
            Assert.Null(group.ItemsSource);
        }
        var info = new SKImageInfo(585, 149);
        using var bitmap = new SKBitmap(info);
        using var canvas = new SKCanvas(bitmap);
        Assert.True(RuntimeControlPainter.TryPaint(new PaintEventArgs(info, canvas, 2.25), control, control.Size,
            new System.Drawing.Rectangle(0, 0, info.Width, info.Height), out var result, out var error), error);
        Assert.True(result.VisibleSampleCount > 0);
    }
}
