using ModernFormsNext.WindowKit.Backend.Android.Lifecycle;
using ModernFormsNext.WindowKit.Backend.Lifecycle;

namespace ModernFormsNext.WindowKit.Backend.Android.Tests;

public sealed class AndroidMemoryReclamationTests
{
    [Fact]
    public void ProcessRegistrationSurvivesHostReplacementAndRevokesBeforeUnregister()
    {
        using var lifecycle = new PlatformApplicationLifecyclePublisher(() => { });
        var memory = new AndroidMemoryReclamation(lifecycle);
        int registrations = 0, removals = 0, deliveries = 0;
        Action<int>? callback = null;
        memory.Attach(() =>
        {
            registrations++;
            callback = memory.Trim;
        }, () =>
        {
            removals++;
            callback!(40);
            callback = null;
        });
        using var token = memory.Service.Subscribe(_ => deliveries++);
        var late = callback!;
        lifecycle.Publish(new(PlatformApplicationPhase.Running, PlatformApplicationLifecycleState.Foreground, true, 1, 1));
        lifecycle.Publish(new(PlatformApplicationPhase.Running, PlatformApplicationLifecycleState.NoHost, false, 0, 1));
        lifecycle.Publish(new(PlatformApplicationPhase.Running, PlatformApplicationLifecycleState.Foreground, true, 1, 2));
        Assert.Equal(1, registrations);
        Assert.Equal(0, removals);
        lifecycle.Publish(new(PlatformApplicationPhase.Running, PlatformApplicationLifecycleState.Background, false, 1, 2));
        callback!(20);
        Assert.Equal(1, deliveries);
        memory.Service.Dispose();
        memory.Service.Dispose();
        Assert.Null(callback);
        Assert.Equal(1, removals);
        lifecycle.Dispose();
        late(40);
        Assert.Equal(1, deliveries);
    }

    [Theory]
    [InlineData(20)]
    [InlineData(40)]
    public void TrimAndLastStopCoalesceUntilReturn(int level)
    {
        var activities = new AndroidActivityLifecycleReducer<object>();
        using var lifecycle = new PlatformApplicationLifecyclePublisher(() => { });
        var memory = new AndroidMemoryReclamation(lifecycle);
        var reasons = new List<MemoryReclamationReason>();
        using var token = memory.Service.Subscribe(reasons.Add);
        var first = new object();
        var replacement = new object();
        void Observe(object host, AndroidActivityPhase phase)
        {
            activities.Observe(host, phase);
            lifecycle.Publish(activities.Snapshot);
        }

        Observe(first, AndroidActivityPhase.Resumed);
        Observe(first, AndroidActivityPhase.Paused);
        foreach (int legacy in new[] { 5, 10, 15, 60, 80 }) memory.Trim(legacy);
        Assert.Empty(reasons);
        memory.Trim(level);
        Assert.Equal([MemoryReclamationReason.UiHidden], reasons);
        Observe(first, AndroidActivityPhase.Stopped);
        memory.Trim(20);
        memory.Trim(40);
        Assert.Single(reasons);

        Observe(first, AndroidActivityPhase.Started);
        Observe(first, AndroidActivityPhase.Resumed);
        Observe(replacement, AndroidActivityPhase.Resumed);
        Observe(first, AndroidActivityPhase.Stopped);
        activities.Destroy(first);
        lifecycle.Publish(activities.Snapshot);
        Observe(first, AndroidActivityPhase.Stopped);
        memory.Trim(level);
        Assert.Single(reasons);
        Observe(replacement, AndroidActivityPhase.Paused);
        Assert.Single(reasons);
        Observe(replacement, AndroidActivityPhase.Stopped);
        memory.Trim(level);
        Assert.Equal([MemoryReclamationReason.UiHidden, MemoryReclamationReason.UiHidden], reasons);

        lifecycle.Publish(new(PlatformApplicationPhase.Exited, PlatformApplicationLifecycleState.NoHost,
            hostGeneration: activities.Snapshot.HostGeneration));
        memory.Trim(level);
        Assert.Throws<ObjectDisposedException>(() => memory.Service.Subscribe(reasons.Add));
        Assert.Equal(2, reasons.Count);
        GC.KeepAlive(replacement);
    }
}
