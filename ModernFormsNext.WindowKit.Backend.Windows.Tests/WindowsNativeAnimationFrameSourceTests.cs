using System.Collections.Concurrent;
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
        using var source = new WindowsNativeAnimationFrameSource(() => 1, queue.Add,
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
        using var source = new WindowsNativeAnimationFrameSource(() => Volatile.Read(ref selected), queue.Add,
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
        using var source = new WindowsNativeAnimationFrameSource(() => 0, queue.Add,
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

    private static Action Take(BlockingCollection<Action> queue)
    {
        Assert.True(queue.TryTake(out var action, TimeSpan.FromSeconds(5)), "Expected a queued animation signal.");
        return action!;
    }

    private sealed class FrameWait(Action released) : IWindowsAnimationFrameWait
    {
        public bool WaitForFrame()
        {
            Thread.Sleep(1);
            return true;
        }

        public void Dispose() => released();
    }
}
