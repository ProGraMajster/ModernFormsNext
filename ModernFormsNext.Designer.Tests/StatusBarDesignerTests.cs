using ModernFormsNext.Designer.Surface;
using SkiaSharp;
using ModernFormsNext.CodeGeneration.CSharp;
using ModernFormsNext.CodeGeneration.Reverse;
using ModernFormsNext.Designer.Properties;
using ModernFormsNext.Designer.Services;
using ModernFormsNext.Designing;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed class StatusBarDesignerTests
{
    [Fact]
    public void StatusBarDefinitionsSurvivePropertyGridSaveGenerationAndReverseParsing()
    {
        const string json = """[{"Id":"state","Text":"Ready"},{"Id":"activity","Alignment":"Center","Progress":35}]""";
        using var session = new DesignerSession();
        var document = new DesignDocument {
            Namespace = "Example", ClassName = "MainForm", FormName = "mainForm", Size = new DesignSize(640, 480)
        };
        var node = new DesignControlNode { TypeName = "StatusBar", Name = "status", Bounds = new(0, 455, 640, 25) };
        document.Controls.Add(node);
        session.OpenDocument(document, "Status.mfdesign");
        session.SelectNode(node);
        var grid = new DesignerPropertyGridState(session);
        Assert.DoesNotContain(grid.Properties, p => p.Name == "Items");
        grid.SelectRow(grid.Rows.Single(r => r.Property?.Name == "ItemDefinitions"));
        Assert.True(grid.CommitSelectedValue(json));
        Assert.False(grid.CommitSelectedValue("""[{"Id":"x"},{"Id":"x"}]"""));
        Assert.False(grid.CommitSelectedValue("""[{"Id":"x","Progress":101}]"""));
        Assert.False(grid.CommitSelectedValue(json.Replace("Ready", new string('x', 65537))));
        var serializer = DesignDocumentSerializer.Default;
        var reopened = serializer.Deserialize(serializer.Serialize(session.Document));
        Assert.Equal(json, Assert.Single(reopened.Controls).Properties[nameof(StatusBar.ItemDefinitions)].Value);
        var generator = new CSharpDesignerGenerator();
        var result = generator.Generate(reopened);
        Assert.True(result.Succeeded);
        Assert.Contains(".ItemDefinitions =", result.Code);
        Assert.DoesNotContain(".Items =", result.Code);
        var parsed = new CSharpDesignerParser().Parse(result.Code);
        Assert.True(parsed.Success);
        Assert.Equal(result.Code, generator.Generate(Assert.IsType<DesignDocument>(parsed.Document)).Code);
        using var bar = new StatusBar { ItemDefinitions = json };
        Assert.Equal("Ready", bar.Items[0].Text);
        Assert.Equal(StatusBarAlignment.Center, bar.Items[1].Alignment);
        Assert.Equal(35, bar.Items[1].Progress);

        var page = new DesignControlNode { TypeName = "ContentPage", Name = "page", Bounds = new(0, 0, 640, 480) };
        var panel = new DesignControlNode { TypeName = "Panel", Name = "panel", Bounds = new(0, 0, 640, 480) };
        page.Children.Add(panel);
        var authored = Assert.Single(reopened.Controls);
        panel.Children.Add(authored);
        using var preview = DesignerPagePreview.TryCreate(page, new(640, 480), out var error);
        Assert.True(preview != null, error);
        var live = Assert.IsType<StatusBar>(preview.Controls[authored]);
        Assert.True(live.Site?.DesignMode);
        Assert.True(live.Parent?.Site?.DesignMode);
        Assert.Equal(bar.ItemDefinitions, live.ItemDefinitions);
        using var pixels = new SKBitmap(640, 25);
        using var canvas = new SKCanvas(pixels);
        Assert.True(RuntimeControlPainter.TryPaint(new PaintEventArgs(pixels.Info, canvas, 1), live,
            new(640, 25), new(0, 0, 640, 25), out _, out error), error);
        canvas.Flush();
        Assert.Contains(Theme.AccentColor2, pixels.Pixels);
    }
}
