namespace ModernFormsNext;

public abstract partial class ItemsControl
{
    private const int RecycledBufferLimit = 8;
    private const long RecycledBufferBytesLimit = 2 * 1024 * 1024;

    private Dictionary<Control, RecycledBackBuffer>? recycledItemBuffers;
    private long recycledItemBufferBytes;
    private bool retainingRecycledItemBuffers;

    // The qualification workload enables the experiment explicitly. Ordinary collection
    // controls keep their existing storage policy while the remaining backends are qualified.
    internal bool RetainRecycledItemBuffers { get; set; }

    private void ParkRecycledItemBuffer(Control row)
    {
        if (!retainingRecycledItemBuffers ||
            (recycledItemBuffers?.Count ?? 0) >= RecycledBufferLimit ||
            recycledItemBuffers?.ContainsKey(row) == true ||
            !row.TryTakeBackBuffer(RecycledBufferBytesLimit - recycledItemBufferBytes, out var retired))
            return;
        (recycledItemBuffers ??= new(RecycledBufferLimit)).Add(row, retired);
        recycledItemBufferBytes += retired.Bytes;
    }

    private void RestoreRecycledItemBuffer(Control row)
    {
        if (recycledItemBuffers?.Remove(row, out var retired) != true)
            return;
        recycledItemBufferBytes -= retired.Bytes;
        bool restored = false;
        try { restored = row.TryRestoreBackBuffer(retired); }
        finally { if (!restored) retired.Dispose(); }
    }

    private void ReleaseRecycledItemBuffers()
    {
        if (recycledItemBuffers is null)
            return;
        foreach (var retired in recycledItemBuffers.Values)
            retired.Dispose();
        recycledItemBuffers.Clear();
        recycledItemBufferBytes = 0;
    }
}
