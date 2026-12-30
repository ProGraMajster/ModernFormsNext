using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Collections.Concurrent;
using ModernFormsNext.WindowKit.Backend.Lifecycle;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

public sealed class WindowsMemoryReclamationTests
{
    [Fact]
    public void NativeLowMemoryWaitIsCreatedAndReleased()
    {
        for (int iteration = 0; iteration < 16; iteration++)
        {
            using var monitor = WindowsMemoryMonitor.TryCreate(_ => { }, () => { });
            Assert.NotNull(monitor);
            var handle = monitor.Notification;
            Assert.False(handle.IsInvalid);
            Assert.False(handle.IsClosed);
            nint original = handle.DangerousGetHandle();
            // Keep the object alive independently so a recycled handle value cannot be
            // mistaken for a leak. Never close the old numeric value ourselves.
            nint process = GetCurrentProcess();
            Assert.True(DuplicateHandle(process, handle, process, out var witness, 0, false, 2));
            using (witness)
            {
                Assert.True(CompareObjectHandles(original, witness));
                monitor.Dispose();
                Assert.True(SpinWait.SpinUntil(() => handle.IsClosed &&
                    !CompareObjectHandles(original, witness), TimeSpan.FromSeconds(5)));
                Assert.False(witness.IsClosed);
            }
        }
    }

    [DllImport("kernel32.dll")]
    private static extern nint GetCurrentProcess();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DuplicateHandle(nint source, SafeWaitHandle handle, nint target,
        out SafeWaitHandle duplicate, uint access, bool inherit, uint options);

    [DllImport("kernelbase.dll")]
    private static extern bool CompareObjectHandles(nint original, SafeWaitHandle witness);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void UnavailableWaitRetiresAtStartupOrRecovery(int failedArm)
    {
        using var signal = new ManualResetEvent(true);
        using var queue = new BlockingCollection<Action>();
        var failures = new List<Exception>();
        int attempts = 0;
        RegisteredWaitHandle Register(WaitHandle handle, WaitOrTimerCallback callback)
        {
            if (++attempts == failedArm) throw new Win32Exception(8);
            return ThreadPool.UnsafeRegisterWaitForSingleObject(handle, callback, null, Timeout.Infinite, true);
        }
        using var monitor = WindowsMemoryMonitor.TryStart(signal, () => signal.WaitOne(0),
            queue.Add, () => throw new Exception("Stale delivery"), Timeout.InfiniteTimeSpan, Register, failures.Add);
        if (failedArm == 1) Assert.Null(monitor);
        else
        {
            Assert.NotNull(monitor);
            var pending = Take(queue);
            signal.Reset();
            monitor.CheckRecovery();
            monitor.CheckRecovery();
            pending();
        }
        Assert.Equal(failedArm, attempts);
        Assert.Equal(8, Assert.IsType<Win32Exception>(Assert.Single(failures)).NativeErrorCode);
        Assert.Throws<ObjectDisposedException>(() => signal.Set());
    }

    [Fact]
    public void ProgrammerErrorEscapesAndFailedDetachCannotStrandWait()
    {
        using var invalid = new ManualResetEvent(false);
        Assert.Throws<ArgumentException>(() => WindowsMemoryMonitor.TryStart(invalid, () => false,
            _ => { }, () => { }, TimeSpan.FromSeconds(1), (_, _) => throw new ArgumentException()));
        Assert.Throws<ObjectDisposedException>(() => invalid.Set());

        using var lifecycle = new PlatformApplicationLifecyclePublisher(() => { });
        using var memory = new MemoryReclamationService(lifecycle);
        using var signal = new ManualResetEvent(false);
        using var monitor = new WindowsMemoryMonitor(signal, () => false, _ => { }, () => { }, TimeSpan.FromSeconds(1));
        memory.Stopping += () => throw new FormatException();
        memory.Stopping += monitor.Dispose;
        var error = Assert.Throws<AggregateException>(memory.Dispose);
        Assert.IsType<FormatException>(Assert.Single(error.InnerExceptions));
        Assert.Throws<ObjectDisposedException>(() => signal.Set());
        memory.Dispose();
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
