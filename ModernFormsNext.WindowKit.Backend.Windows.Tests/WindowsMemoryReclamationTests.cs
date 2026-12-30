using System.Collections.Concurrent;
using ModernFormsNext.WindowKit.Backend.Lifecycle;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

public sealed class WindowsMemoryReclamationTests
{
    [Fact]
    public void NativeLowMemoryWaitIsCreatedAndReleased()
    {
        using var monitor = WindowsMemoryMonitor.TryCreate(_ => { }, () => { });
        Assert.NotNull(monitor);
        var handle = monitor.Notification;
        Assert.False(handle.IsInvalid);
        Assert.False(handle.IsClosed);
        monitor.Dispose();
        Assert.True(SpinWait.SpinUntil(() => handle.IsClosed, TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void SubscriberFailureDoesNotPreventRecoveryOrReentry()
    {
        using var lifecycle = new PlatformApplicationLifecyclePublisher(() => { });
        using var memory = new MemoryReclamationService(lifecycle);
        using var broken = memory.Subscribe(_ => throw new FormatException());
        var delivered = new List<MemoryReclamationReason>();
        using var healthy = memory.Subscribe(delivered.Add);
        using var signal = new ManualResetEvent(true);
        using var queue = new BlockingCollection<Action>();
        using var monitor = new WindowsMemoryMonitor(signal, () => signal.WaitOne(0), queue.Add,
            () => memory.Publish(MemoryReclamationReason.SystemLowMemory), Timeout.InfiniteTimeSpan);
        Assert.Throws<AggregateException>(Take(queue));
        broken.Dispose();
        signal.Reset();
        monitor.CheckRecovery();
        signal.Set();
        Take(queue)();
        Assert.Equal([MemoryReclamationReason.SystemLowMemory, MemoryReclamationReason.SystemLowMemory], delivered);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PersistentLowQueuesOnlyOnceAndNeutralRearms(bool startLow)
    {
        using var queue = new BlockingCollection<Action>();
        using var signal = new ManualResetEvent(startLow);
        int ui = Environment.CurrentManagedThreadId;
        var delivered = new List<int>();
        using var monitor = new WindowsMemoryMonitor(signal, () => signal.WaitOne(0),
            queue.Add, () => delivered.Add(Environment.CurrentManagedThreadId), Timeout.InfiniteTimeSpan);
        if (!startLow) signal.Set();
        Take(queue)();
        for (int i = 0; i < 10000; ++i) monitor.CheckRecovery();
        Assert.Empty(queue);
        signal.Reset();
        monitor.CheckRecovery();
        signal.Set();
        Take(queue)();
        Assert.Equal([ui, ui], delivered);
        signal.Reset();
        monitor.CheckRecovery();
        signal.Set();
        var stale = Take(queue);
        signal.Reset();
        monitor.CheckRecovery();
        stale();
        Assert.Equal(2, delivered.Count);
    }

    [Fact]
    public void ExitDuringPostRevokesQueuedDeliveryAndRearm()
    {
        using var lifecycle = new PlatformApplicationLifecyclePublisher(() => { });
        using var memory = new MemoryReclamationService(lifecycle);
        using var token = memory.Subscribe(_ => throw new Exception("Late callback"));
        using var queue = new BlockingCollection<Action>();
        using var signal = new ManualResetEvent(true);
        using var release = new ManualResetEventSlim();
        using var done = new ManualResetEventSlim();
        using var monitor = new WindowsMemoryMonitor(signal, () => throw new Exception("Late query"),
            action =>
            {
                queue.Add(action);
                release.Wait(TimeSpan.FromSeconds(5));
                done.Set();
            }, () => memory.Publish(MemoryReclamationReason.SystemLowMemory), Timeout.InfiniteTimeSpan);
        memory.Stopping += monitor.Dispose;
        var pending = Take(queue);
        lifecycle.Publish(new(PlatformApplicationPhase.Exiting, PlatformApplicationLifecycleState.NoHost));
        Assert.False(done.IsSet);
        release.Set();
        Assert.True(done.Wait(TimeSpan.FromSeconds(5)));
        monitor.CheckRecovery();
        pending();
        Assert.Throws<ObjectDisposedException>(() => signal.Set());
    }

    [Fact]
    public void RecoveryQueryAndConcurrentShutdownCannotUseClosedHandle()
    {
        using var queue = new BlockingCollection<Action>();
        using var signal = new ManualResetEvent(true);
        using var entered = new ManualResetEventSlim();
        using var closing = new ManualResetEventSlim();
        using var monitor = new WindowsMemoryMonitor(signal, () =>
        {
            entered.Set();
            Assert.True(closing.Wait(TimeSpan.FromSeconds(5)));
            return signal.WaitOne(0);
        }, queue.Add, () => throw new Exception("Stale"), Timeout.InfiniteTimeSpan);
        var pending = Take(queue);
        signal.Reset();
        var shutdown = new Thread(() =>
        {
            entered.Wait(TimeSpan.FromSeconds(5));
            closing.Set();
            monitor.Dispose();
        });
        shutdown.Start();
        monitor.CheckRecovery();
        Assert.True(shutdown.Join(TimeSpan.FromSeconds(5)));
        monitor.CheckRecovery();
        pending();
        Assert.Throws<ObjectDisposedException>(() => signal.Set());
    }

    private static Action Take(BlockingCollection<Action> queue)
    {
        Assert.True(queue.TryTake(out var action, TimeSpan.FromSeconds(5)));
        return action;
    }
}
