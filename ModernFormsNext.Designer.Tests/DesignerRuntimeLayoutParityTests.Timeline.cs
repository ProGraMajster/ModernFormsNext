using ModernFormsNext.Designer.Properties;
using ModernFormsNext.Designer.Services;
using ModernFormsNext.Designer.Surface;
using ModernFormsNext.Designing;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed partial class DesignerRuntimeLayoutParityTests
{
    [Fact]
    public void TimelineScrubberRoundTripsExactLiteralTicksAndExcludesRuntimeCallbacks()
    {
        Assert.Contains(new DesignerToolboxService().GetItems(), item => item.TypeName == nameof(TimelineScrubber));
        var document = BasicDocument();
        var node = Node("timeline", nameof(TimelineScrubber), 10, 10, 400, 104);
        document.Controls.Add(node);
        using var session = new DesignerSession();
        session.LoadDocument(document);
        session.SelectNode(node);
        var grid = new DesignerPropertyGridState(session);
        Assert.DoesNotContain(grid.Properties, p => p.Name is "TickFormatter" or "Markers" or "SelectedMarker");
        Commit(grid, "Minimum", "-1.0001");
        Commit(grid, "Maximum", "900719925474.0995");
        Commit(grid, "Position", "900719925474.0993");
        Commit(grid, "SnapInterval", "0.0001");
        Commit(grid, "SelectionEnabled", "True");
        var parsed = RoundTripPageDocument(DesignDocumentSerializer.Default.Deserialize(DesignDocumentSerializer.Default.Serialize(document)));
        using var root = CompileAndCreateGeneratedRoot(parsed);
        var ruler = Assert.IsType<TimelineScrubber>(Assert.Single(Assert.IsAssignableFrom<Control>(root.Instance).Controls));
        Assert.Equal(-10001, ruler.Minimum.Ticks);
        Assert.Equal(9007199254740995, ruler.Maximum.Ticks);
        Assert.Equal(9007199254740993, ruler.Position.Ticks);
        Assert.Equal(1, ruler.SnapInterval.Ticks);
        Assert.True(ruler.SelectionEnabled);
        Assert.Null(ruler.TickFormatter);
        Assert.Empty(ruler.Markers);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2.25, true)]
    public void TimelineScrubberDesignerPaintUsesOnlyLiteralState(double scale, bool nested)
    {
        int calls = 0;
        using var ruler = new TimelineScrubber { TickFormatter = _ => { calls++; throw new InvalidOperationException(); } };
        using var panel = new Panel();
        if (nested) panel.Controls.Add(ruler);
        DesignerPreviewControl.Prepare(nested ? panel : ruler);
        var info = new SkiaSharp.SKImageInfo((int)(400 * scale), (int)(104 * scale));
        using var bitmap = new SkiaSharp.SKBitmap(info);
        using var canvas = new SkiaSharp.SKCanvas(bitmap);
        Assert.True(RuntimeControlPainter.TryPaint(new PaintEventArgs(info, canvas, scale), ruler, ruler.Size,
            new System.Drawing.Rectangle(0, 0, info.Width, info.Height), out var diagnostics, out var error), error);
        Assert.True(diagnostics.VisibleSampleCount > 0);
        Assert.Equal(0, calls);
    }

    [Theory]
    [InlineData(9007199254740993L)]
    [InlineData(-9007199254740993L)]
    public void TimelineScrubberAppliesBothBoundsBeforeExactPositionRegardlessOfEditOrder(long ticks)
    {
        var document = BasicDocument();
        var node = Node("offset", nameof(TimelineScrubber), 0, 0, 400, 104);
        node.Properties["Position"] = TimeSpanDesignValue.FromDuration(new(ticks));
        node.Properties["Minimum"] = TimeSpanDesignValue.FromDuration(new(ticks - 3));
        node.Properties["Maximum"] = TimeSpanDesignValue.FromDuration(new(ticks + 7));
        document.Controls.Add(node);
        var parsed = RoundTripPageDocument(document);
        using var root = CompileAndCreateGeneratedRoot(parsed);
        var runtime = Assert.IsType<TimelineScrubber>(Assert.Single(Assert.IsAssignableFrom<Control>(root.Instance).Controls));
        using var preview = new TimelineScrubber();
        DesignerPreviewControl.Prepare(preview);
        var errors = new List<string>();
        DesignerSurfaceRenderer.ApplyPreviewProperties(preview, node, errors, includeLayout: true);
        Assert.Empty(errors);
        foreach (var item in new[] { runtime, preview })
        {
            Assert.Equal(ticks - 3, item.Minimum.Ticks);
            Assert.Equal(ticks + 7, item.Maximum.Ticks);
            Assert.Equal(ticks, item.Position.Ticks);
        }
    }
}
