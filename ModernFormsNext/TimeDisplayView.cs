using System.ComponentModel;
using System.Globalization;
using ModernFormsNext.Accessibility;
using ModernFormsNext.WindowKit;
using ModernFormsNext.WindowKit.Backend;
using ModernFormsNext.WindowKit.Backend.Lifecycle;
using ModernFormsNext.WindowKit.Platform;
using ModernFormsNext.WindowKit.Threading;

namespace ModernFormsNext;

/// <summary>Provides formatting, presentation and UI-thread scheduling for read-only time displays.</summary>
/// <remarks>Use <see cref="ClockView"/> or <see cref="CountdownView"/>. Configure on the UI thread.
/// The control owns its timer and animation, never the provider. DisplayText replaces editable
/// text. Changes invalidate the fixed bounds without resizing the parent.</remarks>
public abstract partial class TimeDisplayView : Control
{
    private readonly List<Control> ancestors = [];
    private WindowBase? window;
    private ApplicationLifecycle? lifecycle;
    private IPlatformSettings? settings;
    private Timer? timer;
    private bool retired, seconds;
    private long revision;
    private CultureInfo? culture;
    private string? separator;
    private string hourLabel = "", minuteLabel = "", secondLabel = "";

    private protected TimeDisplayView(TimeProvider source)
    {
        Source = source ?? throw new ArgumentNullException(nameof(source));
        SetControlBehavior(ControlBehaviors.Selectable, false);
        TabStop = false;
        AccessibleRole = AccessibleRole.StaticText;
        AccessibleControlType = AccessibleControlType.Text;
    }

    internal TimeProvider Source { get; }
    internal long Precision => seconds ? TimeSpan.TicksPerSecond : TimeSpan.TicksPerMinute;
    internal bool HasTimer => timer is not null;
    internal bool Scheduled => timer?.Enabled == true;
    internal bool Unavailable => retired || IsDisposed || Disposing || DesignMode ||
        FindWindow()?.Site?.DesignMode == true || ancestors.Exists(c => c.Site?.DesignMode == true);
    internal abstract bool NeedsTime { get; }
    // Provider calls are application callbacks. A nested command, host transition or
    // disposal changes revision, giving that operation exclusive ownership of state.
    internal long Revision => revision;
    internal bool IsCurrent(long operation) => revision == operation && !Unavailable && revision == operation;
    internal abstract long Sample(long operation);
    private string[] runs = [];
    internal abstract string[] Format(CultureInfo format);
    internal virtual void PublishCompletion() { }

    /// <inheritdoc/>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public override ISite? Site
    {
        get => base.Site;
        set
        {
            base.Site = value;
            if (value?.DesignMode == true || Parent is not null) UpdateDisplay();
        }
    }

    /// <summary>Gets the exact formatted text used by all presentations and the accessible value.</summary>
    [Browsable(false)]
    public string DisplayText { get; private set; } = "";

    /// <summary>Occurs only when the formatted value changes, before countdown completion.</summary>
    public event EventHandler? DisplayChanged;

    /// <summary>Gets or sets the formatting culture. Null follows the current UI thread's culture.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public CultureInfo? Culture
    {
        get => culture;
        set { culture = value; UpdateDisplay(); }
    }

    /// <summary>Gets or sets whether to display and schedule seconds. The default is minute precision.</summary>
    [DefaultValue(false)]
    public bool ShowSeconds
    {
        get => seconds;
        set { if (seconds != value) { seconds = value; UpdateDisplay(); } }
    }

    /// <summary>Gets or sets the literal separator. Null follows the culture. Empty removes separators.</summary>
    [DefaultValue(null)]
    public string? Separator
    {
        get => separator;
        set { separator = value; UpdateDisplay(); }
    }

    /// <summary>Gets or sets the literal hour suffix. Null resets to empty.</summary>
    [DefaultValue("")]
    public string HourLabel
    {
        get => hourLabel;
        set { hourLabel = value ?? ""; UpdateDisplay(); }
    }

    /// <summary>Gets or sets the literal minute suffix. Null resets to empty.</summary>
    [DefaultValue("")]
    public string MinuteLabel
    {
        get => minuteLabel;
        set { minuteLabel = value ?? ""; UpdateDisplay(); }
    }

    /// <summary>Gets or sets the literal second suffix. Null resets to empty.</summary>
    [DefaultValue("")]
    public string SecondLabel
    {
        get => secondLabel;
        set { secondLabel = value ?? ""; UpdateDisplay(); }
    }

    internal string Joiner(CultureInfo format) => separator ?? format.DateTimeFormat.TimeSeparator;

    // Even indices are literals and odd indices are numeric fields. Keeping this
    // boundary through paint also avoids parsing translated suffixes back into digits.
    internal string[] FormatParts(CultureInfo format, long hours, long minutes, long secs,
        long? days = null, string dayLabel = "")
    {
        string join = Joiner(format);
        string[] parts = new string[5 + (seconds ? 2 : 0) + (days.HasValue ? 2 : 0)];
        int i = 0;
        parts[i++] = "";
        if (days.HasValue)
        {
            parts[i++] = days.Value.ToString("D2", format);
            parts[i++] = dayLabel + join;
        }
        parts[i++] = hours.ToString("D2", format);
        parts[i++] = hourLabel + join;
        parts[i++] = minutes.ToString("D2", format);
        if (seconds)
        {
            parts[i++] = minuteLabel + join;
            parts[i++] = secs.ToString("D2", format);
        }
        parts[i] = seconds ? secondLabel : minuteLabel;
        return parts;
    }

    /// <summary>Rechecks the source immediately when presented, for example after a system time correction.</summary>
    /// <remarks>Provider or display observer exceptions propagate. After a failed refresh scheduling
    /// stops until the next explicit refresh, configuration change or presentation transition.
    /// A terminal display observer failure leaves completion pending for that recovery.</remarks>
    public void RefreshTime() => UpdateDisplay();

    internal void UpdateDisplay(bool animate = false)
    {
        if (retired || IsDisposed || Disposing) return;
        long operation = ++revision;
        timer?.Stop();
        try { RefreshCore(operation, animate); }
        catch
        {
            // Do not stop a replacement run started by the failing callback.
            if (operation == revision)
            {
                ReleaseTimer();
                Settle();
            }
            throw;
        }
    }

    private void RefreshCore(long operation, bool animate)
    {
        bool active = Presented();
        if (operation != revision) return;
        if (!active || !animate) Settle();
        if (operation != revision) return;
        long delay = active && NeedsTime ? Sample(operation) : 0;
        if (operation != revision) return;
        var parts = Format(culture ?? CultureInfo.CurrentCulture);
        string text = string.Concat(parts);
        // Bound shaping work independently of the complete semantic value. Avoid
        // splitting a surrogate pair at the visual limit.
        for (int i = 0; i < parts.Length; i += 2)
            if (parts[i].Length > 1024)
                parts[i] = parts[i][..(char.IsHighSurrogate(parts[i][1023]) ? 1023 : 1024)];
        if (operation != revision) return;
        if (delay > 0)
        {
            if (timer is null)
            {
                timer = new Timer();
                timer.Tick += Tick;
            }
            timer.Interval = (int)((delay - 1) / TimeSpan.TicksPerMillisecond + 1);
            timer.Start();
        }
        bool changed = DisplayText != text;
        if (changed || !runs.AsSpan().SequenceEqual(parts))
        {
            var old = runs;
            runs = parts;
            DisplayText = text;
            if (active && animate) Flip(old, operation);
            if (operation != revision) return;
            Invalidate();
            if (changed && operation == revision) DisplayChanged?.Invoke(this, EventArgs.Empty);
        }
        // Reentrant cancellation, restart, reparent and disposal own the new state.
        if (active && operation == revision) PublishCompletion();
    }

    private void Tick(object? sender, EventArgs e) => UpdateDisplay(animate: true);

    private void ReleaseTimer()
    {
        // An aborted dispatcher operation may outlive its queued slot. Dispose
        // the component to break the callback chain before exposing failure.
        timer?.Dispose();
        timer = null;
    }

    private bool Presented()
    {
        bool mounted = !Unavailable && Visible && (window is not null
            ? window.shown && window.Visible && !window.InputBindingsClosed && !window.IsBackendClosed
            : ancestors.Count > 0 && ancestors[^1].IsCommandRoutingRoot && ancestors[^1].IsFocusRootAvailable);
        if (!mounted)
        {
            ReleaseTimer();
            ReleaseServices();
            return false;
        }
        if (lifecycle is null)
        {
            lifecycle = Application.Lifecycle;
            lifecycle.LifecycleChanged += LifecycleChanged;
            settings = AvaloniaGlobals.GetService<IPlatformSettings>();
            if (settings is not null) settings.ColorValuesChanged += ColorsChanged;
        }
        var state = lifecycle.Snapshot;
        return state.State is not (PlatformApplicationLifecycleState.Background or PlatformApplicationLifecycleState.NoHost)
            && state.Phase is not (PlatformApplicationPhase.Suspended or PlatformApplicationPhase.Exiting or PlatformApplicationPhase.Exited);
    }

    private void LifecycleChanged(object? sender, PlatformApplicationLifecycleEventArgs e)
    {
        if (ReferenceEquals(sender, lifecycle)) UpdateDisplay();
    }

    private void ColorsChanged(object? sender, PlatformColorValues e)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => ColorsChanged(sender, e));
            return;
        }
        if (retired || settings is null || !ReferenceEquals(settings, sender)) return;
        Settle();
        Invalidate();
    }

    private void ReleaseServices()
    {
        if (lifecycle is not null) lifecycle.LifecycleChanged -= LifecycleChanged;
        if (settings is not null) settings.ColorValuesChanged -= ColorsChanged;
        lifecycle = null;
        settings = null;
    }

    private void Unbind()
    {
        foreach (var ancestor in ancestors) ancestor.NativePresentationChanged -= TreeChanged;
        ancestors.Clear();
        if (window is null) return;
        window.Shown -= HostChanged;
        window.VisibleChanged -= HostChanged;
        window.Closed -= HostChanged;
        window = null;
    }

    private void HostChanged(object? sender, EventArgs e) => UpdateDisplay();

    private void TreeChanged(object? sender, EventArgs e)
    {
        if (retired) return;
        // An entire subtree can move between hosts without a visibility transition.
        int index = 0;
        var current = Parent;
        while (current is not null && index < ancestors.Count && ReferenceEquals(current, ancestors[index]))
        {
            current = current.Parent;
            index++;
        }
        if (current is null && index == ancestors.Count && ReferenceEquals(window, FindWindow()))
        {
            if (!Visible || NeedsTime != Scheduled) UpdateDisplay();
            return;
        }
        Unbind();
        for (var parent = Parent; parent is not null; parent = parent.Parent)
        {
            ancestors.Add(parent);
            parent.NativePresentationChanged += TreeChanged;
        }
        window = FindWindow();
        if (window is not null)
        {
            window.Shown += HostChanged;
            window.VisibleChanged += HostChanged;
            window.Closed += HostChanged;
        }
        UpdateDisplay();
    }

    /// <inheritdoc/>
    protected override void OnParentChanged(EventArgs e)
    {
        TreeChanged(this, e);
        base.OnParentChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e)
    {
        UpdateDisplay();
        base.OnVisibleChanged(e);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !retired)
        {
            retired = true;
            revision++;
            ReleaseTimer();
            Unbind();
            ReleaseServices();
            Settle();
        }
        base.Dispose(disposing);
    }

    /// <inheritdoc/>
    protected override AccessibleObject CreateAccessibilityInstance() => new TimeAccessibleObject(this);

    private sealed class TimeAccessibleObject(TimeDisplayView view) : ControlAccessibleObject(view)
    {
        public override string? Value
        {
            get => view.DisplayText;
            set => throw new InvalidOperationException("Time displays are read-only.");
        }
        public override string? Name
        {
            get => view.AccessibleName ?? view.DisplayText;
            set => base.Name = value;
        }
        public override AccessibleStates State => base.State | AccessibleStates.ReadOnly;
    }
}
