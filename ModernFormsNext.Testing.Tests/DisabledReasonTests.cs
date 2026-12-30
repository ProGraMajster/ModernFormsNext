using ControlGallery.Panels;
using ModernFormsNext.Accessibility;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class DisabledReasonTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2.25)]
    public void GalleryKeyboardAndTouchNeverActivateTargets(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        var gallery = form.Controls.Add(new DisabledReasonPanel { Dock = DockStyle.Fill });
        var save = Assert.IsType<Button>(gallery.Controls[0]);
        var row = Assert.IsType<DisabledReasonPresenter>(gallery.Controls[1]);
        var date = Assert.IsType<DateTimePicker>(gallery.Controls[2].Controls[0]);
        var help = Assert.IsType<DisabledReasonPresenter>(gallery.Controls[3]);
        int invoked = 0;
        save.Click += (_, _) => invoked++;
        save.Command = new DelegateCommand(() => invoked++);
        date.Click += (_, _) => invoked++;
        date.ValueChanged += (_, _) => invoked++;
        var initial = date.Value;
        using var window = host.Show(form, new TestViewport(248, 320, scale));
        Assert.True(row.Visible);
        Assert.True(help.Visible);
        Assert.Equal("Select a row", save.AccessibilityObject.Description);
        Assert.Equal("Why no date?", help.AccessibilityObject.Name);
        Assert.Contains("Choose a project.", date.AccessibilityObject.Description);
        Assert.True(date.AccessibilityObject.State.HasFlag(AccessibleStates.Unavailable));
        using var galleryImage = window.CaptureRenderedSnapshot();
        Assert.Equal(248, gallery.Width);
        // The form snapshot includes both one-pixel logical borders.
        Assert.Equal((int)(250 * scale), galleryImage.PixelWidth);
        Assert.True(window.Input.Focus(row));
        window.Input.PressKey(Keys.Space);
        var popup = Assert.Single(window.Popups, p => p.IsVisible);
        using (var image = popup.CaptureRenderedSnapshot())
        {
            var pixels = new HashSet<uint>();
            for (int y = 3; y < image.PixelHeight - 3; y++)
                for (int x = 3; x < image.PixelWidth - 3; x++)
                    pixels.Add((uint)image.GetPixel(x, y));
            Assert.True(pixels.Count > 8);
        }
        window.Input.PressKey(Keys.Escape);
        Assert.False(popup.IsVisible);
        window.Input.PressKey(Keys.Enter);
        Assert.True(popup.IsVisible);
        window.Input.Tab();
        Assert.Same(help, window.FocusedControl);
        Assert.False(popup.IsVisible);
        help.Style.FontSize = 20;
        var screen = help.PointToScreen(new(help.ScaledWidth / 2, help.ScaledHeight / 2));
        var origin = form.Location;
        var touch = new System.Drawing.Point((int)((screen.X - origin.X) / scale), (int)((screen.Y - origin.Y) / scale));
        window.Input.Touch(1, ControlSurfacePointerAction.Down, touch);
        Assert.True(help.Capture, $"Touch {touch} origin {origin} display {form.DisplayRectangle}");
        window.Input.Touch(1, ControlSurfacePointerAction.Up, touch);
        var datePopup = Assert.Single(window.Popups, p => p.IsVisible);
        date.Parent!.Enabled = true;
        Assert.False(datePopup.IsVisible);
        Assert.False(help.Visible);
        using var enabledImage = window.CaptureRenderedSnapshot();
        int changes = 0;
        for (int y = screen.Y - origin.Y - (int)(15 * scale); y < screen.Y - origin.Y + (int)(15 * scale); y++)
            for (int x = screen.X - origin.X - (int)(80 * scale); x < screen.X - origin.X + (int)(80 * scale); x++)
                if (galleryImage.GetPixel(x, y) != enabledImage.GetPixel(x, y)) changes++;
        Assert.True(changes > 50);
        Assert.Same(date, window.FocusedControl);
        Assert.True(row.Visible);
        window.Input.Click(row);
        save.Enabled = true;
        Assert.False(row.Visible);
        Assert.DoesNotContain(window.Popups, p => p.IsVisible);
        Assert.Equal(initial, date.Value);
        Assert.Equal(0, invoked);
    }

    [Fact]
    public void NestedPolicyRetargetAndLiveDescriptions()
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        var group = form.Controls.Add(new Panel { Enabled = false, Bounds = new(0, 0, 200, 80) });
        var inner = group.Controls.Add(new Panel { Dock = DockStyle.Fill });
        var action = inner.Controls.Add(new Button { AccessibleDescription = "Existing" });
        var other = form.Controls.Add(new Button { Top = 160, Enabled = false });
        var help = form.Controls.Add(new DisabledReasonPresenter { Target = action, Reason = "First", Top = 100 });
        using var window = host.Show(form);
        Assert.False(help.Visible);
        help.IncludeInherited = true;
        Assert.True(help.Visible);
        Assert.Equal("Existing First", action.AccessibilityObject.Description);
        action.AccessibleDescription = "Updated";
        help.PerformClick();
        var popup = Assert.Single(window.Popups, p => p.IsVisible);
        help.Reason = "Second";
        Assert.False(popup.IsVisible);
        Assert.Equal("Updated Second", action.AccessibilityObject.Description);
        action.Left = 500;
        Assert.False(help.Visible);
        action.Left = 0;
        Assert.True(help.Visible);
        inner.Controls.Remove(action);
        Assert.False(help.Visible);
        inner.Controls.Add(action);
        Assert.True(help.Visible);
        help.Target = other;
        Assert.Equal("Updated", action.AccessibilityObject.Description);
        Assert.Equal("Second", other.AccessibilityObject.Description);
        help.PerformClick();
        other.Dispose();
        Assert.Null(help.Target);
        Assert.False(help.Visible);
        Assert.DoesNotContain(window.Popups, p => p.IsVisible);
        help.Target = action;
        help.Dispose();
        Assert.Equal("Updated", action.AccessibilityObject.Description);
    }

    [Fact]
    public void IndependentReasonsResetAndPreserveApplicationMetadata()
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        var action = form.Controls.Add(new Button { Enabled = false, AccessibleName = "Save" });
        var first = form.Controls.Add(new DisabledReasonPresenter { Top = 60, Target = action, Reason = "Row" });
        var second = form.Controls.Add(new DisabledReasonPresenter { Top = 120, Target = action, Reason = "Project" });
        using var window = host.Show(form);
        Assert.Equal("Save", action.AccessibilityObject.Name);
        Assert.Equal("Row Project", action.AccessibilityObject.Description);
        first.Reason = null;
        Assert.False(first.Visible);
        Assert.Equal("Project", action.AccessibilityObject.Description);
        second.Target = null;
        Assert.Null(action.AccessibilityObject.Description);
        Assert.False(second.CanSelect);
        Assert.Throws<ArgumentException>(() => first.Target = first);
        Assert.Same(action, first.Target);
    }

    [Fact]
    public void ScrollAndUnavailableHostDismissWithoutLeavingATabStop()
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        var viewport = form.Controls.Add(new Panel { AutoScroll = true, Bounds = new(0, 0, 200, 90) });
        var action = viewport.Controls.Add(new Button { Enabled = false });
        viewport.Controls.Add(new Label { Top = 400, Text = "End" });
        var panel = form.Controls.Add(new Panel { Bounds = new(0, 120, 200, 60) });
        var help = panel.Controls.Add(new DisabledReasonPresenter { Target = action, Reason = "Select one" });
        using var window = host.Show(form);
        help.PerformClick();
        var popup = Assert.Single(window.Popups, p => p.IsVisible);
        viewport.VerticalScrollProperties.Value = 120;
        Assert.False(popup.IsVisible);
        Assert.False(help.CanSelect);
        viewport.VerticalScrollProperties.Value = 0;
        Assert.True(help.CanSelect);
        help.PerformClick();
        panel.Enabled = false;
        Assert.False(popup.IsVisible);
        Assert.False(help.Visible);
        Assert.Null(action.AccessibilityObject.Description);
        panel.Enabled = true;
        help.Visible = false;
        action.Enabled = true;
        action.Enabled = false;
        Assert.False(help.Visible);
        help.Visible = true;
        Assert.True(help.Visible);
        form.Controls.Remove(panel);
        Assert.Null(action.AccessibilityObject.Description);
        form.Controls.Add(panel);
        Assert.Equal("Select one", action.AccessibilityObject.Description);
    }

    [Fact]
    public void CommandAvailabilityAndThemeChangesKeepHelpIndependent()
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        bool ready = false;
        var save = new DelegateCommand(() => throw new InvalidOperationException(), () => ready);
        var action = form.Controls.Add(new Button { Command = save });
        var order = new List<string>();
        var help = form.Controls.Add(new DisabledReasonPresenter {
            Top = 60, Width = 200, Target = action, Reason = "Select one",
            Command = new DelegateCommand(() => order.Add("command"))
        });
        using var window = host.Show(form);
        help.Click += (_, _) => {
            Assert.Contains(window.Popups, p => p.IsVisible);
            order.Add("click");
        };
        try
        {
            foreach (var theme in new[] { BuiltInTheme.Dark, BuiltInTheme.Light })
            {
                Theme.SetBuiltInTheme(theme);
                window.Input.Click(help);
                Assert.Equal(["click", "command"], order);
                order.Clear();
                ready = true;
                save.RaiseCanExecuteChanged();
                Assert.False(help.Visible);
                Assert.DoesNotContain(window.Popups, p => p.IsVisible);
                ready = false;
                save.RaiseCanExecuteChanged();
                Assert.True(help.Visible);
            }
        }
        finally { Theme.SetBuiltInTheme(BuiltInTheme.Default); }
    }
}
