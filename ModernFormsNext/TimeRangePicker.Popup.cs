using System.ComponentModel;

namespace ModernFormsNext;

public sealed partial class TimeRangePicker
{
    private RangePopup? popup;
    private Form? draftOwner;

    // A backend close can bypass ordinary visibility propagation to descendants.
    // Observe it for inline drafts too, and release the owner as soon as editing ends.
    private void TrackOwner(Form? form)
    {
        if (draftOwner == form) return;
        if (draftOwner is not null)
        {
            draftOwner.VisibleChanged -= Dismiss;
            draftOwner.Closed -= Dismiss;
        }
        draftOwner = form;
        if (form is not null)
        {
            form.VisibleChanged += Dismiss;
            form.Closed += Dismiss;
        }
    }

    /// <summary>Gets whether this picker owns a visible editing popup.</summary>
    [Browsable(false)]
    public bool IsPopupOpen => popup?.Visible == true;

    /// <summary>Shows the pending pair in a temporary popup and requests start focus.</summary>
    /// <returns>False in inline mode or without a visible enabled owner, or after immediate dismissal.</returns>
    public bool OpenPopup()
    {
        Verify();
        if (!PopupMode || !Visible || !Enabled || FindForm() is not { Visible: true, InputBindingsClosed: false } form)
            return false;
        if (popup is not null) return popup.Visible;
        var created = new RangePopup(form, this);
        popup = created;
        try
        {
            created.VisibleChanged += Dismiss;
            created.Closed += Dismiss;
            TrackOwner(form);
            RefreshDraft();
            if (popup != created) return false;
            created.Show(this, 0, Height);
            if (popup != created || !created.Visible) return false;
            created.View.Start.FocusEditor();
            return popup == created && created.Visible;
        }
        catch
        {
            if (popup == created) Cancel();
            throw;
        }
        finally
        {
            if (popup == created && !created.Visible) Cancel();
        }
    }

    private void Dismiss(object? sender, EventArgs e)
    {
        if ((sender == popup || sender == draftOwner) && sender is WindowBase { Visible: false }) Cancel();
    }

    private void ClosePopup()
    {
        TrackOwner(null);
        if (popup is not { } old) return;
        var previousFocus = old.ParentForm.adapter.SelectedControl;
        // Unlink first. Hide, focus and backend closure can synchronously open a new session.
        popup = null;
        old.VisibleChanged -= Dismiss;
        old.Closed -= Dismiss;
        try { if (old.Visible && !old.InputBindingsClosed) old.Hide(); }
        finally { old.Dispose(); }
        if (!retiring && popup is null && PopupMode && Visible && Enabled && FindForm() == old.ParentForm &&
            old.ParentForm is { Visible: true, InputBindingsClosed: false } &&
            old.ParentForm.adapter.SelectedControl == previousFocus) open.Select();
    }

    private sealed class RangePopup : PopupWindow
    {
        internal readonly EditorView View;
        private bool retired;

        internal RangePopup(Form form, TimeRangePicker owner) : base(form)
        {
            int width = Math.Clamp(owner.Width, 280, 520);
            Size = new(width, width < 400 ? 234 : 156);
            View = Controls.Add(new EditorView(owner) { Dock = DockStyle.Fill });
        }

        /// <inheritdoc/>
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

    /// <inheritdoc/>
    protected override void OnParentChanged(EventArgs e)
    {
        if (!retiring && inline is not null) Cancel();
        base.OnParentChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e)
    {
        if (!retiring && !Visible && inline is not null) Cancel();
        base.OnVisibleChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnEnabledChanged(EventArgs e)
    {
        if (!retiring && !Enabled && inline is not null) Cancel();
        base.OnEnabledChanged(e);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (!disposing) { base.Dispose(false); return; }
        if (retiring) return;
        retiring = true;
        ValueChanged = null;
        try { ClosePopup(); }
        finally { base.Dispose(true); }
    }
}
