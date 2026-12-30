using ModernFormsNext.CodeGeneration.CSharp;
using ModernFormsNext.CodeGeneration.Reverse;
using ModernFormsNext.Designer.Properties;
using ModernFormsNext.Designer.Services;
using ModernFormsNext.Designer.Surface;
using ModernFormsNext.Designing;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed partial class DesignerRuntimeLayoutParityTests
{
    [Theory]
    [InlineData(nameof(ClockView))]
    [InlineData(nameof(CountdownView))]
    public void TimeDisplayScalarsRoundTripWithoutLiveSources(string type)
    {
        var document = BasicDocument();
        var node = Node("display", type, 10, 20, 420, 60);
        document.Controls.Add(node);
        using var session = new DesignerSession();
        session.LoadDocument(document);
        session.SelectNode(node);
        var grid = new DesignerPropertyGridState(session);
        Commit(grid, "Presentation", "Flip");
        Commit(grid, "ShowSeconds", "True");
        Commit(grid, "DigitWidth", "24");
        Commit(grid, "MotionEnabled", "False");
        Commit(grid, "Separator", "-");
        Commit(grid, "HourLabel", "h");
        Commit(grid, "MinuteLabel", "m");
        Commit(grid, "SecondLabel", "s");
        if (type == nameof(ClockView)) Commit(grid, "Use24Hour", "False");
        else
        {
            Commit(grid, "ShowDays", "True");
            Commit(grid, "DayLabel", "d");
            Commit(grid, "AnnounceCompletion", "True");
        }
        Assert.DoesNotContain(grid.Properties, p => p.Name is "TimeZone" or "Culture" or "Remaining" or "DisplayText" or "DigitColor" or "CardColor");
        var reopened = DesignDocumentSerializer.Default.Deserialize(DesignDocumentSerializer.Default.Serialize(document));
        var generated = new CSharpDesignerGenerator().Generate(reopened);
        Assert.True(generated.Succeeded, string.Join(Environment.NewLine, generated.Validation.Errors));
        var parsed = new CSharpDesignerParser().Parse(generated.Code, new CSharpDesignerParseOptions
        { RootKind = reopened.RootKind, NamespaceOverride = reopened.Namespace, ClassNameOverride = reopened.ClassName });
        Assert.True(parsed.Success, string.Join(Environment.NewLine, parsed.Diagnostics));
        using var runtime = CompileAndCreateGeneratedRoot(parsed.Document!);
        var root = Assert.IsAssignableFrom<Control>(runtime.Instance);
        var view = Assert.IsAssignableFrom<TimeDisplayView>(Assert.Single(root.Controls));
        Assert.Equal(TimePresentation.Flip, view.Presentation);
        Assert.False(view.MotionEnabled);
        Assert.Equal(24, view.DigitWidth);
        Assert.True(view.ShowSeconds);
        if (view is ClockView clock)
        {
            Assert.False(clock.Use24Hour);
            Assert.Contains("12h-00m-00s", clock.DisplayText);
        }
        else
        {
            var timer = Assert.IsType<CountdownView>(view);
            Assert.True(timer.AnnounceCompletion);
            Assert.Equal("00d-00h-00m-00s", timer.DisplayText);
            Assert.False(timer.IsRunning);
        }
    }
}
