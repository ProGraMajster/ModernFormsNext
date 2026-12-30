using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using ModernFormsNext.Accessibility;
using ModernFormsNext.DataBinding;
using SkiaSharp;

namespace ModernFormsNext;

/// <summary>Specifies whether a telemetry reading can be displayed.</summary>
public enum TelemetryState
{
    /// <summary>A valid reading, including zero.</summary>
    Available,
    /// <summary>No reading yet.</summary>
    Unknown,
    /// <summary>The source cannot supply a reading.</summary>
    Unavailable,
    /// <summary>The connection to the source was lost.</summary>
    Disconnected
}

/// <summary>Specifies how signal segments are drawn.</summary>
public enum SignalStyle
{
    /// <summary>Increasing bars.</summary>
    Bars,
    /// <summary>Concentric arcs.</summary>
    Arcs
}

/// <summary>Displays a passive percentage with independent availability and two inclusive band limits.</summary>
/// <remarks>
/// Set properties and raise bound source notifications on the UI thread. Assigning a reading
/// never changes <see cref="State"/>. Missing states retain the last reading but hide it and
/// its flags. Each changed input invalidates painting and raises its property event before
/// accessibility notifications. Nested changes publish only the latest accessible snapshot.
/// The indicator never polls a service, starts animation or takes keyboard focus.
/// </remarks>
/// <example><code>var power = new BatteryIndicator { Value = 42, ShowValue = true };</code></example>
public abstract class TelemetryIndicator : Control
{
    private double reading, low = 20, medium = 50;
    private int segments = 5, spacing = 2, stroke = 2;
    private TelemetryState state;
    private Orientation orientation;
    private bool showValue, highContrast, releasing;
    private SKColor? lowColor, mediumColor, highColor, outlineColor;
    private int revision;
    private (TelemetryState State, double Value, bool Low, bool Charging) published;

    /// <summary>Initializes nonselectable, pointer-transparent presentation without a service subscription.</summary>
    private protected TelemetryIndicator()
    {
        published = (state, reading, Low, IsCharging);
        TabStop = false;
        SetControlBehavior(ControlBehaviors.Selectable | ControlBehaviors.ReceivesMouseEvents, false);
    }

    /// <inheritdoc/>
    protected override Size DefaultSize => new(100, 32);

    /// <summary>Gets or sets a finite percentage. Values clamp to 0–100 before comparison.</summary>
    /// <value>Zero by default. A retained reading while the source is missing.</value>
    /// <exception cref="ArgumentOutOfRangeException">The input is infinite or NaN.</exception>
    [DefaultValue(0d), Bindable(true)]
    public double Value
    {
        get => reading;
        set => UpdateReading(ref reading, double.IsFinite(value) ? Math.Clamp(value, 0, 100)
            : throw new ArgumentOutOfRangeException(nameof(value)), ValueChanged);
    }

    /// <summary>Occurs once after the clamped reading changes, including while hidden.</summary>
    public event EventHandler? ValueChanged;

    /// <summary>Gets or sets availability independently of the retained reading. Defaults to available.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The state is undefined.</exception>
    [DefaultValue(TelemetryState.Available), Bindable(true)]
    public TelemetryState State
    {
        get => state;
        set => UpdateReading(ref state, Valid(value), StateChanged);
    }

    /// <summary>Occurs once after availability changes.</summary>
    public event EventHandler? StateChanged;

    /// <summary>Gets or sets the inclusive low limit, initially 20 percent.</summary>
    /// <remarks>To move both limits above the current middle limit, raise <see cref="MediumThreshold"/>
    /// first. An incompatible assignment leaves both limits unchanged. Clear this Designer field
    /// to restore 20 when the current middle limit permits it.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The limit is nonfinite or outside [0, MediumThreshold].</exception>
    [DefaultValue(20d)]
    public double LowThreshold
    {
        get => low;
        set => UpdateReading(ref low, value >= 0 && value <= medium ? value
            : throw new ArgumentOutOfRangeException(nameof(value)), LowThresholdChanged);
    }

    /// <summary>Occurs when the low limit changes, even if the reading stays in the same band.</summary>
    public event EventHandler? LowThresholdChanged;

    /// <summary>Gets or sets the inclusive middle limit, initially 50 percent. The low band wins ties.</summary>
    /// <remarks>To move both limits below the current low limit, lower <see cref="LowThreshold"/>
    /// first. Clear this Designer field to restore 50 when the current low limit permits it.
    /// Generated initialization and preview apply each authored limit once in a valid order.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The limit is nonfinite or outside [LowThreshold, 100].</exception>
    [DefaultValue(50d)]
    public double MediumThreshold
    {
        get => medium;
        set => UpdateReading(ref medium, value >= low && value <= 100 ? value
            : throw new ArgumentOutOfRangeException(nameof(value)), MediumThresholdChanged);
    }

    /// <summary>Occurs once after the middle limit changes.</summary>
    public event EventHandler? MediumThresholdChanged;

    /// <summary>Gets or sets the number of equal percentage steps, initially five.</summary>
    /// <remarks>Compact graphics limit the displayed count to one step per eight device pixels for bars or four for other graphics
    /// of drawing extent, with a minimum of one. This does not change the stored percentage.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The count is outside 1–32.</exception>
    [DefaultValue(5)]
    public int SegmentCount { get => segments; set => SetVisual(ref segments, Metric(value, 1)); }

    /// <summary>Gets or sets the preferred gap in logical pixels, initially two. Compact layouts reduce gaps.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The gap is outside 0–32.</exception>
    [DefaultValue(2)]
    public int Spacing { get => spacing; set => SetVisual(ref spacing, Metric(value, 0)); }

    /// <summary>Gets or sets the preferred stroke in logical pixels, initially two. Clamped to fit at paint time.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The width is outside 1–32.</exception>
    [DefaultValue(2)]
    public int StrokeWidth { get => stroke; set => SetVisual(ref stroke, Metric(value, 1)); }

    /// <summary>Gets or sets horizontal (default) or counterclockwise vertical drawing. Text stays upright.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The orientation is undefined.</exception>
    [DefaultValue(Orientation.Horizontal)]
    public Orientation Orientation { get => orientation; set => SetVisual(ref orientation, Valid(value)); }

    /// <summary>Gets or sets whether to reserve room for current-culture percentage or state text when it fits. Initially false.</summary>
    [DefaultValue(false)]
    public bool ShowValue { get => showValue; set => SetVisual(ref showValue, value); }

    /// <summary>Gets or sets whether to use the theme foreground for all ink, ignoring color overrides. Initially false.</summary>
    [DefaultValue(false)]
    public bool HighContrast { get => highContrast; set => SetVisual(ref highContrast, value); }

    /// <summary>Gets or sets the low band ink. Null follows the theme warning color.</summary>
    [DefaultValue(null)]
    public SKColor? LowColor { get => lowColor; set => SetVisual(ref lowColor, value); }

    /// <summary>Gets or sets the middle band ink. Null follows the theme accent.</summary>
    [DefaultValue(null)]
    public SKColor? MediumColor { get => mediumColor; set => SetVisual(ref mediumColor, value); }

    /// <summary>Gets or sets the high band ink. Null follows the secondary theme accent.</summary>
    [DefaultValue(null)]
    public SKColor? HighColor { get => highColor; set => SetVisual(ref highColor, value); }

    /// <summary>Gets or sets outline, marker and text ink. Null follows the theme foreground.</summary>
    [DefaultValue(null)]
    public SKColor? OutlineColor { get => outlineColor; set => SetVisual(ref outlineColor, value); }

    /// <summary>Clears all four local ink overrides without changing readings, thresholds or bindings.</summary>
    public void ResetColors() => LowColor = MediumColor = HighColor = OutlineColor = null;

    private static int Metric(int value, int minimum) => value >= minimum && value <= 32
        ? value : throw new ArgumentOutOfRangeException(nameof(value));

    private protected static T Valid<T>(T value) where T : struct, Enum =>
        Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(value));

    private protected void SetVisual<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Invalidate();
    }

    internal bool Low => this is BatteryIndicator battery && (battery.LowBattery || reading <= low);
    internal bool IsCharging => this is BatteryIndicator { Charging: true };
    internal string DisplayValue => state == TelemetryState.Available
        ? (reading / 100).ToString("P0", CultureInfo.CurrentCulture) : state.ToString();

    private protected void UpdateReading<T>(ref T field, T value, EventHandler? changed)
    {
        if (releasing || IsDisposed || EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        int version = ++revision;
        Invalidate();
        changed?.Invoke(this, EventArgs.Empty);
        if (version != revision || releasing || IsDisposed) return;
        bool available = state == TelemetryState.Available;
        var next = (state, Value: available ? reading : 0, Low: available && Low, Charging: available && IsCharging);
        if (next == published) return;
        bool stateChange = state != published.State || next.Low != published.Low || next.Charging != published.Charging;
        bool availabilityChange = available != (published.State == TelemetryState.Available);
        bool numberChange = available && (availabilityChange || reading != published.Value);
        published = next;
        // The description can change without a numeric change. Never signal a spurious
        // range value for a charging transition or substitute zero for a missing reading.
        NotifyAccessibilityClients(AccessibleEvents.ValueChange);
        if (availabilityChange && version == revision && !IsDisposed)
            NotifyAccessibilityClients(AccessibleEvents.RangeAvailabilityChanged);
        if (numberChange && version == revision && !IsDisposed)
            NotifyAccessibilityClients(AccessibleEvents.RangeValueChanged);
        if (stateChange && version == revision && !IsDisposed)
            NotifyAccessibilityClients(AccessibleEvents.StateChange);
    }

    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Renderers.TelemetryRenderer.Draw(this, e);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !releasing)
        {
            releasing = true;
            try { if (Binding.IsSupported) DataBindings.Clear(); }
            finally { base.Dispose(true); }
        }
        else if (!disposing) base.Dispose(false);
    }

    /// <inheritdoc/>
    protected override AccessibleObject CreateAccessibilityInstance() => new IndicatorObject(this);

    private sealed class IndicatorObject(TelemetryIndicator owner) : ControlAccessibleObject(owner)
    {
        private TelemetryIndicator? Source => Owner is TelemetryIndicator { IsDisposed: false } c ? c : null;
        public override AccessibleControlType ControlType => AccessibleControlType.ProgressBar;
        public override AccessibleRole Role => AccessibleRole.ProgressBar;
        public override AccessibleStates State => base.State | AccessibleStates.ReadOnly;
        public override AccessibleActions SupportedActions => AccessibleActions.None;
        public override bool PerformAction(AccessibleActions action, object? parameter = null) => false;
        public override string? Name
        {
            get => Source is { } c ? c.AccessibleName ?? (string.IsNullOrEmpty(c.Text)
                ? c is BatteryIndicator ? "Battery" : "Signal" : c.Text) : null;
            set => base.Name = value;
        }
        public override string? Value
        {
            get => Source is not { } c ? null : c.State != TelemetryState.Available ? c.DisplayValue
                : c.DisplayValue + (c.Low ? ", low battery" : "") + (c.IsCharging ? ", charging" : "");
            set { }
        }
        public override AccessibleRangeValue? RangeValue => Source is { State: TelemetryState.Available } c
            ? new(c.Value, 0, 100, 0, 0, true) : null;
    }
}

/// <summary>Displays a segmented battery with independent low and charging markers.</summary>
public sealed class BatteryIndicator : TelemetryIndicator
{
    private bool charging, lowBattery;

    /// <summary>Creates a passive, empty battery with both explicit flags clear.</summary>
    public BatteryIndicator() { }

    /// <summary>Gets or sets the source charging flag. Initially false. Hidden while missing.</summary>
    [DefaultValue(false), Bindable(true)]
    public bool Charging { get => charging; set => UpdateReading(ref charging, value, ChargingChanged); }

    /// <summary>Occurs once after the charging flag changes.</summary>
    public event EventHandler? ChargingChanged;

    /// <summary>Gets or sets an explicit low warning, initially false. The low band also triggers a warning.</summary>
    [DefaultValue(false), Bindable(true)]
    public bool LowBattery { get => lowBattery; set => UpdateReading(ref lowBattery, value, LowBatteryChanged); }

    /// <summary>Occurs after the explicit flag changes. Threshold crossings do not set this flag.</summary>
    public event EventHandler? LowBatteryChanged;
}

/// <summary>Displays a connection level as increasing bars or concentric arcs.</summary>
public sealed class SignalIndicator : TelemetryIndicator
{
    private SignalStyle presentation;

    /// <summary>Creates a passive zero signal with five bars.</summary>
    public SignalIndicator() { }

    /// <summary>Gets or sets the signal presentation. Defaults to bars.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The presentation is undefined.</exception>
    [DefaultValue(SignalStyle.Bars)]
    public SignalStyle Presentation { get => presentation; set => SetVisual(ref presentation, Valid(value)); }
}
