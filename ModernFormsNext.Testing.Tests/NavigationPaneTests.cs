using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Animations;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class NavigationPaneTests
{
    [Fact]
    public void RemoveLastLeavesNoSelectionOrOwner()
    {
        using var host = ModernFormsTestHost.Create();
        using var icon = new SKBitmap(1, 1);
        using var pane = new NavigationPane();
        Assert.Null(pane.SelectedItem);
        var item = pane.Items.Add(icon);
        Assert.Same(item, pane.SelectedItem);
        int changes = 0;
        pane.SelectedItemChanged += (_, _) => changes++;

        pane.Items.RemoveAt(0);

        Assert.Null(pane.SelectedItem);
        Assert.Equal(-1, pane.SelectedIndex);
        Assert.Equal(-1, pane.Items.FocusedIndex);
        Assert.Null(item.Parent);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void ClearDetachesAllItemsAndAllowsReuse()
    {
        using var host = ModernFormsTestHost.Create();
        using var icon = new SKBitmap(1, 1);
        var pane = new NavigationPane();
        host.Show(pane);
        var first = pane.Items.Add(icon);
        var last = pane.Items.Add(icon);
        pane.SelectedItem = last;
        var changes = new List<NavigationPaneItem?>();
        pane.SelectedItemChanged += (_, _) => changes.Add(pane.SelectedItem);

        pane.Items.Clear();
        pane.Items.Clear();
        Assert.Null(first.Parent);
        Assert.Null(last.Parent);
        Assert.Equal(-1, pane.SelectedIndex);
        var revision = pane.RenderContentRevision;
        last.Text = "Detached";
        first.Enabled = false;
        Assert.Equal(revision, pane.RenderContentRevision);
        pane.Items.Add(last);
        Assert.Same(pane, last.Parent);
        Assert.True(last.Selected);
        Assert.Equal(new NavigationPaneItem?[] { null, last }, changes);
    }

    [Fact]
    public void EditsBeforeSelectionMoveTheHighlightWithoutNotification()
    {
        using var host = ModernFormsTestHost.Create();
        using var icon = new SKBitmap(1, 1);
        using var pane = new NavigationPane();
        pane.Items.Add(icon);
        pane.Items.Add(icon);
        var last = pane.Items.Add(icon);
        pane.SelectedIndex = 2;
        int changes = 0;
        pane.SelectedItemChanged += (_, _) => changes++;

        pane.Items.RemoveAt(0);
        Assert.Same(last, pane.SelectedItem);
        Assert.Equal(1, pane.SelectedIndex);
        pane.Items.Insert(0, new NavigationPaneItem(icon));
        Assert.Equal(2, pane.SelectedIndex);
        Assert.True(last.Selected);
        Assert.Equal(2, pane.Items.FocusedIndex);
        Assert.Equal(0, changes);
    }

    [Fact]
    public void ReplacementThenRemovalNotifiesOncePerIdentityUsingPreviousOrFirst()
    {
        using var host = ModernFormsTestHost.Create();
        using var icon = new SKBitmap(1, 1);
        using var pane = new NavigationPane();
        var a = pane.Items.Add(icon);
        var b = pane.Items.Add(icon);
        var c = pane.Items.Add(icon);
        var replacement = new NavigationPaneItem(icon);
        pane.SelectedItem = b;
        var changes = new List<NavigationPaneItem?>();
        pane.SelectedItemChanged += (_, _) => {
            Assert.Null(b.Parent);
            Assert.Same(pane, pane.SelectedItem!.Parent);
            Assert.Equal(pane.SelectedIndex, pane.Items.FocusedIndex);
            changes.Add(pane.SelectedItem);
        };

        pane.Items[1] = replacement;
        pane.Items[1] = replacement;
        pane.Items.RemoveAt(1);
        Assert.Null(replacement.Parent);
        pane.Items.RemoveAt(0);
        Assert.Equal(new[] { replacement, a, c }, changes);
    }

    [Fact]
    public void ExplicitDeselectionSurvivesEditsAndInvalidAssignmentsAreAtomic()
    {
        using var host = ModernFormsTestHost.Create();
        using var icon = new SKBitmap(1, 1);
        using var pane = new NavigationPane();
        using var other = new NavigationPane();
        var first = pane.Items.Add(icon);
        var foreign = other.Items.Add(icon);
        int changes = 0;
        pane.SelectedItemChanged += (_, _) => changes++;
        pane.SelectedIndex = 0;
        pane.SelectedItem = first;
        Assert.Throws<ArgumentOutOfRangeException>(() => pane.SelectedIndex = -2);
        Assert.Throws<ArgumentOutOfRangeException>(() => pane.SelectedIndex = 1);
        Assert.Throws<ArgumentException>(() => pane.SelectedItem = foreign);
        Assert.Throws<ArgumentNullException>(() => pane.Items.Insert(0, null!));
        Assert.Throws<ArgumentNullException>(() => pane.Items[0] = null!);
        Assert.Throws<ArgumentException>(() => pane.Items.Add(first));
        Assert.Throws<ArgumentException>(() => pane.Items[0] = foreign);
        Assert.Throws<ArgumentException>(() => pane.Items.Add(foreign));
        Assert.Same(other, foreign.Parent);
        Assert.Same(pane, first.Parent);
        Assert.Same(first, pane.SelectedItem);
        pane.SelectedItem = null;
        pane.Items.Add(icon);
        pane.Items.RemoveAt(0);
        Assert.Equal(-1, pane.SelectedIndex);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void NestedSelectionHandlerCanClearAndRepopulate()
    {
        using var host = ModernFormsTestHost.Create();
        using var icon = new SKBitmap(1, 1);
        using var pane = new NavigationPane();
        pane.Items.Add(icon);
        var replacement = new NavigationPaneItem(icon);
        var final = new NavigationPaneItem(icon);
        var changes = new List<NavigationPaneItem?>();
        pane.SelectedItemChanged += (_, _) => {
            changes.Add(pane.SelectedItem);
            if (pane.SelectedItem == replacement) {
                pane.Items.Clear();
                pane.Items.Add(final);
                pane.Items.Insert(0, new NavigationPaneItem(icon));
            }
        };

        pane.Items[0] = replacement;
        Assert.Equal(new NavigationPaneItem?[] { replacement, null, final }, changes);
        Assert.Same(final, pane.SelectedItem);
        Assert.Equal(1, pane.Items.FocusedIndex);
        Assert.Null(replacement.Parent);
    }

    [Fact]
    public void SelectionUsesReferenceIdentityEvenForEqualChoices()
    {
        using var host = ModernFormsTestHost.Create();
        using var icon = new SKBitmap(1, 1);
        using var pane = new NavigationPane();
        var first = pane.Items.Add(new EqualChoice(icon));
        var second = pane.Items.Add(new EqualChoice(icon));
        int changes = 0;
        pane.SelectedItemChanged += (_, _) => changes++;

        pane.SelectedItem = second;
        pane.Items[0] = new EqualChoice(icon);
        Assert.Null(first.Parent);
        Assert.Same(second, pane.SelectedItem);
        Assert.Throws<ArgumentException>(() => pane.SelectedItem = new EqualChoice(icon));
        Assert.Equal(1, changes);
    }

    private sealed class EqualChoice(SKBitmap icon) : NavigationPaneItem(icon)
    {
        public override bool Equals(object? obj) => obj is EqualChoice;
        public override int GetHashCode() => 0;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void HostedInputAndPaintTrackEditsBeforeNextFrame(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        using var icon = new SKBitmap(1, 1);
        var pane = new NavigationPane { AccessibleName = "Sections" };
        var first = pane.Items.Add(icon);
        var second = pane.Items.Add(icon);
        pane.Items.Add(icon).Enabled = false;
        using var window = host.Show(pane, new TestViewport(160, 260, scale));
        using var initial = window.CaptureRenderedSnapshot();
        var point = new Point(15, (int)((second.Bounds.Top + 10) / scale));
        window.Input.Click(point);
        Assert.True(second.Selected);
        Assert.True(second.Hovered);
        Assert.True(pane.Focused);
        Assert.Equal("Sections", pane.AccessibilityObject.Name);
        Assert.True(pane.AccessibilityObject.State.HasFlag(AccessibleStates.Focused));

        pane.Items.Insert(0, new NavigationPaneItem(icon));
        Assert.True(second.Hovered);
        Assert.Equal(2, pane.Items.FocusedIndex);
        window.Input.Click(point);
        Assert.True(first.Selected);
        window.Resize(190, 290);
        if (scale > 1)
            Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Dark, new ThemeApplyOptions {
                Transition = new ThemeTransitionOptions { Enabled = false }
            }).Success);
        using var frame = window.CaptureRenderedSnapshot();
        Assert.Equal(Theme.AccentColor2, frame.GetPixel(first.Bounds.Left - 1, first.Bounds.Top + 10));
        Assert.NotEqual(Theme.AccentColor2, frame.GetPixel(second.Bounds.Left - 1, second.Bounds.Top + 10));

        // The host application can bind shortcuts through the pane's KeyDown event.
        pane.KeyDown += (_, e) => {
            if (e.KeyCode == Keys.Down)
                pane.SelectedIndex++;
        };
        window.Input.PressKey(Keys.Down);
        Assert.True(second.Selected);
        window.Input.Click(new Point(15, (int)((pane.Items[3].Bounds.Top + 10) / scale)));
        Assert.True(second.Selected);
        var oldTop = second.Bounds.Top;
        first.Margin = new Padding(6);
        using var adjusted = window.CaptureRenderedSnapshot();
        Assert.Equal(oldTop + 4, second.Bounds.Top);
        Assert.Equal(Theme.AccentColor2, adjusted.GetPixel(second.Bounds.Left - 1, second.Bounds.Top + 10));
        window.Input.Move(point);
        Assert.True(first.Hovered);
        pane.Items.RemoveAt(1);
        Assert.Equal(-1, pane.Items.HoveredIndex);
        Assert.False(first.Hovered);
        Assert.Equal(1, pane.Items.FocusedIndex);
        pane.Items.Clear();
        Assert.Equal(-1, pane.Items.FocusedIndex);
        Assert.Equal(-1, pane.Items.HoveredIndex);
    }
}
