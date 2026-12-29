using System.Drawing;
using ModernFormsNext.Animations;
using ModernFormsNext.Accessibility;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class RepeatButtonTests
{
    private static readonly Point Center = new(65, 40);
    private static readonly Rectangle Bounds = new(20, 20, 90, 40);

    [Theory]
    [InlineData("mouse", 1)]
    [InlineData("touch", 1.5)]
    [InlineData("space", 2)]
    public void TapHoldBoundarySlowFrameAndRelease(string input, double scale)
    {
        using var host = ModernFormsTestHost.Create(new TestViewport(320, 180, scale));
        var root = new Panel();
        var button = root.Controls.Add(new RepeatButton { Bounds = Bounds, Acceleration = 40 });
        host.Show(root);
        int clicks = 0;
        button.Click += (_, _) => clicks++;
        int idle = host.Dispatcher.ScheduledTimerCount;
        void Down()
        {
            if (input == "mouse") host.Input.PointerDown(Center);
            else if (input == "touch") host.Input.Touch(7, ControlSurfacePointerAction.Down, Center);
            else
            {
                Assert.True(host.Input.Focus(button));
                host.Input.KeyDown(Keys.Space);
            }
        }
        void Up()
        {
            if (input == "mouse") host.Input.PointerUp(Center);
            else if (input == "touch") host.Input.Touch(7, ControlSurfacePointerAction.Up, Center);
            else host.Input.KeyUp(Keys.Space);
        }
        void Advance(int milliseconds, int expected)
        {
            host.Clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
            Assert.Equal(expected, clicks);
        }

        Down();
        Assert.Same(button, host.FocusedControl);
        Assert.Equal(idle + 1, host.Dispatcher.ScheduledTimerCount);
        Advance(499, 0);
        Up();
        Assert.Equal(1, clicks);
        Assert.Equal(idle, host.Dispatcher.ScheduledTimerCount);
        Down();
        Advance(499, 1);
        if (input == "space") host.Input.KeyDown(Keys.Space);
        Advance(1, 2);
        Advance(99, 2);
        Advance(1, 3);
        Advance(59, 3);
        Advance(1, 4);
        Advance(29, 4);
        Advance(1, 5);
        Advance(3000, 6);
        Advance(29, 6);
        Advance(1, 7);
        Up();
        Assert.Equal(idle, host.Dispatcher.ScheduledTimerCount);
        Advance(5000, 7);
        Assert.False(button.Capture);
    }

    [Fact]
    public void LeavingPausesAndReentryRestartsDelayWithoutAnotherImmediateClick()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var button = root.Controls.Add(new RepeatButton { Bounds = Bounds, ClickOnPress = true, InitialDelay = 75 });
        host.Show(root);
        int clicks = 0;
        button.Click += (_, _) => clicks++;
        int idle = host.Dispatcher.ScheduledTimerCount;
        host.Input.PointerDown(Center);
        Assert.Equal(1, clicks);
        host.Input.Move(new Point(180, 90));
        Assert.Equal(idle, host.Dispatcher.ScheduledTimerCount);
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        host.Input.Move(Center);
        host.Clock.Advance(TimeSpan.FromMilliseconds(74));
        Assert.Equal(1, clicks);
        host.Clock.Advance(TimeSpan.FromMilliseconds(1));
        host.Input.PointerUp(Center);
        Assert.Equal(2, clicks);
        button.ClickOnPress = false;
        host.Input.PointerDown(Center);
        host.Input.PointerUp(new Point(180, 90));
        Assert.Equal(2, clicks);
        Assert.Equal(idle, host.Dispatcher.ScheduledTimerCount);
    }

    [Theory]
    [InlineData("capture")]
    [InlineData("direct")]
    [InlineData("deactivate")]
    [InlineData("disable")]
    [InlineData("hide")]
    [InlineData("remove")]
    [InlineData("dispose")]
    [InlineData("command")]
    [InlineData("silent")]
    public void CancellationLeavesNoScheduledCallbacks(string reason)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        bool available = true;
        int clicks = 0, executions = 0;
        var command = new DelegateCommand(() => executions++, () => available);
        var button = root.Controls.Add(new RepeatButton { Bounds = Bounds, Command = command });
        var window = host.Show(root);
        button.Click += (_, _) =>
        {
            clicks++;
            switch (reason)
            {
                case "capture": host.Input.LoseCapture(); break;
                case "direct": button.Capture = false; break;
                case "deactivate": window.SetActive(false); break;
                case "disable": button.Enabled = false; break;
                case "hide": button.Visible = false; break;
                case "remove": root.Controls.Remove(button); break;
                case "dispose": button.Dispose(); break;
                case "command": available = false; command.RaiseCanExecuteChanged(); break;
            }
        };
        int idle = host.Dispatcher.ScheduledTimerCount;
        host.Input.PointerDown(Center);
        if (reason == "silent") available = false;
        host.Clock.Advance(TimeSpan.FromMilliseconds(500));
        Assert.Equal(idle, host.Dispatcher.ScheduledTimerCount);
        Assert.Equal(reason == "silent" ? 0 : 1, clicks);
        int count = executions;
        if (reason is "command" or "silent" or "dispose" or "disable") Assert.Equal(0, count);
        if (!button.IsDisposed)
        {
            available = true;
            command.RaiseCanExecuteChanged();
            button.Enabled = true;
            button.Visible = true;
        }
        host.Input.PointerUp(Center);
        host.Clock.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(reason == "silent" ? 0 : 1, clicks);
        Assert.Equal(count, executions);
        if (reason == "remove") button.Dispose();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CanceledKeyboardOrTouchCannotClickOnRelease(bool keyboard)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var button = root.Controls.Add(new RepeatButton { Bounds = Bounds });
        var window = host.Show(root);
        int calls = 0;
        button.Click += (_, _) => calls++;
        int idle = host.Dispatcher.ScheduledTimerCount;
        if (keyboard)
        {
            host.Input.Focus(button);
            host.Input.KeyDown(Keys.Space);
            window.SetActive(false);
            window.SetActive(true);
            host.Input.KeyUp(Keys.Space);
        }
        else
        {
            host.Input.Touch(4, ControlSurfacePointerAction.Down, Center);
            host.Input.Touch(4, ControlSurfacePointerAction.Cancel, Center);
            host.Input.Touch(4, ControlSurfacePointerAction.Up, Center);
        }
        Assert.Equal(idle, host.Dispatcher.ScheduledTimerCount);
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(0, calls);
    }

    [Fact]
    public void InvokeEnterAndOrdinaryButtonStaySingleActions()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        int calls = 0;
        var button = root.Controls.Add(new RepeatButton { Bounds = Bounds, ClickOnPress = true });
        var ordinary = root.Controls.Add(new Button { Bounds = new(130, 20, 90, 40) });
        var command = new DelegateCommand(() => calls++);
        ordinary.Command = button.Command = command;
        host.Show(root);
        Assert.True(button.AccessibilityObject.PerformAction(AccessibleActions.Invoke));
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, calls);
        host.Input.Focus(button);
        host.Input.PressKey(Keys.Enter);
        Assert.Equal(2, calls);
        var point = new Point(160, 40);
        host.Input.PointerDown(point);
        host.Clock.Advance(TimeSpan.FromSeconds(3));
        Assert.Equal(2, calls);
        host.Input.PointerUp(point);
        Assert.Equal(3, calls);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1.5)]
    [InlineData(2)]
    public void PressedStyleSurvivesScaledTextThemeAndResize(double scale)
    {
        using var host = ModernFormsTestHost.Create(new TestViewport(320, 180, scale));
        var root = new Panel();
        var button = root.Controls.Add(new RepeatButton { Bounds = Bounds, Text = "+" });
        button.StylePressed.BackgroundColor = SKColors.Magenta;
        var window = host.Show(root);
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Light).Success);
        host.Input.PointerDown(Center);
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Dark, new ThemeApplyOptions { TextScale = 1.5 }).Success);
        host.Resize(380, 220);
        using var held = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Magenta, held.GetPixel((int)(25 * scale), (int)(25 * scale)));
        host.Input.PointerUp(Center);
        using var released = window.CaptureRenderedSnapshot();
        Assert.NotEqual(SKColors.Magenta, released.GetPixel((int)(25 * scale), (int)(25 * scale)));
    }

    [Fact]
    public void InvalidTimingFailsAtAssignment()
    {
        using var button = new RepeatButton();
        Assert.Throws<ArgumentOutOfRangeException>(() => button.InitialDelay = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => button.RepeatInterval = -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => button.MinimumInterval = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => button.Acceleration = -1);
    }

    [Fact]
    public void GalleryZoomStopsAtBothBoundsAndReenablesTheOtherDirection()
    {
        using var host = ModernFormsTestHost.Create();
        var gallery = new ControlGallery.Panels.RepeatButtonPanel();
        var window = host.Show(gallery, 640, 380);
        var preview = gallery.Controls.OfType<Label>().Single(label => label.Text == "100%");
        var increase = gallery.Controls.OfType<RepeatButton>().Single(button => button.Text == "Zoom in");
        var decrease = gallery.Controls.OfType<RepeatButton>().Single(button => button.Text == "Zoom out");
        int idle = host.Dispatcher.ScheduledTimerCount;
        host.Input.PointerDown(new Point(270, 110));
        for (int i = 0; i < 10; i++) host.Clock.Advance(TimeSpan.FromMilliseconds(400));
        Assert.False(increase.Enabled);
        Assert.Equal("200%", preview.Text);
        Assert.Equal(64, preview.Style.FontSize);
        Assert.Equal(idle, host.Dispatcher.ScheduledTimerCount);
        host.Input.PointerUp(new Point(270, 110));
        host.Input.Focus(decrease);
        host.Input.KeyDown(Keys.Space);
        for (int i = 0; i < 15; i++) host.Clock.Advance(TimeSpan.FromMilliseconds(400));
        Assert.False(decrease.Enabled);
        Assert.True(increase.Enabled);
        Assert.Equal(idle, host.Dispatcher.ScheduledTimerCount);
        host.Input.KeyUp(Keys.Space);
        Assert.Equal("50%", preview.Text);
        Assert.Equal(16, preview.Style.FontSize);
        using var frame = window.CaptureRenderedSnapshot();
        Assert.Equal(640, frame.PixelWidth);
    }

    [Fact]
    public void ConsumedSpaceReleaseStillStopsTheHold()
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        int calls = 0;
        var button = form.Controls.Add(new RepeatButton { Bounds = Bounds, Command = new DelegateCommand(() => calls++) });
        form.KeyUp += (_, e) => e.Handled = true;
        host.Show(form);
        host.Input.Focus(button);
        int idle = host.Dispatcher.ScheduledTimerCount;
        host.Input.KeyDown(Keys.Space);
        Assert.Equal(idle + 1, host.Dispatcher.ScheduledTimerCount);
        host.Input.KeyUp(Keys.Space);
        Assert.Equal(idle, host.Dispatcher.ScheduledTimerCount);
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(0, calls);
    }

    [Fact]
    public void ImmediateClickCanReleaseCaptureWithoutRearmingPressedFeedback()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var button = root.Controls.Add(new RepeatButton { Bounds = Bounds, ClickOnPress = true });
        int calls = 0;
        button.Click += (_, _) => { calls++; button.Capture = false; };
        host.Show(root);
        int idle = host.Dispatcher.ScheduledTimerCount;
        host.Input.PointerDown(Center);
        Assert.Equal(1, calls);
        Assert.Equal(idle, host.Dispatcher.ScheduledTimerCount);
        Assert.NotEqual(VisualState.Pressed, button.VisualState);
        host.Input.PointerUp(Center);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void ReentrantReleaseAndNewPressKeepOnlyTheNewDeadline()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var button = root.Controls.Add(new RepeatButton { Bounds = Bounds });
        host.Show(root);
        int calls = 0;
        button.Click += (_, _) =>
        {
            if (++calls != 1) return;
            host.Input.PointerUp(Center);
            button.InitialDelay = 250;
            host.Input.PointerDown(Center);
        };
        int idle = host.Dispatcher.ScheduledTimerCount;
        host.Input.PointerDown(Center);
        host.Clock.Advance(TimeSpan.FromMilliseconds(500));
        Assert.Equal(idle + 1, host.Dispatcher.ScheduledTimerCount);
        host.Clock.Advance(TimeSpan.FromMilliseconds(249));
        Assert.Equal(1, calls);
        host.Clock.Advance(TimeSpan.FromMilliseconds(1));
        host.Input.PointerUp(Center);
        Assert.Equal(2, calls);
        Assert.Equal(idle, host.Dispatcher.ScheduledTimerCount);
    }

    [Fact]
    public void CancelingFirstTouchWithAnotherFingerOnTheButtonEndsTheHold()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var button = root.Controls.Add(new RepeatButton { Bounds = Bounds });
        host.Show(root);
        int calls = 0;
        button.Click += (_, _) => calls++;
        int idle = host.Dispatcher.ScheduledTimerCount;
        host.Input.Touch(5, ControlSurfacePointerAction.Down, Center);
        host.Input.Touch(6, ControlSurfacePointerAction.Down, Center);
        Assert.Equal(idle + 1, host.Dispatcher.ScheduledTimerCount);
        host.Input.Touch(5, ControlSurfacePointerAction.Cancel, Center);
        Assert.Equal(idle, host.Dispatcher.ScheduledTimerCount);
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        host.Input.Touch(6, ControlSurfacePointerAction.Up, Center);
        Assert.Equal(0, calls);
        Assert.False(button.Capture);
    }

    [Fact]
    public void WindowLeaveBeforeFirstMovePausesUntilReentry()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var button = root.Controls.Add(new RepeatButton { Bounds = Bounds });
        host.Show(root);
        int calls = 0;
        button.Click += (_, _) => calls++;
        int idle = host.Dispatcher.ScheduledTimerCount;
        host.Input.PointerDown(Center);
        host.Input.Leave();
        Assert.Equal(idle, host.Dispatcher.ScheduledTimerCount);
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(0, calls);
        host.Input.Move(Center);
        host.Clock.Advance(TimeSpan.FromMilliseconds(500));
        Assert.Equal(1, calls);
        host.Input.PointerUp(Center);
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DeactivationFromDownHandlerPreventsImmediateAndTimedActivation(bool keyboard)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var button = root.Controls.Add(new RepeatButton { Bounds = Bounds, ClickOnPress = true });
        var window = host.Show(root);
        int calls = 0;
        button.Click += (_, _) => calls++;
        button.MouseDown += (_, _) => window.SetActive(false);
        button.KeyDown += (_, _) => window.SetActive(false);
        int idle = host.Dispatcher.ScheduledTimerCount;
        if (keyboard)
        {
            host.Input.Focus(button);
            host.Input.KeyDown(Keys.Space);
        }
        else host.Input.PointerDown(Center);
        Assert.Equal(idle, host.Dispatcher.ScheduledTimerCount);
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(0, calls);
        Assert.NotEqual(VisualState.Pressed, button.VisualState);
    }
}
