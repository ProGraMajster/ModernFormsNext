using System.ComponentModel;
using System.Drawing;
using ControlGallery.Panels;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Animations;
using ModernFormsNext.DataBinding;
using ModernFormsNext.WindowKit.Input;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class ExpanderTests
{
    [Fact]
    public void ResizeAndDirectionChangesPreserveSizeAndRetargetAnimatedLayout()
    {
        using var host = ModernFormsTestHost.Create();
        AnimationScheduler.Default.Policy.ReducedMotion = false;
        var root = new Panel();
        var body = new Panel { Width = 180, Height = 50 };
        var section = root.Controls.Add(new Expander { Content = body, IsExpanded = true });
        host.Show(root, 400, 300);
        section.Width = 110;
        Assert.Equal(110, body.Width);
        section.Width = 300;
        Assert.Equal(180, body.Width);
        section.ToggleButton.LayoutTransition = new LayoutTransition();
        section.Direction = ExpandDirection.Up;
        Assert.True(section.ToggleButton.HasActiveLayoutTransition);
        Assert.Equal(section.Height, section.ToggleButton.Bottom);
        section.Direction = ExpandDirection.Down;
        Assert.Equal(0, section.ToggleButton.Top);
    }

    [Fact]
    public void HeaderCommandIsIndependentOfMouseTouchAndKeyboardToggle()
    {
        using var host = ModernFormsTestHost.Create();
        int calls = 0;
        var command = new Button { Command = new DelegateCommand(() => calls++), Text = "Reset" };
        var section = new Expander { Header = command, Content = new TextBox() };
        var window = host.Show(section, 320, 160);
        window.Input.Click(command);
        Assert.Equal(1, calls);
        Assert.False(section.IsExpanded);
        window.Input.Click(section.ToggleButton);
        Assert.True(section.IsExpanded);
        window.Input.PressKey(Keys.Space);
        Assert.False(section.IsExpanded);
        window.Input.Touch(1, ControlSurfacePointerAction.Down, new Point(20, 20));
        window.Input.Touch(1, ControlSurfacePointerAction.Up, new Point(20, 20));
        Assert.True(section.IsExpanded);
        section.Enabled = false;
        window.Input.Click(section.ToggleButton);
        Assert.True(section.IsExpanded);
        Assert.False(section.AccessibilityObject.PerformAction(AccessibleActions.Collapse));
        Assert.Equal(1, calls);
    }

    [Fact]
    public void CancellationReentryAndThrowingFactoryDoNotLoseRetainedContent()
    {
        using var host = ModernFormsTestHost.Create();
        using var section = new Expander();
        int attempts = 0, changes = 0;
        bool cancel = true;
        section.IsExpandedChanging += (_, e) => { section.IsExpanded = true; e.Cancel = cancel; };
        section.IsExpandedChanged += (_, _) => { changes++; section.IsExpanded = !section.IsExpanded; };
        section.ContentFactory = () =>
        {
            section.IsExpanded = true;
            if (++attempts == 1) throw new FormatException();
            return new TextBox();
        };
        section.IsExpanded = true;
        Assert.False(section.IsExpanded);
        Assert.Equal(0, attempts);
        cancel = false;
        Assert.Throws<FormatException>(() => section.IsExpanded = true);
        Assert.Null(section.Content);
        Assert.False(section.IsExpanded);
        Assert.Equal(0, changes);
        section.IsExpanded = true;
        var editor = Assert.IsType<TextBox>(section.Content);
        section.IsExpanded = false;
        section.IsExpanded = true;
        Assert.Same(editor, section.Content);
        Assert.Equal(2, attempts);
        Assert.Equal(3, changes);
        Assert.Throws<ArgumentException>(() => section.Header = editor);
        Assert.Same(editor, section.Content);
        section.Dispose();
        Assert.True(editor.IsDisposed);
    }

    [Theory]
    [InlineData("removed")]
    [InlineData("disposed")]
    [InlineData("reparented")]
    public void FactoryRejectsBodyRetiredByControlAddedAndAllowsRetry(string mode)
    {
        using var host = ModernFormsTestHost.Create();
        using var other = new Panel();
        using var section = new Expander();
        var candidate = new TextBox { Text = "transfer" };
        int changes = 0;
        section.IsExpandedChanged += (_, _) => changes++;
        section.ContentFactory = () => candidate;
        section.ControlAdded += (_, e) =>
        {
            if (e.Value != candidate) return;
            if (mode == "disposed") candidate.Dispose();
            else if (mode == "removed") section.Controls.Remove(candidate);
            else other.Controls.Add(candidate);
        };
        Assert.Throws<InvalidOperationException>(() => section.IsExpanded = true);
        Assert.False(section.IsExpanded);
        Assert.Null(section.Content);
        Assert.DoesNotContain(candidate, section.Controls);
        Assert.Equal(0, changes);
        if (mode == "reparented")
        {
            Assert.Same(other, candidate.Parent);
            Assert.False(candidate.IsDisposed);
        }
        else Assert.True(candidate.IsDisposed);

        section.ContentFactory = () => new TextBox { Text = "retry" };
        section.IsExpanded = true;
        var editor = Assert.IsType<TextBox>(section.Content);
        editor.Text = "saved";
        section.IsExpanded = false;
        section.IsExpanded = true;
        Assert.Same(editor, section.Content);
        Assert.Equal("saved", editor.Text);
        Assert.Equal(3, changes);
    }

    [Fact]
    public void InvalidFactoryResultsCannotStealControlsOrPublishState()
    {
        using var host = ModernFormsTestHost.Create();
        using var section = new Expander();
        using var owner = new Panel();
        var attached = owner.Controls.Add(new TextBox());
        var disposed = new TextBox();
        disposed.Dispose();
        int changes = 0;
        section.IsExpandedChanged += (_, _) => changes++;
        section.ContentFactory = () => null!;
        Assert.Throws<InvalidOperationException>(() => section.IsExpanded = true);
        foreach (var invalid in new Control[] { attached, disposed, section })
        {
            section.ContentFactory = () => invalid;
            Assert.Throws<ArgumentException>(() => section.IsExpanded = true);
        }
        Assert.Equal(0, changes);
        Assert.False(section.IsExpanded);
        Assert.Null(section.Content);
        Assert.Same(owner, attached.Parent);
        Assert.False(attached.IsDisposed);
    }

    private sealed class Model
    {
        public string Name { get; set; } = "before";
        public bool Open { get; set; } = true;
    }

    [Fact]
    public void ValidationVetoPreservesFocusThenCollapseCommitsBindingsAndSkipsEditor()
    {
        using var host = ModernFormsTestHost.Create();
        var model = new Model();
        using var source = new BindingSource { DataSource = new BindingList<Model> { model } };
        var root = new Panel { BindingContext = new BindingContext(), TabStop = false };
        var editor = new TextBox();
        var body = new Panel { TabStop = false, Width = 200, Height = 50 };
        body.Controls.Add(editor);
        var section = root.Controls.Add(new Expander { Content = body });
        var next = root.Controls.Add(new Button { Top = 170, TabIndex = 3 });
        var window = host.Show(root, 360, 240);
        editor.DataBindings.Add(nameof(TextBox.Text), source, nameof(Model.Name), true);
        section.DataBindings.Add(nameof(Expander.IsExpanded), source, nameof(Model.Open), true, DataSourceUpdateMode.OnPropertyChanged);
        Assert.True(section.IsExpanded);
        editor.Select();
        editor.Text = "after";
        bool veto = true;
        editor.Validating += (_, e) => e.Cancel = veto;
        var peer = section.AccessibilityObject;
        window.Input.Click(section.ToggleButton);
        Assert.Same(editor, window.FocusedControl);
        Assert.True(section.IsExpanded);
        Assert.False(peer.PerformAction(AccessibleActions.Collapse));
        Assert.Same(editor, window.FocusedControl);
        Assert.True(editor.Visible);
        Assert.Equal("before", model.Name);
        veto = false;
        Assert.True(peer.PerformAction(AccessibleActions.Collapse));
        Assert.Same(section.ToggleButton, window.FocusedControl);
        Assert.True(peer.State.HasFlag(AccessibleStates.Collapsed));
        Assert.False(model.Open);
        Assert.Equal("after", model.Name);
        window.Input.Tab();
        Assert.Same(next, window.FocusedControl);
        Assert.True(peer.PerformAction(AccessibleActions.Expand));
        Assert.True(model.Open);
        window.Input.Click(section.ToggleButton);
        Assert.False(section.IsExpanded);
        window.Input.PressKey(Keys.Enter);
        Assert.True(section.IsExpanded);
        Assert.Equal("after", editor.Text);
        Assert.True(editor.Visible);
    }

    [Fact]
    public void NestedAutoSizeUpdatesScrollableExtentAndRestoresAuthoredSize()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel { AutoScroll = true };
        var body = new Panel { Width = 180, Height = 240 };
        var inner = new Expander { AutoSize = true, Content = body };
        var outer = root.Controls.Add(new Expander { AutoSize = true, Content = inner, IsExpanded = true });
        host.Show(root, 320, 150);
        int compact = outer.Height;
        inner.IsExpanded = true;
        Assert.Equal(compact + 246, outer.Height);
        Assert.Equal(240, body.Height);
        root.VerticalScrollProperties.Value = 50;
        Assert.Equal(50, root.VerticalScrollProperties.Value);
        inner.IsExpanded = false;
        Assert.Equal(compact, outer.Height);
        Assert.Equal(0, root.VerticalScrollProperties.Value);
        inner.IsExpanded = true;
        Assert.Equal(240, body.Height);
    }

    [Fact]
    public void GalleryUsesBothDirectionsAndLiveAlignmentUnderReducedMotion()
    {
        using var host = ModernFormsTestHost.Create();
        AnimationScheduler.Default.Policy.ReducedMotion = true;
        var gallery = new ExpanderPanel();
        var window = host.Show(gallery, new TestViewport(450, 480, 1.5));
        var down = Assert.IsType<Expander>(gallery.Controls[0]);
        var up = Assert.IsType<Expander>(gallery.Controls[1]);
        var editor = Assert.IsType<TextBox>(down.Content);
        editor.Text = "Personal";
        window.Input.Click(down.Header!);
        Assert.Equal("Work", editor.Text);
        Assert.True(down.IsExpanded);
        Assert.True(editor.Top > down.ToggleButton.Bottom);
        Assert.True(up.Content!.Bottom < up.ToggleButton.Top);
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Light, new ThemeApplyOptions { TextScale = 1 }).Success);
        // The fixed-width checkbox can dominate the expanded width on narrower system fonts.
        // Measure the header alone, and check its actual arranged label as well.
        up.IsExpanded = false;
        var caption = Assert.Single(up.Controls.OfType<Label>());
        int labelWidth = caption.Width;
        int before = up.PreferredSize.Width;
        using var light = window.CaptureRenderedSnapshot();
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Dark, new ThemeApplyOptions { TextScale = 2 }).Success);
        Assert.True(up.PreferredSize.Width > before);
        Assert.True(caption.Width > labelWidth);
        up.IsExpanded = true;
        Assert.True(up.Content.Visible);
        window.Input.Click(gallery.Controls[2]);
        Assert.Equal(352, editor.Right);
        Assert.Equal(162, editor.Bottom);
        Assert.Equal(352, up.Content.Right);
        Assert.False(editor.HasActiveLayoutTransition);
        using var dark = window.CaptureRenderedSnapshot();
        Assert.NotEqual(light.GetPixel(10, 10), dark.GetPixel(10, 10));
    }
}
