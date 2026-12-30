using ModernFormsNext.Accessibility;
using System.ComponentModel;
using System.Globalization;

namespace ModernFormsNext;

/// <summary>Displays a monotonic interval or the time left until an absolute instant.</summary>
/// <remarks>UI thread only. Positive fractions round up to the next displayed unit.
/// Hidden runs keep their time origin and publish completion when next presented.
/// An interval includes sleep to the extent that the provider's timestamp advances during sleep.</remarks>
/// <example><code>
/// var timer = new CountdownView { ShowSeconds = true };
/// timer.Completed += (_, _) => timer.Stop();
/// timer.Start(TimeSpan.FromMinutes(5));
/// </code></example>
public sealed class CountdownView : TimeDisplayView
{
    private TimeSpan duration, remaining, beforePause;
    private DateTimeOffset? deadline;
    private long origin, run;
    private bool showDays, pending;
    private string dayLabel = "";

    /// <summary>Creates an idle display at zero using the system time provider.</summary>
    public CountdownView() : this(TimeProvider.System) { }

    /// <summary>Creates an idle display with a borrowed time source.</summary>
    /// <param name="source">Supplies monotonic timestamps and UTC instants.</param>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    public CountdownView(TimeProvider source) : base(source) => UpdateDisplay();

    /// <summary>Gets or sets whether to prefix days and wrap hours at 24. The default shows total hours.</summary>
    [DefaultValue(false)]
    public bool ShowDays
    {
        get => showDays;
        set { if (showDays != value) { showDays = value; UpdateDisplay(); } }
    }

    /// <summary>Gets or sets the suffix after days. Null resets to empty.</summary>
    [DefaultValue("")]
    public string DayLabel
    {
        get => dayLabel;
        set { dayLabel = value ?? ""; UpdateDisplay(); }
    }

    /// <summary>Gets the exact last sampled nonnegative duration before display rounding.</summary>
    [Browsable(false)]
    public TimeSpan Remaining => remaining;

    /// <summary>Gets whether the run is advancing, including while hidden.</summary>
    [Browsable(false)]
    public bool IsRunning { get; private set; }

    /// <summary>Gets whether the displayed duration is frozen by <see cref="Pause"/>.</summary>
    [Browsable(false)]
    public bool IsPaused { get; private set; }

    /// <summary>Occurs once per elapsed run after zero is displayed and scheduling stops.</summary>
    /// <remarks>May run synchronously. A replacement run, cancellation or disposal from
    /// DisplayChanged suppresses the superseded completion. A handler may start another run.</remarks>
    public event EventHandler? Completed;

    /// <summary>Replaces any run with a monotonic interval. Zero completes on presentation.</summary>
    /// <param name="interval">Nonnegative duration, independent of wall-clock corrections.</param>
    /// <exception cref="ArgumentOutOfRangeException">The interval is negative.</exception>
    public void Start(TimeSpan interval)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(interval, TimeSpan.Zero);
        if (Unavailable) return;
        long operation = Revision;
        long stamp = Source.GetTimestamp();
        if (!IsCurrent(operation)) return;
        duration = beforePause = remaining = interval;
        deadline = null;
        origin = stamp;
        Begin();
    }

    /// <summary>Replaces any run with an absolute deadline. A past deadline completes on presentation.</summary>
    /// <param name="target">The instant, including its UTC offset.</param>
    public void StartUntil(DateTimeOffset target)
    {
        if (Unavailable) return;
        deadline = target;
        remaining = TimeSpan.Zero;
        Begin();
    }

    private void Begin()
    {
        run++;
        pending = IsPaused = false;
        IsRunning = true;
        UpdateDisplay();
    }

    /// <summary>Runs the original interval again or resamples the same deadline. Before first start this starts zero.</summary>
    public void Restart()
    {
        if (deadline is { } target) StartUntil(target);
        else Start(duration);
    }

    /// <summary>Freezes the current sample. An already elapsed run completes when presented.</summary>
    public void Pause()
    {
        if (!IsRunning || Unavailable) return;
        long operation = Revision;
        Sample(operation);
        if (!IsCurrent(operation)) return;
        if (IsRunning)
        {
            beforePause = remaining;
            IsPaused = true;
            IsRunning = false;
        }
        UpdateDisplay();
    }

    /// <summary>Continues a paused interval excluding paused time, or recomputes the unchanged absolute deadline.</summary>
    public void Resume()
    {
        if (!IsPaused || Unavailable) return;
        if (deadline is null)
        {
            long operation = Revision;
            long stamp = Source.GetTimestamp();
            if (!IsCurrent(operation)) return;
            origin = stamp;
        }
        Begin();
    }

    /// <summary>Cancels completion and resets the display to zero. Retains the target for restart.</summary>
    public void Stop()
    {
        run++;
        IsRunning = IsPaused = pending = false;
        remaining = TimeSpan.Zero;
        UpdateDisplay();
    }

    internal override bool NeedsTime => IsRunning;

    internal override long Sample(long operation)
    {
        TimeSpan next;
        if (deadline is { } target)
            next = target - Source.GetUtcNow();
        else
        {
            // Widen before subtraction and conversion. GetElapsedTime uses floating point,
            // which loses the last tick near TimeSpan.MaxValue.
            long stamp = Source.GetTimestamp();
            if (!IsCurrent(operation)) return 0;
            Int128 delta = (Int128)stamp - origin;
            Int128 ticks = Int128.Max(0, delta) * TimeSpan.TicksPerSecond / Source.TimestampFrequency;
            next = ticks >= beforePause.Ticks ? TimeSpan.Zero : beforePause - TimeSpan.FromTicks((long)ticks);
        }
        if (!IsCurrent(operation)) return 0;
        remaining = next;
        if (remaining <= TimeSpan.Zero)
        {
            remaining = TimeSpan.Zero;
            IsRunning = false;
            pending = true;
            return 0;
        }
        return (remaining.Ticks - 1) % Precision + 1;
    }

    internal override void PublishCompletion()
    {
        if (!pending) return;
        pending = false;
        long completedRun = run;
        Completed?.Invoke(this, EventArgs.Empty);
        // A handler may already have reset the display or started a new run.
        if (run == completedRun && AnnounceCompletion && !Unavailable && Visible)
            NotifyAccessibilityClients(AccessibleEvents.ValueChange);
    }

    /// <summary>Gets or sets whether to send one accessibility value notification at completion. Default is silent.</summary>
    [DefaultValue(false)]
    public bool AnnounceCompletion { get; set; }

    internal override string[] Format(CultureInfo culture)
    {
        long seconds = remaining == TimeSpan.Zero ? 0 :
            ((remaining.Ticks - 1) / Precision + 1) * (Precision / TimeSpan.TicksPerSecond);
        long hours = seconds / 3600;
        return FormatParts(culture, showDays ? hours % 24 : hours, seconds / 60 % 60, seconds % 60,
            showDays ? hours / 24 : null, dayLabel);
    }
}
