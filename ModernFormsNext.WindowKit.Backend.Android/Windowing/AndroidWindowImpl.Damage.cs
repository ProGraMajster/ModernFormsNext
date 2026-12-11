namespace ModernFormsNext.WindowKit.Backend.Android.Windowing;

internal partial class AndroidWindowImpl
{
    private Rect? pendingLogicalDamage;
    private bool pendingDamageRequiresFullFrame = true;

    // Framework requests coalesce in logical pixels on the owning UI thread.
    // A native paint continues to cover the full client area on every drawable.
    internal Rect? LastDispatchedLogicalDamage { get; private set; }

    internal void RecordPresentationDamage(Rect request)
    {
        Verify();
        if (pendingDamageRequiresFullFrame)
            return;

        if (!double.IsFinite(request.Left) || !double.IsFinite(request.Top) ||
            !double.IsFinite(request.Right) || !double.IsFinite(request.Bottom) ||
            request.Width <= 0 || request.Height <= 0)
        {
            pendingLogicalDamage = null;
            pendingDamageRequiresFullFrame = true;
            return;
        }

        var clipped = request.Intersect(new Rect(ClientSize));
        if (clipped.Width > 0 && clipped.Height > 0)
            pendingLogicalDamage = pendingLogicalDamage is { } pending ? pending.Union(clipped) : clipped;
    }

    internal void PaintFullPresentation(long expectedEpoch)
    {
        if (expectedEpoch != PresentationEpoch || IsClosed || !Visible)
            return;

        Verify();
        LastDispatchedLogicalDamage = pendingLogicalDamage;
        // Consume before calling the framework so a reentrant invalidation belongs
        // to the next paint instead of being overwritten when this paint returns.
        pendingLogicalDamage = null;
        pendingDamageRequiresFullFrame = false;
        Paint?.Invoke(new Rect(ClientSize));
    }

    internal void ForgetPresentationDamage()
    {
        // Retirement can run after Dispose marks the window closed.
        Platform.VerifyAccess();
        LastDispatchedLogicalDamage = null;
        pendingLogicalDamage = null;
        pendingDamageRequiresFullFrame = true;
    }
}
