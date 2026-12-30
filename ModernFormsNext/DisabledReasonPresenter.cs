using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

namespace ModernFormsNext;

/// <summary>Provides an independent help button for an unavailable control.</summary>
/// <remarks>
/// Place this button outside disabled containers on the same form as <see cref="Target"/>.
/// The presenter manages its own visibility and caption. Activation displays passive help
/// before the normal button Click and optional Command. It never invokes or enables the target.
/// Configure and dispose on the UI thread. The presenter owns its tooltip only.
/// </remarks>
/// <example><code>
/// var save = form.Controls.Add(new Button { Text = "Save", Enabled = false });
/// form.Controls.Add(new DisabledReasonPresenter { Top = 40, Target = save, Reason = "Select a row" });
/// </code></example>
public sealed class DisabledReasonPresenter : Button
{
    private readonly HashSet<Control> observed = new();
    private Control? target;
    private ToolTip? tip;
    private string reason = "";
    private string details = "";
    private string indicator = "";
    private bool includeInherited;
    private bool retired;
    private bool requested = true;
    private long revision;
    private Form? owner;

    /// <summary>Creates a hidden inline presenter with no target or reason.</summary>
    public DisabledReasonPresenter()
    {
        base.SetVisibleCore(false);
        AutoEllipsis = true;
        ParentChanged += TreeChanged;
        EnabledChanged += Changed;
        LocationChanged += Changed;
        SizeChanged += Changed;
        LostFocus += Dismiss;
    }

    /// <summary>Gets or sets the borrowed control. Assign null to detach.</summary>
    /// <value>Initially null. Disposal of an observed target clears the reference.</value>
    /// <remarks>The assignment holds a strong reference until cleared. When the presenter is
    /// detached, disposal is detected on reconnection. Clear Target before storing a detached
    /// presenter independently of its target. A different routing root cannot receive help.</remarks>
    /// <exception cref="ArgumentException">The target is this presenter or another presenter.</exception>
    /// <exception cref="ObjectDisposedException">The target has been disposed.</exception>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Control? Target
    {
        get => target;
        set
        {
            if (value is DisabledReasonPresenter)
                throw new ArgumentException("A help presenter cannot be a target.", nameof(value));
            ObjectDisposedException.ThrowIf(value is { IsDisposed: true } or { Disposing: true }, value!);
            if (target == value || retired) return;
            var previous = target;
            target = value;
            try { previous?.SetDisabledReason(this, null); }
            finally
            {
                // An observer can dispose or replace the assignment while it is being removed.
                if (!retired && target == value) Reconnect();
            }
        }
    }

    /// <summary>Gets or sets the explanation. Empty or whitespace text hides help.</summary>
    /// <value>Empty by default. Null is normalized to empty.</value>
    [Category("Accessibility"), DefaultValue("")]
    [AllowNull]
    public string Reason { get => reason; set => SetCaption(ref reason, value); }

    /// <summary>Gets or sets optional additional help shown on activation and exposed to accessibility clients.</summary>
    /// <value>Empty by default. Null is normalized to empty.</value>
    [Category("Accessibility"), DefaultValue("")]
    [AllowNull]
    public string Details { get => details; set => SetCaption(ref details, value); }

    /// <summary>Gets or sets a short button caption instead of the inline reason.</summary>
    /// <value>Empty by default. Null or whitespace selects inline presentation on forms.
    /// A standalone surface without details uses a compact prompt to reveal the reason.</value>
    [Category("Appearance"), DefaultValue("")]
    [AllowNull]
    public string IndicatorText { get => indicator; set => SetCaption(ref indicator, value); }

    /// <summary>Gets or sets whether help is eligible while a target ancestor is disabled.</summary>
    /// <value>False by default, including when both the target and its parent are disabled.</value>
    [Category("Behavior"), DefaultValue(false)]
    public bool IncludeInherited
    {
        get => includeInherited;
        set
        {
            if (includeInherited == value) return;
            includeInherited = value;
            UpdateHelp();
        }
    }

    private string Caption
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(indicator)) return indicator;
            // Without a popup or extra detail, activation must still reveal something.
            return owner == null && Parent != null && RootOf(this).IsCommandRoutingRoot &&
                string.IsNullOrWhiteSpace(details) ? "Why unavailable?" : reason;
        }
    }

    private string Explanation => string.IsNullOrWhiteSpace(details) ? reason : reason + " " + details;

    private void SetCaption(ref string field, string? value)
    {
        value ??= "";
        if (field == value) return;
        field = value;
        UpdateHelp();
    }

    private void TreeChanged(object? sender, EventArgs e) => Reconnect();
    private void Changed(object? sender, EventArgs e) => UpdateHelp();
    private void Dismiss(object? sender, EventArgs e)
    {
        tip?.Hide(this);
        if (owner == null && !retired) Text = Caption;
    }

    /// <summary>Honors an explicit hide and permits showing only when help is eligible.</summary>
    /// <param name="value">True to resume automatic visibility, false to suppress help.</param>
    protected override void SetVisibleCore(bool value)
    {
        requested = value;
        UpdateHelp();
    }

    private void TargetDisposed(object? sender, EventArgs e)
    {
        // An earlier subscriber may have already selected a replacement.
        if (ReferenceEquals(sender, target)) Target = null;
    }

    private ToolTip? Disconnect()
    {
        // A hidden ToolTip can still own a cached popup for the previous form.
        var previous = tip;
        tip = null;
        if (owner != null) owner.VisibleChanged -= Changed;
        owner = null;
        foreach (var item in observed)
        {
            item.ParentChanged -= TreeChanged;
            item.EnabledChanged -= Changed;
            item.VisibleChanged -= Changed;
            item.LocationChanged -= Changed;
            item.SizeChanged -= Changed;
            item.Disposed -= TargetDisposed;
            if (item is ScrollableControl scroll) scroll.Scroll -= Changed;
        }
        observed.Clear();
        return previous;
    }

    private void Reconnect()
    {
        if (retired) return;
        ++revision;
        // Retire the old popup after wiring the current tree. A popup close callback
        // may itself reparent us and must leave the newest subscriptions in place.
        using var previous = Disconnect();
        if (target is { IsDisposed: true } or { Disposing: true })
        {
            target.SetDisabledReason(this, null);
            target = null;
        }
        if (Parent != null && target != null)
        {
            Observe(Parent);
            // Detached subtrees must not be retained by a long-lived action or window.
            if (RootOf(this).IsCommandRoutingRoot)
            {
                owner = FindForm();
                if (owner != null) owner.VisibleChanged += Changed;
                Observe(target);
                target.Disposed += TargetDisposed;
            }
        }
        UpdateHelp();
    }

    private void Observe(Control? item)
    {
        for (; item != null && observed.Add(item); item = item.Parent)
        {
            item.ParentChanged += TreeChanged;
            item.EnabledChanged += Changed;
            item.VisibleChanged += Changed;
            item.LocationChanged += Changed;
            item.SizeChanged += Changed;
            if (item is ScrollableControl scroll) scroll.Scroll += Changed;
        }
    }

    private static Control RootOf(Control item)
    {
        while (item.Parent != null) item = item.Parent;
        return item;
    }

    private bool Eligible() => !retired && requested && owner?.Visible != false && Enabled && Parent is { Visible: true }
        && !string.IsNullOrWhiteSpace(reason)
        && target is { Enabled: false, Visible: true, IsDisposed: false, Disposing: false }
        && (includeInherited || target.Parent?.Enabled == true)
        && RootOf(this) is { IsCommandRoutingRoot: true, IsFocusRootAvailable: true } root && root == RootOf(target)
        && target.HasVisibleClientArea() && HasVisibleClientArea();

    private void UpdateHelp()
    {
        if (retired) return;
        // Text, accessibility and visibility notifications can synchronously retarget us.
        long current = ++revision;
        tip?.Hide(this);
        if (revision != current) return;
        Text = Caption;
        if (revision != current) return;
        bool show = Eligible();
        var restore = !show && Focused && owner?.Visible != false &&
            target is { Enabled: true, CanSelect: true, IsDisposed: false } &&
            RootOf(this) == RootOf(target) && target.HasVisibleClientArea() ? target : null;
        string? text = show ? Explanation : null;
        target?.SetDisabledReason(this, text);
        if (revision != current) return;
        SetDisabledReason(this, text);
        if (revision != current) return;
        if (DesiredVisibility != show) base.SetVisibleCore(show);
        if (revision != current) return;
        if (restore != null && restore == target && restore.CanSelect) restore.Select();
    }

    /// <summary>Shows anchored help on a form or toggles a surface caption before normal button activation.</summary>
    /// <param name="e">The activation event. Only primary clicks activate help.</param>
    protected override void OnClick(MouseEventArgs e)
    {
        if (!Visible || !Eligible() || e.Button != MouseButtons.Left) return;
        long current = revision;
        if (owner != null)
        {
            tip ??= new ToolTip { UseAnimation = false, UseFading = false };
            tip.MaximumWidth = Math.Clamp(owner.DisplayRectangle.Width, 1, ToolTip.DefaultMaximumWidth);
            tip.TextFont = string.IsNullOrEmpty(Style.GetFontFamily()) ? null : Font;
            tip.Show(Explanation, this);
        }
        else
        {
            // Windowless surfaces have no native popup owner.
            Text = Text == Explanation ? Caption : Explanation;
        }
        bool StillCurrent() => revision == current && Visible && Eligible();
        if (StillCurrent()) ActivateButton(e, StillCurrent);
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape && (tip?.IsShowingFor(this) == true || Text != Caption))
        {
            Dismiss(this, e);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (!disposing || retired)
        {
            base.Dispose(disposing);
            return;
        }
        try
        {
            retired = true;
            revision++;
            using var previous = Disconnect();
            var oldTarget = target;
            target = null;
            try { oldTarget?.SetDisabledReason(this, null); }
            finally { SetDisabledReason(this, null); }
        }
        finally { base.Dispose(disposing); }
    }
}
