using System.Drawing;
using System.Text;
using ModernFormsNext.Accessibility;
using ModernFormsNext.WindowKit.Input;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed partial class InputRecordingTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SemanticHidingBlocksRecordingAndLiveReplayEvenWhileVisible(bool ancestor)
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new Panel();
        var editor = panel.Controls.Add(new TextBox());
        host.Show(panel);
        Assert.True(host.Input.Focus(editor));
        var trace = host.Input.Record(editor, r => r.Commit(InputFixture.Latin));
        Assert.False(trace.IsRedacted);
        editor.Text = "";
        Control hidden = ancestor ? panel : editor;
        hidden.AccessibilityView = AccessibilityView.Hidden;
        Assert.True(editor.Visible);
        Assert.True(editor.Selected);
        bool entered = false;
        var rejected = host.Input.Record(editor, _ => entered = true);
        var result = host.Input.ReplayJson(trace, trace.ToJson(), allowFixtures: true);
        Assert.False(entered);
        AssertRedacted(rejected);
        Assert.Equal(InputReplayResult.Unavailable, result);
        Assert.Empty(editor.Text);
        Assert.Equal("Commit", Assert.Single(host.Input.RecentEvents));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HiddenSemanticRouteRejectsPinnedFixtureBeforeTimeOrInput(bool ancestor)
    {
        using var host = ModernFormsTestHost.Create();
        var button = new Button();
        host.Show(button);
        Assert.True(host.Input.Focus(button));
        Control hidden = ancestor ? button.Parent! : button;
        hidden.AccessibilityView = AccessibilityView.Hidden;
        Assert.True(button.Visible);
        Assert.True(button.Selected);
        Assert.Equal(InputReplayResult.Unavailable,
            host.Input.ReplayFixture(button, Encoding.UTF8.GetBytes(ClickDocument), ClickPin));
        Assert.Equal(TimeSpan.Zero, host.Clock.CurrentTime);
        Assert.Empty(host.Input.RecentEvents);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SemanticHidingDuringZeroFramePreventsSubsequentCommit(bool ancestor)
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new Panel();
        var editor = panel.Controls.Add(new TextBox());
        host.Show(panel);
        Assert.True(host.Input.Focus(editor));
        var trace = host.Input.Record(editor, r =>
        {
            r.Advance(TimeSpan.Zero);
            r.Commit(InputFixture.Latin);
        });
        Assert.False(trace.IsRedacted);
        editor.Text = "";
        Control hidden = ancestor ? panel : editor;
        host.Dispatcher.Post(() => hidden.AccessibilityView = AccessibilityView.Hidden);
        Assert.Equal(InputReplayResult.Unavailable, host.Input.Replay(trace, allowFixtures: true));
        Assert.Empty(editor.Text);
        Assert.Equal("Commit", Assert.Single(host.Input.RecentEvents));
    }

    [Fact]
    public void HidingDuringFocusBlocksScenarioButLeavesOrdinaryInputAlone()
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new Panel();
        var other = panel.Controls.Add(new Button());
        var editor = panel.Controls.Add(new TextBox());
        host.Show(panel);
        Assert.True(host.Input.Focus(other));
        editor.GotFocus += (_, _) => panel.AccessibilityView = AccessibilityView.Hidden;
        Assert.True(host.Input.Focus(editor));
        Assert.Equal(AccessibilityView.Hidden, panel.AccessibilityView);
        AssertRedacted(host.Input.Record(editor, r => r.Commit(InputFixture.Latin)));
        Assert.Empty(editor.Text);
        Assert.Empty(host.Input.RecentEvents);
        Assert.True(host.Input.CommitComposition("sample"));
        Assert.Equal("sample", editor.Text);
    }

    [Fact]
    public void CanonicalJsonRejectsCorruptionBeforeDispatchOrTimeAdvance()
    {
        using var host = ModernFormsTestHost.Create(new TestViewport(400, 200));
        var button = new Button();
        host.Show(button);
        Assert.True(host.Input.Focus(button));
        var trace = host.Input.Record(button, r =>
        {
            r.Advance(TimeSpan.FromTicks(3));
            r.Move(Center);
        });
        const string Expected = """{"version":1,"target":1,"width":400,"height":200,"events":[[7,0,0,0,0,3],[1,100,50,0,0,0]]}""";
        var bytes = trace.ToJson();
        Assert.Equal(Expected, Encoding.UTF8.GetString(bytes));
        bytes[0] = 0xff;
        Assert.Equal(InputReplayResult.InvalidRecording, host.Input.ReplayJson(trace, bytes));
        Assert.Equal(InputReplayResult.InvalidRecording, host.Input.ReplayJson(trace, new byte[4_000_000]));
        foreach (string value in new[]
        {
            "", "null", Expected[..^1], Expected + " ", Expected + Expected, new string('[', 10000),
            Expected.Replace("version\":1", "version\":2"), Expected.Replace("width", "dummy-secret"),
            Expected.Replace("width", "version"), Expected.Replace("[7,", "[99,"),
            Expected.Replace(",3]", ",-3]"), Expected.Replace("100", "1e300"),
            Expected.Replace("100", "-1"), Expected.Replace("100", "2147483648"),
            Expected.Replace("100", "NaN"), Expected.Replace("100", "null")
        })
            Assert.Equal(InputReplayResult.InvalidRecording, host.Input.ReplayJson(trace, Encoding.UTF8.GetBytes(value)));
        Assert.Equal(3, host.Clock.CurrentTime.Ticks);
        Assert.Equal("Move", Assert.Single(host.Input.RecentEvents));
        Assert.Equal(InputReplayResult.Completed, host.Input.ReplayJson(trace, trace.ToJson()));
        Assert.Equal(6, host.Clock.CurrentTime.Ticks);
    }

    [Fact]
    public void InvalidActionsFailBeforeDeliveryAndDoNotRecordPartialSessions()
    {
        using var host = ModernFormsTestHost.Create();
        var button = new Button();
        host.Show(button);
        Assert.True(host.Input.Focus(button));
        foreach (Action<InputRecorder> invalid in new Action<InputRecorder>[]
        {
            r => r.PressKey(Keys.A), r => r.PressKey(Keys.Control | Keys.V), r => r.PressKey((Keys)(-1)),
            r => r.Advance(TimeSpan.MaxValue), r => r.Advance(TimeSpan.FromTicks(-1)),
            r => r.Move(new Point(int.MaxValue, 20)), r => r.Move(new Point(-1, 2)),
            r => r.Touch(2, (ControlSurfacePointerAction)99, Center),
            r => r.Touch(-1, ControlSurfacePointerAction.Down, Center),
            r => r.Touch(0, ControlSurfacePointerAction.Up, Center),
            r => r.PointerUp(Center), r => r.Wheel(Center, new(int.MinValue, 1)),
            r => r.LoseCapture(), r => r.Commit((InputFixture)0)
        })
            AssertRedacted(host.Input.Record(button, invalid));
        Assert.Empty(host.Input.RecentEvents);
        Assert.Equal(TimeSpan.Zero, host.Clock.CurrentTime);
        AssertRedacted(host.Input.Record(button, r =>
        {
            for (int index = 0; index < 1025; index++) r.Move(Center);
        }));
        Assert.Equal(64, host.Input.RecentEvents.Count);
        Assert.All(host.Input.RecentEvents, entry => Assert.Equal("Move", entry));
    }

    [Fact]
    public void NestedRawInputAndNestedRecorderCallsPoisonEvenWhenCaught()
    {
        using var host = ModernFormsTestHost.Create();
        var editor = new TextBox();
        host.Show(editor);
        Assert.True(host.Input.Focus(editor));
        InputRecorder? escaped = null;
        int blocked = 0;
        editor.KeyDown += (_, _) =>
        {
            try { host.Input.TextInput("dummy-secret"); }
            catch (InvalidOperationException) { blocked++; }
            try { escaped!.Commit(InputFixture.Latin); }
            catch (InvalidOperationException) { blocked++; }
        };
        AssertRedacted(host.Input.Record(editor, r =>
        {
            escaped = r;
            r.PressKey(Keys.F2);
        }));
        Assert.Equal(2, blocked);
        Assert.Empty(editor.Text);
        Assert.Equal("KeyDown", Assert.Single(host.Input.RecentEvents));
        Assert.Throws<InvalidOperationException>(() => escaped!.PressKey(Keys.F1));
        host.Input.TextInput("ordinary");
        Assert.Equal("ordinary", editor.Text);
    }

    [Fact]
    public void PreviewRedirectCannotDeliverKeyReleaseOrFixtureToReplacement()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var editor = root.Controls.Add(new TextBox());
        var other = root.Controls.Add(new TextBox { PasswordCharacter = '*' });
        host.Show(root);
        Assert.True(host.Input.Focus(editor));
        var trace = host.Input.Record(editor, r =>
        {
            r.PressKey(Keys.F2);
            r.Commit(InputFixture.Latin);
        });
        Assert.False(trace.IsRedacted);
        int redirected = 0;
        other.KeyDown += (_, _) => redirected++;
        other.KeyUp += (_, _) => redirected++;
        editor.FindForm()!.KeyDown += (_, _) => other.Select();
        Assert.Equal(InputReplayResult.Unavailable, host.Input.Replay(trace, true));
        Assert.Same(other, host.FocusedControl);
        Assert.Empty(other.Text);
        Assert.Equal(0, redirected);
        Assert.Equal("café", editor.Text);
    }

    [Fact]
    public void UnavailableCommandCannotFallThroughToProtectedFocus()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var button = root.Controls.Add(new Button());
        var password = root.Controls.Add(new TextBox { PasswordCharacter = '*' });
        host.Show(root);
        Assert.True(host.Input.Focus(button));
        var trace = host.Input.Record(button, r => r.PressKey(Keys.F3));
        Assert.False(trace.IsRedacted);
        int deliveries = 0;
        password.KeyDown += (_, _) => deliveries++;
        password.KeyUp += (_, _) => deliveries++;
        button.InputBindings.Add(new KeyBinding(new DelegateCommand(() => deliveries++, () =>
        {
            password.Select();
            return false;
        }), new KeyGesture(Keys.F3)));
        Assert.Equal(InputReplayResult.Unavailable, host.Input.Replay(trace));
        Assert.Equal(0, deliveries);
        Assert.True(host.Input.Focus(password));
    }

    [Fact]
    public void EditorBindingCannotChangePrivacyDuringKeyResolution()
    {
        using var host = ModernFormsTestHost.Create();
        var editor = new TextBox();
        host.Show(editor);
        Assert.True(host.Input.Focus(editor));
        var trace = host.Input.Record(editor, r => r.PressKey(Keys.F4));
        Assert.False(trace.IsRedacted);
        int deliveries = 0;
        editor.KeyDown += (_, _) => deliveries++;
        editor.InputBindings.Add(new KeyBinding(new DelegateCommand(() => deliveries++, () =>
        {
            editor.PasswordCharacter = '*';
            return false;
        }), new KeyGesture(Keys.F4)));
        Assert.Equal(InputReplayResult.Unavailable, host.Input.Replay(trace));
        Assert.Null(editor.PasswordCharacter);
        Assert.Equal(0, deliveries);
    }

    [Fact]
    public void ConsumedKeyIsRetiredAfterReentrantFocusAttempt()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var button = root.Controls.Add(new Button());
        var other = root.Controls.Add(new TextBox { PasswordCharacter = '*' });
        host.Show(root);
        Assert.True(host.Input.Focus(button));
        int releases = 0;
        button.KeyUp += (_, _) => releases++;
        button.InputBindings.Add(new KeyBinding(new DelegateCommand(() =>
        {
            other.Select();
        }), new KeyGesture(Keys.F2)));
        AssertRedacted(host.Input.Record(button, r => r.PressKey(Keys.F2)));
        Assert.Equal(0, releases);
        button.InputBindings.Clear();
        Assert.False(host.Input.PressKey(Keys.F2));
        Assert.Equal(1, releases);
    }

    [Fact]
    public void OccludedHiddenDetachedOrDifferentWindowCannotSubstituteTarget()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var button = root.Controls.Add(new Button { Bounds = new(20, 20, 160, 80) });
        var window = host.Show(root);
        Assert.True(window.Input.Focus(button));
        int clicks = 0;
        button.Click += (_, _) => clicks++;
        var trace = window.Input.Record(button, r => r.Click(Center));
        Assert.False(trace.IsRedacted);
        var other = host.Show(new Button());
        Assert.Equal(InputReplayResult.Unavailable, other.Input.Replay(trace));
        var overlay = root.Controls.Add(new TextBox { PasswordCharacter = '*', Bounds = button.Bounds });
        overlay.BringToFront();
        Assert.Equal(InputReplayResult.Unavailable, window.Input.Replay(trace));
        Assert.Same(button, window.FocusedControl);
        root.Visible = false;
        Assert.Equal(InputReplayResult.Unavailable, window.Input.Replay(trace));
        root.Visible = true;
        root.Controls.Remove(button);
        root.Controls.Add(button);
        Assert.True(window.Input.Focus(button));
        Assert.Equal(InputReplayResult.Unavailable, window.Input.Replay(trace));
        Assert.Equal(1, clicks);
        window.Close();
        Assert.Throws<ObjectDisposedException>(() => window.Input.Replay(trace));
    }

    [Fact]
    public void ClockCallbackChangingPrivacySuppressesEveryLaterEdit()
    {
        using var host = ModernFormsTestHost.Create();
        var editor = new TextBox();
        host.Show(editor);
        Assert.True(host.Input.Focus(editor));
        var trace = host.Input.Record(editor, r =>
        {
            r.Advance(TimeSpan.Zero);
            r.Commit(InputFixture.Japanese);
        });
        Assert.False(trace.IsRedacted);
        editor.Text = "";
        host.Dispatcher.Post(() => editor.PasswordCharacter = '*');
        Assert.Equal(InputReplayResult.Unavailable, host.Input.Replay(trace, true));
        Assert.Empty(editor.Text);
        Assert.Equal("Commit", Assert.Single(host.Input.RecentEvents));
        AssertRedacted(host.Input.Record(editor, r => r.PressKey(Keys.F3)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CancellationDuringPressRetiresOwnedGestureWithoutClick(bool touch)
    {
        using var host = ModernFormsTestHost.Create();
        var button = new Button();
        host.Show(button);
        Assert.True(host.Input.Focus(button));
        int clicks = 0;
        button.Click += (_, _) => clicks++;
        var trace = host.Input.Record(button, r =>
        {
            if (touch)
            {
                r.Touch(0, ControlSurfacePointerAction.Down, Center);
                r.Touch(0, ControlSurfacePointerAction.Up, Center);
            }
            else r.Click(Center);
        });
        Assert.False(trace.IsRedacted);
        using var cancellation = new CancellationTokenSource();
        button.MouseDown += (_, _) => cancellation.Cancel();
        Assert.Equal(InputReplayResult.Cancelled, host.Input.Replay(trace, cancellationToken: cancellation.Token));
        Assert.False(button.Capture);
        Assert.Equal(1, clicks);
        host.Input.Click(Center);
        Assert.Equal(2, clicks);
    }

    [Fact]
    public void CompositionRollbackDoesNotCancelAnUnownedExistingSession()
    {
        using var host = ModernFormsTestHost.Create();
        var editor = new TextBox();
        host.Show(editor);
        Assert.True(host.Input.Focus(editor));
        AssertRedacted(host.Input.Record(editor, r => r.Compose(InputFixture.Latin)));
        Assert.Empty(editor.Text);
        Assert.False(host.Input.TextInputClient!.GetState(0)!.HasComposition);
        Assert.True(host.Input.SetComposingText("synthetic"));
        AssertRedacted(host.Input.Record(editor, r => r.CancelComposition()));
        Assert.Equal("synthetic", editor.Text);
        Assert.True(host.Input.CancelComposition());
    }

    [Fact]
    public void ScopeRejectsWrongThreadWithoutSchedulingInput()
    {
        using var host = ModernFormsTestHost.Create();
        var button = new Button();
        host.Show(button);
        Assert.True(host.Input.Focus(button));
        var trace = host.Input.Record(button, r => r.PressKey(Keys.F1));
        Assert.False(trace.IsRedacted);
        Exception? error = null;
        var thread = new Thread(() => error = Record.Exception(() => host.Input.Replay(trace)));
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(5)));
        Assert.IsType<InvalidOperationException>(error);
        Assert.Equal(new[] { "KeyDown", "KeyUp" }, host.Input.RecentEvents);
    }

    [Fact]
    public void RetiredTextClientCannotBorrowAReplacementOnTheSameControl()
    {
        using var host = ModernFormsTestHost.Create();
        var editor = new TextBox();
        host.Show(editor);
        Assert.True(host.Input.Focus(editor));
        var trace = host.Input.Record(editor, r => r.Commit(InputFixture.Latin));
        Assert.False(trace.IsRedacted);
        var old = host.Input.TextInputClient;
        editor.FindForm()!.SetTextInputActive(false);
        editor.FindForm()!.SetTextInputActive(true);
        Assert.NotSame(old, host.Input.TextInputClient);
        Assert.Equal(InputReplayResult.Unavailable, host.Input.Replay(trace, true));
        Assert.Equal("café", editor.Text);
    }

    [Fact]
    public void RedactionDropsEarlierActionsAndReleasesTheScenarioClosure()
    {
        using var host = ModernFormsTestHost.Create();
        var editor = new TextBox();
        host.Show(editor);
        Assert.True(host.Input.Focus(editor));
        var (trace, recorder, payload) = MakeFailedScenario(host.Input, editor);
        AssertRedacted(trace);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(payload.IsAlive);
        Assert.Equal("KeyDown", host.Input.RecentEvents[0]);
        Assert.Equal("KeyUp", host.Input.RecentEvents[1]);
        Assert.Equal(2, host.Input.RecentEvents.Count);
        Assert.Empty(editor.Text);
        GC.KeepAlive(recorder);
        GC.KeepAlive(trace);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static (InputRecording, InputRecorder, WeakReference) MakeFailedScenario(TestInput input, TextBox editor)
    {
        var dummy = new string('Z', 63);
        InputRecorder? borrowed = null;
        var trace = input.Record(editor, r =>
        {
            borrowed = r;
            r.PressKey(Keys.F1);
            editor.PasswordCharacter = '*';
            input.TextInput(dummy);
        });
        return (trace, borrowed!, new WeakReference(dummy));
    }

    [Fact]
    public void OutOfBandZeroFrameAndLateOverflowCannotSilentlyChangeTiming()
    {
        using var host = ModernFormsTestHost.Create();
        var button = new Button();
        host.Show(button);
        Assert.True(host.Input.Focus(button));
        int calls = 0;
        button.Click += (_, _) => calls++;
        AssertRedacted(host.Input.Record(button, r =>
        {
            host.Clock.Advance(TimeSpan.Zero);
            r.Click(Center);
        }));
        Assert.Equal(0, calls);
        var trace = host.Input.Record(button, r =>
        {
            r.Click(Center);
            r.Advance(TimeSpan.FromTicks(13));
        });
        Assert.False(trace.IsRedacted);
        host.Clock.Advance(TimeSpan.MaxValue - host.Clock.CurrentTime);
        Assert.Equal(InputReplayResult.Unavailable, host.Input.Replay(trace));
        Assert.Equal(1, calls);
        Assert.Equal(TimeSpan.MaxValue, host.Clock.CurrentTime);
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(2.25)]
    public void CaptureLossAndTouchCancellationRemainBalancedAtDifferentScales(double scale)
    {
        using var host = ModernFormsTestHost.Create(new TestViewport(400, 200, scale));
        var root = new Panel();
        var button = root.Controls.Add(new Button { Bounds = new Rectangle(20, 20, 160, 80) });
        var window = host.Show(root);
        Assert.True(window.Input.Focus(button));
        int calls = 0;
        button.Click += (_, _) => calls++;
        var trace = window.Input.Record(button, r =>
        {
            r.PointerDown(Center);
            r.LoseCapture();
            r.Touch(2, ControlSurfacePointerAction.Down, Center);
            r.Touch(2, ControlSurfacePointerAction.Cancel, Center);
            r.Click(Center);
        });
        Assert.False(trace.IsRedacted);
        Assert.Equal(InputReplayResult.Completed, window.Input.Replay(trace));
        Assert.Equal(2, calls);
        Assert.False(button.Capture);
        Assert.Same(button, window.FocusedControl);
        Assert.True(button.AccessibilityObject.State.HasFlag(ModernFormsNext.Accessibility.AccessibleStates.Focused));
        using var image = window.CaptureRenderedSnapshot();
        Assert.Equal((int)(400 * scale), image.PixelWidth);
    }
}
