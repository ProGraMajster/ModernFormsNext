namespace ModernFormsNext.DataBinding;

using System.Diagnostics;

// Used by the BindingBaseline fixture on its owning thread.
internal sealed class BindingCostProbe
{
    [ThreadStatic] private static BindingCostProbe? active;
    private readonly Sample[] samples = new Sample[Enum.GetValues<Phase>().Length];
    private long accountedTicks, accountedBytes;

    internal enum Phase
    {
        SourceDescriptor, TargetDescriptor, ContextLookup, WeakManagerSweep,
        ManagerCreation, ManagerRegistration, ManagerRemoval, SourceRead,
        SourceSubscription, SourceUnsubscription, TargetSubscription, TargetUnsubscription,
        Conversion, TargetWrite, Replacement, Recycling,
        ManagerKeyAllocation, ManagerWeakHandle, TargetDescriptorWrite
    }

    internal static BindingCostProbe Start() => active = new BindingCostProbe();

    internal Dictionary<string, Observation> Complete()
    {
        active = null;
        var result = new Dictionary<string, Observation>();
        foreach (var phase in Enum.GetValues<Phase>()) {
            var sample = samples[(int)phase];
            result.Add(phase.ToString(), new(sample.Calls, sample.Ticks * 1000d / Stopwatch.Frequency,
                sample.Bytes, sample.OwnTicks * 1000d / Stopwatch.Frequency, sample.OwnBytes));
        }
        return result;
    }

    internal static Scope Measure(Phase phase) => active is { } probe ? new(probe, phase) : default;

    internal readonly record struct Observation(long Calls, double InclusiveWallMs, long AllocatedBytes,
        double OwnWallMs, long OwnAllocatedBytes);
    private struct Sample { internal long Calls, Ticks, Bytes, OwnTicks, OwnBytes; }

    internal readonly struct Scope : IDisposable
    {
        private readonly BindingCostProbe? probe;
        private readonly Phase phase;
        private readonly long started, allocated, previouslyAccountedTicks, previouslyAccountedBytes;

        internal Scope(BindingCostProbe probe, Phase phase)
        {
            this.probe = probe;
            this.phase = phase;
            allocated = GC.GetAllocatedBytesForCurrentThread();
            started = Stopwatch.GetTimestamp();
            previouslyAccountedTicks = probe.accountedTicks;
            previouslyAccountedBytes = probe.accountedBytes;
        }

        public void Dispose()
        {
            if (probe is null) return;
            ref var sample = ref probe.samples[(int)phase];
            long inclusiveTicks = Stopwatch.GetTimestamp() - started;
            long inclusiveBytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
            // Each completed inner scope contributes its own cost once to the enclosing interval.
            long ownTicks = inclusiveTicks - (probe.accountedTicks - previouslyAccountedTicks);
            long ownBytes = inclusiveBytes - (probe.accountedBytes - previouslyAccountedBytes);
            probe.accountedTicks += ownTicks;
            probe.accountedBytes += ownBytes;
            sample.Calls++;
            sample.Ticks += inclusiveTicks;
            sample.Bytes += inclusiveBytes;
            sample.OwnTicks += ownTicks;
            sample.OwnBytes += ownBytes;
        }
    }
}
