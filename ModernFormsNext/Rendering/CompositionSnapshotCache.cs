using System.Diagnostics;
using ModernFormsNext.WindowKit.Platform;
using ModernFormsNext.WindowKit.Rendering;
using SkiaSharp;
using ResourceGeneration = ModernFormsNext.WindowKit.Rendering.RenderResourceBudget.Owner.Generation;

namespace ModernFormsNext.Rendering;

internal enum CompositionSnapshotAdmission
{
    Eager,
    Adaptive
}

/// <summary>Retains immutable CPU copies of complete, successfully painted window layers.</summary>
/// <remarks>
/// Owned by one window on its dispatcher. Its budget counts the images owned by this cache.
/// Recorded commands and graphics backends can keep their own native references after eviction.
/// </remarks>
internal sealed class CompositionSnapshotCache : IDisposable
{
    private const int MinimumStableFrames = 3;
    private const int StableFramesAfterEarlyRetirement = 6;
    private const int MinimumReusesToKeepAdmission = 2;

    private readonly Dictionary<Control, Entry> entries = new();
    private readonly List<Control> unused = new();
    private readonly int maxEntries;
    private readonly int? maxObservers;
    private readonly CompositionSnapshotAdmission admission;
    private readonly ResourceGeneration resources;
    private long frameOwnerLimit, ownedBytes, copiedBytes, creationTicks;
    private IGpuCompositionTextures? compositionTextures;
    private uint frame;
    private int paintDepth;
    private int created, reused, released, retainedImages, deferredForStability, deniedByBudget;
    private long requests, deniedEntryLimit, observationsAtDenial, deniedImageSize, deniedReservation;
    private long deniedActiveImageLimit;
    private long pressureFrames, revisionChanges, deferredAfterRevision, unavailable, lifetimeFrames;
    private long textureSourceFrames, textureRequests, textureResults;
    private bool disposed;

    internal CompositionSnapshotCache(int maxEntries, long byteBudget,
        CompositionSnapshotAdmission admission = CompositionSnapshotAdmission.Eager, int? maxObservers = null)
        : this(maxEntries, new RenderResourceBudget(new(new(byteBudget, 0), new(byteBudget, 0)))
            .CreateOwner().OpenGeneration(), admission, maxObservers)
    {
    }

    internal CompositionSnapshotCache(int maxEntries, ResourceGeneration resources,
        CompositionSnapshotAdmission admission = CompositionSnapshotAdmission.Eager, int? maxObservers = null)
        => (this.maxEntries, this.resources, this.admission, this.maxObservers) = (maxEntries, resources, admission, maxObservers);

    private int ObserverCount => entries.Count - retainedImages;

    internal CompositionSnapshotMetrics Metrics => new(created, reused, released, retainedImages, ownedBytes) {
        CopiedBytes = copiedBytes,
        CreationWallMs = Stopwatch.GetElapsedTime(0, creationTicks).TotalMilliseconds,
        DeferredForStability = deferredForStability,
        DeniedByBudget = deniedByBudget
    };

    internal CompositionSnapshotActivity Activity => new(requests, maxEntries, ObserverCount,
        deniedEntryLimit, observationsAtDenial, deniedImageSize, deniedReservation, pressureFrames,
        revisionChanges, deferredAfterRevision, unavailable, lifetimeFrames, textureSourceFrames, textureRequests, textureResults) {
        ObservationLimit = maxObservers,
        DeniedActiveImageLimit = deniedActiveImageLimit
    };

    internal void BeginFrame(IGpuCompositionTextures? textures = null)
    {
        if (paintDepth++ != 0)
            return;

        frame++;
        compositionTextures = textures;
        if (textures is not null)
            textureSourceFrames++;
        resources.RefreshCpuPressure();
        frameOwnerLimit = resources.CpuOwnerLimit;
        if (resources.IsCpuUnderPressure) {
            pressureFrames++;
            // Eviction happens on the dispatcher before a frame can borrow images.
            foreach (var (control, entry) in entries) {
                if (entry.Image is not null) {
                    if (maxObservers is int observerLimit && ObserverCount - unused.Count >= observerLimit)
                        unused.Add(control);
                    ReleaseImage(entry);
                }
                if (!resources.IsCpuUnderPressure)
                    break;
            }
            foreach (var control in unused)
                entries.Remove(control);
            unused.Clear();
        }
    }

    /// <summary>Gets a synchronously borrowed image for a draw within the current frame.</summary>
    internal SKImage? GetImage(Control control, SKBitmap bitmap)
    {
        requests++;
        if (disposed || !control.CanCaptureBackBuffer(bitmap)) {
            unavailable++;
            return null;
        }

        bool revisionChanged = false;
        uint revision = control.CachedPixelRevision;
        long bytes = (long)bitmap.RowBytes * bitmap.Height;
        if (bytes == 0) {
            unavailable++;
            return null;
        }
        if (!entries.TryGetValue(control, out var entry)) {
            if (bytes > frameOwnerLimit) {
                deniedByBudget++;
                deniedImageSize++;
                return null;
            }
            if (maxObservers is int observerLimit ? ObserverCount >= observerLimit : entries.Count >= maxEntries) {
                deniedByBudget++;
                deniedEntryLimit++;
                observationsAtDenial += ObserverCount;
                return null;
            }

            entry = new Entry(revision, frame);
            entries.Add(control, entry);
        }
        else if (entry.Revision != revision) {
            revisionChanges++;
            revisionChanged = true;
            // A copy that saw little reuse before the next write must prove a longer
            // stable interval before consuming budget again.
            if (entry.Image is not null) {
                entry.RecentlyRetired = entry.Reuses < MinimumReusesToKeepAdmission;
                bool dropObservation = maxObservers is int observerLimit && ObserverCount >= observerLimit;
                ReleaseImage(entry);
                if (dropObservation) {
                    entries.Remove(control);
                    deniedByBudget++;
                    deniedEntryLimit++;
                    observationsAtDenial += ObserverCount;
                    return null;
                }
            }
            entry.Revision = revision;
            entry.LastUsed = frame;
            entry.StableFrames = 1;
            entry.Reuses = 0;
        }
        else if (entry.LastUsed != frame) {
            entry.LastUsed = frame;
            if (entry.StableFrames < StableFramesAfterEarlyRetirement)
                entry.StableFrames++;
        }

        if (entry.Image is { } cached) {
            if (entry.Reuses < MinimumReusesToKeepAdmission)
                entry.Reuses++;
            reused++;
            return SelectImage(cached);
        }

        if (admission == CompositionSnapshotAdmission.Adaptive) {
            // Byte size includes device-pixel dimensions and stride. A layer consuming
            // a majority of the budget must demonstrate another stable frame.
            int required = entry.RecentlyRetired ? StableFramesAfterEarlyRetirement :
                MinimumStableFrames + (bytes > frameOwnerLimit / 2 ? 1 : 0);
            if (entry.StableFrames < required) {
                deferredForStability++;
                if (revisionChanged)
                    deferredAfterRevision++;
                return null;
            }
        }

        if (maxObservers.HasValue && retainedImages >= maxEntries) {
            deniedByBudget++;
            deniedActiveImageLimit++;
            return null;
        }

        var charge = resources.TryReserve(RenderResourceDomain.Cpu, bytes);
        if (charge is null || !charge.TryBeginAllocation()) {
            charge?.CancelAllocation();
            deniedByBudget++;
            deniedReservation++;
            return null;
        }

        // Skia copies a mutable bitmap for this immutable image. The paint path is free
        // to update or dispose its bitmap as soon as the draw or recording returns.
        long started = Stopwatch.GetTimestamp();
        SKImage? image;
        try {
            using var sample = CompositionQualification.Measure(CompositionQualification.Phase.SnapshotImage, allocations: true);
            image = SKImage.FromBitmap(bitmap);
        }
        catch {
            charge.CancelAllocation();
            throw;
        }
        finally {
            creationTicks += Stopwatch.GetTimestamp() - started;
        }
        if (image is null) {
            unavailable++;
            charge.CancelAllocation();
            return null;
        }

        charge.MarkAllocated();
        entry.Charge = charge;
        entry.Image = image;
        entry.CreatedInFrame = frame;
        ownedBytes += bytes;
        copiedBytes += bytes;
        retainedImages++;
        created++;
        return SelectImage(image);
    }

    private SKImage SelectImage(SKImage image)
    {
        if (compositionTextures is null)
            return image;

        textureRequests++;
        if (compositionTextures.GetTexture(image) is not { } texture)
            return image;
        textureResults++;
        return texture;
    }

    internal void EndFrame()
    {
        if (--paintDepth != 0)
            return;

        compositionTextures = null;
        if (disposed)
            return;

        foreach (var (control, entry) in entries)
            if (entry.LastUsed != frame)
                unused.Add(control);

        foreach (var control in unused) {
            ReleaseImage(entries[control]);
            entries.Remove(control);
        }
        unused.Clear();
    }

    private void ReleaseImage(Entry entry)
    {
        if (entry.Image is not { } image || entry.Charge is not { } charge)
            return;

        lifetimeFrames += frame - entry.CreatedInFrame;
        image.Dispose();
        charge.ReleaseCpuOwnership();
        entry.Image = null;
        entry.Charge = null;
        ownedBytes -= charge.Bytes;
        retainedImages--;
        released++;
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        foreach (var entry in entries.Values)
            ReleaseImage(entry);
        entries.Clear();
    }

    private sealed class Entry(uint revision, uint lastUsed)
    {
        internal uint Revision = revision;
        internal uint LastUsed = lastUsed;
        internal uint CreatedInFrame;
        internal int StableFrames = 1;
        internal int Reuses;
        internal bool RecentlyRetired;
        internal ResourceGeneration.Reservation? Charge;
        internal SKImage? Image;
    }
}

internal readonly record struct CompositionSnapshotMetrics(
    int Created, int Reused, int Released, int RetainedImages, long OwnedBytes)
{
    public long CopiedBytes { get; init; }
    public double CreationWallMs { get; init; }
    public int DeferredForStability { get; init; }
    public int DeniedByBudget { get; init; }
}

internal readonly record struct CompositionSnapshotActivity(long Requests, int EntryLimit, int CurrentObservationEntries,
    long DeniedEntryLimit, long ObservationEntriesAtDenialTotal, long DeniedImageSize, long DeniedReservation,
    long FramesUnderCpuPressure, long RevisionChanges, long DeferredAfterRevision, long Unavailable,
    long ReleasedImageLifetimeFrames, long TextureSourceFrames, long TextureRequests, long TextureResults)
{
    public int? ObservationLimit { get; init; }
    public long DeniedActiveImageLimit { get; init; }
}
