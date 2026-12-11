namespace ModernFormsNext.WindowKit.Rendering;

internal enum RenderResourceDomain { Cpu, Gpu }

internal readonly record struct RenderResourceBytes(long Cpu, long Gpu)
{
    internal long For(RenderResourceDomain domain) => domain == RenderResourceDomain.Cpu ? Cpu : Gpu;

    internal RenderResourceBytes Add(RenderResourceDomain domain, long bytes)
        => domain == RenderResourceDomain.Cpu ? this with { Cpu = Cpu + bytes } : this with { Gpu = Gpu + bytes };
}

internal readonly record struct RenderResourceLimits(RenderResourceBytes PerOwner, RenderResourceBytes Process, long? PerDeviceGpu = null)
{
    internal long DeviceGpu => PerDeviceGpu ?? Process.Gpu;

    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegative(PerOwner.Cpu);
        ArgumentOutOfRangeException.ThrowIfNegative(PerOwner.Gpu);
        ArgumentOutOfRangeException.ThrowIfNegative(Process.Cpu);
        ArgumentOutOfRangeException.ThrowIfNegative(Process.Gpu);
        ArgumentOutOfRangeException.ThrowIfNegative(DeviceGpu);
    }
}

/// <summary>Accounts for estimated CPU and GPU bytes across owner and device lifetimes.</summary>
/// <remarks>
/// Select limits from policy or measurements and update them under pressure. Lowering a limit
/// leaves existing charges intact and prevents new admissions until retirement makes room.
/// The ledger counts estimated owned bytes independently from operating system memory or GPU residency.
/// </remarks>
internal sealed class RenderResourceBudget
{
    // Lazily initialized for opt-in consumers. Ordinary rendering does not consult the ledger.
    internal static RenderResourceBudget Shared => SharedPolicy.Budget;

    private static class SharedPolicy
    {
        internal static readonly RenderResourceBudget Budget = new(InitialLimits(), observeCpuPressure: true);

        private static RenderResourceLimits InitialLimits()
        {
            const long MiB = 1024 * 1024;
            long available = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
            long cpu = Math.Clamp(available / 128, 8 * MiB, 192 * MiB);
            // Without platform residency data, keep the GPU estimate conservative.
            return new(new(cpu / 4, 16 * MiB), new(cpu, 64 * MiB), PerDeviceGpu: 32 * MiB);
        }
    }

    private readonly object gate = new();
    // Empty identity is the shared conservative bucket for backends without an adapter ID.
    private readonly Dictionary<string, long> deviceCharges = new(StringComparer.Ordinal);
    private readonly bool observeCpuPressure;
    private RenderResourceLimits configured, limits;
    private RenderResourceBytes charged;
    private long nextPressureObservation;
    private bool cpuConstrained, gpuConstrained;

    internal RenderResourceBudget(RenderResourceLimits limits, bool observeCpuPressure = false)
    {
        this.observeCpuPressure = observeCpuPressure;
        UpdateLimits(limits);
    }

    internal RenderResourceBytes Charged
    {
        get { lock (gate) return charged; }
    }

    internal RenderResourceLimits Limits
    {
        get { lock (gate) return limits; }
    }

    internal void UpdateLimits(RenderResourceLimits limits)
    {
        limits.Validate();
        lock (gate) {
            configured = limits;
            ApplyPressure();
        }
    }

    /// <summary>Apply a backend-observed GPU pressure signal without releasing currently charged storage.</summary>
    internal void UpdateGpuPressure(bool constrained)
    {
        lock (gate) {
            gpuConstrained = constrained;
            ApplyPressure();
        }
    }

    private void RefreshCpuPressure()
    {
        if (!observeCpuPressure)
            return;

        long now = Environment.TickCount64;
        long next = Volatile.Read(ref nextPressureObservation);
        if (now < next || Interlocked.CompareExchange(ref nextPressureObservation, now + 2000, next) != next)
            return;

        var memory = GC.GetGCMemoryInfo();
        ObserveCpuMemory(memory.MemoryLoadBytes, memory.HighMemoryLoadThresholdBytes);
    }

    /// <summary>Update CPU admission from the latest observed memory load with hysteresis.</summary>
    internal void ObserveCpuMemory(long load, long highLoadThreshold)
    {
        if (load < 0 || highLoadThreshold <= 0)
            return;

        lock (gate) {
            bool constrained = load / (double)highLoadThreshold >= (cpuConstrained ? 0.80 : 0.90);
            if (constrained != cpuConstrained) {
                cpuConstrained = constrained;
                ApplyPressure();
            }
        }
    }

    private void ApplyPressure()
    {
        int cpuDivisor = cpuConstrained ? 2 : 1;
        int gpuDivisor = gpuConstrained ? 2 : 1;
        limits = new(
            new(configured.PerOwner.Cpu / cpuDivisor, configured.PerOwner.Gpu / gpuDivisor),
            new(configured.Process.Cpu / cpuDivisor, configured.Process.Gpu / gpuDivisor),
            configured.DeviceGpu / gpuDivisor);
    }

    internal Owner CreateOwner() => new(this);

    // Unknown adapter charges could belong to any adapter. Reserve conservatively
    // against every known device until the backend can report a stable ID.
    private long DeviceUsage(string deviceId)
    {
        long unknown = deviceCharges.GetValueOrDefault(string.Empty);
        if (deviceId.Length != 0)
            return deviceCharges.GetValueOrDefault(deviceId) + unknown;

        long largestKnown = 0;
        foreach (var (key, bytes) in deviceCharges)
            if (key.Length != 0 && bytes > largestKnown)
                largestKnown = bytes;
        return largestKnown + unknown;
    }

    /// <summary>Keeps charges shared across recreation of a window's contexts or devices.</summary>
    internal sealed class Owner
    {
        private readonly RenderResourceBudget budget;
        private RenderResourceBytes charged;

        internal Owner(RenderResourceBudget budget) => this.budget = budget;

        internal Generation OpenGeneration(string? deviceId = null) => new(this, deviceId ?? string.Empty);

        internal RenderResourceBytes Charged
        {
            get { lock (budget.gate) return charged; }
        }

        /// <summary>Reservations bound to a single native owner lifetime.</summary>
        internal sealed class Generation
        {
            private readonly Owner owner;
            private readonly string deviceId;
            private readonly HashSet<Reservation> reservations = new();
            private bool quarantined, closed, tearingDown;
            private int gpuAllocationsInProgress;

            internal Generation(Owner owner, string deviceId) => (this.owner, this.deviceId) = (owner, deviceId);

            internal void RefreshCpuPressure() => owner.budget.RefreshCpuPressure();

            internal long CpuOwnerLimit => owner.budget.Limits.PerOwner.Cpu;

            internal bool IsCpuUnderPressure
            {
                get {
                    var budget = owner.budget;
                    lock (budget.gate)
                        return owner.charged.Cpu > budget.limits.PerOwner.Cpu ||
                            budget.charged.Cpu > budget.limits.Process.Cpu;
                }
            }

            internal bool IsGpuUnderPressure
            {
                get {
                    var budget = owner.budget;
                    lock (budget.gate)
                        return owner.charged.Gpu > budget.limits.PerOwner.Gpu ||
                            budget.charged.Gpu > budget.limits.Process.Gpu ||
                            budget.DeviceUsage(deviceId) > budget.limits.DeviceGpu;
                }
            }

            /// <summary>Charge before native allocation. A declined request leaves the ledger unchanged.</summary>
            internal Reservation? TryReserve(RenderResourceDomain domain, long bytes)
            {
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bytes);
                if (domain is not (RenderResourceDomain.Cpu or RenderResourceDomain.Gpu))
                    throw new ArgumentOutOfRangeException(nameof(domain));
                var budget = owner.budget;
                lock (budget.gate) {
                    if (closed || quarantined || tearingDown ||
                        (domain == RenderResourceDomain.Gpu && bytes > budget.limits.DeviceGpu - budget.DeviceUsage(deviceId)) ||
                        bytes > budget.limits.PerOwner.For(domain) - owner.charged.For(domain) ||
                        bytes > budget.limits.Process.For(domain) - budget.charged.For(domain))
                        return null;

                    var reservation = new Reservation(this, domain, bytes);
                    reservations.Add(reservation);
                    owner.charged = owner.charged.Add(domain, bytes);
                    budget.charged = budget.charged.Add(domain, bytes);
                    if (domain == RenderResourceDomain.Gpu)
                        budget.deviceCharges[deviceId] = budget.deviceCharges.GetValueOrDefault(deviceId) + bytes;
                    return reservation;
                }
            }

            /// <summary>Stop this generation from admitting resources. Existing charges remain held.</summary>
            internal void Quarantine()
            {
                lock (owner.budget.gate) quarantined = true;
            }

            /// <summary>Seal admission and obtain exclusive permission to destroy the native owner.</summary>
            /// <remarks>
            /// A false result leaves admission sealed if an allocation is finishing. Retry on the native
            /// owner thread after it completes. Backend callers also serialize this with use of the context.
            /// </remarks>
            internal bool TryBeginGpuOwnerTeardown()
            {
                lock (owner.budget.gate) {
                    if (closed || tearingDown)
                        return false;

                    quarantined = true;
                    if (gpuAllocationsInProgress != 0)
                        return false;

                    tearingDown = true;
                    return true;
                }
            }

            /// <summary>Refund GPU charges after teardown of the native owner.</summary>
            /// <remarks>Independently owned CPU images keep their charges until their wrappers are released.</remarks>
            internal void ConfirmGpuOwnerDestroyed()
            {
                lock (owner.budget.gate) {
                    if (!tearingDown || closed)
                        throw new InvalidOperationException("GPU owner teardown must be acquired before confirmation.");

                    closed = true;
                    reservations.RemoveWhere(reservation => {
                        if (reservation.Domain != RenderResourceDomain.Gpu)
                            return false;

                        Refund(reservation);
                        return true;
                    });
                }
            }

            private void Refund(Reservation reservation)
            {
                reservation.MarkReleased();
                owner.charged = owner.charged.Add(reservation.Domain, -reservation.Bytes);
                var budget = owner.budget;
                budget.charged = budget.charged.Add(reservation.Domain, -reservation.Bytes);
                if (reservation.Domain == RenderResourceDomain.Gpu) {
                    long remaining = budget.deviceCharges[deviceId] - reservation.Bytes;
                    if (remaining == 0)
                        budget.deviceCharges.Remove(deviceId);
                    else
                        budget.deviceCharges[deviceId] = remaining;
                }
            }

            internal sealed class Reservation
            {
                private readonly Generation generation;
                private State state;

                internal RenderResourceDomain Domain { get; }
                internal long Bytes { get; }

                internal Reservation(Generation generation, RenderResourceDomain domain, long bytes)
                    => (this.generation, Domain, Bytes) = (generation, domain, bytes);

                /// <summary>Claim a reservation before invoking a native or managed resource factory.</summary>
                internal bool TryBeginAllocation()
                {
                    lock (generation.owner.budget.gate) {
                        if (state != State.Reserved || generation.closed || generation.quarantined || generation.tearingDown)
                            return false;

                        state = State.Allocating;
                        if (Domain == RenderResourceDomain.Gpu)
                            generation.gpuAllocationsInProgress++;
                        return true;
                    }
                }

                internal void MarkAllocated()
                {
                    lock (generation.owner.budget.gate) {
                        Require(State.Allocating);
                        EndAllocation();
                        state = State.Owned;
                    }
                }

                /// <summary>Refund an allocation that produced no resource.</summary>
                internal void CancelAllocation()
                {
                    lock (generation.owner.budget.gate) {
                        if (state == State.Released)
                            return;

                        if (state == State.Allocating)
                            EndAllocation();
                        else
                            Require(State.Reserved);
                        Release();
                    }
                }

                /// <summary>Refund a CPU wrapper after releasing the wrapper this owner charged.</summary>
                internal void ReleaseCpuOwnership()
                {
                    lock (generation.owner.budget.gate) {
                        Require(State.Owned, RenderResourceDomain.Cpu);
                        Release();
                    }
                }

                /// <summary>Keep the charge while the backend obtains a completion witness.</summary>
                internal void BeginGpuRetirement()
                {
                    lock (generation.owner.budget.gate) {
                        Require(State.Owned, RenderResourceDomain.Gpu);
                        state = State.Pending;
                    }
                }

                /// <summary>Refund after the backend observes completion and releases its native resource.</summary>
                internal void ConfirmGpuRetirement()
                {
                    lock (generation.owner.budget.gate) {
                        Require(State.Pending, RenderResourceDomain.Gpu);
                        if (generation.quarantined)
                            throw new InvalidOperationException("GPU retirement in a quarantined generation needs owner teardown.");
                        Release();
                    }
                }

                internal void MarkReleased() => state = State.Released;

                private void EndAllocation()
                {
                    if (Domain == RenderResourceDomain.Gpu)
                        generation.gpuAllocationsInProgress--;
                }

                private void Release()
                {
                    generation.reservations.Remove(this);
                    generation.Refund(this);
                }

                private void Require(State expected, RenderResourceDomain? domain = null)
                {
                    if (state != expected || (domain is { } kind && Domain != kind))
                        throw new InvalidOperationException("Invalid render resource ownership transition.");
                }

                private enum State { Reserved, Allocating, Owned, Pending, Released }
            }
        }
    }
}
