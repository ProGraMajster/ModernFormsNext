using System.Drawing;
using Xunit;

namespace ModernFormsNext.Tests;

public sealed class PipsPagerOverlayTests
{
    [Fact]
    public void EnabledRedirectPublishesBothCommitsAndReconcilesAfterDisable()
    {
        using var source = new CarouselView { ItemsSource = new[] { 1, 2, 3 }, ShowNavigationButtons = true };
        using var surface = new SkiaControlSurface(source);
        surface.Resize(320, 180);
        var arrows = source.Controls.GetAllControls().OfType<Button>().ToArray();
        using var pager = new PipsPager { Carousel = source };
        var events = new List<int>();
        pager.SelectedIndexChanged += (_, _) => events.Add(pager.SelectedIndex);
        bool once = false;
        arrows[0].EnabledChanged += (_, _) =>
        {
            if (once || !arrows[0].Enabled) return;
            once = true;
            source.Enabled = false;
            source.SelectedIndex = 2;
        };
        pager.MoveNext();
        Assert.True(once);
        Assert.Equal(new[] { 1, 2 }, events);
        Assert.All(arrows, arrow => Assert.False(arrow.Enabled));
        source.Enabled = true;
        Assert.True(arrows[0].Enabled);
        Assert.False(arrows[1].Enabled);
        Assert.Equal(2, pager.SelectedIndex);
    }

    [Fact]
    public void HidingDuringVisibilityPublicationCannotLeaveAnOrphanButton()
    {
        using var source = new CarouselView { ItemsSource = new[] { 1, 2, 3 }, ShowNavigationButtons = true };
        using var surface = new SkiaControlSurface(source);
        surface.Resize(320, 180);
        var arrows = source.Controls.GetAllControls().OfType<Button>().ToArray();
        source.ShowNavigationButtons = false;
        arrows[1].VisibleChanged += (_, _) => { if (arrows[1].Visible) source.ShowNavigationButtons = false; };
        source.ShowNavigationButtons = true;
        Assert.False(source.ShowNavigationButtons);
        Assert.All(arrows, arrow => Assert.False(arrow.Visible));
        Assert.Equal(1, source.AccessibilityObject.GetChildCount());
    }

    [Fact]
    public void BoundChangesCanRedirectAxisAndSourceAndPreservePaddedRtlEdges()
    {
        using var source = new CarouselView { ItemsSource = new[] { 1, 2 }, ShowNavigationButtons = true };
        using var surface = new SkiaControlSurface(source);
        surface.Resize(320, 200);
        var arrows = source.Controls.GetAllControls().OfType<Button>().ToArray();
        bool once = false;
        arrows[0].LocationChanged += (_, _) =>
        {
            if (once) return;
            once = true;
            source.PageOrientation = Orientation.Vertical;
            source.ItemsSource = new[] { 4, 5, 6 };
            source.SelectedIndex = 2;
        };
        source.Padding = new Padding(10, 20, 30, 40);
        Assert.True(once);
        Assert.Equal(new Rectangle(128, 20, 44, 44), arrows[0].Bounds);
        Assert.Equal(new Rectangle(128, 116, 44, 44), arrows[1].Bounds);
        Assert.Equal("↓", arrows[1].Text);
        Assert.False(arrows[1].Enabled);
        source.PageOrientation = Orientation.Horizontal;
        source.RightToLeft = RightToLeft.Yes;
        Assert.Equal(new Rectangle(246, 68, 44, 44), arrows[0].Bounds);
        Assert.Equal(new Rectangle(10, 68, 44, 44), arrows[1].Bounds);
        source.Visible = false;
        source.SelectedIndex = 0;
        source.Visible = true;
        Assert.False(arrows[0].Enabled);
        Assert.True(arrows[1].Enabled);
        surface.Resize(160, 200);
        Assert.All(arrows, arrow => Assert.False(arrow.Visible));
    }

    [Theory]
    [InlineData("creation")]
    [InlineData("bounds")]
    [InlineData("visibility")]
    [InlineData("enabled")]
    public void DisposalDuringOverlayCallbacksStopsLayoutAndReleasesChildren(string trigger)
    {
        using var source = new CarouselView { ItemsSource = new[] { 1, 2, 3 } };
        using var surface = new SkiaControlSurface(source);
        surface.Resize(320, 180);
        var added = new List<Button>();
        source.ControlAdded += (_, e) =>
        {
            if (e.Value is not Button button) return;
            added.Add(button);
            if (trigger == "creation") source.Dispose();
        };
        source.ShowNavigationButtons = true;
        if (trigger == "bounds")
        {
            added[0].LocationChanged += (_, _) => source.Dispose();
            source.PageOrientation = Orientation.Vertical;
        }
        if (trigger == "visibility")
        {
            added[1].VisibleChanged += (_, _) => source.Dispose();
            source.ShowNavigationButtons = false;
        }
        if (trigger == "enabled")
        {
            added[0].EnabledChanged += (_, _) => source.Dispose();
            source.MoveNext();
        }
        Assert.True(source.IsDisposed);
        Assert.NotEmpty(added);
        Assert.All(added, button => Assert.True(button.IsDisposed));
    }
}
