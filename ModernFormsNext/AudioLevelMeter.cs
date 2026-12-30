using System.ComponentModel;
using System.Drawing;
using System.Text;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Animations;
using ModernFormsNext.Renderers;
using ModernFormsNext.WindowKit.Threading;

namespace ModernFormsNext;

/// <summary>Specifies the amplitude reference for supplied levels and bands.</summary>
public enum AudioLevelUnit
{
    /// <summary>Linear amplitude, with one representing full scale.</summary>
    Normalized,
    /// <summary>Amplitude in dBFS, with zero representing full scale and a silence floor of -96.</summary>
    Decibels
}

/// <summary>Displays supplied channel metrics and optional precomputed bands without opening a device.</summary>
/// <remarks>
/// Configure and read on the UI thread. Only <see cref="TrySubmit"/> accepts worker calls.
/// Hold and envelope times use the shared monotonic UI clock. Source timestamps order snapshots
/// within one stream and need no synchronization with the display clock.
/// Hiding or detaching suspends display work but still accepts buffered observations.
/// The next active frame samples the motion policy. Reduced motion applies the latest
/// level directly while preserving the timed peak and clipping indicators.
/// </remarks>
/// <example><code>
/// var meter = form.Controls.Add(new AudioLevelMeter());
/// long stream = meter.Reset("L", "R");
/// meter.TrySubmit(stream, TimeSpan.Zero, [0.5f, 0.25f]);
/// </code></example>
public sealed partial class AudioLevelMeter : Control
{
    private const int MaxBands = 128;
    private readonly object gate = new();
    private DispatcherTimer? wake;
    private readonly float[] pendingBands = new float[MaxBands];
    private readonly float[] bands = new float[MaxBands];
    private readonly StringBuilder textBuffer = new();
    private Channel[] channels = [new("Level")];
    private DispatcherOperation? operation;
    private long generation;
    private long timestamp = -1;
    private int pendingCount;
    private bool pending, scheduled, active, closed, paused;
    private long received;
    private long lastFrame = -1;
    private long lastNotification = -1;
    private bool notify;

    private sealed class Channel(string name)
    {
        internal readonly string Name = name;
        internal float Latest, Maximum, Current;
        internal double Display, Peak, Hold, Clip;
        internal bool Clipped;
    }

    /// <summary>Initializes a silent, non-focusable single-channel meter with stream token zero.</summary>
    public AudioLevelMeter()
    {
        TabStop = false;
        SetControlBehavior(ControlBehaviors.Selectable, false);
        ValueText = FormatValue();
    }

    /// <inheritdoc/>
    protected override Size DefaultSize => new(240, 48);

    /// <summary>Gets the latest applied percentages and held clipping flags, initially Level 0%.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string ValueText { get; private set; }

    /// <summary>Gets the number of named channels, from one to sixteen.</summary>
    [Browsable(false)]
    public int ChannelCount => channels.Length;

    /// <summary>Gets the current stream token to capture before starting a producer.</summary>
    [Browsable(false)]
    public long StreamToken => generation;

    /// <summary>Gets the applied state of a channel in linear full-scale units.</summary>
    /// <param name="index">Zero-based channel index.</param>
    /// <returns>The newest level, smoothed bar, held peak and inclusive clipping flag.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside the stream.</exception>
    public (float Level, float Display, float Peak, bool Clipped) GetChannel(int index)
    {
        if ((uint)index >= channels.Length)
            throw new ArgumentOutOfRangeException(nameof(index));
        var channel = channels[index];
        return (channel.Current, (float)channel.Display, (float)channel.Peak, channel.Clipped);
    }

    internal int BandCount { get; private set; }
    internal float Band(int index) => bands[index];
    internal string Label(int index) => channels[index].Name;

    /// <summary>Clears pending and displayed data and invalidates all earlier producer tokens.</summary>
    /// <param name="labels">One to sixteen nonblank names of up to 64 characters. Omit to keep existing names.</param>
    /// <returns>The token required by the replacement producer. Pause state is preserved.</returns>
    /// <exception cref="ArgumentNullException">The array is null.</exception>
    /// <exception cref="ArgumentException">A label or the number of channels is invalid.</exception>
    /// <exception cref="ObjectDisposedException">The meter was disposed.</exception>
    public long Reset(params string[] labels)
    {
        ArgumentNullException.ThrowIfNull(labels);
        if (labels.Length > 16 || labels.Any(s => string.IsNullOrWhiteSpace(s) || s.Length > 64))
            throw new ArgumentException("Supply up to sixteen nonblank names of at most 64 characters.", nameof(labels));

        long token;
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(closed, this);
            CancelWork();
            token = ++generation;
            channels = labels.Length == 0
                ? channels.Select(c => new Channel(c.Name)).ToArray()
                : labels.Select(name => new Channel(name)).ToArray();
            pending = false;
            timestamp = -1;
            BandCount = pendingCount = 0;
        }
        Publish(Clock);
        return token;
    }

    /// <summary>Copies one complete observation from any thread. No input memory is retained.</summary>
    /// <param name="token">Stream token captured on the UI thread.</param>
    /// <param name="time">Nonnegative, strictly increasing stream time, independent of UI time.</param>
    /// <param name="levels">One finite value per configured channel.</param>
    /// <param name="frequencyBands">Zero to 128 finite values in ascending frequency order. Empty clears the spectrum.</param>
    /// <param name="unit">Common unit. Linear inputs saturate at zero and one, dBFS at -96 and zero.</param>
    /// <returns>False for invalid, duplicate, stale, paused or disposed submissions. True means buffered, possibly coalesced.</returns>
    public bool TrySubmit(long token, TimeSpan time, ReadOnlySpan<float> levels,
        ReadOnlySpan<float> frequencyBands = default, AudioLevelUnit unit = AudioLevelUnit.Normalized)
    {
        lock (gate)
        {
            if (closed || paused || generation != token || time.Ticks <= timestamp ||
                levels.Length != channels.Length || frequencyBands.Length > MaxBands ||
                unit is not (AudioLevelUnit.Normalized or AudioLevelUnit.Decibels) ||
                !Finite(levels) || !Finite(frequencyBands))
                return false;

            timestamp = time.Ticks;
            received = active ? Clock : 0;
            for (int i = 0; i < channels.Length; i++)
            {
                var channel = channels[i];
                channel.Latest = Normalize(levels[i], unit);
                // An impulse between two quiet readings must survive a blocked dispatcher.
                channel.Maximum = Math.Max(channel.Maximum, channel.Latest);
            }
            pendingCount = frequencyBands.Length;
            for (int i = 0; i < pendingCount; i++)
                pendingBands[i] = Normalize(frequencyBands[i], unit);
            pending = true;
            RequestFrame();
            return true;
        }
    }

    private static bool Finite(ReadOnlySpan<float> values)
    {
        foreach (float value in values)
            if (!float.IsFinite(value))
                return false;
        return true;
    }

    private static float Normalize(float value, AudioLevelUnit unit) =>
        unit == AudioLevelUnit.Normalized ? Math.Clamp(value, 0, 1) :
        value <= -96 ? 0 : value >= 0 ? 1 : MathF.Pow(10, value / 20);

    /// <summary>Gets or sets whether readings and elapsed display time are frozen. Defaults to false.</summary>
    [DefaultValue(false)]
    public bool Paused
    {
        get => paused;
        set
        {
            lock (gate)
            {
                if (paused == value || closed)
                    return;
                paused = value;
                UpdateActivity();
            }
        }
    }

    private static long Clock => AnimationScheduler.Default.ClockTime.Ticks;

    // While the timer owns the next frame, even a very fast producer cannot enqueue another drain.
    private void RequestFrame()
    {
        if (active && !scheduled)
        {
            operation = Dispatcher.UIThread.InvokeAsync(Drain, DispatcherPriority.Render);
            scheduled = true;
        }
    }

    private void CancelWork()
    {
        operation?.Abort();
        operation = null;
        wake?.Stop();
        scheduled = false;
        lastFrame = -1;
    }

    private void UpdateActivity()
    {
        lock (gate)
        {
            // ControlAdapter stays visible while its window is hidden. A standalone
            // SkiaControlSurface supplies a visible root without a WindowBase.
            active = !closed && !paused && Visible && FindWindow() is not { Visible: false };
            if (!active)
                CancelWork();
            else if (pending || notify || channels.Any(c => c.Peak > c.Current || c.Display != c.Current || c.Clipped))
                RequestFrame();
        }
    }

    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        UpdateActivity();
    }

    /// <inheritdoc/>
    protected override void OnParentChanged(EventArgs e)
    {
        base.OnParentChanged(e);
        UpdateActivity();
    }

    private void OnWake(object? sender, EventArgs e)
    {
        wake?.Stop();
        Drain();
    }

    private void Wait(double milliseconds)
    {
        scheduled = true;
        if (wake is null)
        {
            wake = new DispatcherTimer(DispatcherPriority.Render);
            wake.Tick += OnWake;
        }
        wake.Interval = TimeSpan.FromMilliseconds(Math.Max(1, Math.Ceiling(milliseconds)));
        wake.Start();
    }

    private void Drain()
    {
        long now = Clock;
        bool changed;
        lock (gate)
        {
            operation = null;
            scheduled = false;
            if (!active || !Visible)
                return;

            double interval = 1000d / RefreshRate;
            double elapsed = lastFrame < 0 ? 0 : (now - lastFrame) / (double)TimeSpan.TicksPerMillisecond;
            if (lastFrame >= 0 && elapsed < interval)
            {
                Wait(interval - elapsed);
                return;
            }

            lastFrame = now;
            changed = pending;
            if (pending)
            {
                BandCount = pendingCount;
                Array.Copy(pendingBands, bands, BandCount);
            }

            bool moving = false;
            bool immediate = AnimationScheduler.Default.Policy.ShouldCompleteImmediately;
            double after = pending ? Math.Clamp((now - received) / (double)TimeSpan.TicksPerMillisecond, 0, elapsed) : 0;
            foreach (var c in channels)
            {
                var before = (c.Display, c.Peak, c.Clipped);
                Advance(c, elapsed - after, after, immediate);
                changed |= before != (c.Display, c.Peak, c.Clipped);
                moving |= c.Display != c.Current || c.Peak > c.Current || (c.Clip > 0 && c.Current < ClipThreshold);
            }
            pending = false;
            if (moving)
                Wait(interval);
        }

        if (changed)
            Publish(now);
        else if (notify)
            SendNotification(now);
    }

    private void Integrate(Channel c, double elapsed)
    {
        int duration = c.Display < c.Current ? Attack : Release;
        double step = duration == 0 ? 1 : elapsed / duration;
        c.Display += Math.Clamp(c.Current - c.Display, -step, step);
        // Only the part of a frame beyond the hold boundary contributes to decay.
        double decay = Math.Max(0, elapsed - c.Hold);
        c.Hold = Math.Max(0, c.Hold - elapsed);
        c.Clip = Math.Max(0, c.Clip - elapsed);
        c.Peak = Math.Max(c.Current, c.Peak - decay / PeakDecay);
    }

    private void Advance(Channel c, double before, double after, bool immediate)
    {
        // Split the interval at receipt, so a cap-delayed frame does not add a
        // cadence-dependent extra frame to the attack or release.
        Integrate(c, before);
        if (pending)
        {
            c.Current = c.Latest;
            Integrate(c, after);
            if (c.Maximum >= c.Peak)
            {
                c.Peak = c.Maximum;
                c.Hold = PeakHold;
            }
            if (c.Maximum >= ClipThreshold)
                c.Clip = Math.Max(1, PeakHold);
            c.Maximum = 0;
        }
        // A steady high value stays flagged, but a display-only frame must never
        // renew the deadline. Only another supplied maximum starts a fresh hold.
        c.Clipped = c.Current >= ClipThreshold || c.Clip > 0;
        if (immediate || (c.Display < c.Current ? Attack : Release) == 0)
            c.Display = c.Current;
        if (immediate && c.Hold <= 0)
            c.Peak = c.Current;
    }

    private string FormatValue()
    {
        textBuffer.Clear();
        foreach (var c in channels)
        {
            if (textBuffer.Length > 0)
                textBuffer.Append(", ");
            textBuffer.Append(c.Name).Append(' ').Append((int)Math.Round(c.Current * 100)).Append('%');
            if (c.Clipped)
                textBuffer.Append(" CLIP");
        }
        if (ValueText is { } previous && textBuffer.Equals(previous.AsSpan()))
            return previous;
        return textBuffer.ToString();
    }

    private void Publish(long now)
    {
        string value = FormatValue();
        if (value != ValueText)
        {
            ValueText = value;
            notify = true;
        }
        Invalidate();
        SendNotification(now);
    }

    private void SendNotification(long now)
    {
        if (!notify || closed)
            return;
        if (lastNotification >= 0 && now - lastNotification < TimeSpan.TicksPerMillisecond * 250)
        {
            lock (gate)
                RequestFrame();
            return;
        }
        notify = false;
        lastNotification = now;
        NotifyAccessibilityClients(AccessibleEvents.ValueChange);
    }

    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        RenderManager.Render(this, e);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            lock (gate)
            {
                active = false;
                closed = true;
                CancelWork();
                if (wake is not null)
                    wake.Tick -= OnWake;
            }
        }
        base.Dispose(disposing);
    }
}
