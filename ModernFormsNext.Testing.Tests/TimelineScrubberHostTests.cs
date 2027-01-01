using System.Drawing;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class TimelineScrubberHostTests
{
    [Fact]
    public void PointerPreviewCommitsOnceThenPlaybackCanAdvanceWithoutSeeking()
    {
        using var host = ModernFormsTestHost.Create();
        var c = new TimelineScrubber();
        host.Show(c, 400, 104);
        List<string> order = [];
        c.DragStarted += (_, _) => order.Add("start");
        c.PositionChanging += (_, _) => { Assert.Equal(TimeSpan.Zero, c.Position); order.Add("preview"); };
        c.PositionChanged += (_, _) => order.Add("position");
        c.SeekRequested += (_, e) => { Assert.Equal(TimeSpan.FromSeconds(30), e.Time); order.Add("seek"); };
        c.DragEnded += (_, e) => order.Add(e.Canceled ? "cancel" : "end");
        host.Input.PointerDown(new(18, 52));
        Assert.True(c.Capture);
        Assert.True(c.Focused);
        host.Input.Move(new Point(200, 52));
        host.Input.PointerUp(new(200, 52));
        Assert.False(c.Capture);
        c.Position = TimeSpan.FromSeconds(31);
        Assert.Equal(["start", "preview", "preview", "position", "seek", "end", "position"], order);
    }

    [Theory]
    [InlineData("domain")]
    [InlineData("view")]
    [InlineData("position")]
    [InlineData("selection")]
    [InlineData("source")]
    [InlineData("disable")]
    [InlineData("hide")]
    [InlineData("capture")]
    [InlineData("escape")]
    [InlineData("dispose")]
    public void ObsoletePreviewNeverSeeks(string mutation)
    {
        using var host = ModernFormsTestHost.Create();
        var c = new TimelineScrubber();
        host.Show(c, 400, 104);
        int seeks = 0;
        c.SeekRequested += (_, _) => seeks++;
        c.PositionChanging += (_, _) =>
        {
            switch (mutation)
            {
                case "domain": c.Maximum = TimeSpan.Zero; break;
                case "view": c.SetViewport(TimeSpan.Zero, TimeSpan.FromSeconds(3)); break;
                case "position": c.Position = TimeSpan.FromTicks(7); break;
                case "selection": c.SetSelection(TimeSpan.Zero, TimeSpan.Zero); break;
                case "source": c.Markers = [new("new", TimeSpan.Zero)]; break;
                case "disable": c.Enabled = false; break;
                case "hide": c.Visible = false; break;
                case "dispose": c.Dispose(); break;
            }
        };
        host.Input.PointerDown(new(210, 50));
        if (mutation == "capture") host.Input.LoseCapture();
        if (mutation == "escape") host.Input.PressKey(Keys.Escape);
        host.Input.PointerUp(new(240, 50));
        Assert.False(c.Capture);
        Assert.Equal(0, seeks);
        Assert.Equal(mutation == "position" ? 7 : 0, c.Position.Ticks);
    }

    [Fact]
    public void KeyboardNavigatesDuplicateMarkersAndReflectsDirectionWhileZoomed()
    {
        using var host = ModernFormsTestHost.Create();
        var c = new TimelineScrubber { Markers = [new("B", new(12)), new("A", new(12)), new("C", new(15))] };
        host.Show(c, 400, 104);
        Assert.True(host.Input.Focus(c));
        host.Input.PressKey(Keys.Control | Keys.Right);
        Assert.Equal("A", c.SelectedMarker?.Id);
        host.Input.PressKey(Keys.Control | Keys.Right);
        Assert.Equal("B", c.SelectedMarker?.Id);
        c.RightToLeft = RightToLeft.Yes;
        host.Input.PressKey(Keys.Control | Keys.Left);
        Assert.Equal("C", c.SelectedMarker?.Id);
        host.Input.PressKey(Keys.Home);
        host.Input.Wheel(new(200, 52), new(0, 120));
        Assert.Equal(TimeSpan.FromSeconds(15), c.VisibleStart);
        host.Input.PressKey(Keys.Left | Keys.Shift);
        Assert.Equal(TimeSpan.FromSeconds(21), c.VisibleStart);
        host.Input.PressKey(Keys.End);
        Assert.Equal(c.Maximum, c.Position);
        Assert.Equal(c.Maximum, c.VisibleEnd);
    }

    [Fact]
    public void CoincidentHandlesCanSeparateAndCannotCross()
    {
        using var host = ModernFormsTestHost.Create();
        var c = new TimelineScrubber { SelectionEnabled = true };
        c.SetSelection(TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
        host.Show(c, 400, 104);
        host.Input.PointerDown(new(200, 72));
        host.Input.PointerUp(new(18, 72));
        Assert.Equal(TimeSpan.Zero, c.SelectionStart);
        host.Input.PointerDown(new(200, 94));
        host.Input.PointerUp(new(382, 94));
        Assert.Equal(c.Maximum, c.SelectionEnd);
        host.Input.PointerDown(new(18, 72));
        host.Input.PointerUp(new(200, 72));
        host.Input.PointerDown(new(382, 94));
        host.Input.PointerUp(new(18, 94));
        Assert.Equal(TimeSpan.FromSeconds(30), c.SelectionEnd);
        Assert.Equal(TimeSpan.Zero, c.Position);
    }

    [Fact]
    public void PreviewFailureKeepsFirstExceptionAndReleasesCapture()
    {
        using var host = ModernFormsTestHost.Create();
        var c = new TimelineScrubber();
        host.Show(c, 400, 104);
        var error = new InvalidOperationException("preview");
        c.PositionChanging += (_, _) => throw error;
        c.DragEnded += (_, _) => throw new FormatException();
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => host.Input.PointerDown(new(150, 50))));
        Assert.False(c.Capture);
    }

    [Fact]
    public void SecondTouchZoomsWithoutCommittingPreview()
    {
        using var host = ModernFormsTestHost.Create();
        var c = new TimelineScrubber();
        host.Show(c, 400, 104);
        int seeks = 0;
        c.SeekRequested += (_, _) => seeks++;
        host.Input.Touch(1, ControlSurfacePointerAction.Down, new(100, 50));
        host.Input.Touch(2, ControlSurfacePointerAction.Down, new(200, 50));
        host.Input.Touch(2, ControlSurfacePointerAction.Move, new(300, 50));
        host.Input.Touch(2, ControlSurfacePointerAction.Up, new(300, 50));
        host.Input.Touch(1, ControlSurfacePointerAction.Up, new(100, 50));
        Assert.Equal(TimeSpan.FromSeconds(30), c.VisibleEnd - c.VisibleStart);
        Assert.False(c.Capture);
        Assert.Equal(0, seeks);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2.25)]
    public void GalleryClockAndRealPointerSharePlayheadWithoutFeedback(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var page = new ControlGallery.Panels.TimelineScrubberPanel();
        host.Show(page, new TestViewport(460, 400, scale));
        var c = Assert.Single(page.Controls.OfType<TimelineScrubber>());
        int seeks = 0;
        c.SeekRequested += (_, _) => seeks++;
        page.Advance();
        Assert.Equal(TimeSpan.FromSeconds(10), c.Position);
        host.Input.PointerDown(new(212, 64));
        Assert.True(c.Focused && c.Capture);
        page.Advance();
        Assert.Equal(TimeSpan.FromSeconds(10), c.Position);
        host.Input.PointerUp(new(212, 64));
        Assert.InRange(c.Position.TotalSeconds, 59.8, 60.2);
        var committed = c.Position;
        page.Advance();
        Assert.Equal(committed + TimeSpan.FromMilliseconds(100), c.Position);
        Assert.Equal(1, seeks);
        page.UnloadPanel();
    }
}
