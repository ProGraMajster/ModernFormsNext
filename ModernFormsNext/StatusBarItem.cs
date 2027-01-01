using System.ComponentModel;
using System.Windows.Input;
using ModernFormsNext.DataBinding;
using SkiaSharp;

namespace ModernFormsNext;

/// <summary>Places a group in logical reading order within a status bar.</summary>
public enum StatusBarAlignment
{
    /// <summary>Leading edge (right in RTL).</summary>
    Start,
    /// <summary>Centered in the available strip, constrained by both edge groups.</summary>
    Center,
    /// <summary>Trailing edge, before any overflow button.</summary>
    End
}

/// <summary>One independently mutable section of a <see cref="StatusBar"/>.</summary>
/// <remarks>
/// Use on the UI thread. The bar owns attached items. Removal detaches and permits reuse.
/// Commands, targets, parameters and bitmaps are borrowed. An item with neither a command
/// nor a Click subscriber is read-only. Separators always ignore actions.
/// </remarks>
/// <example><code>bar.Items.Add(new StatusBarItem("state") { Text = "Ready", Priority = 10 });</code></example>
public sealed class StatusBarItem : IDisposable, ICommandBindingTargetProvider
{
    private string text = "", toolTipText = "";
    private bool visible = true, enabled = true, available = true, separator, stretch;
    private int minimumWidth = 32, width = 80, maximumWidth = 4096, priority;
    private StatusBarAlignment alignment;
    private SKBitmap? image;
    private ProgressBar? progress;
    private CommandSource? source;
    private EventHandler? click;
    private Func<bool>? activationGuard;
    internal StatusBar? Owner { get; private set; }
    internal object Attachment { get; private set; } = new();
    internal bool Disposed { get; private set; }
    internal bool Actionable => !Separator && (Command != null || click != null);
    internal bool EffectiveEnabled => enabled && available && Owner is { Enabled: true, Visible: true } && Visible && !Disposed;
    internal ProgressBar? Indicator => progress;

    // Only the bar can create the synthetic overflow button.
    internal StatusBarItem() => Id = "More";

    /// <summary>Creates a detached, visible, enabled start section.</summary>
    /// <param name="id">Nonblank, case-sensitive key unique within one bar.</param>
    /// <exception cref="ArgumentException">The key is null, empty, whitespace or the reserved automation ID "More".</exception>
    public StatusBarItem(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (id == "More") throw new ArgumentException("More is reserved for the overflow button.", nameof(id));
        Id = id;
    }

    /// <summary>Gets the immutable key, also used as the logical automation ID.</summary>
    public string Id { get; }

    /// <summary>Gets or sets the single-line caption. Null is treated as empty.</summary>
    public string Text { get => text; set => Set(ref text, value ?? "", change: Accessibility.AccessibleEvents.NameChange); }

    /// <summary>Gets or sets optional hover help. Empty or null suppresses it.</summary>
    public string ToolTipText { get => toolTipText; set => Set(ref toolTipText, value ?? "", change: Accessibility.AccessibleEvents.HelpChange); }

    /// <summary>Gets or sets a borrowed leading bitmap. Null omits it. Assign in code.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public SKBitmap? Image { get => image; set => Set(ref image, value); }

    /// <summary>Gets or sets local availability, initially true. Commands and the bar can further restrict it.</summary>
    public bool Enabled { get => enabled; set => Set(ref enabled, value); }

    /// <summary>Gets or sets participation in layout and overflow, initially true.</summary>
    public bool Visible { get => visible; set => Set(ref visible, value, true); }

    /// <summary>Gets or sets whether to draw a noninteractive divider instead of content. Defaults to false.</summary>
    public bool Separator { get => separator; set => Set(ref separator, value, true); }

    /// <summary>Gets or sets logical grouping, initially <see cref="StatusBarAlignment.Start"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is undefined.</exception>
    public StatusBarAlignment Alignment
    {
        get => alignment;
        set {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            Set(ref alignment, value, true);
        }
    }

    /// <summary>Gets or sets signed display priority. Higher values survive first, ties favor earlier entries. Default zero.</summary>
    public int Priority { get => priority; set => Set(ref priority, value, true); }

    /// <summary>Gets or sets whether to share spare space after preferred widths. Defaults to false.</summary>
    public bool Stretch { get => stretch; set => Set(ref stretch, value, true); }

    /// <summary>Gets or sets the minimum in logical pixels (1–65535, default 32). Raises the maximum if needed.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Outside the supported range.</exception>
    public int MinimumWidth
    {
        get => minimumWidth;
        set {
            ValidateWidth(value);
            maximumWidth = Math.Max(maximumWidth, value);
            Set(ref minimumWidth, value, true);
        }
    }

    /// <summary>Gets or sets preferred logical pixels (1–65535, default 80), clamped during layout.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Outside the supported range.</exception>
    public int Width { get => width; set { ValidateWidth(value); Set(ref width, value, true); } }

    /// <summary>Gets or sets the stretch limit in logical pixels (1–65535, default 4096). Lowers the minimum if needed.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Outside the supported range.</exception>
    public int MaximumWidth
    {
        get => maximumWidth;
        set {
            ValidateWidth(value);
            minimumWidth = Math.Min(minimumWidth, value);
            Set(ref maximumWidth, value, true);
        }
    }

    /// <summary>Gets or sets a determinate percentage, 0–100. Null (default) removes the progress strip.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The percentage falls outside 0–100.</exception>
    public int? Progress
    {
        get => progress?.Value;
        set {
            Verify();
            if (value is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(value));
            if (Progress == value) return;
            if (value.HasValue) (progress ??= new ProgressBar()).Value = value.Value;
            else { progress?.Dispose(); progress = null; }
            Owner?.Changed(this, false, Accessibility.AccessibleEvents.ValueChange);
        }
    }

    /// <summary>Gets or sets a runtime command. Null (default) allows event-only activation.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ICommand? Command
    {
        get => source?.Command;
        set { Verify(); (source ??= new(this)).Command = value; Owner?.Changed(this, false); }
    }

    /// <summary>Gets or sets the nullable runtime parameter passed to the current command.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public object? CommandParameter
    {
        get => source?.Parameter;
        set { Verify(); (source ??= new(this)).Parameter = value; }
    }

    /// <summary>Gets or sets the routed target in the bar's tree. Null defaults to the bar.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Control? CommandTarget
    {
        get => source?.Target;
        set { Verify(); (source ??= new(this)).Target = value; }
    }

    /// <summary>Raised after availability checks and before rechecking and executing the current command.</summary>
    public event EventHandler? Click
    {
        add { Verify(); click += value; Owner?.Changed(this, false); }
        remove { click -= value; Owner?.Changed(this, false); }
    }

    bool ICommandBindingTargetProvider.Enabled => EffectiveEnabled && Actionable && (activationGuard?.Invoke() ?? true);
    bool ICommandBindingTargetProvider.IsCommandSourceDisposed => Disposed;
    bool ICommandBindingTargetProvider.IsCommandSourceActive => Owner != null && CommandRouting.IsSourceActive(Owner);
    Control? ICommandBindingTargetProvider.CommandSourceControl => Owner;
    void ICommandBindingTargetProvider.SetCommandEnabled(bool value) => Set(ref available, value);

    private void Verify() => ObjectDisposedException.ThrowIf(Disposed, this);
    private void ValidateWidth(int value)
    {
        Verify();
        ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 65535);
    }

    private void Set<T>(ref T field, T value, bool layout = false, Accessibility.AccessibleEvents change = Accessibility.AccessibleEvents.StateChange)
    {
        Verify();
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Owner?.Changed(this, layout, change);
    }

    internal void Attach(StatusBar? bar)
    {
        Owner = bar;
        Attachment = new();
    }

    internal void Refresh() => source?.RefreshOwner();

    internal bool Activate(Func<bool> current)
    {
        if (activationGuard != null || !Actionable || !enabled || !current()) return false;
        // CommandSource rechecks Enabled after the final CanExecute. That predicate may
        // synchronously retire the logical action without replacing the binding itself.
        activationGuard = current;
        try {
            if (source?.CanExecute() == false || !EffectiveEnabled || !Actionable || !current()) return false;
            click?.Invoke(this, EventArgs.Empty);
            if (current() && EffectiveEnabled && Actionable) source?.Execute();
            return true;
        } finally { activationGuard = null; }
    }

    /// <summary>Removes this item and releases its subscriptions and internal progress control. Idempotent.</summary>
    public void Dispose()
    {
        if (Disposed) return;
        Disposed = true;
        StatusBarFailures failures = default;
        if (Owner != null) failures.Run(() => Owner?.Items.Remove(this));
        if (source != null) failures.Run(source.Dispose);
        if (progress != null) failures.Run(progress.Dispose);
        source = null;
        progress = null;
        click = null;
        image = null;
        failures.ThrowIfAny();
    }
}
