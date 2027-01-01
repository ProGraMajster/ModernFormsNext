using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.WindowKit.Input;

namespace ModernFormsNext.Testing;

public sealed partial class TestInput
{
    private Session? activeSession;

    /// <summary>Runs an explicit synthetic scenario and records only successful owned actions.</summary>
    /// <param name="target">Already focused built-in Button or TextBox in this window, under ordinary Panels.</param>
    /// <param name="scenario">Synchronous owner-thread actions. Never pass async code or real user data.</param>
    /// <param name="cancellationToken">Checked before and after actions. No background work is started.</param>
    /// <returns>A weakly bound recording, or a constant redacted marker on cancellation, failure or uncertainty.</returns>
    /// <remarks>
    /// Use a dedicated test window. Direct input during this scope is rejected. Up to 1024 actions
    /// are allowed. Previously delivered effects and elapsed time are not rolled back on failure.
    /// No production input, raw text, target names or application exception messages are collected.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The scenario or target is null.</exception>
    /// <exception cref="InvalidOperationException">Called off the owner thread or recursively.</exception>
    /// <exception cref="ObjectDisposedException">This input was disposed.</exception>
    /// <example><code>
    /// host.Input.Focus(button);
    /// var trace = host.Input.Record(button, r => r.PressKey(Keys.F2));
    /// var result = host.Input.Replay(trace);
    /// </code></example>
    public InputRecording Record(Control target, Action<InputRecorder> scenario, CancellationToken cancellationToken = default)
    {
        VerifyAccess();
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(scenario);
        if (window is not TestWindowHost host) return InputRecording.Redacted;

        using var session = new Session(this, host, target, cancellationToken);
        var recorder = new InputRecorder(session.Send);
        try
        {
            session.Start();
            scenario(recorder);
            session.Complete();
            return session.Snapshot();
        }
        catch (Exception) { return InputRecording.Redacted; }
        finally { recorder.Retire(); }
    }

    /// <summary>Replays an owned trace on its original live focused target using the current viewport.</summary>
    /// <param name="recording">Locally recorded actions from this input instance.</param>
    /// <param name="allowFixtures">Explicitly allow built-in text symbols. Defaults to false.</param>
    /// <param name="cancellationToken">Stops at an action boundary and unwinds owned gestures.</param>
    /// <returns>A fixed diagnostic. Earlier events, committed edits and clock advances remain applied.</returns>
    /// <exception cref="ArgumentNullException">The recording is null.</exception>
    /// <exception cref="InvalidOperationException">Called off the owner thread or recursively.</exception>
    /// <exception cref="ObjectDisposedException">This input was disposed.</exception>
    public InputReplayResult Replay(InputRecording recording, bool allowFixtures = false, CancellationToken cancellationToken = default)
    {
        VerifyAccess();
        ArgumentNullException.ThrowIfNull(recording);
        if (window is not TestWindowHost host || recording.Resolve(this) is not { } target)
            return InputReplayResult.Unavailable;
        if (!allowFixtures && recording.NeedsFixtures) return InputReplayResult.FixturesRequired;

        using var session = new Session(this, host, target, cancellationToken);
        try
        {
            session.Start();
            if (!recording.MatchesEditor(session.Editor) || recording.DurationTicks > TimeSpan.MaxValue.Ticks - host.Clock.CurrentTime.Ticks)
                return InputReplayResult.Unavailable;
            foreach (var step in recording.Steps)
                session.Send(step with { Point = ScalePoint(step.Point, recording.Viewport, host.Viewport) });
            session.Complete();
            return InputReplayResult.Completed;
        }
        catch (Exception)
        {
            return cancellationToken.IsCancellationRequested ? InputReplayResult.Cancelled : InputReplayResult.Unavailable;
        }
    }

    /// <summary>Checks the complete canonical JSON against an owned trace before replaying any action.</summary>
    /// <param name="recording">The original trusted, window-bound capability. External traces are unsupported.</param>
    /// <param name="json">Exact UTF-8 bytes from <see cref="InputRecording.ToJson"/>.</param>
    /// <param name="allowFixtures">Whether to allow built-in synthetic text.</param>
    /// <param name="cancellationToken">Cooperative cancellation at action boundaries.</param>
    /// <returns>InvalidRecording for any byte difference, otherwise the normal replay result.</returns>
    /// <exception cref="ArgumentNullException">The recording is null.</exception>
    /// <exception cref="InvalidOperationException">Called off the owner thread or recursively.</exception>
    /// <exception cref="ObjectDisposedException">This input was disposed.</exception>
    public InputReplayResult ReplayJson(InputRecording recording, ReadOnlySpan<byte> json,
        bool allowFixtures = false, CancellationToken cancellationToken = default)
    {
        VerifyAccess();
        ArgumentNullException.ThrowIfNull(recording);
        return recording.Matches(json) ? Replay(recording, allowFixtures, cancellationToken) : InputReplayResult.InvalidRecording;
    }

    private static Point ScalePoint(Point point, TestViewport source, TestViewport destination)
    {
        // Store each normalized component as a rational number. Round once, with ties up.
        static int Scale(int value, int from, int to)
            => checked((int)Math.Min(to - 1L, ((long)value * to + from / 2) / from));
        return new(Scale(point.X, source.Width, destination.Width), Scale(point.Y, source.Height, destination.Height));
    }

    private sealed class Session(TestInput input, TestWindowHost host, Control target, CancellationToken token) : IDisposable
    {
        private readonly TestViewport viewport = host.Viewport;
        private readonly Form form = host.HostedForm;
        private readonly int thread = Environment.CurrentManagedThreadId;
        private ControlFocusScope? scope;
        private long version;
        private long start;
        private long elapsed;
        private long frameVersion;
        private ITextInputClient? client;
        private volatile bool failed;
        private bool busy;
        private bool permission;
        private bool pressed;
        private int contact = -1;
        private bool composing;

        private readonly List<InputStep> events = [];

        internal InputRecording Snapshot() => new(input, target, viewport, events, client, elapsed);
        internal ITextInputClient? Editor => client;

        internal void Start()
        {
            input.activeSession = this;
            Require(form.GetType() == typeof(Form) && host.ControlRoot is not null &&
                (target.GetType() == typeof(Button) || target.GetType() == typeof(TextBox)) &&
                viewport.Width <= 65535 && viewport.Height <= 65535 && viewport.RenderScale <= 16 &&
                input.buttons == MouseButtons.None && !form.adapter.Capture);
            Require(host.Dispatcher.UnhandledExceptions.Count == 0);
            scope = form.adapter.FindExistingFocusScope();
            version = scope?.Version ?? -1;
            start = host.Clock.CurrentTime.Ticks;
            frameVersion = host.Clock.FrameVersion;
            CheckRoute();
            client = form.TextInputClient;
            Check();
        }

        internal void Complete()
        {
            Check();
            Require(events.Count != 0 && !pressed && contact < 0 && !composing);
        }

        private void Require(bool condition)
        {
            if (condition && !failed) return;
            failed = true;
            throw new InvalidOperationException("Synthetic input is unavailable.");
        }

        // A single primitive may enter TestInput. Its permission is consumed before any production
        // callback, including callbacks which catch the rejection and try to resume the outer action.
        internal void ConsumePermission()
        {
            // A failed session can still issue its own cancellation primitive.
            if (!permission) Require(false);
            permission = false;
        }

        private void Invoke(Action primitive)
        {
            permission = true;
            try { primitive(); }
            finally { permission = false; }
        }

        private void CheckRoute()
        {
            token.ThrowIfCancellationRequested();
            Require(input.activeSession == this && !input.IsWindowClosed() && host.CanReceiveInput &&
                host.Viewport == viewport && form.ClientSize == viewport.Size() && form.Scaling == viewport.RenderScale &&
                host.Clock.CurrentTime.Ticks == checked(start + elapsed) && host.Clock.FrameVersion == frameVersion &&
                !host.Clock.IsAdvancing &&
                Application.ActivePopupWindow is null && Application.ActiveMenu is null &&
                scope is not null && scope.Version == version && ReferenceEquals(scope.Owner, target) &&
                ReferenceEquals(form.adapter.SelectedControl, target) && target.Selected && host.Contains(target));
            // Reject custom ancestry before invoking any virtual accessibility property. No unknown
            // peer, even one returning a plausible first answer, can approve its own input.
            int depth = 0;
            for (Control? node = target; ; node = node!.Parent)
            {
                Require(node is not null && ++depth <= 64 && (ReferenceEquals(node, target) ||
                    node.GetType() == typeof(Panel) || ReferenceEquals(node, form.Controls.Owner) || ReferenceEquals(node, form.adapter)));
                Require(!node!.IsDisposed && !node.Disposing && node.Visible && node.Enabled &&
                    node.FocusRetirementDepth == 0 && node is not TextBox { IsAccessibilitySensitive: true });
                if (ReferenceEquals(node, form.adapter)) break;
            }
            Require(!TextBoxAccessibleTextProvider.HasSensitiveAncestor(target.AccessibilityObject));
        }

        private void Check()
        {
            CheckRoute();
            Require(ReferenceEquals(client, form.TextInputClient) && (target is TextBox) == (client is not null));
            // Never ask even a trusted editor for surrounding text or selection offsets.
            if (target is TextBox editor)
                Require(editor.document.HasComposition == composing && !editor.IsAccessibilitySensitive);
            CheckRoute();
            Require(form.adapter.Capture == (pressed || contact >= 0) && target.Capture == form.adapter.Capture);
        }

        internal void Send(InputStep step)
        {
            Require(thread == Environment.CurrentManagedThreadId);
            Require(!busy && events.Count < 1024);
            busy = true;
            try
            {
                Check();
                bool pointer = step.Kind is InputKind.Move or InputKind.Down or InputKind.Up or InputKind.Wheel or InputKind.Touch;
                if (pointer) CheckPoint(step);
                Dispatch(step);
                Check();
                if (pointer) CheckPoint(step);
                events.Add(step);
            }
            catch (Exception)
            {
                failed = true;
                throw new InvalidOperationException("Synthetic input is unavailable.");
            }
            finally { busy = false; }
        }

        private void CheckPoint(InputStep step)
        {
            var p = step.Point;
            Require(!composing && p.X >= 0 && p.X < viewport.Width && p.Y >= 0 && p.Y < viewport.Height);
            var root = form.adapter;
            double scale = viewport.RenderScale;
            var display = form.DisplayRectangle;
            bool touch = step.Kind == InputKind.Touch;
            Point local = touch
                ? new(checked((int)Math.Round((p.X - display.Left) * scale)), checked((int)Math.Round((p.Y - display.Top) * scale)))
                : new((int)(p.X * scale - root.LogicalToDeviceUnits(form.CurrentStyle.Border.Left.GetWidth())),
                    (int)(p.Y * scale - root.LogicalToDeviceUnits(form.CurrentStyle.Border.Top.GetWidth())));
            // Both transports must agree with the entire approved path. Refuse occlusion and
            // ambiguous transparent or disabled overlays instead of selecting a substitute.
            Control current = root;
            for (int depth = 0; depth < 64; depth++)
            {
                Control? child = null;
                foreach (var candidate in current.Controls.GetAllControls().Reverse())
                {
                    // Custom visibility and hit-test callbacks cannot validate their own route.
                    Require(candidate.GetType().Assembly == typeof(Control).Assembly);
                    if (!candidate.Visible || !candidate.PresentationContains(local)) continue;
                    child = candidate;
                    break;
                }
                if (child is null)
                {
                    Require(ReferenceEquals(current, target));
                    CheckRoute();
                    return;
                }
                Require((ReferenceEquals(child, target) || ReferenceEquals(child, form.Controls.Owner) || child.GetType() == typeof(Panel)) &&
                    child.Enabled && child.GetControlBehavior(ControlBehaviors.ReceivesMouseEvents));
                local = child.ParentPresentationPointToClient(local);
                current = child;
            }
            Require(false);
        }

        private void Dispatch(InputStep step)
        {
            var p = step.Point;
            switch (step.Kind)
            {
                case InputKind.Move:
                    Require(contact < 0);
                    Invoke(() => input.Move(p));
                    break;
                case InputKind.Down:
                    Require(!pressed && contact < 0);
                    pressed = true;
                    Invoke(() => input.PointerDown(p));
                    break;
                case InputKind.Up:
                    Require(pressed);
                    Invoke(() => input.PointerUp(p));
                    pressed = false;
                    break;
                case InputKind.LoseCapture:
                    Require(pressed);
                    Invoke(input.LoseCapture);
                    pressed = false;
                    break;
                case InputKind.Wheel:
                    Require(!pressed && contact < 0 && step.A == (short)step.A && step.B == (short)step.B);
                    Invoke(() => input.Wheel(p, new(step.A, step.B)));
                    break;
                case InputKind.Touch:
                    var action = (ControlSurfacePointerAction)step.B;
                    Require(!pressed && step.A is >= 0 and < 16 && Enum.IsDefined(action) &&
                        (action == ControlSurfacePointerAction.Down ? contact < 0 : contact == step.A));
                    contact = step.A;
                    Invoke(() => input.Touch(contact, action, p));
                    if (action is ControlSurfacePointerAction.Up or ControlSurfacePointerAction.Cancel) contact = -1;
                    break;
                case InputKind.Advance:
                    Require(step.Ticks >= 0 && step.Ticks <= TimeSpan.TicksPerDay - elapsed);
                    elapsed += step.Ticks;
                    frameVersion++;
                    host.Clock.Advance(TimeSpan.FromTicks(step.Ticks));
                    Require(host.Dispatcher.UnhandledExceptions.Count == 0);
                    break;
                case InputKind.Key:
                    Press((Keys)step.A);
                    break;
                default:
                    Edit(step);
                    break;
            }
        }

        private void Press(Keys key)
        {
            var code = key & Keys.KeyCode;
            Require(!composing && !pressed && contact < 0 && (key & ~(Keys.KeyCode | Keys.Control | Keys.Shift)) == 0 &&
                code is (>= Keys.F1 and <= Keys.F12) or Keys.Left or Keys.Right or Keys.Up or Keys.Down);
            // This private test wrapper can have preview subscribers. Check after their
            // callbacks, before WindowBase can forward an unhandled key to a new focus owner.
            var focus = scope!;
            var previous = focus.Preflight;
            void CheckPreview(object? sender, KeyEventArgs args)
            {
                Check();
                // A predicate can also switch an editor to password mode and fall through
                // to the same editor. Keep matching commands on non-editable targets only.
                if (target is TextBox)
                {
                    bool Matches(InputBindingCollection? bindings) =>
                        bindings?.Any(binding => binding.Gesture.Matches(args)) == true;
                    Require(!Matches(form.InputBindingsInternal) && !Matches(Application.InputBindingsInternal));
                    for (Control? node = target; node is not null; node = node.Parent)
                        Require(!Matches(node.InputBindingsInternal));
                }
                // A CanExecute predicate may redirect focus and then return false. The
                // resolver would fall through to the replacement before KeyDown returns.
                // Reject voluntary transfers on this one test root during resolution.
                // Forced retirement still wins, and the generation check rejects the run.
                focus.Preflight = (_, _) =>
                {
                    failed = true;
                    throw new InvalidOperationException("Synthetic key focus changed.");
                };
            }
            form.KeyDown += CheckPreview;
            form.KeyUp += CheckPreview;
            try
            {
                Invoke(() => input.KeyDown(key));
                Check();
                Invoke(() => input.KeyUp(key));
            }
            catch
            {
                form.SurfaceInputBindingResolver.ResetKey(key);
                throw;
            }
            finally
            {
                focus.Preflight = previous;
                form.KeyDown -= CheckPreview;
                form.KeyUp -= CheckPreview;
            }
        }

        private void Edit(InputStep step)
        {
            Require(client is not null && !pressed && contact < 0);
            if (step.Kind is InputKind.Compose or InputKind.Commit)
            {
                string text = (InputFixture)step.A switch
                {
                    InputFixture.Latin => "café",
                    InputFixture.Japanese => "こんにちは",
                    _ => throw new InvalidOperationException()
                };
                bool provisional = step.Kind == InputKind.Compose;
                if (provisional) composing = true;
                Require(provisional
                    ? input.SendComposition(client!, "Compose", c => c.SetComposingText(text))
                    : input.SendComposition(client!, "Commit", c => c.CommitText(text)));
                composing = provisional;
                return;
            }
            Require(composing && step.Kind is InputKind.Finish or InputKind.Cancel);
            bool finish = step.Kind == InputKind.Finish;
            Require(finish
                ? input.SendComposition(client!, "Finish", c => c.FinishComposition())
                : input.SendComposition(client!, "Cancel", c => c.CancelComposition()));
            composing = false;
        }

        public void Dispose()
        {
            busy = true;
            try
            {
                if (pressed && !input.IsWindowClosed()) Invoke(input.LoseCapture);
                if (contact >= 0 && !input.IsWindowClosed())
                    Invoke(() => input.Touch(contact, ControlSurfacePointerAction.Cancel, Point.Empty));
                if (composing) client?.CancelComposition();
            }
            catch (Exception) { /* Never propagate application data from cancellation callbacks. */ }
            finally
            {
                if (pressed) input.buttons = MouseButtons.None;
                input.activeSession = null;
            }
        }
    }
}
