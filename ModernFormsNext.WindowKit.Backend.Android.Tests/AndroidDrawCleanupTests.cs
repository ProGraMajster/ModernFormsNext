using ModernFormsNext.WindowKit.Backend.Android.Rendering;

namespace ModernFormsNext.WindowKit.Backend.Android.Tests;

public sealed class AndroidDrawCleanupTests
{
    [Fact]
    public void ContainerFollowsDeferredPeersAndPresentationEvenWhenDisposeRepeats()
    {
        var calls = new List<string>();
        var callbacks = new Queue<Action>();
        var cleanup = new AndroidDrawCleanup(action => { callbacks.Enqueue(action); return true; });

        cleanup.Draw(() =>
        {
            cleanup.Release(() =>
            {
                cleanup.Release(() => calls.Add("inner peer"));
                calls.Add("presentation");
            });
            cleanup.Release(() => calls.Add("remaining peer"));
            cleanup.ReleaseContainer(() => calls.Add("container"));
            cleanup.ReleaseContainer(() => calls.Add("repeated container"));
            cleanup.DrainUnposted();
            Assert.Empty(calls);
        });

        cleanup.DrainUnposted();
        Assert.Empty(calls);
        Assert.Single(callbacks)();
        Assert.Equal(["inner peer", "presentation", "remaining peer", "container"], calls);
    }

    [Fact]
    public void RejectedPostRetainsOldOwnershipUntilASafeLifecycleBoundary()
    {
        var calls = new List<string>();
        var old = new AndroidDrawCleanup(_ => false);
        var replacement = new AndroidDrawCleanup(_ => throw new InvalidOperationException());

        old.Draw(() =>
        {
            old.Release(() => calls.Add("old presentation"));
            old.ReleaseContainer(() => calls.Add("old container"));
            old.DrainUnposted();
            Assert.Empty(calls);
        });

        Assert.Empty(calls);
        replacement.Release(() => calls.Add("replacement ready"));
        old.DrainUnposted();
        old.DrainUnposted();
        Assert.Equal(["replacement ready", "old presentation", "old container"], calls);
    }

    [Fact]
    public void AFailingPeerDoesNotSkipSiblingOrContainerRelease()
    {
        var calls = new List<string>();
        var pending = new Queue<Action>();
        var cleanup = new AndroidDrawCleanup(action => { pending.Enqueue(action); return true; });
        var error = new InvalidOperationException("peer cleanup failed");

        cleanup.Draw(() =>
        {
            cleanup.Release(() => throw error);
            cleanup.Release(() => calls.Add("remaining peer"));
            cleanup.ReleaseContainer(() => calls.Add("container"));
        });

        Assert.Same(error, Assert.Throws<InvalidOperationException>(pending.Dequeue()));
        Assert.Equal(["remaining peer", "container"], calls);
    }

    [Fact]
    public void ReentrantContainerDisposeWaitsForImmediateReleaseToReturn()
    {
        var calls = new List<string>();
        var cleanup = new AndroidDrawCleanup(_ => throw new InvalidOperationException());
        cleanup.Release(() =>
        {
            cleanup.ReleaseContainer(() => calls.Add("container"));
            calls.Add("presentation");
        });
        Assert.Equal(["presentation", "container"], calls);
    }
}
