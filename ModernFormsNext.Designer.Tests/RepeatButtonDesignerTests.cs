using ModernFormsNext.CodeGeneration.CSharp;
using ModernFormsNext.CodeGeneration.Reverse;
using ModernFormsNext.Designer.Properties;
using ModernFormsNext.Designer.Services;
using ModernFormsNext.Designer.Surface;
using ModernFormsNext.Designing;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed class RepeatButtonDesignerTests
{
    [Fact]
    public void ToolboxGridDocumentPreviewAndGeneratedCodeRoundTripOnlyAuthoredTiming()
    {
        Assert.Contains(new DesignerToolboxService().GetItems(), item => item.TypeName == nameof(RepeatButton));
        using var session = new DesignerSession();
        var document = new DesignDocument
        {
            Namespace = "Example", ClassName = "MainForm", FormName = "mainForm", Size = new DesignSize(640, 480)
        };
        var node = new DesignControlNode
        {
            TypeName = nameof(RepeatButton), Name = "zoomIn", Bounds = new DesignBounds(10, 10, 140, 50)
        };
        document.Controls.Add(node);
        session.OpenDocument(document, "Zoom.mfdesign");
        session.SelectNode(node);
        var grid = new DesignerPropertyGridState(session);
        Assert.DoesNotContain(grid.Properties, property => property.Name is "Command" or "CommandParameter" or "CommandTarget");
        bool Edit(string name, string text)
        {
            var property = Assert.Single(grid.Properties, property => property.Name == name);
            grid.SelectRow(new DesignerPropertyGridRow(property));
            return grid.CommitSelectedValue(text);
        }
        Assert.False(Edit("InitialDelay", "0"));
        Assert.False(Edit("Acceleration", "-1"));
        Assert.Empty(node.Properties);
        // Author Dock explicitly so the generator and reverse parser share the same property order.
        Assert.True(Edit("Dock", "Top"));
        Assert.True(Edit("InitialDelay", "350"));
        Assert.True(Edit("RepeatInterval", "120"));
        Assert.True(Edit("MinimumInterval", "40"));
        Assert.True(Edit("Acceleration", "15"));
        Assert.True(Edit("ClickOnPress", "True"));

        var serializer = DesignDocumentSerializer.Default;
        string saved = serializer.Serialize(session.Document);
        Assert.DoesNotContain("Command", saved, StringComparison.Ordinal);
        var reopened = serializer.Deserialize(saved);
        var generator = new CSharpDesignerGenerator();
        var generated = generator.Generate(reopened);
        Assert.True(generated.Succeeded, string.Join(Environment.NewLine, generated.Validation.Errors));
        Assert.Contains("new RepeatButton(", generated.Code);
        var parsed = new CSharpDesignerParser().Parse(generated.Code);
        Assert.True(parsed.Success, string.Join(Environment.NewLine, parsed.Diagnostics.Select(d => d.Message)));
        var roundTrip = Assert.IsType<DesignDocument>(parsed.Document);
        Assert.Equal(generated.Code, generator.Generate(roundTrip).Code);
        using var preview = new RepeatButton();
        DesignerPreviewControl.Prepare(preview);
        var errors = new List<string>();
        DesignerSurfaceRenderer.ApplyPreviewProperties(preview, Assert.Single(roundTrip.Controls), errors, includeLayout: true);
        Assert.Empty(errors);
        Assert.Equal(350, preview.InitialDelay);
        Assert.Equal(120, preview.RepeatInterval);
        Assert.Equal(40, preview.MinimumInterval);
        Assert.Equal(15, preview.Acceleration);
        Assert.True(preview.ClickOnPress);
        Assert.Null(preview.Command);
        Assert.False(preview.Capture);
    }
}
