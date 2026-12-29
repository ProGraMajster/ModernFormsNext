using System;
using System.ComponentModel;

namespace ModernFormsNext;

/// <summary>Repeats a button action while the primary pointer or Space is held.</summary>
/// <remarks>
/// Use on the UI thread. Each activation follows <see cref="Button.PerformClick"/> including
/// command eligibility, Click and command execution. Enter, accessible Invoke and direct calls
/// remain single actions. Use <see cref="Control.StylePressed"/> to customize feedback.
/// The first contact owns the gesture. Additional contacts on this button are ignored.
/// Leaving the button pauses the pointer gesture. Re-entry restarts the delay. Release inside
/// clicks only if the gesture has not fired. Lost capture, focus loss, window deactivation,
/// disabling, hiding, detachment and disposal retire the gesture and its dispatcher timer.
/// Timing settings are sampled on press and do not request layout or repaint.
/// </remarks>
/// <example><code>
/// int zoom = 100;
/// var zoomIn = new RepeatButton { Text = "Zoom in", InitialDelay = 400, Acceleration = 10 };
/// zoomIn.Click += (_, _) => zoom += 5;
/// </code></example>
public class RepeatButton : Button
{
    private Press? press;

    /// <summary>Creates a button that clicks on a short release and repeats after 500 ms.</summary>
    public RepeatButton() { }

    /// <summary>Gets or sets the delay before the first timed click.</summary>
    /// <value>1 through <see cref="int.MaxValue"/> milliseconds. The default is 500.</value>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than one.</exception>
    [DefaultValue(500)]
    public int InitialDelay
    {
        get;
        set { ArgumentOutOfRangeException.ThrowIfLessThan(value, 1); field = value; }
    } = 500;

    /// <summary>Gets or sets the interval following the first timed click.</summary>
    /// <value>1 through <see cref="int.MaxValue"/> milliseconds. The default is 100.</value>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than one.</exception>
    [DefaultValue(100)]
    public int RepeatInterval
    {
        get;
        set { ArgumentOutOfRangeException.ThrowIfLessThan(value, 1); field = value; }
    } = 100;

    /// <summary>Gets or sets whether to activate immediately on press.</summary>
    /// <value>By default, <see langword="false"/> waits for release or the delay, whichever
    /// occurs first. An immediate click leaves the first timed deadline unchanged.</value>
    [DefaultValue(false)]
    public bool ClickOnPress { get; set; }

    /// <summary>Gets or sets the reduction after each completed repeat interval.</summary>
    /// <value>0 through <see cref="int.MaxValue"/> milliseconds. Zero (default) disables acceleration.</value>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    [DefaultValue(0)]
    public int Acceleration
    {
        get;
        set { ArgumentOutOfRangeException.ThrowIfNegative(value); field = value; }
    }

    /// <summary>Gets or sets the lower bound for accelerated intervals.</summary>
    /// <value>1 through <see cref="int.MaxValue"/> milliseconds. The default is 30.
    /// A value above <see cref="RepeatInterval"/> prevents acceleration without slowing the button.</value>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than one.</exception>
    [DefaultValue(30)]
    public int MinimumInterval
    {
        get;
        set { ArgumentOutOfRangeException.ThrowIfLessThan(value, 1); field = value; }
    } = 30;

    // Identity protects a new gesture started synchronously from inside an old Click handler.
    private sealed class Press(RepeatButton owner, int? pointerId) : Timer
    {
        internal readonly WindowBase? Window = owner.FindWindow();
        internal int? PointerId { get; } = pointerId;
        internal readonly bool Immediate = owner.ClickOnPress;
        internal readonly int Delay = owner.InitialDelay;
        internal readonly int Acceleration = owner.Acceleration;
        internal readonly int Minimum = Math.Min(owner.MinimumInterval, owner.RepeatInterval);
        internal int Next = owner.RepeatInterval;
        internal bool Inside = true;
        internal bool Fired;
    }

    // Register before raising MouseDown or KeyDown. Either callback may synchronously
    // deactivate the window or retire this route, including when ClickOnPress is enabled.
    private Press Begin(int? pointerId)
    {
        var current = press = new Press(this, pointerId);
        if (current.Window != null)
        {
            current.Window.Deactivated += WindowUnavailable;
            current.Window.Closed += WindowUnavailable;
            // Captured movement bypasses hover tracking. The window can receive Leave
            // without a preceding move that would make this button its hover target.
            if (pointerId.HasValue) current.Window.adapter.MouseLeave += WindowLeave;
        }
        current.Tick += Tick;
        current.Interval = current.Delay;
        return current;
    }

    private void Start(Press current)
    {
        if (press != current || !current.Inside) return;
        if (current.Immediate) Activate(current);
        if (press == current && current.Inside) current.Start();
    }

    private void Tick(object? sender, EventArgs e)
    {
        if (press is not { Inside: true } current || sender != current) return;
        // Stop before calling application code. A nested dispatcher pump must not execute a
        // second tick, and a delayed frame earns only one click, without a catch-up burst.
        current.Stop();
        Activate(current);
        // A synchronous leave and re-entry has already armed a new initial delay.
        if (press != current || !current.Inside || current.Enabled) return;
        current.Interval = current.Next;
        current.Next = Math.Max(current.Minimum, current.Next - current.Acceleration);
        current.Start();
    }

    private void Activate(Press current)
    {
        current.Fired = true;
        try { PerformClick(); }
        catch
        {
            if (press == current) Cancel();
            throw;
        }
    }

    private void End()
    {
        if (press is not { } current) return;
        press = null;
        if (current.Window != null)
        {
            current.Window.Deactivated -= WindowUnavailable;
            current.Window.Closed -= WindowUnavailable;
            if (current.PointerId.HasValue) current.Window.adapter.MouseLeave -= WindowLeave;
        }
        current.Dispose();
    }

    private void Cancel()
    {
        if (press is not { } current) return;
        End();
        if (current.PointerId.HasValue) CancelPointerInteraction(current.PointerId);
        else CancelKeyboardInteraction();
    }

    private void WindowUnavailable(object? sender, EventArgs e)
    {
        if (press?.Window == sender) Cancel();
    }

    private void WindowLeave(object? sender, EventArgs e)
    {
        if (press?.Window?.adapter == sender) SetInside(false);
    }

    // Only the first contact owns the hold. A second contact on this same control must
    // not keep the original capture alive after its owning finger lifts or cancels.
    internal override bool RaiseMouseDown(MouseEventArgs e)
        => (e.Button != MouseButtons.Left || press == null) && base.RaiseMouseDown(e);

    /// <inheritdoc/>
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || press != null || !Capture || !Enabled || IsDisposed || Disposing)
        {
            base.OnMouseDown(e);
            return;
        }
        var current = Begin(e.PointerId);
        try
        {
            base.OnMouseDown(e);
            Start(current);
        }
        catch
        {
            if (press == current) Cancel();
            throw;
        }
    }

    /// <inheritdoc/>
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (press?.PointerId == e.PointerId) SetInside(NonClientRectangle.Contains(e.Location));
        base.OnMouseMove(e);
    }

    /// <inheritdoc/>
    protected override void OnMouseLeave(EventArgs e)
    {
        SetInside(false);
        base.OnMouseLeave(e);
    }

    private void SetInside(bool inside)
    {
        if (press is not { PointerId: int id } current || current.Inside == inside) return;
        current.Inside = inside;
        if (inside)
        {
            current.Interval = current.Delay;
            current.Start();
        }
        else current.Stop();
        SetPointerVisualPressed(inside, id);
    }

    internal override void OnPointerClick(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
        {
            base.OnPointerClick(e);
            return;
        }
        if (press is not { } current || current.PointerId != e.PointerId) return;
        End();
        if (!current.Fired && current.Inside && NonClientRectangle.Contains(e.Location))
            base.OnPointerClick(e);
    }

    internal override void OnCaptureReleased()
    {
        if (press?.PointerId is int id)
        {
            End();
            ClearPointerVisualPressed(id);
        }
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Space || !Selected || press != null)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space && press != null) e.Handled = true;
            return;
        }
        var current = Begin(null);
        try
        {
            base.OnKeyDown(e);
            if (press != current) return;
            if (e.Handled)
            {
                End();
                return;
            }
            e.Handled = true;
            Start(current);
        }
        catch
        {
            if (press == current) Cancel();
            throw;
        }
    }

    internal override void NotifyInteractionKeyDown(KeyEventArgs e)
    {
        // A canceled Space down must not recreate pressed visuals after cleanup.
        if (e.KeyCode != Keys.Space || press is { PointerId: null })
            base.NotifyInteractionKeyDown(e);
    }

    /// <inheritdoc/>
    protected override void OnKeyUp(KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Space)
        {
            base.OnKeyUp(e);
            return;
        }
        e.Handled = true;
        bool click = press is { PointerId: null, Fired: false };
        if (press is { PointerId: null }) End();
        NotifyInteractionKeyUp(e);
        if (click) PerformClick();
    }

    internal override void CancelKeyboardInteraction()
    {
        if (press is { PointerId: null }) End();
        base.CancelKeyboardInteraction();
    }

    /// <inheritdoc/>
    protected override void OnLostFocus(EventArgs e)
    {
        End();
        base.OnLostFocus(e);
    }

    /// <inheritdoc/>
    protected override void OnEnabledChanged(EventArgs e)
    {
        if (!Enabled) Cancel();
        base.OnEnabledChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e)
    {
        if (!Visible) Cancel();
        base.OnVisibleChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnParentChanged(EventArgs e)
    {
        Cancel();
        base.OnParentChanged(e);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing) End();
        base.Dispose(disposing);
    }
}
