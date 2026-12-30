using ModernFormsNext.CrossPlatform.Sample;
using ModernFormsNext.WindowKit.Backend;
using ModernFormsNext.WindowKit.Backend.Lifecycle;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class MemoryReclamationTests
{
    [Fact]
    public void DocumentSessionKeepsLeasedBytesAndReleasesOnlyIdleBuffers()
    {
        using var host = ModernFormsTestHost.Create();
        using var cache = new DocumentBufferCache();
        using var active = cache.Rent();
        active.Bytes[0] = 42;
        cache.Rent().Dispose();
        Assert.Equal(1, cache.IdleCount);
        host.Services.RequestMemoryReclamation(MemoryReclamationReason.UiHidden);
        Assert.Equal(0, cache.IdleCount);
        Assert.Equal(42, active.Bytes[0]);
        active.Dispose();
        Assert.Equal(1, cache.IdleCount);
        host.Services.RequestMemoryReclamation(MemoryReclamationReason.SystemLowMemory);
        Assert.Equal(0, cache.IdleCount);
    }

    [Fact]
    public void UiThreadFailureAndRevocationDoNotSuppressOtherSubscribers()
    {
        using var host = ModernFormsTestHost.Create();
        var service = PlatformServiceRegistry.GetRequiredService<IMemoryReclamationService>();
        var calls = new List<int>();
        IDisposable? revoked = null;
        using var first = service.Subscribe(_ =>
        {
            revoked!.Dispose();
            throw new FormatException();
        });
        revoked = service.Subscribe(_ => calls.Add(-1));
        using var last = service.Subscribe(_ => calls.Add(Environment.CurrentManagedThreadId));
        Exception? failure = null;
        var worker = new Thread(() => failure = Record.Exception(() => { service.Subscribe(_ => { }); }));
        worker.Start();
        Assert.True(worker.Join(TimeSpan.FromSeconds(5)));
        Assert.IsType<InvalidOperationException>(failure);

        var error = Assert.Throws<AggregateException>(() =>
            host.Services.RequestMemoryReclamation(MemoryReclamationReason.SystemLowMemory));
        Assert.IsType<FormatException>(Assert.Single(error.InnerExceptions));
        first.Dispose();
        host.Services.RequestMemoryReclamation(MemoryReclamationReason.UiHidden);
        int ui = Environment.CurrentManagedThreadId;
        Assert.Equal([ui, ui], calls);
        host.Services.Lifecycle.Publish(new(PlatformApplicationPhase.Exiting,
            PlatformApplicationLifecycleState.NoHost, hostGeneration: 1));
        host.Services.RequestMemoryReclamation(MemoryReclamationReason.UiHidden);
        Assert.Equal(2, calls.Count);
        Assert.Throws<ObjectDisposedException>(() => service.Subscribe(_ => { }));
    }

    [Fact]
    public void HostRestoresOptionalResolverEvenInCapturedContext()
    {
        var baseline = PlatformServiceRegistry.GetService<IMemoryReclamationService>();
        Assert.Null(baseline);
        IMemoryReclamationService scoped;
        ExecutionContext captured;
        using (var host = ModernFormsTestHost.Create())
        {
            scoped = PlatformServiceRegistry.GetRequiredService<IMemoryReclamationService>();
            Assert.NotSame(baseline, scoped);
            captured = ExecutionContext.Capture()!;
        }

        Assert.Throws<ObjectDisposedException>(() => scoped.Subscribe(_ => { }));
        ExecutionContext.Run(captured, _ =>
            Assert.Same(baseline, PlatformServiceRegistry.GetService<IMemoryReclamationService>()), null);
        Assert.Same(baseline, PlatformServiceRegistry.GetService<IMemoryReclamationService>());
        using var unsupported = new DocumentBufferCache();
        using var buffer = unsupported.Rent();
        Assert.Equal(65536, buffer.Bytes.Length);
    }
}
