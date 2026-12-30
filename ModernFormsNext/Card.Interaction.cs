using System.ComponentModel;
using System.Drawing;
using System.Windows.Input;
using ModernFormsNext.Accessibility;
using ModernFormsNext.DataBinding;

namespace ModernFormsNext;

public partial class Card : ICommandBindingTargetProvider
{
    private bool interactive, selectedCard, invoking;
    private bool available = true;
    private CommandSource? source;
    private int routeVersion;
    private Keys? activationKey;

    /// <summary>Gets or sets whether the surface accepts focus, hover and activation. Defaults to false.</summary>
    /// <remarks>Changing this value also sets TabStop. Child actions remain independent of the surface command.</remarks>
    [DefaultValue(false), Category("Behavior")]
    public bool Interactive
    {
        get => interactive;
        set
        {
            if (interactive == value) return;
            interactive = value;
            routeVersion++;
            activationKey = null;
            SetControlBehavior(ControlBehaviors.Selectable, value);
            // Focus retirement and TabStop changes can synchronously change the mode again.
            if (interactive != value || IsDisposed) return;
            TabStop = value;
            if (interactive != value || IsDisposed) return;
            if (!interactive)
            {
                if (Capture && !Controls.GetAllControls(true).Any(c => c.Capture))
                    CancelPointerInteraction();
                else if (IsHovering)
                    OnMouseLeave(EventArgs.Empty);
            }
            SetControlBehavior(ControlBehaviors.Hoverable, interactive);
            source?.RefreshOwner();
            NotifyAccessibilityClients(AccessibleEvents.StateChange);
            Invalidate();
        }
    }

    /// <summary>Gets or sets a persistent selection indicator, initially false. Activation never toggles it automatically.</summary>
    [DefaultValue(false), Category("Appearance")]
    public bool IsSelected
    {
        get => selectedCard;
        set
        {
            if (selectedCard == value) return;
            selectedCard = value;
            Invalidate();
            NotifyAccessibilityClients(AccessibleEvents.StateChange);
        }
    }

    /// <summary>Gets or sets the optional UI-thread command for the interactive surface.</summary>
    /// <remarks>Unavailable commands suppress surface activation while leaving child controls enabled.</remarks>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ICommand? Command
    {
        get => source?.Command;
        set { ObjectDisposedException.ThrowIf(IsDisposed, this); (source ??= new(this)).Command = value; }
    }

    /// <summary>Gets or sets the borrowed parameter passed to the current command. Defaults to null.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public object? CommandParameter
    {
        get => source?.Parameter;
        set { ObjectDisposedException.ThrowIf(IsDisposed, this); (source ??= new(this)).Parameter = value; }
    }

    internal bool CanInvoke => Interactive && (Command is null || available);
    bool ICommandBindingTargetProvider.IsCommandSourceDisposed => IsDisposed || Disposing;
    bool ICommandBindingTargetProvider.IsCommandSourceActive => !DesignMode && Interactive && Visible && CommandRouting.IsSourceActive(this);

    void ICommandBindingTargetProvider.SetCommandEnabled(bool enabled)
    {
        if (available == enabled) return;
        available = enabled;
        NotifyAccessibilityClients(AccessibleEvents.StateChange);
        Invalidate();
    }

    internal override void RefreshRoutedCommandSource() => source?.RefreshRouted();

    /// <summary>Activates the visible, enabled interactive surface on the UI thread.</summary>
    /// <remarks>Checks CanExecute, raises Click and rechecks the current command before execution.
    /// Nested activation and execution after detachment are suppressed. Callback exceptions propagate.</remarks>
    public void PerformClick() => OnClick(new MouseEventArgs(MouseButtons.Left, 1, 0, 0, Point.Empty));

    /// <inheritdoc/>
    protected override void OnClick(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
        {
            if (Interactive || ContextMenu is not null) base.OnClick(e);
            return;
        }
        int version = routeVersion;
        bool Current() => version == routeVersion && !DesignMode && Interactive && Enabled && Visible && !IsDisposed && !Disposing;
        if (invoking || !Current()) return;
        invoking = true;
        try
        {
            if (source?.CanExecute() == false || !Current()) return;
            base.OnClick(e);
            if (Current()) source?.Execute();
        }
        finally { invoking = false; }
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Focused && Interactive && !e.Handled && e.KeyCode is Keys.Space or Keys.Enter)
        {
            activationKey = e.KeyCode;
            e.Handled = true;
        }
    }

    /// <inheritdoc/>
    protected override void OnKeyUp(KeyEventArgs e)
    {
        bool activate = activationKey == e.KeyCode;
        if (activate) activationKey = null;
        int version = routeVersion;
        base.OnKeyUp(e);
        if (activate && version == routeVersion && Focused && !e.Handled)
        {
            e.Handled = true;
            PerformClick();
        }
    }

    /// <inheritdoc/>
    protected override void OnLostFocus(EventArgs e)
    {
        activationKey = null;
        base.OnLostFocus(e);
    }

    /// <inheritdoc/>
    protected override void OnParentChanged(EventArgs e)
    {
        activationKey = null;
        routeVersion++;
        base.OnParentChanged(e);
        source?.RefreshOwner();
    }

    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e)
    {
        activationKey = null;
        routeVersion++;
        base.OnVisibleChanged(e);
        source?.RefreshOwner();
    }

    /// <inheritdoc/>
    protected override void OnEnabledChanged(EventArgs e)
    {
        activationKey = null;
        routeVersion++;
        base.OnEnabledChanged(e);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        try
        {
            if (disposing)
            {
                routeVersion++;
                image = null;
                source?.Dispose();
            }
        }
        finally { base.Dispose(disposing); }
    }
}
