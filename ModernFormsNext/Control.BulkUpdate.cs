namespace ModernFormsNext;

public partial class Control
{
    /// <summary>
    /// Starts a synchronous update that coalesces this control's deferred layouts and the UI
    /// thread's window invalidations.
    /// </summary>
    /// <returns>Dispose on the thread that started the update to resume layout and deliver pending damage.</returns>
    /// <remarks>
    /// Nest scopes as needed. The control participates in its existing layout suspension count.
    /// Descendants retain their own layout state. Dirty regions accumulate in the existing window
    /// invalidation batch. Control events, focus, bindings, native view notifications and existing
    /// paint callbacks continue through their regular paths. Keep the scope short, use it on the
    /// owning UI thread, and dispose it before yielding to the dispatcher or awaiting work.
    /// </remarks>
    /// <example>
    /// <code>
    /// using (panel.BeginBulkUpdate())
    /// {
    ///     panel.Controls.Clear();
    ///     panel.Controls.Add(new Label { Text = "Updated content" });
    /// }
    /// </code>
    /// </example>
    /// <exception cref="ObjectDisposedException">The control is disposing or disposed.</exception>
    public IDisposable BeginBulkUpdate()
    {
        ObjectDisposedException.ThrowIf(Disposing || IsDisposed, this);
        return new BulkUpdateScope(this);
    }

    private sealed class BulkUpdateScope : IDisposable
    {
        private readonly Thread owningThread = Thread.CurrentThread;
        private readonly Application.VisualInvalidationBatchScope batch;
        private Control? control;

        internal BulkUpdateScope(Control owner)
        {
            control = owner;
            batch = Application.BeginVisualInvalidationBatch();
            owner.SuspendLayout();
        }

        public void Dispose()
        {
            if (control is not { } owner)
                return;
            if (Thread.CurrentThread != owningThread)
                throw new InvalidOperationException("Dispose the bulk update on the thread that started it.");

            // Layout may add damage, so release the shared paint batch even if
            // an application layout handler throws while the control resumes.
            control = null;
            try { owner.ResumeLayout(!owner.Disposing && !owner.IsDisposed); }
            finally { batch.Dispose(); }
        }
    }
}
