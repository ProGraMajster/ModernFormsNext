using System.ComponentModel;
using System.Drawing;
using System.Windows.Input;
using ModernFormsNext.Accessibility;
using ModernFormsNext.DataBinding;
using SkiaSharp;

namespace ModernFormsNext;

/// <summary>Defines the primary action of a <see cref="Chip"/>.</summary>
public enum ChipKind
{
    /// <summary>Displays text without a primary action.</summary>
    Passive,
    /// <summary>Raises Click and executes the optional command.</summary>
    Action,
    /// <summary>Selects this alternative and clears other choices in its group.</summary>
    Choice,
    /// <summary>Toggles a filter subject to the group's selection policy.</summary>
    Filter
}

/// <summary>Draws noninteractive content in a chip's label slot. The chip owns the instance.</summary>
/// <remarks>Supply a fresh instance per chip and retain Text for measurement and accessibility.</remarks>
public interface IChipContent : IDisposable
{
    /// <summary>Paints the label on the UI thread without retaining the borrowed canvas.</summary>
    /// <param name="chip">The owning control.</param>
    /// <param name="canvas">Canvas clipped to the label slot.</param>
    /// <param name="bounds">Slot in device pixels.</param>
    void Draw(Chip chip, SKCanvas canvas, Rectangle bounds);
}

/// <summary>Displays a tag, action, choice or filter with an independently focusable remove action.</summary>
/// <remarks>Use on the UI thread. Selection and removal never execute the action command.
/// A group manages selection constraints, sizing and focus. Detached manual chips remain caller owned.</remarks>
/// <example><code>var tag = new Chip { Text = "Open", Kind = ChipKind.Filter, Removable = true };</code></example>
[DefaultProperty(nameof(Text)), DefaultEvent(nameof(Invoking))]
public sealed partial class Chip : Control, ICommandBindingTargetProvider
{
    private readonly CloseTarget close;
    private readonly CommandSource command;
    private string key = Guid.NewGuid().ToString("N");
    private ChipKind kind;
    private bool selected, busy, retiring, detached, error, removable, showCheck = true;
    private SKBitmap? icon;
    private IChipContent? content;
    private bool tabEntry = true;
    private int revision;
    private int? pointer;
    private Keys armedKey;

    /// <summary>Creates a passive, unchecked chip with a generated key and no close target shown.</summary>
    public Chip()
    {
        command = new CommandSource(this);
        SetControlBehavior(ControlBehaviors.Hoverable | ControlBehaviors.InvalidateOnTextChanged);
        Style.Border.Width = 1;
        Style.Border.Radius = 14;
        StyleHover = new ControlStyle(hoverDefaults = new ControlStyle(Style));
        StyleFocused = new ControlStyle(focusDefaults = new ControlStyle(Style));
        StyleChecked = new ControlStyle(Style);
        StyleError = new ControlStyle(errorDefaults = new ControlStyle(Style));
        ApplyStateDefaults();
        close = Controls.AddImplicitControl(new CloseTarget(this) { Visible = false });
        UpdateCloseName();
        UpdateTargets();
    }

    /// <summary>Gets or sets the ordinal identity before attachment. Defaults to a generated unique string.</summary>
    /// <exception cref="ArgumentException">The value is null or blank.</exception>
    /// <exception cref="InvalidOperationException">The chip belongs to a group.</exception>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Key
    {
        get => key;
        set
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            if (Parent is ChipGroup) throw new InvalidOperationException("Detach the chip before changing its key.");
            key = value;
            RetireInput();
        }
    }

    /// <summary>Gets or sets the body behavior. Changing to a nonselectable kind clears selection.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Unknown kind.</exception>
    [DefaultValue(ChipKind.Passive)]
    public ChipKind Kind
    {
        get => kind;
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            if (kind == value) return;
            kind = value;
            UpdateTargets();
            NotifyAccessibilityClients(AccessibleEvents.StateChange);
            RetireInput();
            command.RefreshOwner();
            EligibilityChanged();
            MeasureChanged();
        }
    }

    /// <summary>Gets or requests a selection change. Only visible enabled choices and filters can be checked.</summary>
    /// <remarks>Cancellation or a policy conflict leaves the old value intact.</remarks>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Checked { get => selected; set => TryCheck(value); }

    /// <summary>Gets or sets whether selected chips display a leading check mark. Defaults to true.</summary>
    [DefaultValue(true)]
    public bool ShowCheck { get => showCheck; set { if (showCheck != value) { showCheck = value; MeasureChanged(); } } }

    /// <summary>Gets or sets whether to show and enable the separate close target and Delete action.</summary>
    [DefaultValue(false)]
    public bool Removable
    {
        get => removable;
        set
        {
            if (removable == value) return;
            RetireInput();
            bool restore = close.Focused;
            removable = value;
            UpdateTargets();
            NotifyAccessibilityClients(AccessibleEvents.Reorder);
            if (restore && !value && Available) Select();
            MeasureChanged();
        }
    }

    /// <summary>Gets or sets the localized close action prefix. Defaults to Remove.</summary>
    [DefaultValue("Remove")]
    public string RemoveText
    {
        get => field;
        set { ArgumentException.ThrowIfNullOrWhiteSpace(value); field = value; UpdateCloseName(); }
    } = "Remove";

    /// <summary>Gets or sets a borrowed leading bitmap or avatar. Null removes it without disposal.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public SKBitmap? Icon { get => icon; set { if (icon != value) { icon = value; MeasureChanged(); } } }

    /// <summary>Gets or replaces the owned label renderer. Null restores ordinary text.</summary>
    /// <remarks>Replacement and disposal dispose the old renderer exactly once. Do not share it.</remarks>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public IChipContent? Content
    {
        get => content;
        set
        {
            ObjectDisposedException.ThrowIf(retiring || IsDisposed, this);
            if (ReferenceEquals(content, value)) return;
            var previous = content;
            content = value;
            RetireInput();
            Invalidate();
            previous?.Dispose();
        }
    }

    /// <summary>Gets or sets the borrowed action command. Null allows event-only activation.</summary>
    /// <remarks>Only action chips track availability. Replacing or detaching releases the subscription.</remarks>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ICommand? Command
    {
        get => command.Command;
        set { RetireInput(); command.Command = value; }
    }

    /// <summary>Gets or sets the borrowed action parameter, initially null.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public object? CommandParameter
    {
        get => command.Parameter;
        set { RetireInput(); command.Parameter = value; }
    }

    bool ICommandBindingTargetProvider.IsCommandSourceDisposed => retiring || IsDisposed;
    bool ICommandBindingTargetProvider.IsCommandSourceActive => !detached && Kind == ChipKind.Action && CommandRouting.IsSourceActive(this);
    void ICommandBindingTargetProvider.SetCommandEnabled(bool enabled) => SetCommandEnabled(Kind != ChipKind.Action || enabled);
    internal override void RefreshRoutedCommandSource() => command?.RefreshRouted();

    /// <summary>Raised before Click and command execution. Cancel to suppress both.</summary>
    public event EventHandler<CancelEventArgs>? Invoking;
    /// <summary>Raised before an optional check change, including deselection of a previous choice.</summary>
    public event EventHandler<CancelEventArgs>? CheckedChanging;
    /// <summary>Raised after selection is consistent, including required repairs.</summary>
    public event EventHandler? CheckedChanged;
    /// <summary>Raised before a removal request. Cancel to keep the chip.</summary>
    public event EventHandler<CancelEventArgs>? Removing;
    /// <summary>Raised on accepted removal. Standalone and bound owners handle removal here.</summary>
    public event EventHandler? RemovalRequested;

    internal bool Available => !retiring && !IsDisposed && !Disposing && !detached && Enabled && PathVisible
        && Parent is not ChipGroup { Publishing: true };

    private bool PathVisible
    {
        get
        {
            // Detached trees have no presentation surface yet. Honor local visibility
            // during construction, then the actual window's visibility when attached.
            for (Control? node = this; node is not null; node = node.Parent)
            {
                if (node is ControlAdapter root) return root.ParentForm.Visible && root.IsFocusRootAvailable;
                if (!node.DesiredVisibility || node.IsDisposed || node.Disposing) return false;
            }
            return true;
        }
    }
    internal bool SelectableKind => Kind is ChipKind.Filter or ChipKind.Choice;
    // Selection is item state. Ancestor visibility and availability gate input only.
    internal bool Eligible => SelectableKind && !retiring && !IsDisposed && !Disposing
        && !detached && DesiredVisibility && GetState(States.Enabled);
    internal bool HasBody => Kind != ChipKind.Passive && Width > CloseWidth && Height > 0;
    internal bool HasClose => Removable && CloseWidth > 0 && Height > 0;
    internal bool Navigable => Available && (HasBody || HasClose);
    internal bool HasChipFocus => Focused || close.Focused;
    internal bool CloseFocused => close.Focused;
    internal void SetTabEntry(bool enabled)
    {
        tabEntry = enabled;
        TabStop = enabled && HasBody;
        close.TabStop = enabled && HasClose;
    }

    private void UpdateTargets()
    {
        SetControlBehavior(ControlBehaviors.Selectable, HasBody);
        close.Visible = HasClose;
        SetTabEntry(tabEntry);
        if (Parent is ChipGroup group) group.UpdateTabs();
    }
    internal void FocusPart(bool trailing)
    {
        if ((trailing || !HasBody) && HasClose) close.Select();
        else if (HasBody) Select();
    }

    /// <summary>Requests the primary action without touching the remove action.</summary>
    /// <returns>True when an action was admitted or a selection was changed.</returns>
    public bool Activate() => Activate(null);

    private bool Activate(MouseEventArgs? click)
    {
        if (!Available || busy || !HasBody) return false;
        if (SelectableKind) return TryCheck(Kind == ChipKind.Choice || !Checked);
        busy = true;
        try
        {
            int stamp = revision;
            if (!command.CanExecute() || !Current(stamp)) return false;
            var args = new CancelEventArgs();
            Invoking?.Invoke(this, args);
            if (args.Cancel || !Current(stamp)) return false;
            base.OnClick(click ?? new MouseEventArgs(MouseButtons.Left, 1, 0, 0, Point.Empty));
            if (Current(stamp)) command.Execute();
            return true;
        }
        finally { busy = false; }
    }

    /// <summary>Requests removal via the same route as Delete and close activation.</summary>
    /// <returns>True when the request reached RemovalRequested. Bound sources are never mutated.</returns>
    public bool RequestRemoval()
    {
        if (!Available || !HasClose || busy) return false;
        busy = true;
        try
        {
            int stamp = revision;
            var args = new CancelEventArgs();
            Removing?.Invoke(this, args);
            if (args.Cancel || !Current(stamp)) return false;
            RemovalRequested?.Invoke(this, EventArgs.Empty);
            if (Current(stamp) && Parent is ChipGroup group) group.RemoveManual(this);
            return true;
        }
        finally { busy = false; }
    }

    private bool Current(int stamp) => stamp == revision && Available;

    private bool TryCheck(bool value)
    {
        if (!Available || !Eligible || busy || Checked == value) return false;
        if (Parent is ChipGroup group) return group.Change(this, value);
        busy = true;
        try
        {
            if (!ApproveChange() || Parent is ChipGroup) return false;
            SetChecked(value);
            return true;
        }
        finally { busy = false; }
    }

    internal bool ApproveChange()
    {
        int stamp = revision;
        var args = new CancelEventArgs();
        CheckedChanging?.Invoke(this, args);
        return !args.Cancel && Current(stamp);
    }

    // Invalidating a created control calls application code synchronously. A group
    // must commit its entire selection before it can publish any part of it.
    internal void CommitChecked(bool value) => selected = value;

    private void SetChecked(bool value)
    {
        if (selected == value) return;
        selected = value;
        Invalidate();
        NotifyChecked();
    }

    internal void NotifyChecked()
    {
        CheckedChanged?.Invoke(this, EventArgs.Empty);
        if (retiring || IsDisposed) return;
        NotifyAccessibilityClients(AccessibleEvents.StateChange);
        NotifyAccessibilityClients(AccessibleEvents.ValueChange);
    }

    private void EligibilityChanged()
    {
        if (retiring || IsDisposed) return;
        if (Parent is ChipGroup group) group.Reconcile();
        else if (!Eligible && !detached) SetChecked(false);
    }

    private void RetireInput()
    {
        revision++;
        pointer = null;
        armedKey = Keys.None;
        close?.ResetInput();
    }

    /// <inheritdoc/>
    protected override void OnParentChanged(EventArgs e)
    {
        detached = Parent is null;
        if (Parent is not ChipGroup) SetTabEntry(true);
        RetireInput();
        base.OnParentChanged(e);
        if (!retiring && !IsDisposed) command?.RefreshOwner();
    }

    /// <inheritdoc/>
    protected override void OnEnabledChanged(EventArgs e)
    {
        RetireInput();
        EligibilityChanged();
        base.OnEnabledChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e)
    {
        RetireInput();
        EligibilityChanged();
        base.OnVisibleChanged(e);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (!disposing) { base.Dispose(false); return; }
        if (retiring) return;
        retiring = true;
        RetireInput();
        if (Parent is ChipGroup { Disposing: false, IsDisposed: false } group)
            group.Reconcile();
        var old = content;
        content = null;
        icon = null;
        Invoking = CheckedChanging = Removing = null;
        CheckedChanged = RemovalRequested = null;
        try { command.Dispose(); }
        finally
        {
            try { old?.Dispose(); }
            finally { base.Dispose(true); }
        }
    }
}
