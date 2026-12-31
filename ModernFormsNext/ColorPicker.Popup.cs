namespace ModernFormsNext;

public sealed partial class ColorPicker
{
    private PickerPopup? popup;
    private bool dismissing;

    /// <summary>Gets whether the compact editor currently owns a popup.</summary>
    public bool IsOpen => popup != null;

    /// <summary>Opens the compact editor if attached to a live form. Outside dismissal cancels.</summary>
    public void OpenPopup()
    {
        if (!CanEdit || dismissing || !Compact || !Visible || !Enabled || popup != null ||
            FindForm() is not { InputBindingsClosed: false } owner) return;
        var session = popup = new PickerPopup(owner) { Size = new(480, 540) };
        session.VisibleChanged += PopupVisibility;
        session.Closed += PopupVisibility;
        try
        {
            Controls.Remove(viewport);
            if (session != popup) return;
            session.Controls.Add(viewport);
            PerformLayout();
            if (session != popup) return;
            session.Show(trigger, 0, trigger.Height);
            if (session != popup) return;
            if (!session.Visible) { Dismiss(); return; }
            body.Controls.Cast<Control>().FirstOrDefault(c => c.CanSelect && c.TabStop)?.Select();
        }
        catch
        {
            if (session == popup) Dismiss();
            throw;
        }
    }

    private void PopupVisibility(object? sender, EventArgs e)
    {
        if (popup != null && popup == sender && !popup.Visible) AbandonPopup();
    }

    private void AbandonPopup()
    {
        if (popup == null) return;
        try
        {
            if (CanEdit) Change(saved);
            else if (Alive) Value = saved.Color;
        }
        finally { Dismiss(); }
    }

    private void Dismiss()
    {
        if (popup is not { } session) return;
        dismissing = true;
        popup = null;
        session.VisibleChanged -= PopupVisibility;
        session.Closed -= PopupVisibility;
        try
        {
            session.Controls.Remove(viewport);
            if (Alive)
            {
                viewport.Visible = !Compact;
                Controls.Add(viewport);
            }
            else viewport.Dispose();
        }
        finally
        {
            try { session.Dispose(); }
            finally { dismissing = false; }
        }
        if (Alive && Compact && popup == null && trigger.CanSelect) trigger.Select();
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
        private bool retired;
        protected override void Dispose(bool disposing)
        {
            if (!disposing) { base.Dispose(false); return; }
            if (retired) return;
            retired = true;
            try { window.Dispose(); }
            finally
            {
                try { adapter.Dispose(); }
                finally { base.Dispose(true); }
            }
        }
    }
}
