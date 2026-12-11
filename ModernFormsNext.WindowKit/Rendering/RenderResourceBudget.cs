namespace ModernFormsNext.WindowKit.Rendering;

internal enum RenderResourceDomain { Cpu, Gpu }

internal readonly record struct RenderResourceBytes(long Cpu, long Gpu)
{
    internal long For(RenderResourceDomain domain) => domain == RenderResourceDomain.Cpu ? Cpu : Gpu;

    internal RenderResourceBytes Add(RenderResourceDomain domain, long bytes)
        => domain == RenderResourceDomain.Cpu ? this with { Cpu = Cpu + bytes } : this with { Gpu = Gpu + bytes };
}

internal readonly record struct RenderResourceLimits(RenderResourceBytes PerOwner, RenderResourceBytes Process)
{
    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegative(PerOwner.Cpu);
        ArgumentOutOfRangeException.ThrowIfNegative(PerOwner.Gpu);
        ArgumentOutOfRangeException.ThrowIfNegative(Process.Cpu);
        ArgumentOutOfRangeException.ThrowIfNegative(Process.Gpu);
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
    private readonly object gate = new();
    private RenderResourceLimits limits;
    private RenderResourceBytes charged;

    internal RenderResourceBudget(RenderResourceLimits limits) => UpdateLimits(limits);

    internal RenderResourceBytes Charged
    {
        get { lock (gate) return charged; }
    }

    internal void UpdateLimits(RenderResourceLimits limits)
    {
        limits.Validate();
        lock (gate) this.limits = limits;
    }

    internal Owner CreateOwner() => new(this);

    /// <summary>Keeps charges shared across recreation of a window's contexts or devices.</summary>
    internal sealed class Owner
    {
        private readonly RenderResourceBudget budget;
        private RenderResourceBytes charged;

        internal Owner(RenderResourceBudget budget) => this.budget = budget;

        internal Generation OpenGeneration() => new(this);

        internal RenderResourceBytes Charged
        {
            get { lock (budget.gate) return charged; }
        }

        /// <summary>Reservations bound to a single native owner lifetime.</summary>
        internal sealed class Generation
        {
            private readonly Owner owner;
            private readonly HashSet<Reservation> reservations = new();
            private bool quarantined, closed;

            internal Generation(Owner owner) => this.owner = owner;

            /// <summary>Charge before native allocation. A declined request leaves the ledger unchanged.</summary>
            internal Reservation? TryReserve(RenderResourceDomain domain, long bytes)
            {
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bytes);
                if (domain is not (RenderResourceDomain.Cpu or RenderResourceDomain.Gpu))
                    throw new ArgumentOutOfRangeException(nameof(domain));
                var budget = owner.budget;
                lock (budget.gate) {
                    if (closed || quarantined ||
                        bytes > budget.limits.PerOwner.For(domain) - owner.charged.For(domain) ||
                        bytes > budget.limits.Process.For(domain) - budget.charged.For(domain))
                        return null;

                    var reservation = new Reservation(this, domain, bytes);
                    reservations.Add(reservation);
                    owner.charged = owner.charged.Add(domain, bytes);
                    budget.charged = budget.charged.Add(domain, bytes);
                    return reservation;
                }
            }

            /// <summary>Stop this generation from admitting resources. Existing charges remain held.</summary>
            internal void Quarantine()
            {
                lock (owner.budget.gate) quarantined = true;
            }

            /// <summary>Close admission and refund GPU charges after teardown of the native owner.</summary>
            /// <remarks>Independently owned CPU images keep their charges until their wrappers are released.</remarks>
            internal void ConfirmGpuOwnerDestroyed()
            {
                lock (owner.budget.gate) {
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
                owner.budget.charged = owner.budget.charged.Add(reservation.Domain, -reservation.Bytes);
            }

            internal sealed class Reservation
            {
                private readonly Generation generation;
                private State state;

                internal RenderResourceDomain Domain { get; }
                internal long Bytes { get; }

                internal Reservation(Generation generation, RenderResourceDomain domain, long bytes)
                    => (this.generation, Domain, Bytes) = (generation, domain, bytes);

                internal void MarkAllocated()
                {
                    lock (generation.owner.budget.gate) {
                        Require(State.Reserved);
                        state = State.Owned;
                    }
                }

                /// <summary>Refund an allocation that produced no resource.</summary>
                internal void CancelAllocation()
                {
                    lock (generation.owner.budget.gate) {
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

                private enum State { Reserved, Owned, Pending, Released }
            }
        }
    }
}
