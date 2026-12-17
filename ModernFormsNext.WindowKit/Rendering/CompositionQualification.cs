using System.Diagnostics;

namespace ModernFormsNext.WindowKit.Rendering;

// The lab enables this on its render thread for separate attribution runs.
internal sealed class CompositionQualification
{
    [ThreadStatic] private static CompositionQualification? active;
    private readonly Measurement[] observations = new Measurement[Enum.GetValues<Phase>().Length];

    internal enum Phase
    {
        MixedApplied, UnsupportedForm, UnsupportedDpi, UnsupportedCanvas,
        UnsupportedClient, NoDirectLayer, UnsupportedPainter, NonOpaqueLayer,
        UnqualifiedCollectionTemplate, UnqualifiedCollectionChild, UnsupportedLeaf, UnsupportedIsolation,
        ChildVisited, LayerSelection, LayerList, LayerSet, DirectPaintArguments,
        RasterPaintArguments, SnapshotImage, BitmapDraw, RowBitmapDraw,
        RetentionMaintenance, RetainedBackingLookup, RetainedBackingUnavailable,
        RetainedBackingUsed, ExplicitTextureLookup, ExplicitTextureUpload,
        TextureCacheHit, TextureCacheCreated, TextureCacheUnavailable, TextureStagingDenied,
        TextureConversion, TextureUploadWall, TextureGpuReservationDenied, TextureGpuPressure,
        TextureCacheRetired, TextureRetirementPoll, TextureRetirementCompleted,
        TextureStorageAllocated, TextureCompatibleReuse, TextureNativeDelete
    }

    internal static bool IsActive => active is not null;

    internal static CompositionQualification Start()
    {
        if (active is not null) throw new InvalidOperationException("Composition qualification is already active.");
        return active = new CompositionQualification();
    }

    internal Dictionary<string, Observation> Complete()
    {
        if (!ReferenceEquals(active, this)) throw new InvalidOperationException("The capture must close on its render thread.");
        active = null;
        var result = new Dictionary<string, Observation>();
        foreach (var phase in Enum.GetValues<Phase>()) {
            var value = observations[(int)phase];
            result.Add(phase.ToString(), new(value.Calls, value.Ticks * 1000d / Stopwatch.Frequency, value.Bytes, value.Frames));
        }
        return result;
    }

    internal static void Count(Phase phase, long bytes = 0, uint frames = 0)
    {
        if (active is { } capture) {
            ref var value = ref capture.observations[(int)phase];
            value.Calls++;
            value.Bytes += bytes;
            value.Frames += frames;
        }
    }

    internal static Scope Measure(Phase phase, bool allocations = false)
        => active is { } capture ? new(capture, phase, allocations) : default;

    internal readonly record struct Observation(long Calls, double InclusiveWallMs, long Bytes, long Frames);

    private struct Measurement
    {
        internal long Calls, Ticks, Bytes, Frames;
    }

    internal readonly struct Scope : IDisposable
    {
        private readonly CompositionQualification? capture;
        private readonly Phase phase;
        private readonly long started, allocated;

        internal Scope(CompositionQualification capture, Phase phase, bool allocations)
        {
            this.capture = capture;
            this.phase = phase;
            started = Stopwatch.GetTimestamp();
            allocated = allocations ? GC.GetAllocatedBytesForCurrentThread() : -1;
        }

        public void Dispose()
        {
            if (capture is null) return;
            ref var value = ref capture.observations[(int)phase];
            value.Calls++;
            value.Ticks += Stopwatch.GetTimestamp() - started;
            if (allocated >= 0)
                value.Bytes += GC.GetAllocatedBytesForCurrentThread() - allocated;
        }
    }
}
