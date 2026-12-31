namespace ModernFormsNext;

public sealed partial class ColorPicker
{
    private PickerPopup? popup;
    private bool dismissing;

    // Cleanup obligations are independent. Keep the original exception and stack
    // if one callback fails, or report all failures in occurrence order.
    private static void RunAll(params Action[] steps) => RunAll(null, steps);

    private static void RunAll(Exception? original, params Action[] steps)
    {
        List<Exception>? errors = original == null ? null : [original];
        foreach (var step in steps)
        {
            try { step(); }
            catch (Exception error) { (errors ??= []).Add(error); }
        }
        if (errors is { Count: 1 }) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(errors[0]).Throw();
        if (errors != null) throw new AggregateException(errors);
    }

    private Control? FirstTabStop() => body.Controls.Cast<Control>()
        .Where(child => child.CanSelect && child.TabStop).MinBy(child => child.TabIndex);

    /// <summary>Gets whether the compact editor currently owns a popup.</summary>
    public bool IsOpen => popup != null;

    /// <summary>Opens the compact editor if attached to a live form. Outside dismissal cancels.</summary>
    /// <remarks>Focus selects the hex text when visible, otherwise the first eligible tab stop.
    /// Escape restores the source. Closing retires the session before returning focus to the trigger.</remarks>
    public void OpenPopup()
    {
        if (!CanEdit || !Compact || !Visible || !Enabled || popup != null ||
            FindForm() is not { InputBindingsClosed: false } owner) return;
        var session = popup = new PickerPopup(owner) { Size = new(480, 540) };
        owner.VisibleChanged += OwnerVisibility;
        owner.Closed += OwnerVisibility;
        session.VisibleChanged += PopupVisibility;
        session.Closed += PopupVisibility;
        try
        {
            Controls.Remove(viewport);
            if (session != popup) return;
            session.Controls.Add(viewport);
            if (session != popup) return;
            PerformLayout();
            if (session != popup) return;
            session.Show(trigger, 0, trigger.Height);
            if (session != popup) return;
            if (!session.Visible) { Dismiss(); return; }
            var hex = editors[7];
            (hex.CanSelect ? hex : FirstTabStop())?.Select();
            if (session == popup && hex.Focused && !hex.IsDisposed) hex.SelectAll();
        }
        catch (Exception failure)
        {
            if (session == popup) RunAll(failure, Dismiss);
            throw;
        }
    }

    private void OwnerVisibility(object? sender, EventArgs e)
    {
        if (popup?.ParentForm == sender && sender is Form owner && (!owner.Visible || owner.InputBindingsClosed))
            AbandonPopup();
    }

    private void PopupVisibility(object? sender, EventArgs e)
    {
        if (popup != null && popup == sender && !popup.Visible) AbandonPopup();
    }

    private void AbandonPopup()
    {
        if (popup == null) return;
        RunAll(() =>
        {
            if (CanEdit) Change(saved);
            else if (Alive) Value = saved.Color;
        }, Dismiss);
    }

    private void Dismiss()
    {
        if (popup is not { } session) return;
        dismissing = true;
        popup = null;
        session.ParentForm.VisibleChanged -= OwnerVisibility;
        session.ParentForm.Closed -= OwnerVisibility;
        session.VisibleChanged -= PopupVisibility;
        session.Closed -= PopupVisibility;
        try
        {
            // ControlRemoved/VisibleChanged/ControlAdded run synchronously, often
            // after a transfer has already taken effect. Always retire the old session.
            RunAll(
                () => session.Controls.Remove(viewport),
                () => { if (Alive && !viewport.IsDisposed) viewport.Visible = !Compact; },
                () =>
                {
                    if (viewport.IsDisposed || viewport.Parent != null) return;
                    if (Alive) Controls.Add(viewport);
                    else viewport.Dispose();
                },
                session.Dispose,
                () => { if (Alive && Compact && trigger.CanSelect) trigger.Select(); });
        }
        finally { dismissing = false; }
    }

    /// <inheritdoc/>
    protected override void OnParentChanged(EventArgs e)
    {
        try { AbandonPopup(); }
        finally { base.OnParentChanged(e); }
    }

    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e)
    {
        try { if (!Visible) AbandonPopup(); }
        finally { base.OnVisibleChanged(e); }
    }

    /// <inheritdoc/>
    protected override void OnEnabledChanged(EventArgs e)
    {
        try { if (!Enabled) AbandonPopup(); }
        finally { base.OnEnabledChanged(e); }
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        try
        {
            if (disposing) { retiring = true; Dismiss(); }
        }
        finally { base.Dispose(disposing); }
    }

    // PopupWindow supports reuse. This session instead owns its backend and adapter,
    // while the picker keeps its editors across successive opens.
    private sealed class PickerPopup(Form owner) : PopupWindow(owner)
    {
        internal override bool RoutesOwnerKeyboard => true;
        private bool retired;
        protected override void Dispose(bool disposing)
        {
            if (!disposing) { base.Dispose(false); return; }
            if (retired) return;
            retired = true;
            RunAll(window.Dispose, adapter.Dispose, () => base.Dispose(true));
        }
    }
}
