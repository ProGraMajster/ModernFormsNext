using ModernFormsNext.WindowKit.Backend.Android.Windowing;

namespace ModernFormsNext.WindowKit.Backend.Android.Rendering;

// Main-thread ownership for native view cleanup. A posted drain runs after
// Android finishes its display-list traversal, beyond the managed paint callback.
internal sealed class AndroidDrawCleanup(Func<Action, bool> post)
{
    private readonly Queue<Action> deferred = new();
    private Action? releaseContainer;
    private int drawDepth;
    private bool posted, releasing, containerRequested;

    internal void Draw(Action paint)
    {
        drawDepth++;
        try { paint(); }
        finally { drawDepth--; }
    }

    internal void Release(Action release)
    {
        if (drawDepth != 0)
        {
            deferred.Enqueue(release);
            EnsurePosted();
            return;
        }

        RunRelease(release);
    }

    internal void ReleaseContainer(Action release)
    {
        if (containerRequested) return;
        containerRequested = true;
        releaseContainer = release;
        if (drawDepth != 0) EnsurePosted();
        else DrainUnposted();
    }

    // A later lifecycle callback is a safe boundary if Handler rejected a post.
    // Always retain cleanup ownership while draw is still active.
    internal void DrainUnposted()
    {
        if (!posted && drawDepth == 0 && !releasing) Drain();
    }

    private void EnsurePosted()
    {
        if (posted) return;
        posted = true;
        if (!post(Drain)) posted = false;
    }

    private void Drain()
    {
        posted = false;
        if (drawDepth != 0 || releasing) return;
        RunRelease(() => AndroidWindowingPlatform.Complete(DequeueAll()));
    }

    private IEnumerable<Action> DequeueAll()
    {
        while (deferred.TryDequeue(out var release))
            yield return release;
    }

    private void RunRelease(Action release)
    {
        if (releasing)
        {
            release();
            return;
        }

        releasing = true;
        AndroidWindowingPlatform.Complete([
            release,
            () =>
            {
                releasing = false;
                if (drawDepth != 0 || deferred.Count != 0 || releaseContainer is not { } container) return;
                releaseContainer = null;
                container();
            }
        ]);
    }
}
