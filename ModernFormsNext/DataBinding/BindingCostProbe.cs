namespace ModernFormsNext.DataBinding;

using System.Diagnostics;

// Used by the BindingBaseline fixture on its owning thread.
internal sealed class BindingCostProbe
{
    [ThreadStatic] private static BindingCostProbe? active;
    private readonly Sample[] samples = new Sample[Enum.GetValues<Phase>().Length];

    internal enum Phase
    {
        SourceDescriptor, TargetDescriptor, ContextLookup, WeakManagerSweep,
        ManagerCreation, ManagerRegistration, ManagerRemoval, SourceRead,
        SourceSubscription, SourceUnsubscription, TargetSubscription, TargetUnsubscription,
        Conversion, TargetWrite, Replacement, Recycling
    }

    internal static BindingCostProbe Start() => active = new BindingCostProbe();

    internal Dictionary<string, Observation> Complete()
    {
        active = null;
        var result = new Dictionary<string, Observation>();
        foreach (var phase in Enum.GetValues<Phase>()) {
            var sample = samples[(int)phase];
            result.Add(phase.ToString(), new(sample.Calls, sample.Ticks * 1000d / Stopwatch.Frequency, sample.Bytes));
        }
        return result;
    }

    internal static Scope Measure(Phase phase) => active is { } probe ? new(probe, phase) : default;

    internal readonly record struct Observation(long Calls, double InclusiveWallMs, long AllocatedBytes);
    private struct Sample { internal long Calls, Ticks, Bytes; }

    internal readonly struct Scope : IDisposable
    {
        private readonly BindingCostProbe? probe;
        private readonly Phase phase;
        private readonly long started, allocated;

        internal Scope(BindingCostProbe probe, Phase phase)
        {
            this.probe = probe;
            this.phase = phase;
            allocated = GC.GetAllocatedBytesForCurrentThread();
            started = Stopwatch.GetTimestamp();
        }

        public void Dispose()
        {
            if (probe is null) return;
            ref var sample = ref probe.samples[(int)phase];
            sample.Calls++;
            sample.Ticks += Stopwatch.GetTimestamp() - started;
            sample.Bytes += GC.GetAllocatedBytesForCurrentThread() - allocated;
        }
    }
}
