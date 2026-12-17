using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using ModernFormsNext.WindowKit.Backend.Windows;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

public sealed class WindowsNativeAnimationFrameSourceTests
{
    [Fact]
    public void OneSignalWaitsForUiAcknowledgementAndStopDropsTheQueuedCallback()
    {
        using var queue = new BlockingCollection<Action>();
        using var released = new ManualResetEventSlim();
        using var source = new WindowsNativeAnimationFrameSource(() => 1, TickQueue(queue),
            _ => new FrameWait(released.Set));
        int deliveries = 0;
        source.Start(() => deliveries++);
        var next = Take(queue);
        source.Start(() => deliveries += 2);
        Assert.True(source.IsCallbackPending);
        Assert.Empty(queue);

        next();
        var stale = Take(queue);
        Assert.Equal(2, deliveries);
        source.Stop();
        stale();
        Assert.False(source.IsCallbackPending);
        Assert.Equal(2, deliveries);
        Assert.True(released.Wait(TimeSpan.FromSeconds(5)));
        Assert.Empty(queue);
    }

    [Fact]
    public void HandoffReleasesTheOldOutputAndRetainsOneCallbackAfterRestart()
    {
        using var queue = new BlockingCollection<Action>();
        using var released = new ManualResetEventSlim();
        var monitors = new ConcurrentQueue<nint>();
        int selected = 1;
        using var source = new WindowsNativeAnimationFrameSource(() => Volatile.Read(ref selected), TickQueue(queue),
            monitor =>
            {
                monitors.Enqueue(monitor);
                return new FrameWait(() => { if (monitor == 1) released.Set(); });
            });

        source.Start(() => throw new InvalidOperationException("The stopped callback ran."));
        var previous = Take(queue);
        source.Stop();
        Volatile.Write(ref selected, 2);
        int deliveries = 0;
        source.Start(() => deliveries++);
        // Restart preserves backpressure until the old posted message is consumed.
        Assert.Empty(queue);
        previous();

        var current = Take(queue);
        Assert.True(released.Wait(TimeSpan.FromSeconds(5)));
        Assert.Equal(new nint[] { 1, 2 }, monitors.ToArray());
        current();
        source.Stop();
        Assert.Equal(1, deliveries);
    }

    [Fact]
    public void AnUnavailableOutputStillTicksAsynchronouslyAndCanStop()
    {
        using var queue = new BlockingCollection<Action>();
        using var source = new WindowsNativeAnimationFrameSource(() => 0, TickQueue(queue),
            _ => throw new InvalidOperationException("No output should be opened."));
        int deliveries = 0;
        source.Start(() => deliveries++);
        Assert.Equal(0, deliveries);
        var delivery = Take(queue);
        delivery();
        source.Stop();
        Assert.Equal(1, deliveries);
        Assert.False(source.IsCallbackPending);
    }

    [Fact]
    public void StalledWaitKeepsItsOutputWhileFallbackSurvivesStopRestartAndDispose()
    {
        using var queue = new BlockingCollection<Action>();
        using var entered = new ManualResetEventSlim();
        using var unblock = new ManualResetEventSlim();
        using var released = new ManualResetEventSlim();
        int opened = 0, deliveries = 0;
        using var source = new WindowsNativeAnimationFrameSource(() => 1, TickQueue(queue), _ =>
        {
            Interlocked.Increment(ref opened);
            return new FrameWait(released.Set, () =>
            {
                entered.Set();
                return unblock.Wait(TimeSpan.FromSeconds(10));
            });
        });

        try
        {
            source.Start(() => deliveries++);
            Assert.True(entered.Wait(TimeSpan.FromSeconds(5)));
            Take(queue)();
            var stale = Take(queue);
            source.Stop();
            source.Start(() => deliveries += 10);
            stale();
            Take(queue)();
            Assert.Equal(11, deliveries);
            Assert.Equal(1, Volatile.Read(ref opened));
            Assert.Equal(1, source.GetObservation().NativeTimeouts);
            Assert.True(source.GetObservation().NativeWaitPending);
            Assert.False(released.IsSet);
            source.Dispose();
            Assert.False(released.IsSet);
        }
        finally { unblock.Set(); }

        Assert.True(released.Wait(TimeSpan.FromSeconds(5)));
        Assert.False(source.IsCallbackPending);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AbortedOrUnconsumedDispatcherOperationRecoversWithoutDuplicateDelivery(bool cancelled)
    {
        using var queue = new BlockingCollection<Action>();
        int posts = 0, deliveries = 0;
        Action? retired = null;
        var post = TickQueue(queue);
        using var source = new WindowsNativeAnimationFrameSource(() => 1, action =>
        {
            if (Interlocked.Increment(ref posts) != 1)
                return post(action);
            retired = action;
            return cancelled ? Task.FromCanceled(new CancellationToken(canceled: true)) : Task.CompletedTask;
        }, _ => new FrameWait(() => { }));

        source.Start(() => deliveries++);
        var next = Take(queue);
        Assert.Equal(1, source.GetObservation().RejectedPosts);
        retired!.Invoke();
        Assert.Equal(0, deliveries);
        next();
        source.Stop();
        Assert.Equal(1, deliveries);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OutputFailureUsesFallbackAndRetriesWithoutAMonitorChange(bool failOpen)
    {
        using var queue = new BlockingCollection<Action>();
        int opens = 0;
        using var source = new WindowsNativeAnimationFrameSource(() => 1, TickQueue(queue), _ =>
        {
            int attempt = Interlocked.Increment(ref opens);
            if (attempt == 1 && failOpen) throw new ExternalException("Injected open failure.");
            return new FrameWait(() => { }, () =>
            {
                if (attempt == 1) throw new ExternalException("Injected wait failure.");
                return true;
            });
        });
        source.Start(() => { });
        for (int attempt = 0; attempt < 64 && source.GetObservation().NativeSignals == 0; attempt++)
            Take(queue)();
        source.Stop();
        Assert.Equal(2, Volatile.Read(ref opens));
        Assert.True(source.GetObservation().FallbackSignals > 0);
        Assert.True(source.GetObservation().NativeSignals > 0);
    }

    [Fact]
    public void AJustInTimeVBlankDoesNotCountAsAnInvalidSignalBurst()
    {
        Assert.Equal(0, WindowsNativeAnimationFrameSource.UpdateRapidSignalStreak(2, 6.94, 0.02));
        Assert.Equal(0, WindowsNativeAnimationFrameSource.UpdateRapidSignalStreak(2, 0.05, 0.8));
        Assert.Equal(1, WindowsNativeAnimationFrameSource.UpdateRapidSignalStreak(0, 0.3, 0.02));
        Assert.Equal(2, WindowsNativeAnimationFrameSource.UpdateRapidSignalStreak(1, 0.3, 0.02));
        Assert.Equal(3, WindowsNativeAnimationFrameSource.UpdateRapidSignalStreak(2, 0.3, 0.02));
    }

    private static Func<Action, Task> TickQueue(BlockingCollection<Action> queue) => action =>
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        queue.Add(() =>
        {
            try { action(); }
            finally { completion.SetResult(); }
        });
        return completion.Task;
    };

    private static Action Take(BlockingCollection<Action> queue)
    {
        Assert.True(queue.TryTake(out var action, TimeSpan.FromSeconds(5)), "Expected a queued animation signal.");
        return action!;
    }

    private sealed class FrameWait(Action released, Func<bool>? wait = null) : IWindowsAnimationFrameWait
    {
        public bool WaitForFrame() => wait?.Invoke() ?? true;

        public void Dispose() => released();
    }
}
