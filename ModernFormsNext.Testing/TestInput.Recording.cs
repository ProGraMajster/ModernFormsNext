using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Animations;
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
    /// Pointer input requires one unobscured, opaque button without a Command, clip or siblings.
    /// Text uses explicit fixture symbols only. No production input, raw text, target names or
    /// application exception messages are collected. A target or ancestor hidden from
    /// accessibility is unavailable even when visible and focused.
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

        return ReplayCore(host, target, recording.Steps, recording.Viewport, recording.DurationTicks, cancellationToken, recording);
    }

    /// <summary>Reproduces a reviewed synthetic scenario in a fresh, directly hosted test fixture.</summary>
    /// <param name="target">The explicitly selected, already focused root Button or TextBox.</param>
    /// <param name="json">Canonical UTF-8 from <see cref="InputRecording.ToJson"/>, at most 65,536 bytes.</param>
    /// <param name="expectedSha256">Exactly 32 independently pinned bytes from the trusted test source.
    /// Never derive this value from the document being loaded or accept a pin from its supplier.</param>
    /// <param name="allowedFixtures">Zero to two explicitly approved built-in text symbols. Defaults to none.</param>
    /// <param name="cancellationToken">Stops before dispatch or at an action boundary.</param>
    /// <returns>A fixed status. Invalid data, missing consent and mismatched roots dispatch no actions.</returns>
    /// <remarks>
    /// Only for locally authored TestHost fixtures. The digest checks equality to a reviewed document,
    /// not its provenance. Do not load external input. The target must have no input history.
    /// The host retains ownership. Reset application state by constructing a fresh fixture on each run.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The target is null.</exception>
    /// <exception cref="InvalidOperationException">Called off the owner thread or recursively.</exception>
    /// <exception cref="ObjectDisposedException">This input was disposed.</exception>
    public InputReplayResult ReplayFixture(Control target, ReadOnlySpan<byte> json, ReadOnlySpan<byte> expectedSha256,
        ReadOnlySpan<InputFixture> allowedFixtures = default, CancellationToken cancellationToken = default)
    {
        VerifyAccess();
        ArgumentNullException.ThrowIfNull(target);
        if (cancellationToken.IsCancellationRequested) return InputReplayResult.Cancelled;
        if (window is not TestWindowHost host || !ReferenceEquals(host.ControlRoot, target) || recentEvents.Count != 0)
            return InputReplayResult.Unavailable;

        var fixture = new InputFixtureReader();
        var result = fixture.Read(json, expectedSha256, allowedFixtures);
        if (result != InputReplayResult.Completed) return result;
        if (target.GetType() != (fixture.IsEditor ? typeof(TextBox) : typeof(Button)))
            return InputReplayResult.Unavailable;
        return ReplayCore(host, target, fixture.Steps, fixture.Viewport, fixture.Duration, cancellationToken);
    }

    private InputReplayResult ReplayCore(TestWindowHost host, Control target, IReadOnlyList<InputStep> steps,
        TestViewport source, long duration, CancellationToken cancellationToken, InputRecording? recording = null)
    {
        using var session = new Session(this, host, target, cancellationToken);
        try
        {
            session.Start();
            if (recording?.MatchesEditor(session.Editor) == false || duration > TimeSpan.MaxValue.Ticks - host.Clock.CurrentTime.Ticks)
                return InputReplayResult.Unavailable;
            session.Replay(steps, source);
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
                input.buttons == MouseButtons.None && !form.adapter.Capture && target.VisualState != VisualState.Pressed);
            Require(host.Dispatcher.UnhandledExceptions.Count == 0);
            scope = form.adapter.FindExistingFocusScope();
            version = scope?.Version ?? -1;
            start = host.Clock.CurrentTime.Ticks;
            frameVersion = host.Clock.FrameVersion;
            CheckRoute();
            client = form.TextInputClient;
            Check();
        }

        internal void Replay(IReadOnlyList<InputStep> steps, TestViewport source)
        {
            InputStep Scale(InputStep step) => step with { Point = ScalePoint(step.Point, source, viewport) };
            // A bad final point must not let an earlier clock delta or click through.
            foreach (var step in steps)
            {
                if (InputFixtureReader.IsPointer(step.Kind)) CheckPoint(Scale(step));
                if (step.Kind == InputKind.Key) CheckKeyRoute(new KeyEventArgs((Keys)step.A));
            }
            foreach (var step in steps) Send(Scale(step));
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
            // Semantic hiding does not change Visible or focus. Check the physical chain
            // too, since a hidden panel may be absent from the projected peer tree.
            for (Control node = target; ; node = node.Parent!)
            {
                Require(node.AccessibilityView != AccessibilityView.Hidden &&
                    node.AccessibilityObject.View != AccessibilityView.Hidden);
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
            Require(!busy && events.Count < InputFixtureReader.MaxEvents);
            busy = true;
            try
            {
                Check();
                if (InputFixtureReader.IsPointer(step.Kind)) DispatchPointer(step);
                else Dispatch(step);
                Check();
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
            // Only a single, unclipped path is eligible. There is no choice of sibling,
            // capture owner, scroll delegate, or nested editor for either transport to make.
            Require(target is Button { Command: null } && !composing && form.UseSystemDecorations);
            var p = step.Point;
            var root = form.adapter;
            var scale = viewport.RenderScale;
            int x = checked((int)(p.X * scale));
            int y = checked((int)(p.Y * scale));
            Require(p.X >= 0 && p.X < viewport.Width && p.Y >= 0 && p.Y < viewport.Height &&
                form.DisplayRectangle == new Rectangle(Point.Empty, viewport.Size()) &&
                x >= 4 && y >= 4 && x < form.ScaledSize.Width - 4 && y < form.ScaledSize.Height - 4);
            Point local = step.Kind == InputKind.Touch
                ? new(checked((int)Math.Round(p.X * scale)), checked((int)Math.Round(p.Y * scale)))
                : new(x, y);
            Control current = root;
            for (int depth = 0; depth < 64; depth++)
            {
                Require(current.ClipGeometry is null && current.EffectiveOpacity == 1 && current is not Panel { AutoScroll: true });
                Control? child = null;
                foreach (var candidate in current.Controls.GetAllControls())
                {
                    // Ignore only the wrapper's hidden chrome and framework-owned
                    // scrollbar/grip instances. Even a hidden application sibling is ambiguous.
                    if ((ReferenceEquals(current, root) && !ReferenceEquals(candidate, form.Controls.Owner)) ||
                        (current is Panel panel && panel.IsInternalScrollControl(candidate)))
                    {
                        Require(candidate.GetType().Assembly == typeof(Control).Assembly && !candidate.Visible);
                        continue;
                    }
                    Require(child is null && (ReferenceEquals(candidate, form.Controls.Owner) ||
                        ReferenceEquals(candidate, target) || candidate.GetType() == typeof(Panel)));
                    child = candidate;
                }
                if (child is null)
                {
                    Require(ReferenceEquals(current, target));
                    CheckRoute();
                    return;
                }
                Require(child.Visible && child.Enabled && child.ClipGeometry is null &&
                    child.GetControlBehavior(ControlBehaviors.ReceivesMouseEvents) && child.PresentationContains(local));
                local = child.ParentPresentationPointToClient(local);
                current = child;
            }
            Require(false);
        }

        private void DispatchPointer(InputStep step)
        {
            CheckPoint(step);
            // A move can enter before delivering MouseMove. Release can raise DoubleClick
            // and Click before the separate MouseUp hit test. Revalidate in between so a
            // callback cannot replace the approved leaf or transfer capture for the tail.
            void CheckIntermediate(object? sender, MouseEventArgs args)
            {
                CheckRoute();
                CheckPoint(step);
                Require(target.Capture == (pressed || contact >= 0));
            }

            target.MouseEnter += CheckIntermediate;
            target.DoubleClick += CheckIntermediate;
            target.Click += CheckIntermediate;
            try { Dispatch(step); }
            finally
            {
                target.MouseEnter -= CheckIntermediate;
                target.DoubleClick -= CheckIntermediate;
                target.Click -= CheckIntermediate;
            }
            CheckPoint(step);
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

        private void CheckKeyRoute(KeyEventArgs args)
        {
            Require(InputFixtureReader.SafeKey(args.KeyData, target is TextBox));
            if (!InputFixtureReader.SafeKey(args.KeyData, editor: true))
                Require(ReferenceEquals(host.ControlRoot, target) && target is Button { Command: null } && target.Controls.Count == 0);

            // A predicate can switch an editor to password mode and fall through to the
            // same editor. Keep matching commands on non-editable targets only.
            if (target is not TextBox) return;
            bool Matches(InputBindingCollection? bindings) =>
                bindings?.Any(binding => binding.Gesture.Matches(args)) == true;
            Require(!Matches(form.InputBindingsInternal) && !Matches(Application.InputBindingsInternal));
            for (Control? node = target; node is not null; node = node.Parent)
                Require(!Matches(node.InputBindingsInternal));
        }

        private void Press(Keys key)
        {
            Require(!composing && !pressed && contact < 0);
            CheckKeyRoute(new KeyEventArgs(key));
            // This private test wrapper can have preview subscribers. Check after their
            // callbacks, before WindowBase can forward an unhandled key to a new focus owner.
            var focus = scope!;
            var previous = focus.Preflight;
            void CheckPreview(object? sender, KeyEventArgs args)
            {
                Check();
                CheckKeyRoute(args);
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
                Require(target.VisualState != VisualState.Pressed);
            }
            catch
            {
                // A cancelled Space/Enter must unwind pressed visuals without performing
                // the activation that a synthetic KeyUp would cause.
                form.SurfaceInputBindingResolver.ResetKey(key);
                target.CancelKeyboardInteraction();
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
