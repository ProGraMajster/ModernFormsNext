using System.Drawing;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed partial class ColorPickerTests
{
    [Theory]
    [InlineData(360, true)]
    [InlineData(360, false)]
    [InlineData(800, true)]
    [InlineData(800, false)]
    public void TabOrderFollowsVisualSectionsAndRevealsEachTarget(int width, bool channelsFirst)
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new ColorPicker { UseHueRing = true, ChannelsFirst = channelsFirst };
        picker.AddPresets("Group", ("One", SKColors.Blue), ("Two", SKColors.Red));
        var window = host.Show(picker, width, 320);
        var more = Children(picker).Single(c => c.Text == "Less");
        var viewport = more.Parent!.Parent!;
        window.Input.Focus(more);
        void Visit(string name, bool back = false)
        {
            window.Input.Tab(back);
            Control target = window.FocusedControl!;
            Assert.Equal(name, target.AccessibleName ?? target.Text);
            var location = target.PointToScreen(Point.Empty);
            var bounds = new Rectangle(viewport.PointToScreen(Point.Empty), viewport.ScaledSize);
            Assert.True(bounds.Contains(new Rectangle(location, target.ScaledSize)), $"{name} at {location} outside {bounds}");
        }
        List<string> path = ["Red", "Red slider", "Green", "Green slider", "Blue", "Blue slider",
            "Hue", "Saturation", "Brightness", "Alpha", "Alpha slider", "Hex"];
        path.Insert(channelsFirst ? path.Count : 0, "Hue ring");
        path.AddRange(["Group One", "Group Two", "Reset", "Apply", "Cancel"]);
        foreach (string name in path) Visit(name);
        for (int i = path.Count - 2; i >= 0; --i) Visit(path[i], true);
        Visit("Less", true);
        window.Input.PressKey(Keys.Enter);
        Assert.False(picker.Expanded);
        picker.ShowHue = false;
        Visit("Hex");
        Visit("Reset");
        Visit("Hex", true);
        Visit("More", true);
    }

    [Fact]
    public void CompactKeyboardUsesPopupRouteAndReturnsToTrigger()
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new ColorPicker { Compact = true, Value = new SKColor(7, 23, 41, 0) };
        var window = host.Show(picker, 280, 46);
        var trigger = picker.Controls.OfType<Button>().Single();
        int commits = 0;
        picker.Committed += (_, _) => commits++;
        window.Input.Focus(trigger);
        foreach (var key in new[] { Keys.Escape, Keys.Enter })
        {
            window.Input.PressKey(Keys.Enter);
            var popup = Assert.IsType<TestPopupHost>(window.ActivePopup);
            var hex = Field(popup.Window.adapter, "Hex");
            Assert.Same(hex, popup.FocusedControl);
            if (key == Keys.Escape)
            {
                window.Input.Tab();
                Assert.Equal("Reset", popup.FocusedControl?.Text);
                window.Input.Tab(true);
                Assert.Same(hex, popup.FocusedControl);
                window.Input.PressKey(Keys.Control | Keys.A);
            }
            foreach (char digit in "#80234567") window.Input.TextInput(digit.ToString());
            Assert.Equal("#80234567", hex.Text);
            window.Input.PressKey(key);
            Assert.True(popup.IsClosed);
            Assert.Same(trigger, window.FocusedControl);
            Assert.Null(Application.ActivePopupWindow);
            Assert.Equal(key == Keys.Enter ? new SKColor(35, 69, 103, 128) : new SKColor(7, 23, 41, 0), picker.Value);
            Assert.Equal(key == Keys.Enter ? 1 : 0, commits);
        }
    }

    [Fact]
    public void MountedInvalidationCoalescesEchoAndBoundsConflictingSources()
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new ColorPicker();
        host.Show(picker, 780, 600);
        var box = Children(picker).OfType<ColorBox>().Single();
        int calls = 0;
        bool oscillate = false;
        void Replace(object? sender, EventArgs<Rectangle> e)
        {
            if (++calls > 20) throw new Exception("Unbounded invalidation feedback");
            picker.Value = oscillate && picker.Value == SKColors.Blue ? SKColors.Green : SKColors.Blue;
        }
        box.Invalidated += Replace;
        picker.Value = SKColors.Red;
        Assert.InRange(calls, 1, 3);
        Assert.Equal("#FF0000FF", Field(picker, "Hex").Text);
        oscillate = true;
        Assert.Throws<InvalidOperationException>(() => picker.Value = SKColors.Red);
        box.Invalidated -= Replace;
        picker.Preview(SKColors.Teal);
        picker.Commit();
        Assert.Equal(SKColors.Teal, picker.Value);
        Assert.Equal("#FF008080", Field(picker, "Hex").Text);
    }

    [Fact]
    public void MountedChildCallbacksStopStaleWritesAndRecoverFromFailure()
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new ColorPicker();
        host.Show(picker, 780, 600);
        var red = Field(picker, "Red");
        var green = Field(picker, "Green");
        var values = new List<string>();
        green.TextChanged += (_, _) => values.Add(green.Text);
        EventHandler replace = (_, _) => picker.Value = SKColors.Blue;
        red.TextChanged += replace;
        picker.Preview(SKColors.Black);
        Assert.Equal(SKColors.Blue, picker.Value);
        Assert.Equal(["0"], values);
        red.TextChanged -= replace;
        var failure = new InvalidOperationException("Editor observer");
        EventHandler fail = (_, _) => throw failure;
        red.TextChanged += fail;
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => picker.Preview(SKColors.Red)));
        red.TextChanged -= fail;
        picker.Value = SKColors.Green;
        Assert.Equal("#FF008000", Field(picker, "Hex").Text);
        var box = Children(picker).OfType<ColorBox>().Single();
        var hue = Children(picker).OfType<HueSlider>().Single();
        int stale = 0;
        box.Invalidated += (_, _) => picker.Dispose();
        hue.Invalidated += (_, _) => { if (hue.IsDisposed) stale++; };
        picker.Value = SKColors.Red;
        Assert.True(picker.IsDisposed);
        Assert.Equal(0, stale);
    }

    [Fact]
    public void TextChangedCanDisposeDuringACommittedSourceRefresh()
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new ColorPicker();
        host.Show(picker, 780, 600);
        var red = Field(picker, "Red");
        var green = Field(picker, "Green");
        red.TextChanged += (_, _) => picker.Dispose();
        int stale = 0;
        green.TextChanged += (_, _) => stale++;
        picker.Value = SKColors.Black;
        Assert.True(picker.IsDisposed);
        Assert.Equal(0, stale);
    }

    [Fact]
    public void PresetFailureAndContentTransferLeaveOnlyOwnedControls()
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new ColorPicker();
        host.Show(picker, 760, 560);
        var body = Field(picker, "Red").Parent!;
        var first = new Button();
        var second = new Button();
        using var other = new Panel();
        picker.ActionContent = first;
        body.ControlRemoved += (_, e) => { if (e.Value == first) other.Controls.Add(second); };
        picker.ActionContent = second;
        Assert.Same(other, second.Parent);
        Assert.Null(picker.ActionContent);
        var error = new InvalidOperationException("preset observer");
        EventHandler<EventArgs<Control>> fail = (_, e) => { if (e.Value.Text == "Fail") throw error; };
        body.ControlAdded += fail;
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() =>
            picker.AddPresets("Broken", ("First", SKColors.Blue), ("Fail", SKColors.Red))));
        body.ControlAdded -= fail;
        Assert.DoesNotContain(Children(picker), c => c.Text is "Broken" or "First" or "Fail");
        picker.AddPresets("Retry", ("Good", SKColors.Blue));
        Assert.Single(Children(picker), c => c.Text == "Good");
        body.ControlAdded += (_, e) => { if (e.Value.Text == "Dispose") picker.Dispose(); };
        picker.AddPresets("Dispose", ("Retired", SKColors.Red));
        Assert.True(picker.IsDisposed);
        Assert.All(body.Controls, c => Assert.True(c.IsDisposed));
        Assert.DoesNotContain(body.Controls, c => c.Text == "Retired");
    }

    [Theory]
    [InlineData("hide")]
    [InlineData("detach")]
    [InlineData("close")]
    [InlineData("throw")]
    public void PopupRetiresEvenWhenOwnerOrViewportChanges(string action)
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        var picker = form.Controls.Add(new ColorPicker { Compact = true, Value = SKColors.Black });
        var window = host.Show(form, 360, 240);
        picker.OpenPopup();
        var session = Assert.IsType<TestPopupHost>(window.ActivePopup);
        picker.Preview(SKColors.Red);
        if (action == "hide") form.Hide();
        if (action == "detach") form.Controls.Remove(picker);
        if (action == "close") form.Close();
        if (action == "throw")
        {
            var error = new InvalidOperationException("viewport removal");
            session.Window.adapter.ControlRemoved += (_, _) => { picker.OpenPopup(); throw error; };
            Assert.Same(error, Assert.Throws<InvalidOperationException>(picker.Cancel));
            Assert.Single(picker.Controls.OfType<Panel>());
        }
        Assert.False(picker.IsOpen);
        Assert.True(session.IsClosed);
        Assert.Null(Application.ActivePopupWindow);
        Assert.Equal(SKColors.Black, picker.PreviewValue);
        picker.Dispose();
    }

    [Fact]
    public void LiveSourceRetiresHeldRingGesture()
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new ColorPicker { UseHueRing = true, Value = SKColors.Red };
        var window = host.Show(picker, 800, 640);
        var ring = Children(picker).Single(c => c.AccessibleName == "Hue ring");
        Point origin = ring.PointToScreen(Point.Empty), root = picker.PointToScreen(Point.Empty);
        Point left = new(origin.X - root.X + 24, origin.Y - root.Y + ring.Height / 2);
        Point right = new(left.X + ring.Width - 48, left.Y);
        window.Input.Touch(5, ControlSurfacePointerAction.Down, left);
        Assert.NotEqual(SKColors.Red, picker.PreviewValue);
        picker.Value = SKColors.Blue;
        window.Input.Touch(5, ControlSurfacePointerAction.Move, right);
        window.Input.Touch(5, ControlSurfacePointerAction.Up, right);
        Assert.Equal(SKColors.Blue, picker.PreviewValue);
    }

    [Fact]
    public void ReplaceContentHonorsNewestRequestAndRollsBackFailedAttachment()
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new ColorPicker();
        host.Show(picker, 800, 600);
        var body = Field(picker, "Red").Parent!;
        using var old = new Label();
        using var skipped = new Button();
        using var latest = new Label();
        picker.PreviewContent = old;
        body.ControlRemoved += (_, e) => { if (e.Value == old) picker.PreviewContent = latest; };
        picker.PreviewContent = skipped;
        Assert.Same(latest, picker.PreviewContent);
        Assert.Null(skipped.Parent);
        var failure = new InvalidOperationException("content observer");
        body.ControlAdded += (_, e) => { if (e.Value == skipped) throw failure; };
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => picker.PreviewContent = skipped));
        Assert.Null(picker.PreviewContent);
        Assert.Null(skipped.Parent);
        Assert.False(skipped.IsDisposed);
        picker.ActionContent = latest;
        body.ControlRemoved += (_, e) => { if (e.Value == latest) picker.Dispose(); };
        picker.ActionContent = skipped;
        Assert.True(picker.IsDisposed);
        Assert.Null(skipped.Parent);
    }

    [Fact]
    public void PopupCommitReportsRefreshAndReattachmentFailuresWithoutLosingCommit()
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new ColorPicker { Compact = true };
        var window = host.Show(picker, 280, 48);
        picker.OpenPopup();
        var popup = Assert.IsType<TestPopupHost>(window.ActivePopup);
        picker.Preview(SKColors.Red);
        var box = Children(popup.Window.adapter).OfType<ColorBox>().Single();
        var refresh = new InvalidOperationException("refresh");
        var attach = new InvalidOperationException("attachment");
        int commits = 0;
        picker.Committed += (_, _) => commits++;
        bool fail = true;
        box.Invalidated += (_, _) => { if (fail) { fail = false; throw refresh; } };
        EventHandler<EventArgs<Control>> handler = (_, _) => { picker.OpenPopup(); throw attach; };
        picker.ControlAdded += handler;
        var errors = Assert.Throws<AggregateException>(picker.Commit).Flatten().InnerExceptions;
        Assert.Equal([refresh, attach], errors);
        picker.ControlAdded -= handler;
        Assert.True(popup.IsClosed);
        Assert.False(picker.IsOpen);
        Assert.Null(Application.ActivePopupWindow);
        Assert.Equal(SKColors.Red, picker.Value);
        Assert.Equal(1, commits);
        picker.OpenPopup();
        picker.Preview(SKColors.Blue);
        picker.Commit();
        Assert.Equal(SKColors.Blue, picker.Value);
        Assert.Equal(2, commits);
    }

    [Fact]
    public void PopupOpeningFailureRestoresViewportAfterOwnerRemoveThrows()
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new ColorPicker { Compact = true };
        var window = host.Show(picker, 280, 48);
        var failure = new InvalidOperationException("viewport removed");
        EventHandler<EventArgs<Control>> handler = (_, _) => throw failure;
        picker.ControlRemoved += handler;
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(picker.OpenPopup));
        picker.ControlRemoved -= handler;
        Assert.False(picker.IsOpen);
        Assert.Null(window.ActivePopup);
        Assert.Single(picker.Controls.OfType<Panel>());
        picker.OpenPopup();
        Assert.True(picker.IsOpen);
        picker.Cancel();
        Assert.Null(Application.ActivePopupWindow);
    }
}
