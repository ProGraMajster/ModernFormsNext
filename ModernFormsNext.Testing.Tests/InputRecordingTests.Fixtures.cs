using System.Drawing;
using System.Security.Cryptography;
using System.Text;
using ModernFormsNext.Drawing;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed partial class InputRecordingTests
{
    private const string ClickDocument =
        """{"version":1,"target":1,"width":400,"height":200,"events":[[7,0,0,0,0,11],[1,100,50,0,0,0],[2,100,50,0,0,0],[3,100,50,0,0,0]]}""";
    private static byte[] ClickPin => Convert.FromHexString("EFC2DBDBDE9572A94D3169ED4549B1CB11D5674F8B6A4DFCB86FC18C3243C418");
    private static byte[] EditorPin => Convert.FromHexString("D972FBAF09C85CBBE8ADD162CA94B1A999AFB7B43C481AE383A0B683C73CEF17");

    [Fact]
    public void ReviewedClickSurvivesOriginalHostAndReplaysAtNewDensity()
    {
        byte[] saved;
        using (var first = ModernFormsTestHost.Create(new TestViewport(400, 200)))
        {
            var button = new Button();
            first.Show(button);
            Assert.True(first.Input.Focus(button));
            saved = first.Input.Record(button, r =>
            {
                r.Advance(TimeSpan.FromTicks(11));
                r.Click(Center);
            }).ToJson();
            Assert.Equal(ClickDocument, Encoding.UTF8.GetString(saved));
        }

        using var host = ModernFormsTestHost.Create(new TestViewport(800, 600, 2.25));
        var replacement = new Button();
        host.Show(replacement);
        Assert.True(host.Input.Focus(replacement));
        var clicks = new List<Point>();
        replacement.Click += (_, e) => clicks.Add(e.Location);
        Assert.Equal(InputReplayResult.InvalidRecording, host.Input.ReplayFixture(replacement, saved, new byte[32]));
        Assert.Equal(InputReplayResult.InvalidRecording, host.Input.ReplayFixture(replacement, saved, []));
        Assert.Equal(TimeSpan.Zero, host.Clock.CurrentTime);
        Assert.Empty(host.Input.RecentEvents);
        Assert.Equal(InputReplayResult.Completed, host.Input.ReplayFixture(replacement, saved, ClickPin));
        Assert.Equal(new Point(450, 337), Assert.Single(clicks));
        Assert.Equal(11, host.Clock.CurrentTime.Ticks);
        Assert.Equal(InputReplayResult.Unavailable, host.Input.ReplayFixture(replacement, saved, ClickPin));
        Assert.Single(clicks);
    }

    [Fact]
    public void ReviewedCompositionRequiresEverySymbolAndRejectsPasswordOrWrongRoot()
    {
        byte[] saved;
        using (var original = ModernFormsTestHost.Create(new TestViewport(400, 200)))
        {
            var field = new TextBox();
            original.Show(field);
            Assert.True(original.Input.Focus(field));
            saved = original.Input.Record(field, r =>
            {
                r.Compose(InputFixture.Latin);
                r.Commit(InputFixture.Japanese);
            }).ToJson();
        }

        using var host = ModernFormsTestHost.Create();
        var wrong = new Button();
        var first = host.Show(wrong);
        Assert.True(first.Input.Focus(wrong));
        InputFixture[] symbols = [InputFixture.Latin, InputFixture.Japanese];
        Assert.Equal(InputReplayResult.Unavailable, first.Input.ReplayFixture(wrong, saved, EditorPin, symbols));
        Assert.Empty(first.Input.RecentEvents);
        var password = new TextBox { PasswordCharacter = '*' };
        var protectedWindow = host.Show(password);
        Assert.True(protectedWindow.Input.Focus(password));
        Assert.Equal(InputReplayResult.Unavailable, protectedWindow.Input.ReplayFixture(password, saved, EditorPin, symbols));
        Assert.Empty(password.Text);
        Assert.Empty(protectedWindow.Input.RecentEvents);
        var editor = new TextBox();
        var window = host.Show(editor);
        Assert.True(window.Input.Focus(editor));
        Assert.Equal(InputReplayResult.FixturesRequired, window.Input.ReplayFixture(editor, saved, EditorPin));
        Assert.Equal(InputReplayResult.FixturesRequired, window.Input.ReplayFixture(editor, saved, EditorPin, [InputFixture.Latin]));
        Assert.Equal(InputReplayResult.InvalidRecording, window.Input.ReplayFixture(editor, saved, EditorPin, [(InputFixture)999]));
        Assert.Empty(window.Input.RecentEvents);
        Assert.Equal(InputReplayResult.Completed, window.Input.ReplayFixture(editor, saved, EditorPin, symbols));
        Assert.Equal("こんにちは", editor.Text);
        Assert.Equal(new[] { "Compose", "Commit" }, window.Input.RecentEvents);
    }

    [Fact]
    public void EvenPinnedMalformedRowsFailBeforeFirstClockFrame()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Button();
        host.Show(root);
        Assert.True(host.Input.Focus(root));
        // These locally constructed negative fixtures deliberately pass the integrity check to
        // exercise the parser. Production fixture code pins reviewed bytes independently.
        void Reject(byte[] bytes)
        {
            Assert.Equal(InputReplayResult.InvalidRecording, host.Input.ReplayFixture(root, bytes, SHA256.HashData(bytes)));
            Assert.Empty(host.Input.RecentEvents);
            Assert.Equal(TimeSpan.Zero, host.Clock.CurrentTime);
        }
        foreach (var bad in new[]
        {
            "", "null", ClickDocument + " ", ClickDocument + ClickDocument, ClickDocument[..^1],
            ClickDocument.Replace("version\":1", "version\":2"), ClickDocument.Replace("target\":1", "target\":0"),
            ClickDocument.Replace("width", "unexpected"), ClickDocument.Replace("width", "height"),
            ClickDocument.Replace("400", "65536"), ClickDocument.Replace("400", "0"),
            ClickDocument.Replace("400", "1e99"), ClickDocument.Replace("400", "\"dummy\""),
            ClickDocument.Replace("11]", "9223372036854775808]"), ClickDocument.Replace("11]", "-1]"),
            ClickDocument.Replace("11]", "864000000001]"), ClickDocument.Replace("100", "-1"),
            ClickDocument.Replace("100", "400"), ClickDocument.Replace("50", "200"),
            ClickDocument.Replace("100", "100.0"), ClickDocument.Replace("100", "2147483648"),
            ClickDocument.Replace("100", "null"), ClickDocument.Replace("100", "[[[[[]]]]]")
        }) Reject(Encoding.UTF8.GetBytes(bad));
        foreach (string row in new[]
        {
            "[0,0,0,0,0,0]", "[15,0,0,0,0,0]", "[1,20,20,1,0,0]", "[1,20,20,0,0,1]",
            "[2,20,20,0,0,0]", "[3,20,20,0,0,0]", "[2,20,20,0,0,0],[2,20,20,0,0,0]",
            "[4,20,20,32768,0,0]", "[4,20,20,0,-32769,0]", "[5,20,20,16,0,0]",
            "[5,20,20,0,4,0]", "[5,20,20,0,1,0]", "[5,20,20,0,0,0],[5,20,20,1,2,0]",
            "[6,0,0,65,0,0]", "[6,1,0,112,0,0]", "[6,0,0,112,1,0]", "[6,0,0,-1,0,0]",
            "[7,1,0,0,0,0]", "[7,0,0,0,0,864000000000]", "[8,0,0,1,0,0]", "[9,0,0,0,0,0]",
            "[10,0,0,0,0,0]", "[11,0,0,0,0,0]", "[12,0,0,0,0,0]", "[7,0,0,0,0]", "[7,0,0,0,0,1,0]",
            string.Join(",", Enumerable.Repeat("[1,20,20,0,0,0]", 1024))
        })
            Reject(Encoding.UTF8.GetBytes(ClickDocument[..ClickDocument.IndexOf("[1,100", StringComparison.Ordinal)] + row + "]}"));
        Reject([0xff, 0xfe]);
        Reject(new byte[65537]);
    }

    [Fact]
    public void UnbalancedOrUnapprovedCompositionCannotStart()
    {
        using var host = ModernFormsTestHost.Create();
        var field = new TextBox();
        host.Show(field);
        Assert.True(host.Input.Focus(field));
        foreach (string row in new[] { "[8,0,0,1,0,0]", "[9,0,0,3,0,0]", "[10,0,0,0,0,0]", "[6,0,0,32,0,0]" })
        {
            byte[] bytes = Encoding.UTF8.GetBytes("{\"version\":1,\"target\":2,\"width\":400,\"height\":200,\"events\":[[7,0,0,0,0,11]," + row + "]}");
            Assert.Equal(InputReplayResult.InvalidRecording, host.Input.ReplayFixture(field, bytes, SHA256.HashData(bytes), [InputFixture.Latin]));
        }
        Assert.Empty(host.Input.RecentEvents);
        Assert.Empty(field.Text);
        Assert.Equal(TimeSpan.Zero, host.Clock.CurrentTime);
    }

    [Theory]
    [InlineData("hidden")]
    [InlineData("clip")]
    [InlineData("transparent")]
    [InlineData("overlay")]
    [InlineData("capture")]
    public void InvalidFixtureRouteDoesNotEvenAdvanceTheClock(string reason)
    {
        using var host = ModernFormsTestHost.Create();
        var button = new Button();
        host.Show(button);
        Assert.True(host.Input.Focus(button));
        if (reason == "hidden") button.Visible = false;
        if (reason == "clip") button.ClipGeometry = new RectangleGeometry(new RectangleF(0, 0, 10, 10));
        if (reason == "transparent") button.Opacity = 0;
        if (reason == "overlay") button.Controls.Add(new TextBox { Enabled = false, PasswordCharacter = '*' });
        if (reason == "capture") button.Capture = true;
        Assert.Equal(InputReplayResult.Unavailable, host.Input.ReplayFixture(button, Encoding.UTF8.GetBytes(ClickDocument), ClickPin));
        Assert.Equal(TimeSpan.Zero, host.Clock.CurrentTime);
        Assert.Empty(host.Input.RecentEvents);
        Assert.Equal(reason == "capture", button.Capture);
        button.Capture = false;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EnterAndClickMutationCannotRedirectRemainingMouseEvents(bool onClick)
    {
        using var host = ModernFormsTestHost.Create(new TestViewport(400, 200));
        var root = new Panel();
        var button = root.Controls.Add(new Button { Bounds = new(20, 20, 160, 80) });
        host.Show(root);
        Assert.True(host.Input.Focus(button));
        int unexpected = 0;
        void Replace(object? sender, MouseEventArgs args)
        {
            button.Capture = false;
            var password = root.Controls.Add(new TextBox { PasswordCharacter = '*', Bounds = button.Bounds });
            password.MouseMove += (_, _) => unexpected++;
            password.MouseUp += (_, _) => unexpected++;
            password.BringToFront();
            password.Select();
        }
        if (onClick) button.Click += Replace;
        else button.MouseEnter += Replace;
        AssertRedacted(host.Input.Record(button, r => r.Click(Center)));
        Assert.Equal(0, unexpected);
        Assert.False(button.Capture);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TouchOrWheelCallbackCannotRedirectNextAction(bool touch)
    {
        using var host = ModernFormsTestHost.Create(new TestViewport(400, 200));
        var button = new Button();
        host.Show(button);
        Assert.True(host.Input.Focus(button));
        int calls = 0;
        button.Click += (_, _) => calls++;
        var trace = host.Input.Record(button, r =>
        {
            if (touch)
            {
                r.Touch(2, ControlSurfacePointerAction.Down, Center);
                r.Touch(2, ControlSurfacePointerAction.Up, Center);
            }
            else r.Wheel(Center, new(0, 120));
            r.Click(Center);
        });
        Assert.False(trace.IsRedacted);
        int before = calls;
        if (touch) button.MouseDown += (_, _) => button.Enabled = false;
        else button.MouseWheel += (_, _) => button.Visible = false;
        Assert.Equal(InputReplayResult.Unavailable, host.Input.Replay(trace));
        Assert.Equal(before, calls);
        Assert.False(button.Capture);
    }

    [Fact]
    public void ApprovedButtonActivationAndNavigationStayNonTextual()
    {
        using var host = ModernFormsTestHost.Create();
        var button = new Button();
        host.Show(button);
        Assert.True(host.Input.Focus(button));
        int calls = 0;
        button.Click += (_, _) => calls++;
        var trace = host.Input.Record(button, r =>
        {
            foreach (var key in new[] { Keys.Enter, Keys.Space, Keys.Escape, Keys.Home, Keys.End, Keys.PageUp, Keys.PageDown })
                r.PressKey(key);
        });
        Assert.False(trace.IsRedacted);
        Assert.Equal(2, calls);
        Assert.Equal(InputReplayResult.Completed, host.Input.Replay(trace));
        Assert.Equal(4, calls);
        Assert.DoesNotContain("TextInput", host.Input.RecentEvents);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PinnedCancellationAndThrowingReleaseClearOnlyOwnedState(bool cancel)
    {
        using var host = ModernFormsTestHost.Create();
        var button = new Button();
        host.Show(button);
        Assert.True(host.Input.Focus(button));
        using var source = new CancellationTokenSource();
        int clicks = 0;
        button.Click += (_, _) =>
        {
            clicks++;
            throw new InvalidOperationException("synthetic-callback-payload");
        };
        if (cancel) button.MouseDown += (_, _) => source.Cancel();
        var status = host.Input.ReplayFixture(button, Encoding.UTF8.GetBytes(ClickDocument), ClickPin,
            cancellationToken: source.Token);
        Assert.Equal(cancel ? InputReplayResult.Cancelled : InputReplayResult.Unavailable, status);
        Assert.Equal(cancel ? 0 : 1, clicks);
        Assert.False(button.Capture);
        Assert.DoesNotContain(host.Input.RecentEvents, name => name.Contains("payload"));
        Assert.True(host.Input.Focus(button));
    }

    [Fact]
    public void CancelledActivationDropsPressedVisualWithoutSyntheticRelease()
    {
        using var host = ModernFormsTestHost.Create();
        var button = new Button();
        host.Show(button);
        Assert.True(host.Input.Focus(button));
        int clicks = 0;
        button.Click += (_, _) => clicks++;
        var trace = host.Input.Record(button, r => r.PressKey(Keys.Space));
        Assert.False(trace.IsRedacted);
        using var token = new CancellationTokenSource();
        button.KeyDown += (_, _) => token.Cancel();
        Assert.Equal(InputReplayResult.Cancelled, host.Input.Replay(trace, cancellationToken: token.Token));
        Assert.Equal(1, clicks);
        Assert.NotEqual(Animations.VisualState.Pressed, button.VisualState);
        Assert.Equal("KeyDown", host.Input.RecentEvents.Last());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AmbiguousSiblingIsRejectedBeforeMouseOrTouch(bool touch)
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new Panel();
        var button = panel.Controls.Add(new Button { Bounds = new(20, 20, 160, 80) });
        var sibling = panel.Controls.Add(new TextBox { PasswordCharacter = '*', Bounds = button.Bounds, Enabled = false });
        host.Show(panel);
        Assert.True(host.Input.Focus(button));
        void Gesture(InputRecorder r)
        {
            if (touch) r.Touch(2, ControlSurfacePointerAction.Down, Center);
            else r.PointerDown(Center);
        }
        AssertRedacted(host.Input.Record(button, Gesture));
        sibling.Enabled = true;
        sibling.Opacity = 0;
        AssertRedacted(host.Input.Record(button, Gesture));
        sibling.Visible = false;
        AssertRedacted(host.Input.Record(button, Gesture));
        Assert.Empty(host.Input.RecentEvents);
        Assert.Same(button, host.FocusedControl);
        Assert.False(button.Capture);
    }

    [Fact]
    public void ForeignRecorderCallAndReentrantReplayCannotResumeOuterAction()
    {
        using var host = ModernFormsTestHost.Create();
        var button = new Button();
        host.Show(button);
        Assert.True(host.Input.Focus(button));
        var trace = host.Input.Record(button, r => r.PressKey(Keys.F4));
        Assert.False(trace.IsRedacted);
        Exception? otherThread = null;
        bool joined = false;
        AssertRedacted(host.Input.Record(button, r =>
        {
            var worker = new Thread(() => otherThread = Record.Exception(() => r.PressKey(Keys.F1)));
            worker.Start();
            joined = worker.Join(TimeSpan.FromSeconds(5));
            r.Click(Center);
        }));
        Assert.True(joined);
        Assert.IsType<InvalidOperationException>(otherThread);
        Exception? nested = null;
        button.KeyDown += (_, _) => nested = Record.Exception(() => host.Input.Replay(trace));
        Assert.Equal(InputReplayResult.Unavailable, host.Input.Replay(trace));
        Assert.IsType<InvalidOperationException>(nested);
        Assert.Equal(new[] { "KeyDown", "KeyUp", "KeyDown" }, host.Input.RecentEvents);
    }
}
