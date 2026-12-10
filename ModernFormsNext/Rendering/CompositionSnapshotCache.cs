using SkiaSharp;

namespace ModernFormsNext.Rendering;

/// <summary>Retains immutable CPU copies of complete, successfully painted window layers.</summary>
/// <remarks>
/// Owned by one window on its dispatcher. Its budget counts the images owned by this cache.
/// Recorded commands and graphics backends can keep their own native references after eviction.
/// </remarks>
internal sealed class CompositionSnapshotCache(int maxEntries, long byteBudget) : IDisposable
{
    private readonly Dictionary<Control, Entry> entries = new();
    private readonly List<Control> unused = new();
    private long ownedBytes;
    private uint frame;
    private int paintDepth;
    private int created;
    private int reused;
    private int released;
    private bool disposed;

    internal CompositionSnapshotMetrics Metrics => new(created, reused, released, entries.Count, ownedBytes);

    internal void BeginFrame()
    {
        if (paintDepth++ == 0)
            frame++;
    }

    /// <summary>Gets a synchronously borrowed image for a draw within the current frame.</summary>
    internal SKImage? GetImage(Control control, SKBitmap bitmap)
    {
        if (disposed || !control.CanCaptureBackBuffer(bitmap))
            return null;

        if (entries.TryGetValue(control, out var previous)) {
            if (previous.Revision == control.CachedPixelRevision) {
                previous.LastUsed = frame;
                reused++;
                return previous.Image;
            }

            Release(control, previous);
        }

        long bytes = (long)bitmap.RowBytes * bitmap.Height;
        if (entries.Count >= maxEntries || bytes > byteBudget - ownedBytes)
            return null;

        // Skia copies a mutable bitmap for this immutable image. The paint path is free
        // to update or dispose its bitmap as soon as the draw or recording returns.
        var image = SKImage.FromBitmap(bitmap);
        if (image is null)
            return null;

        entries.Add(control, new Entry(control.CachedPixelRevision, frame, bytes, image));
        ownedBytes += bytes;
        created++;
        return image;
    }

    internal void EndFrame()
    {
        if (--paintDepth != 0 || disposed)
            return;

        foreach (var (control, entry) in entries)
            if (entry.LastUsed != frame)
                unused.Add(control);

        foreach (var control in unused)
            Release(control, entries[control]);
        unused.Clear();
    }

    private void Release(Control control, Entry entry)
    {
        entries.Remove(control);
        ownedBytes -= entry.Bytes;
        released++;
        entry.Image.Dispose();
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        foreach (var entry in entries.Values)
            entry.Image.Dispose();
        released += entries.Count;
        entries.Clear();
        ownedBytes = 0;
    }

    private sealed class Entry(uint revision, uint lastUsed, long bytes, SKImage image)
    {
        internal readonly uint Revision = revision;
        internal readonly long Bytes = bytes;
        internal readonly SKImage Image = image;
        internal uint LastUsed = lastUsed;
    }
}

internal readonly record struct CompositionSnapshotMetrics(
    int Created, int Reused, int Released, int RetainedImages, long OwnedBytes);
