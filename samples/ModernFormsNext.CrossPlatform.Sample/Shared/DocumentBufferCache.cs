using ModernFormsNext.WindowKit.Backend;

namespace ModernFormsNext.CrossPlatform.Sample;

// UI-thread cache for a document session. Only idle buffers are reachable from the
// cache. A lease owns its buffer until returned, even if the session closes first.
internal sealed class DocumentBufferCache : IDisposable
{
    private readonly Stack<byte[]> idle = [];
    private readonly IDisposable? subscription;
    private bool closed;

    internal DocumentBufferCache(Action<MemoryReclamationReason>? trimmed = null)
    {
        subscription = PlatformServiceRegistry.GetService<IMemoryReclamationService>()
            ?.Subscribe(reason =>
            {
                idle.Clear();
                trimmed?.Invoke(reason);
            });
    }

    internal int IdleCount => idle.Count;

    internal Lease Rent()
    {
        ObjectDisposedException.ThrowIf(closed, this);
        return new Lease(this, idle.TryPop(out var buffer) ? buffer : new byte[65536]);
    }

    public void Dispose()
    {
        subscription?.Dispose();
        closed = true;
        idle.Clear();
    }

    internal sealed class Lease(DocumentBufferCache cache, byte[] buffer) : IDisposable
    {
        private byte[]? data = buffer;

        internal Span<byte> Bytes => data ?? throw new ObjectDisposedException(nameof(Lease));

        public void Dispose()
        {
            if (data is null) return;
            if (!cache.closed)
            {
                Array.Clear(data);
                cache.idle.Push(data);
            }
            data = null;
        }
    }
}
