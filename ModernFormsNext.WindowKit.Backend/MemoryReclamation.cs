using ModernFormsNext.WindowKit.Backend.Lifecycle;

namespace ModernFormsNext.WindowKit.Backend;

/// <summary>Identifies an opportunity to release reconstructible, unused application resources.</summary>
/// <remarks>Reasons have no severity ordering. Platforms may omit or coalesce notifications.</remarks>
public enum MemoryReclamationReason
{
    /// <summary>The system reported low available memory.</summary>
    SystemLowMemory,
    /// <summary>The UI became hidden or the process entered the background.</summary>
    UiHidden
}

/// <summary>Offers optional, best-effort memory reclamation notifications on the application UI thread.</summary>
/// <remarks>
/// Resolve after backend initialization. A missing provider returns null from
/// <see cref="PlatformServiceRegistry.GetService{TService}"/>. Delivery is neither guaranteed nor replayed.
/// Windows reports low memory and Android reports hidden UI. Keep callbacks short and release only
/// resources you own that are no longer in use. The framework does not collect or purge anything.
/// </remarks>
/// <example><code>
/// using var subscription = PlatformServiceRegistry.GetService&lt;IMemoryReclamationService&gt;()
///     ?.Subscribe(reason =&gt; ReleaseUnusedBuffers());
/// RunDocumentSession();
/// </code></example>
public interface IMemoryReclamationService
{
    /// <summary>Registers one callback until its token is disposed or the runtime exits.</summary>
    /// <param name="callback">Called synchronously on the UI thread in subscription order.</param>
    /// <returns>An idempotent token. Dispose on the UI thread to prevent subsequent calls, including
    /// pending delivery. Disposal does not interrupt a callback already running.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="callback"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Subscription is attempted off the UI thread.</exception>
    /// <exception cref="ObjectDisposedException">The service has shut down.</exception>
    /// <remarks>Remaining subscribers run even after a failure. Failures are aggregated and raised
    /// on the dispatcher or reported through native lifecycle diagnostics on Android.</remarks>
    IDisposable Subscribe(Action<MemoryReclamationReason> callback);
}

internal sealed class MemoryReclamationService : IMemoryReclamationService, IDisposable
{
    private readonly int uiThread = Environment.CurrentManagedThreadId;
    private readonly List<Subscription> subscriptions = [];
    private readonly PlatformApplicationLifecyclePublisher lifecycle;
    private bool disposed;

    internal MemoryReclamationService(PlatformApplicationLifecyclePublisher lifecycle)
    {
        this.lifecycle = lifecycle;
        lifecycle.LifecycleChanged += OnLifecycleChanged;
    }

    internal event Action? Stopping;

    private void OnLifecycleChanged(object? sender, PlatformApplicationLifecycleEventArgs args)
    {
        if (args.Current.Phase is PlatformApplicationPhase.Exiting or PlatformApplicationPhase.Exited)
            Dispose();
    }

    public IDisposable Subscribe(Action<MemoryReclamationReason> callback)
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(callback);
        var token = new Subscription(this, callback);
        subscriptions.Add(token);
        return token;
    }

    internal void Publish(MemoryReclamationReason reason)
    {
        VerifyAccess();
        if (disposed) return;
        List<Exception>? failures = null;
        foreach (var token in subscriptions.ToArray())
        {
            try { token.Callback?.Invoke(reason); }
            catch (Exception error) { (failures ??= []).Add(error); }
        }
        if (failures is not null) throw new AggregateException(failures);
    }

    private void VerifyAccess()
    {
        if (Environment.CurrentManagedThreadId != uiThread)
            throw new InvalidOperationException("Memory reclamation requires the UI thread.");
    }

    public void Dispose()
    {
        VerifyAccess();
        if (disposed) return;
        disposed = true;
        lifecycle.LifecycleChanged -= OnLifecycleChanged;
        foreach (var token in subscriptions.ToArray()) token.Dispose();
        var stop = Stopping;
        Stopping = null;
        if (stop is null) return;
        // A failing detach must never strand later native waits or registrations.
        List<Exception>? failures = null;
        foreach (Action cleanup in stop.GetInvocationList())
        {
            try { cleanup(); }
            catch (Exception error) { (failures ??= []).Add(error); }
        }
        if (failures is not null) throw new AggregateException(failures);
    }

    private sealed class Subscription(MemoryReclamationService owner, Action<MemoryReclamationReason> callback) : IDisposable
    {
        private MemoryReclamationService? service = owner;
        internal Action<MemoryReclamationReason>? Callback { get; private set; } = callback;

        public void Dispose()
        {
            service?.VerifyAccess();
            service?.subscriptions.Remove(this);
            Callback = null;
            service = null;
        }
    }
}
