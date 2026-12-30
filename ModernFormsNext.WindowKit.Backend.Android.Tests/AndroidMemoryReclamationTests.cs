using ModernFormsNext.WindowKit.Backend.Android.Lifecycle;
using ModernFormsNext.WindowKit.Backend.Lifecycle;

namespace ModernFormsNext.WindowKit.Backend.Android.Tests;

public sealed class AndroidMemoryReclamationTests
{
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
