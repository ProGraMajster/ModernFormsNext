using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.ExceptionServices;
using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Animations;
using ModernFormsNext.WindowKit.Backend.Lifecycle;

namespace ModernFormsNext;

/// <summary>Requests signed movement while a pointer or key is held. Idle output is always zero.</summary>
/// <remarks>
/// Use on the UI thread. Positive means right (left in horizontal RTL) or up before inversion.
/// <see cref="Started"/> precedes changes and elapsed repeats. A final zero precedes
/// <see cref="Ended"/>, even on cancellation. Changing input settings cancels the request.
/// Color overrides repaint without changing layout. Provide an accessible name for the destination.
/// The control owns and retires its timer. The application owns subscriptions and adapter targets.
/// Call <see cref="Reset"/> before reusing a still-mounted control for another item.
/// </remarks>
/// <example><code>
/// var rate = form.Controls.Add(new VelocitySlider { AccessibleName = "Preview" });
/// rate.Repeat += (_, e) => Console.WriteLine(e.Distance * 30);
/// </code></example>
public sealed partial class VelocitySlider : Control
{
    // The public route always uses the framework clock and dispatcher. Core tests can
    // supply individual samples without initializing an application or native window.
    private readonly IAnimationClock? manualClock;
    private TimeSpan Now => manualClock?.CurrentTime ?? AnimationScheduler.Default.ClockTime;
    private Session? active;
    private AnimationHandle? spring;
    private int version;
    private bool ending;
    private bool retired;
    private double displacement;

    // Each callback captures its original session. A queued tick cannot operate on a replacement.
    private sealed class Session(TimeSpan now, int? pointer, Keys key)
    {
        internal readonly int? Pointer = pointer;
        internal Keys Key = key;
        internal TimeSpan Last = now;
        internal Timer? Timer;
        internal bool EmittedZero;
        internal bool Dispatching;
        internal Queue<Sample>? Pending;
        internal WindowBase? Window;
        internal ApplicationLifecycle? Lifecycle;
    }

    /// <summary>Creates a neutral horizontal control with keyboard focus enabled.</summary>
    public VelocitySlider() : this(null) { }

    internal VelocitySlider(IAnimationClock? clock)
    {
        manualClock = clock;
        TabStop = true;
        SetControlBehavior(ControlBehaviors.Selectable | ControlBehaviors.Hoverable);
    }

    /// <inheritdoc/>
    protected override Size DefaultSize => new(200, 40);

    /// <summary>Gets the current signed request in [-1, 1], independent of the return animation.</summary>
    /// <value>Negative for backward motion, positive for forward motion and zero while idle or returning.</value>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double Rate { get; private set; }

    /// <summary>Gets or sets the ignored fraction of each half track. The default is 0.1.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is nonfinite or outside [0, 1).</exception>
    [DefaultValue(0.1)]
    public double DeadZone
    {
        get;
        set { if (!(value >= 0 && value < 1)) throw new ArgumentOutOfRangeException(nameof(value)); Change(ref field, value); }
    } = 0.1;

    /// <summary>Gets or sets the positive power applied after removing the dead zone. One is linear.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is nonfinite or nonpositive.</exception>
    [DefaultValue(1d)]
    public double ResponseExponent
    {
        get;
        set { if (!double.IsFinite(value) || value <= 0) throw new ArgumentOutOfRangeException(nameof(value)); Change(ref field, value); }
    } = 1;

    /// <summary>Gets or sets pointer rate spacing. Zero is continuous. Both endpoints remain reachable.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside [0, 1] or nonfinite.</exception>
    [DefaultValue(0d)]
    public double Step
    {
        get;
        set { if (!(value >= 0 && value <= 1)) throw new ArgumentOutOfRangeException(nameof(value)); Change(ref field, value); }
    }

    /// <summary>Gets or sets the normalized arrow and accessible increment, initially 0.1.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside (0, 1] or nonfinite.</exception>
    [DefaultValue(0.1)]
    public double KeyboardStep
    {
        get;
        set { if (!(value > 0 && value <= 1)) throw new ArgumentOutOfRangeException(nameof(value)); Change(ref field, value); }
    } = 0.1;

    /// <summary>Gets or sets the travel axis without changing the bounds. Defaults to horizontal.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The axis is undefined.</exception>
    [DefaultValue(Orientation.Horizontal)]
    public Orientation Orientation
    {
        get;
        set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); Change(ref field, value); }
    }

    /// <summary>Gets or sets whether to reverse the axis after resolving RTL. Defaults to false.</summary>
    [DefaultValue(false)]
    public bool Inverted { get; set => Change(ref field, value); }

    /// <summary>Gets or sets whether normal release animates the thumb when motion is allowed. Defaults to true.</summary>
    [DefaultValue(true)]
    public bool AnimateReturn { get; set => Change(ref field, value); } = true;

    // Commit before notifying handlers so a nested assignment can supersede this one.
    private void Change<T>(ref T storage, T value)
    {
        if (Equals(storage, value)) return;
        storage = value;
        Reset();
    }

    /// <summary>Occurs once at the start of an accepted interaction, before its first rate.</summary>
    public event EventHandler? Started;
    /// <summary>Occurs after a rate change, including the terminal zero. Read <see cref="Rate"/> synchronously.</summary>
    public event EventHandler? RateChanged;
    /// <summary>Occurs for each elapsed nonzero interval. Apply <see cref="VelocityRepeatEventArgs.Distance"/> once.</summary>
    /// <remarks>
    /// Nested input and normal release are processed in timestamp order after the current
    /// notification. Reset cancels immediately and drops queued input. A callback failure
    /// cancels the session. If cleanup also fails, an <see cref="AggregateException"/>
    /// preserves the original failure first.
    /// </remarks>
    public event EventHandler<VelocityRepeatEventArgs>? Repeat;
    /// <summary>Occurs after output and scheduling stop. A release animation may follow.</summary>
    /// <remarks>
    /// A new interaction is accepted from this event, never from the preceding terminal
    /// zero. Starting one retires further subscribers to the old end notification.
    /// </remarks>
    public event EventHandler? Ended;

    internal double Map(double position)
    {
        double magnitude = Math.Abs(position);
        if (magnitude <= DeadZone) return 0;
        if (magnitude >= 1) return Math.Sign(position);
        double result = Math.Pow((magnitude - DeadZone) / (1 - DeadZone), ResponseExponent);
        if (Step > 0 && double.IsFinite(result / Step))
            result = Math.Min(1, Math.Round(result / Step, MidpointRounding.AwayFromZero) * Step);
        return Math.CopySign(result, position);
    }

    private bool Available => !retired && !IsDisposed && !Disposing && Enabled && Visible && !ending;

    private enum ActionKind { Start, Move, Tick, Release }
    private readonly record struct Sample(ActionKind Kind, TimeSpan At, double Position = 0, double Rate = 0);

    private void Request(double position, double rate, int? pointer, Keys key)
    {
        if (!Available || (active != null && active.Pointer != pointer)) return;
        // A bounded accessible nudge has no physical owner to replace or release.
        if (active is { Pointer: null, Key: Keys.None }) return;
        var now = Now;
        bool starting = active == null;
        if (starting)
        {
            CancelSpring();
            active = new(now, pointer, key) { Window = FindWindow() };
        }
        var current = active!;
        current.Key = key;
        Dispatch(current, new(starting ? ActionKind.Start : ActionKind.Move, now, position, rate));
    }

    // Input pumped by an observer belongs to its arrival time, not the time the callback
    // returns. Only a nested route allocates a queue. Cancellation always wins immediately.
    private void Dispatch(Session current, Sample sample)
    {
        if (current != active) return;
        if (current.Dispatching)
        {
            (current.Pending ??= new()).Enqueue(sample);
            return;
        }

        current.Dispatching = true;
        try
        {
            do
            {
                ApplySample(current, sample);
            } while (active == current && current.Pending != null && current.Pending.TryDequeue(out sample));
        }
        catch (Exception error)
        {
            Abort(current, error);
            throw;
        }
        finally { current.Dispatching = false; }
    }

    private void Abort(Session? current, Exception error)
    {
        if (current == null || active != current) return;
        try { Reset(); }
        catch (Exception cleanup) { throw new AggregateException(error, cleanup); }
    }

    private void ApplySample(Session current, Sample sample)
    {
        if (sample.Kind == ActionKind.Start)
        {
            if (current.Window is { } window)
            {
                window.Deactivated += Interrupted;
                window.Closed += Interrupted;
                window.KeyUp += PreviewRelease;
                current.Lifecycle = Application.Lifecycle;
                current.Lifecycle.LifecycleChanged += LifecycleChanged;
            }
            Publish(Started, version);
        }
        else
        {
            TimeSpan elapsed = sample.At - current.Last;
            current.Last = sample.At;
            if (elapsed > TimeSpan.Zero) Emit(elapsed);
        }
        if (active != current || sample.Kind == ActionKind.Tick) return;
        if (sample.Kind == ActionKind.Release)
        {
            Finish(current, true);
            return;
        }
        displacement = sample.Position;
        if (Rate != sample.Rate)
        {
            Rate = sample.Rate;
            current.EmittedZero = Rate == 0;
            if (Rate == 0) StopTimer(current);
            else if (manualClock == null && current.Timer == null && (current.Pointer != null || current.Key != Keys.None))
            {
                current.Timer = new Timer { Interval = 16 };
                current.Timer.Tick += (_, _) => Dispatch(current, new(ActionKind.Tick, Now));
                current.Timer.Start();
            }
            Publish(RateChanged, version);
            if (active == current) NotifyAccessibilityClients(AccessibleEvents.ValueChange);
        }
        if (active == current) Invalidate();
    }

    private void Publish(EventHandler? handlers, int stamp)
    {
        foreach (EventHandler handler in Delegate.EnumerateInvocationList(handlers))
        {
            handler(this, EventArgs.Empty);
            if (stamp != version) break;
        }
    }

    internal void Tick()
    {
        if (active is { } current) Dispatch(current, new(ActionKind.Tick, Now));
    }

    private void Release(Session current) => Dispatch(current, new(ActionKind.Release, Now));

    private void Emit(TimeSpan elapsed)
    {
        if (Rate == 0 || Repeat is not { } handlers) return;
        int stamp = version;
        var args = new VelocityRepeatEventArgs(Rate, elapsed);
        foreach (EventHandler<VelocityRepeatEventArgs> handler in Delegate.EnumerateInvocationList(handlers))
        {
            handler(this, args);
            if (stamp != version) break;
        }
    }

    private static void StopTimer(Session current)
    {
        current.Timer?.Dispose();
        current.Timer = null;
    }

    private void LifecycleChanged(object? sender, PlatformApplicationLifecycleEventArgs e)
    {
        if (active?.Lifecycle is not { } lifecycle || sender != lifecycle) return;
        var state = lifecycle.Snapshot;
        if (state.State is PlatformApplicationLifecycleState.Background or PlatformApplicationLifecycleState.NoHost ||
            state.Phase is PlatformApplicationPhase.Suspended or PlatformApplicationPhase.Exiting or PlatformApplicationPhase.Exited)
            Reset();
    }

    // A form can consume a release in preview. Retire the original key even in that case.
    private void PreviewRelease(object? sender, KeyEventArgs e)
    {
        if (e.Handled && active is { Pointer: null } current && current.Window == sender && current.Key == e.KeyCode)
            Release(current);
    }

    private void Interrupted(object? sender, EventArgs e)
    {
        if (active?.Window == sender) Reset();
    }

    /// <summary>Immediately cancels input, pending motion and any visual return. Repeated calls are safe.</summary>
    /// <remarks>Cancellation discards unreported time. Ordinary release first reports the last held interval.</remarks>
    public void Reset()
    {
        CancelSpring();
        if (active is { } current) Finish(current, false);
        else if (!IsDisposed && !Disposing) Invalidate();
    }

    // Detach before terminal callbacks. Ended may start a replacement, whose thumb
    // and timer must survive the previous interaction's finally block.
    private void Finish(Session current, bool release)
    {
        if (active != current) return;
        current.Pending = null;
        active = null;
        int stamp = ++version;
        Rate = 0;
        ending = true;
        List<Exception>? errors = null;
        void Notify(EventHandler? handlers, bool stopOnReplacement)
        {
            foreach (EventHandler handler in Delegate.EnumerateInvocationList(handlers))
            {
                try { handler(this, EventArgs.Empty); }
                catch (Exception error) { (errors ??= []).Add(error); }
                if (stopOnReplacement && version != stamp) break;
            }
        }
        try
        {
            StopTimer(current);
            if (current.Window is { } window)
            {
                window.Deactivated -= Interrupted;
                window.Closed -= Interrupted;
                window.KeyUp -= PreviewRelease;
                if (current.Lifecycle != null) current.Lifecycle.LifecycleChanged -= LifecycleChanged;
            }
            if (current.Pointer != null)
            {
                DeferTouch = false;
                Capture = false;
                try { ClearPointerVisualPressed(current.Pointer); }
                catch (Exception error) { (errors ??= []).Add(error); }
            }
            if (!current.EmittedZero)
            {
                Notify(RateChanged, false);
                try { if (!IsDisposed) NotifyAccessibilityClients(AccessibleEvents.ValueChange); }
                catch (Exception error) { (errors ??= []).Add(error); }
            }
            ending = false;
            Notify(Ended, true);
        }
        finally
        {
            ending = false;
            if (stamp == version)
            {
                try
                {
                    if (errors == null && release && AnimateReturn && Available && displacement != 0 &&
                        !AnimationScheduler.Default.Policy.ShouldCompleteImmediately)
                        ReturnThumb(stamp);
                    else CancelSpring();
                    if (!IsDisposed && !Disposing) Invalidate();
                }
                catch (Exception error) { (errors ??= []).Add(error); }
            }
        }
        if (errors is { Count: 1 }) ExceptionDispatchInfo.Capture(errors[0]).Throw();
        if (errors != null) throw new AggregateException(errors);
    }

    private void CancelSpring()
    {
        version++;
        displacement = 0;
        StopObservingContrast();
        spring?.Cancel();
        spring = null;
    }

    private void ReturnThumb(int stamp)
    {
        if (!ObserveReturnContrast())
        {
            CancelSpring();
            return;
        }
        var handle = AnimationScheduler.Default.Animate(this, "VelocityReturn", (float)displacement, 0f,
            AnimationInterpolators.Float, value =>
            {
                if (stamp != version || retired) return;
                displacement = value;
                if (value == 0)
                {
                    spring = null;
                    StopObservingContrast();
                }
                Invalidate();
            }, new AnimationOptions { Duration = TimeSpan.FromMilliseconds(150), Easing = Easings.EaseOut });
        if (stamp == version && displacement != 0) spring = handle;
        else handle.Cancel();
    }
}
