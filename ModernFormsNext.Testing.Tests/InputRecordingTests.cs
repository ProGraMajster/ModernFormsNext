using System.Drawing;
using System.Globalization;
using System.Text;
using ModernFormsNext.Accessibility;
using ModernFormsNext.WindowKit.Input;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed partial class InputRecordingTests
{
    private static readonly Point Center = new(100, 50);

    [Fact]
    public void GalleryButtonRunsThroughNormalClickAndSharedSurfaceAtExactTimes()
    {
        using var host = ModernFormsTestHost.Create(new TestViewport(400, 200));
        using var gallery = new ControlGallery.Panels.ButtonPanel();
        // Isolate the actual Gallery button and its existing callback in a plain owned root.
        var button = Assert.IsType<Button>(gallery.Controls[0]);
        gallery.Controls.Remove(button);
        host.Show(button);
        Assert.True(host.Input.Focus(button));
        var ticks = new List<long>();
        button.Click += (_, _) => ticks.Add(host.Clock.CurrentTime.Ticks);
        var trace = host.Input.Record(button, r =>
        {
            r.Click(Center);
            r.Advance(TimeSpan.FromTicks(9_000_007));
            r.Touch(3, ControlSurfacePointerAction.Down, Center);
            r.Touch(3, ControlSurfacePointerAction.Move, Center);
            r.Touch(3, ControlSurfacePointerAction.Up, Center);
        });
        Assert.False(trace.IsRedacted);
        Assert.Equal("Clicked", button.Text);
        Assert.Equal(new long[] { 0, 9_000_007 }, ticks);
        button.Text = "OK";
        Assert.Equal(InputReplayResult.Completed, host.Input.ReplayJson(trace, trace.ToJson()));
        Assert.Equal("Clicked", button.Text);
        Assert.Equal(new long[] { 0, 9_000_007, 9_000_007, 18_000_014 }, ticks);
        Assert.False(button.Capture);
        Assert.Same(button, host.FocusedControl);
        Assert.Empty(host.Dispatcher.UnhandledExceptions);
    }

    [Fact]
    public void NormalizedPointerScalesOnceAndWheelPreservesBothDirections()
    {
        using var host = ModernFormsTestHost.Create(new TestViewport(400, 200));
        var button = new Button();
        var window = host.Show(button);
        Assert.True(host.Input.Focus(button));
        var moves = new List<Point>();
        var deltas = new List<Point>();
        button.MouseMove += (_, e) => moves.Add(e.Location);
        button.MouseWheel += (_, e) => deltas.Add(e.Delta);
        var trace = host.Input.Record(button, r =>
        {
            r.Move(Center);
            r.Wheel(Center, new(-120, 240));
        });
        Assert.False(trace.IsRedacted);
        Assert.Equal(Center, Assert.Single(moves));
        window.Resize(800, 600);
        window.SetRenderScale(1.5);
        Assert.Equal(InputReplayResult.Completed, host.Input.Replay(trace));
        Assert.Equal(new Point(300, 225), moves.Last());
        Assert.Equal(new Point[] { new(-120, 240), new(-120, 240) }, deltas);
    }

    [Fact]
    public void SymbolicCompositionRequiresConsentAndNeverSerializesText()
    {
        using var host = ModernFormsTestHost.Create();
        var editor = new TextBox { Name = "private-fixture-name" };
        host.Show(editor);
        Assert.True(host.Input.Focus(editor));
        var trace = host.Input.Record(editor, r =>
        {
            r.Compose(InputFixture.Japanese);
            r.CancelComposition();
            r.Compose(InputFixture.Latin);
            r.FinishComposition();
            r.Commit(InputFixture.Japanese);
        });
        Assert.False(trace.IsRedacted);
        Assert.Equal("caféこんにちは", editor.Text);
        var bytes = trace.ToJson();
        Assert.All(bytes, value => Assert.InRange(value, 0, 127));
        Assert.DoesNotContain(editor.Name, Encoding.UTF8.GetString(bytes));
        editor.Text = "";
        Assert.Equal(InputReplayResult.FixturesRequired, host.Input.Replay(trace));
        Assert.Empty(editor.Text);
        Assert.Equal(InputReplayResult.Completed, host.Input.ReplayJson(trace, bytes, allowFixtures: true));
        Assert.Equal("caféこんにちは", editor.Text);
        Assert.DoesNotContain(host.Input.RecentEvents, x => x.Contains("café") || x.Contains("こんにちは"));
        Assert.False(host.Input.TextInputClient!.GetState(0)!.HasComposition);
    }

    [Fact]
    public void FunctionShortcutReplaysTwiceWithoutLayoutOrCultureDependence()
    {
        using var host = ModernFormsTestHost.Create();
        var button = new Button();
        int calls = 0;
        button.InputBindings.Add(new KeyBinding(new DelegateCommand(() => calls++), new KeyGesture(Keys.F2, KeyModifiers.Control)));
        host.Show(button);
        Assert.True(host.Input.Focus(button));
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ar-EG");
            var trace = host.Input.Record(button, r => r.PressKey(Keys.Control | Keys.F2));
            Assert.False(trace.IsRedacted);
            Assert.Equal(1, calls);
            var bytes = trace.ToJson();
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            Assert.Equal(InputReplayResult.Completed, host.Input.ReplayJson(trace, bytes));
            Assert.Equal(InputReplayResult.Completed, host.Input.Replay(trace));
            Assert.Equal(3, calls);
            Assert.Equal(bytes, trace.ToJson());
            Assert.Equal(new[] { "KeyDown", "KeyUp", "KeyDown", "KeyUp", "KeyDown", "KeyUp" }, host.Input.RecentEvents);
        }
        finally { CultureInfo.CurrentCulture = original; }
    }

    [Fact]
    public void ProtectedAndUnknownRoutesCollapseToOneMarkerWithoutEnteringScenario()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var password = root.Controls.Add(new TextBox { PasswordCharacter = '*', Text = "dummy-secret" });
        var scope = root.Controls.Add(new TextBox { TextInputOptions = new() { Scope = TextInputScope.Password } });
        var unknown = root.Controls.Add(new UnknownPanel());
        var nested = unknown.Controls.Add(new TextBox());
        host.Show(root);
        int entered = 0;
        foreach (var field in new[] { password, scope, nested })
        {
            Assert.True(host.Input.Focus(field));
            var trace = host.Input.Record(field, r =>
            {
                entered++;
                r.Advance(TimeSpan.FromTicks(127));
                r.PressKey(Keys.A);
                r.Commit(InputFixture.Latin);
            });
            AssertRedacted(trace);
            Assert.Equal(InputReplayResult.Unavailable, host.Input.Replay(trace, true));
        }
        Assert.Equal(0, entered);
        Assert.Empty(host.Input.RecentEvents);
        Assert.Equal(TimeSpan.Zero, host.Clock.CurrentTime);
        Assert.Equal("dummy-secret", password.Text);
    }

    [Fact]
    public void AbortedGestureAndCallbackFailureLeaveNoCaptureOrPayload()
    {
        using var host = ModernFormsTestHost.Create();
        var button = new Button();
        host.Show(button);
        Assert.True(host.Input.Focus(button));
        int clicks = 0;
        button.Click += (_, _) => clicks++;
        AssertRedacted(host.Input.Record(button, r => r.PointerDown(Center)));
        Assert.False(button.Capture);
        AssertRedacted(host.Input.Record(button, r =>
        {
            r.Touch(1, ControlSurfacePointerAction.Down, Center);
            r.Touch(1, ControlSurfacePointerAction.Down, Center);
        }));
        Assert.False(button.Capture);
        Assert.Equal(0, clicks);
        button.MouseDown += (_, _) => throw new InvalidOperationException("dummy-secret");
        Exception? observed = null;
        AssertRedacted(host.Input.Record(button, r => observed = Record.Exception(() => r.Click(Center))));
        Assert.NotNull(observed);
        Assert.DoesNotContain("dummy-secret", observed.ToString());
        Assert.False(button.Capture);
    }

    private static void AssertRedacted(InputRecording trace)
    {
        Assert.True(trace.IsRedacted);
        Assert.Equal("{\"version\":1,\"redacted\":true}", Encoding.UTF8.GetString(trace.ToJson()));
    }

    private sealed class UnknownPanel : Panel
    {
        protected override AccessibleObject CreateAccessibilityInstance() => new UnknownPeer(this);
        private sealed class UnknownPeer(Control owner) : ControlAccessibleObject(owner)
        {
            public override bool IsSensitive => throw new InvalidOperationException("dummy-secret");
        }
    }
}
