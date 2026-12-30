using System.Drawing;
using ControlGallery.Panels;
using ModernFormsNext.Accessibility;
using ModernFormsNext.WindowKit.Input;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class QuerySelectionGalleryTests
{
    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 1.5)]
    public void ReviewAcrossPagesAndDiscardOnFilterChange(bool dark, double scale)
    {
        using var host = ModernFormsTestHost.Create();
        Assert.True(ThemeManager.Current.Apply(dark ? BuiltInThemes.Dark : BuiltInThemes.Light,
            new ThemeApplyOptions { TextScale = dark ? 2 : 1 }).Success);
        var panel = new QuerySelectionPanel();
        var window = host.Show(panel, new TestViewport(320, 680, scale));
        var input = window.Input;
        Assert.False(panel.Items[2].Enabled);
        Assert.True(input.Focus(panel.Header));
        input.PressKey(Keys.Space);
        Assert.Same(panel.Header, window.FocusedControl);
        Assert.Equal("Selected 2 / 4", panel.Count.Text);
        Assert.Equal(CheckState.Checked, panel.Header.CheckState);
        Assert.False(panel.Items[2].Checked);
        input.Click(panel.All);
        Assert.Equal("Selected 4 / 4", panel.Count.Text);

        var first = panel.Items[0];
        var point = new Point(first.Left + 22, first.Top + 24);
        input.Touch(7, ControlSurfacePointerAction.Down, point);
        input.Touch(7, ControlSurfacePointerAction.Up, point);
        Assert.False(first.Checked);
        Assert.Equal(CheckState.Indeterminate, panel.Header.CheckState);
        Assert.True(panel.Header.AccessibilityObject.State.HasFlag(AccessibleStates.Mixed));
        Assert.Equal("Select page, 1 of 2 eligible", panel.Header.AccessibilityObject.Name);
        Assert.Equal("Selected 3 / 4", panel.Count.Text);
        using var mixed = window.CaptureRenderedSnapshot();

        input.Click(panel.TogglePage);
        Assert.Equal("Item 4", first.Text);
        Assert.Equal(CheckState.Checked, panel.Header.CheckState);
        input.Click(panel.TogglePage);
        Assert.Equal("Item 1", first.Text);
        Assert.False(first.Checked);
        input.Click(panel.Review);
        var review = Assert.IsType<QuerySelectionSnapshot>(panel.Proposal);
        Assert.True(review.AllMatching);
        Assert.Equal("1", Assert.Single(review.Keys));
        Assert.Equal("Except: 1", panel.Details.Text);

        input.Click(panel.Header);
        Assert.Equal(CheckState.Checked, panel.Header.CheckState);
        Assert.Null(panel.Proposal);
        input.Click(panel.Review);
        Assert.Equal("Except: none", panel.Details.Text);
        input.Click(panel.Filter);
        Assert.Null(panel.Proposal);
        Assert.Equal("No review", panel.Details.Text);
        Assert.Equal("Selected 0 / ?", panel.Count.Text);
        Assert.Equal(CheckState.Unchecked, panel.Header.CheckState);
        input.Click(panel.All);
        Assert.Equal("All except 0 / ?", panel.Count.Text);
        input.Click(panel.Review);
        Assert.Equal("Unread v2 · 1/2", panel.Scope.Text);
        Assert.Equal("Unread", panel.Proposal!.Query);
        Assert.NotEqual(review.Revision, panel.Proposal.Revision);
        Assert.Equal("Inbox", review.Query);
        Assert.Equal(3L, review.SelectedCount);
        Assert.Null(panel.Proposal.SelectedCount);
        using var changed = window.CaptureRenderedSnapshot();
        Assert.False(mixed.CopyPixels().AsSpan().SequenceEqual(changed.CopyPixels()));

        foreach (Control child in panel.Controls)
        {
            var text = TextMeasurer.MeasureText(child.Text, child);
            Assert.InRange(child.Right, 1, 320);
            Assert.True(text.Width <= (child.Width - (child is CheckBox ? 32 : 8)) * scale, child.Text);
            Assert.True(text.Height <= child.Height * scale, child.Text);
        }
        input.Click(panel.Clear);
        input.Click(panel.Header);
        input.Click(panel.Review);
        Assert.Equal("Only: 1,5", panel.Details.Text);
        Assert.False(panel.Proposal!.AllMatching);
        window.Resize(320, 360);
        input.Wheel(new Point(140, 220), new Point(0, -120));
        Assert.True(panel.VerticalScrollProperties.Value > 0);
        Assert.Empty(host.Dispatcher.UnhandledExceptions);
        window.Close();
    }
}
