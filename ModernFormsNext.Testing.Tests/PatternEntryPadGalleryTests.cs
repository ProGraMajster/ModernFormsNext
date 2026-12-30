using ControlGallery.Panels;
using System.Drawing;
using Xunit;
using static ModernFormsNext.ControlSurfacePointerAction;

namespace ModernFormsNext.Testing.Tests;

public sealed class PatternEntryPadGalleryTests
{
    [Fact]
    public void AccessibleHitTestingFindsTheNumberedNodeUnderThePointer()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new PatternEntryPadPanel();
        var window = host.Show(root, new TestViewport(760, 560, 2.25));
        window.LayoutUntilStable();
        var pad = root.Controls.OfType<PatternEntryPad>().Last();
        var peer = pad.AccessibilityObject;
        var bounds = peer.Bounds;
        Assert.True(bounds.Width > 0);
        var hit = peer.HitTest(bounds.Left + bounds.Width / 8, bounds.Top + bounds.Height / 6);
        Assert.Same(peer.GetChild(0), hit);
    }

    [Fact]
    public void RawClickReplacementOwnsItsOwnRelease()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new PatternEntryPadPanel();
        var window = host.Show(root, 760, 560);
        var pad = root.Controls.OfType<PatternEntryPad>().First();
        var results = new List<IReadOnlyList<int>>();
        pad.PatternCompleted += (_, e) => results.Add(e.Nodes);
        bool replace = true;
        pad.Click += (_, _) =>
        {
            if (!replace) return;
            replace = false;
            pad.Reset();
            window.Input.PointerDown(new Point(212, 320));
        };
        window.Input.Click(new Point(52, 160));
        Assert.Empty(results);
        Assert.Equal(PatternEntryState.Pending, pad.State);
        Assert.True(pad.Capture);
        window.Input.PointerUp(new Point(52, 320));
        Assert.Equal(new[] { 8, 7, 6 }, Assert.Single(results));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2.25)]
    public void GalleryRendersAndRoutesTouchKeyboardAndCaptureLoss(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new PatternEntryPadPanel();
        var window = host.Show(root, new TestViewport(760, 560, scale));
        window.LayoutUntilStable();
        var basic = root.Controls.OfType<PatternEntryPad>().First();
        var numbered = root.Controls.OfType<PatternEntryPad>().Last();
        var input = window.Input;
        var results = new List<IReadOnlyList<int>>();
        numbered.PatternCompleted += (_, e) => results.Add(e.Nodes);
        int Pixel(int logical) => (int)Math.Round(logical * scale);
        var start = new Point(316, 160);
        var end = new Point(556, 160);
        foreach (var theme in new[] { BuiltInThemes.Light, BuiltInThemes.Dark })
        {
            Assert.True(ThemeManager.Current.Apply(theme, new ThemeApplyOptions { TextScale = 1.5 }).Success);
            window.LayoutUntilStable();
            numbered.ConcealTrace = true;
            using var idle = window.CaptureRenderedSnapshot();
            var background = idle.GetPixel(Pixel(356), Pixel(160));
            input.Touch(0, Down, start);
            input.Touch(0, Move, end);
            Assert.Equal(PatternEntryState.Pending, numbered.State);
            using var hidden = window.CaptureRenderedSnapshot();
            Assert.Equal(background, hidden.GetPixel(Pixel(356), Pixel(160)));
            numbered.ConcealTrace = false;
            using var visible = window.CaptureRenderedSnapshot();
            Assert.Equal(numbered.PathColor!.Value, visible.GetPixel(Pixel(356), Pixel(160)));
            input.Touch(0, Up, end);
            Assert.Equal(new[] { 0, 1, 2, 3 }, Assert.Single(results));
            results.Clear();
            using var finished = window.CaptureRenderedSnapshot();
            Assert.Equal(background, finished.GetPixel(Pixel(356), Pixel(160)));
        }

        input.PointerDown(new Point(52, 160));
        Assert.True(basic.Capture);
        input.LoseCapture();
        input.PointerUp(new Point(212, 160));
        Assert.Equal(PatternEntryState.Cancelled, basic.State);
        Assert.True(input.Focus(numbered));
        input.PressKey(Keys.Space);
        input.PressKey(Keys.Right);
        input.PressKey(Keys.Right);
        input.PressKey(Keys.Space);
        input.PressKey(Keys.Enter);
        Assert.Equal(new[] { 0, 1, 2 }, Assert.Single(results));
        input.PressKey(Keys.Space);
        input.PressKey(Keys.F2);
        Assert.Equal(PatternEntryState.Cancelled, numbered.State);
        Assert.Same(root.Controls.OfType<Button>().Last(), window.FocusedControl);
    }

    [Fact]
    public void FormBindingsNeverSubmitOrDismissDuringExerciseAndTabLeavesPad()
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        var pad = form.Controls.Add(new PatternEntryPad());
        var other = form.Controls.Add(new Button { Top = 250 });
        int calls = 0;
        foreach (var key in new[] { Keys.Enter, Keys.Escape })
            form.InputBindings.Add(new KeyBinding(new DelegateCommand(() => calls++), new KeyGesture(key)));
        var window = host.Show(form, 600, 450);
        var input = window.Input;
        Assert.True(input.Focus(pad));
        input.PressKey(Keys.Space);
        input.PressKey(Keys.Escape);
        Assert.Equal(PatternEntryState.Cancelled, pad.State);
        input.PressKey(Keys.Space);
        input.PressKey(Keys.Enter);
        Assert.Equal(PatternEntryState.Completed, pad.State);
        Assert.Equal(0, calls);
        input.PressKey(Keys.Space);
        input.Tab();
        Assert.Same(other, window.FocusedControl);
        Assert.Equal(PatternEntryState.Cancelled, pad.State);
        Assert.True(input.Focus(pad));
        input.PressKey(Keys.Space);
        form.Hide();
        Assert.Equal(PatternEntryState.Cancelled, pad.State);
        form.Show();
        Assert.True(input.Focus(pad));
        input.PressKey(Keys.Enter);
        Assert.Equal(PatternEntryState.Cancelled, pad.State);
    }
}
