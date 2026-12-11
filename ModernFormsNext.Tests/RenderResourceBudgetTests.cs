using ModernFormsNext.WindowKit.Rendering;
using Xunit;

namespace ModernFormsNext.Tests;

public sealed class RenderResourceBudgetTests
{
    [Fact]
    public void UnknownAdapterChargesCountAgainstEveryKnownDevice()
    {
        var budget = new RenderResourceBudget(new(new(0, 100), new(0, 200), PerDeviceGpu: 60));
        var first = budget.CreateOwner().OpenGeneration("first");
        var second = budget.CreateOwner().OpenGeneration("second");
        var unknown = budget.CreateOwner().OpenGeneration();
        var firstTexture = first.TryReserve(RenderResourceDomain.Gpu, 50)!;
        Assert.Null(unknown.TryReserve(RenderResourceDomain.Gpu, 11));
        var unknownTexture = unknown.TryReserve(RenderResourceDomain.Gpu, 10)!;
        Assert.Null(first.TryReserve(RenderResourceDomain.Gpu, 1));
        Assert.Null(second.TryReserve(RenderResourceDomain.Gpu, 51));
        var secondTexture = second.TryReserve(RenderResourceDomain.Gpu, 50)!;

        firstTexture.CancelAllocation();
        secondTexture.CancelAllocation();
        unknownTexture.CancelAllocation();
        Assert.Equal(default, budget.Charged);
    }

    [Fact]
    public void CpuAndGpuPressureChangeAdmissionIndependentlyAndRecover()
    {
        var budget = new RenderResourceBudget(new(new(100, 100), new(200, 200), PerDeviceGpu: 120));
        var generation = budget.CreateOwner().OpenGeneration("adapter");
        var cpu = generation.TryReserve(RenderResourceDomain.Cpu, 60)!;
        var gpu = generation.TryReserve(RenderResourceDomain.Gpu, 55)!;
        Assert.True(cpu.TryBeginAllocation());
        cpu.MarkAllocated();
        Assert.True(gpu.TryBeginAllocation());
        gpu.MarkAllocated();

        budget.ObserveCpuMemory(92, 100);
        Assert.True(generation.IsCpuUnderPressure);
        Assert.False(generation.IsGpuUnderPressure);
        Assert.Null(generation.TryReserve(RenderResourceDomain.Cpu, 1));
        budget.ObserveCpuMemory(86, 100);
        Assert.True(generation.IsCpuUnderPressure);

        budget.UpdateGpuPressure(constrained: true);
        Assert.True(generation.IsGpuUnderPressure);
        Assert.Equal(new RenderResourceBytes(60, 55), budget.Charged);
        budget.ObserveCpuMemory(79, 100);
        Assert.False(generation.IsCpuUnderPressure);
        Assert.True(generation.IsGpuUnderPressure);
        budget.UpdateGpuPressure(constrained: false);
        Assert.False(generation.IsGpuUnderPressure);

        cpu.ReleaseCpuOwnership();
        gpu.BeginGpuRetirement();
        gpu.ConfirmGpuRetirement();
        Assert.Equal(default, budget.Charged);
    }

    [Fact]
    public void DeviceBudgetIncludesPendingResourcesAcrossOwnersAndGenerations()
    {
        var budget = new RenderResourceBudget(new(new(0, 100), new(0, 200), PerDeviceGpu: 60));
        var window = budget.CreateOwner();
        var gpu = window.OpenGeneration("first").TryReserve(RenderResourceDomain.Gpu, 50)!;
        Assert.True(gpu.TryBeginAllocation());
        gpu.MarkAllocated();
        gpu.BeginGpuRetirement();

        Assert.Null(window.OpenGeneration("first").TryReserve(RenderResourceDomain.Gpu, 11));
        Assert.Null(budget.CreateOwner().OpenGeneration("first").TryReserve(RenderResourceDomain.Gpu, 11));
        var otherAdapter = window.OpenGeneration("second").TryReserve(RenderResourceDomain.Gpu, 50)!;
        otherAdapter.CancelAllocation();
        gpu.ConfirmGpuRetirement();
        Assert.Equal(default, budget.Charged);
    }

    [Fact]
    public async Task TeardownCannotStartUntilNativeAllocationLeavesItsCriticalSection()
    {
        var budget = new RenderResourceBudget(new(new(0, 100), new(0, 100)));
        var generation = budget.CreateOwner().OpenGeneration();
        var active = generation.TryReserve(RenderResourceDomain.Gpu, 50)!;
        var queued = generation.TryReserve(RenderResourceDomain.Gpu, 50)!;
        Assert.True(active.TryBeginAllocation());

        Assert.False(await Task.Run(generation.TryBeginGpuOwnerTeardown));
        Assert.False(queued.TryBeginAllocation());
        Assert.Null(generation.TryReserve(RenderResourceDomain.Gpu, 1));
        Assert.Throws<InvalidOperationException>(generation.ConfirmGpuOwnerDestroyed);
        Assert.Equal(100, budget.Charged.Gpu);

        active.MarkAllocated();
        Assert.True(generation.TryBeginGpuOwnerTeardown());
        generation.ConfirmGpuOwnerDestroyed();
        queued.CancelAllocation(); // May run after native destruction revoked this reservation.
        Assert.Equal(default, budget.Charged);
    }

    [Fact]
    public void PendingGpuResourcesConstrainReplacementAndPeerOwnersUntilCompletion()
    {
        var budget = new RenderResourceBudget(new(new(200, 200), new(300, 240)));
        var owner = budget.CreateOwner();
        var original = owner.OpenGeneration();
        var replacement = owner.OpenGeneration();
        var peer = budget.CreateOwner().OpenGeneration();

        var texture = original.TryReserve(RenderResourceDomain.Gpu, 180)!;
        Assert.True(texture.TryBeginAllocation());
        texture.MarkAllocated();
        texture.BeginGpuRetirement();

        Assert.Equal(180, owner.Charged.Gpu);
        Assert.Null(replacement.TryReserve(RenderResourceDomain.Gpu, 21));
        Assert.Null(peer.TryReserve(RenderResourceDomain.Gpu, 61));

        var cpu = replacement.TryReserve(RenderResourceDomain.Cpu, 200)!;
        Assert.True(cpu.TryBeginAllocation());
        cpu.MarkAllocated();
        Assert.Equal(new RenderResourceBytes(200, 180), budget.Charged);
        cpu.ReleaseCpuOwnership();

        texture.ConfirmGpuRetirement();
        Assert.Equal(default, budget.Charged);
        Assert.NotNull(replacement.TryReserve(RenderResourceDomain.Gpu, 200));
    }

    [Fact]
    public void QuarantinedGenerationRetainsCreditsUntilOwnerTeardown()
    {
        var budget = new RenderResourceBudget(new(new(200, 100), new(300, 100)));
        var owner = budget.CreateOwner();
        var generation = owner.OpenGeneration();
        var replacement = owner.OpenGeneration();
        var texture = generation.TryReserve(RenderResourceDomain.Gpu, 100)!;
        Assert.True(texture.TryBeginAllocation());
        texture.MarkAllocated();
        texture.BeginGpuRetirement();

        generation.Quarantine();
        Assert.Throws<InvalidOperationException>(texture.ConfirmGpuRetirement);
        Assert.Null(generation.TryReserve(RenderResourceDomain.Cpu, 1));
        Assert.Null(replacement.TryReserve(RenderResourceDomain.Gpu, 1));
        Assert.Equal(100, budget.Charged.Gpu);

        Assert.True(generation.TryBeginGpuOwnerTeardown());
        generation.ConfirmGpuOwnerDestroyed();
        Assert.Equal(default, budget.Charged);
        Assert.Equal(default, owner.Charged);
        Assert.Null(generation.TryReserve(RenderResourceDomain.Gpu, 1));
        var newTexture = replacement.TryReserve(RenderResourceDomain.Gpu, 100)!;
        newTexture.CancelAllocation();
        Assert.Equal(default, budget.Charged);
    }

    [Fact]
    public void NativeTeardownLeavesSeparatelyOwnedCpuSnapshotCharged()
    {
        var budget = new RenderResourceBudget(new(new(100, 100), new(100, 100)));
        var owner = budget.CreateOwner();
        var original = owner.OpenGeneration();
        var cpuImage = original.TryReserve(RenderResourceDomain.Cpu, 100)!;
        var gpuImage = original.TryReserve(RenderResourceDomain.Gpu, 100)!;
        Assert.True(cpuImage.TryBeginAllocation());
        cpuImage.MarkAllocated();
        Assert.True(gpuImage.TryBeginAllocation());
        gpuImage.MarkAllocated();
        original.Quarantine();

        Assert.True(original.TryBeginGpuOwnerTeardown());
        original.ConfirmGpuOwnerDestroyed();
        Assert.Equal(new RenderResourceBytes(100, 0), budget.Charged);
        var replacement = owner.OpenGeneration();
        Assert.Null(replacement.TryReserve(RenderResourceDomain.Cpu, 1));
        var pendingTexture = replacement.TryReserve(RenderResourceDomain.Gpu, 100)!;
        pendingTexture.CancelAllocation();

        cpuImage.ReleaseCpuOwnership();
        Assert.Equal(default, budget.Charged);
    }

    [Fact]
    public void ConcurrentAdmissionAcrossOwnersDoesNotOverspendTheProcessBudget()
    {
        var budget = new RenderResourceBudget(new(new(0, 100), new(0, 100)));
        var reservations = new RenderResourceBudget.Owner.Generation.Reservation?[24];
        Parallel.For(0, reservations.Length, i => {
            var owner = budget.CreateOwner();
            reservations[i] = owner.OpenGeneration().TryReserve(RenderResourceDomain.Gpu, 10);
        });

        Assert.Equal(10, reservations.Count(reservation => reservation is not null));
        Assert.Equal(100, budget.Charged.Gpu);
        Parallel.ForEach(reservations, reservation => reservation?.CancelAllocation());
        Assert.Equal(default, budget.Charged);
    }

    [Fact]
    public void LowerLimitsPreserveLiveChargesAndFailedAllocationCanBeCanceled()
    {
        var budget = new RenderResourceBudget(new(new(100, 100), new(200, 200)));
        var first = budget.CreateOwner().OpenGeneration();
        var second = budget.CreateOwner().OpenGeneration();

        var live = first.TryReserve(RenderResourceDomain.Cpu, 60)!;
        Assert.True(live.TryBeginAllocation());
        live.MarkAllocated();
        var candidate = second.TryReserve(RenderResourceDomain.Cpu, 50)!;
        budget.UpdateLimits(new(new(64, 80), new(90, 160)));
        Assert.Equal(110, budget.Charged.Cpu);
        Assert.Null(first.TryReserve(RenderResourceDomain.Cpu, 1));
        Assert.Throws<InvalidOperationException>(live.CancelAllocation);

        candidate.CancelAllocation();
        Assert.Equal(60, budget.Charged.Cpu);
        Assert.Null(first.TryReserve(RenderResourceDomain.Cpu, 5));
        Assert.Null(second.TryReserve(RenderResourceDomain.Cpu, 31));

        var admitted = second.TryReserve(RenderResourceDomain.Cpu, 30)!;
        admitted.CancelAllocation();
        live.ReleaseCpuOwnership();
        Assert.Equal(default, budget.Charged);
    }
}
