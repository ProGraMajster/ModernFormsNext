namespace ModernFormsNext.GpuQualification;

// A reservation roots its target and pending native ownership until either
// proved teardown or process exit. Admission never changes an existing session.
internal sealed class WindowsVulkanSessionBudget(int limit)
{
    private readonly object gate = new();
    private readonly HashSet<object> owners = new(ReferenceEqualityComparer.Instance);

    internal int Count
    {
        get { lock (gate) return owners.Count; }
    }

    internal bool TryReserve(object owner)
    {
        lock (gate) {
            if (owners.Contains(owner)) return true;
            return owners.Count < limit && owners.Add(owner);
        }
    }

    internal void Release(object owner)
    {
        lock (gate) owners.Remove(owner);
    }
}
