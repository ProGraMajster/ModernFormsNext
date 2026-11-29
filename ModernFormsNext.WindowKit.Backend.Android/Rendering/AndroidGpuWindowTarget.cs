using ModernFormsNext.WindowKit.Platform;

namespace ModernFormsNext.WindowKit.Backend.Android.Rendering;

// A framework window outlives an Activity presentation. Keep a stable render adapter
// while replacing the native drawable and rejecting borrowed frames from retired hosts.
internal sealed class AndroidGpuWindowTarget(Func<IGpuRenderTarget?> createDrawable, Action verifyAccess) : IGpuRenderTarget
{
    private IGpuRenderTarget? drawable, lease;
    private long generation, offset;
    internal bool IsDisposed { get; private set; }

    public GpuTargetFrame? BeginFrame()
    {
        verifyAccess();
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        if (lease is not null) throw new InvalidOperationException("The Android target already has an active frame.");
        drawable ??= createDrawable();
        if (drawable?.BeginFrame() is not { } frame) return null;
        lease = drawable;
        generation = offset + frame.Generation;
        return frame with { Generation = generation };
    }

    public bool EndFrame(bool present)
    {
        verifyAccess();
        var frameOwner = lease ?? throw new InvalidOperationException("The Android target has no active frame.");
        bool current = ReferenceEquals(frameOwner, drawable);
        try { return frameOwner.EndFrame(present && current) && current; }
        finally
        {
            lease = null;
            if (!ReferenceEquals(frameOwner, drawable)) frameOwner.Dispose();
        }
    }

    internal void Detach()
    {
        verifyAccess();
        var retired = drawable;
        drawable = null;
        offset = generation;
        if (!ReferenceEquals(retired, lease)) retired?.Dispose();
    }

    public void Dispose()
    {
        verifyAccess();
        if (IsDisposed) return;
        IsDisposed = true;
        Detach();
    }
}
