using System.ComponentModel;
using ModernFormsNext.WindowKit.Threading;

namespace ModernFormsNext.DataBinding;

/// <summary>Describes the state of an opt-in asynchronous binding source.</summary>
public enum AsyncBindingState
{
    /// <summary>No value is available, or the provider returned null.</summary>
    Empty,

    /// <summary>The current provider has not published its result.</summary>
    Loading,

    /// <summary>The current provider produced a value.</summary>
    Loaded,

    /// <summary>The current provider failed.</summary>
    Error
}

/// <summary>Adapts an explicitly requested asynchronous value to an ordinary one-way binding.</summary>
/// <typeparam name="T">The type of the value supplied by the provider.</typeparam>
/// <remarks>
/// Create, bind, load, cancel, and dispose the source on the UI dispatcher thread.
/// Each load supersedes the earlier one. Loading clears the earlier value and error,
/// and a null result is published as <see cref="AsyncBindingState.Empty"/>. Pending
/// completions are applied on the owning dispatcher. The source does not own or dispose
/// values returned by its providers.
/// </remarks>
public sealed class AsyncBindingSource<T> : INotifyPropertyChanged, IDisposable
{
    private static readonly PropertyChangedEventArgs stateChanged = new(null);
    private readonly Dispatcher dispatcher;
    private Request? active;
    private bool disposed;

    /// <summary>Creates an empty source owned by the UI dispatcher.</summary>
    public AsyncBindingSource()
    {
        dispatcher = Dispatcher.UIThread;
        dispatcher.VerifyAccess();
    }

    /// <summary>Gets the current value, or the default value of its type until a value is loaded.</summary>
    public T? Value { get; private set; }

    /// <summary>Gets the state of the current asynchronous request.</summary>
    public AsyncBindingState State { get; private set; }

    /// <summary>Gets the current provider exception, or null when the source has no error.</summary>
    public Exception? Error { get; private set; }

    /// <summary>Occurs on the owning dispatcher after the source properties have changed together.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Starts a load and requests cancellation of the previous active load.</summary>
    /// <param name="provider">A callback invoked on the UI thread that supplies the value asynchronously.</param>
    /// <returns>A task that completes after the provider result has been applied or discarded.</returns>
    /// <remarks>
    /// The provider should return promptly and observe its cancellation token. Provider failures are
    /// published through <see cref="Error"/>. A canceled or superseded provider can still run to
    /// completion, but its result cannot update the source.
    /// </remarks>
    public Task LoadAsync(Func<CancellationToken, ValueTask<T>> provider)
    {
        VerifyUsable();
        ArgumentNullException.ThrowIfNull(provider);

        var previous = active;
        var request = new Request();
        active = request;
        try
        {
            previous?.Cancel();
            if (ReferenceEquals(active, request))
            {
                Publish(AsyncBindingState.Loading);
                // Observers may cancel, dispose, or start a different load from this notification.
                if (ReferenceEquals(active, request))
                    return LoadCoreAsync(request, provider);
            }
        }
        catch (Exception startFailure)
        {
            request.Complete();
            if (ReferenceEquals(active, request))
            {
                active = null;
                try { Publish(AsyncBindingState.Empty); }
                catch (Exception observerFailure) { throw new AggregateException(startFailure, observerFailure); }
            }

            throw;
        }

        request.Complete();
        return Task.CompletedTask;
    }

    /// <summary>Cancels an active load and clears the source immediately.</summary>
    /// <remarks>
    /// The provider can complete later, and its result is discarded. If both state notification and
    /// provider cancellation fail, both exceptions are reported.
    /// </remarks>
    public void Cancel()
    {
        VerifyUsable();
        var request = active;
        if (request is null)
            return;

        active = null;
        try { Publish(AsyncBindingState.Empty); }
        catch (Exception notificationFailure)
        {
            try { request.Cancel(); }
            catch (Exception cancellationFailure)
            {
                throw new AggregateException(notificationFailure, cancellationFailure);
            }
            throw;
        }
        request.Cancel();
    }

    /// <summary>Cancels the active load and releases the current value, error and notification subscriptions.</summary>
    /// <remarks>Dispose on the owning UI thread. No further property notifications are published.</remarks>
    public void Dispose()
    {
        dispatcher.VerifyAccess();
        if (disposed)
            return;

        disposed = true;
        var request = active;
        active = null;
        Value = default;
        Error = null;
        State = AsyncBindingState.Empty;
        PropertyChanged = null;
        request?.Cancel();
    }

    private async Task LoadCoreAsync(Request request, Func<CancellationToken, ValueTask<T>> provider)
    {
        T? value = default;
        Exception? error = null;
        try
        {
            try { value = await provider(request.Token).ConfigureAwait(false); }
            catch (Exception failure) { error = failure; }

            if (request.Token.IsCancellationRequested)
                return;

            await dispatcher.InvokeAsync<bool>(() => ApplyResult(request, value, error)).GetTask().ConfigureAwait(false);
        }
        finally { request.Complete(); }
    }

    private bool ApplyResult(Request request, T? value, Exception? error)
    {
        // The active request is the generation token. Always check after entering the
        // dispatcher because a queued result may have been canceled or superseded.
        if (!ReferenceEquals(active, request))
            return false;

        active = null;
        var state = error is not null ? AsyncBindingState.Error
            : value is null ? AsyncBindingState.Empty
            : AsyncBindingState.Loaded;
        Publish(state, value, error);
        return true;
    }

    private void Publish(AsyncBindingState state, T? value = default, Exception? error = null)
    {
        Value = value;
        Error = error;
        State = state;
        PropertyChanged?.Invoke(this, stateChanged);
    }

    private void VerifyUsable()
    {
        dispatcher.VerifyAccess();
        ObjectDisposedException.ThrowIf(disposed, this);
    }

    private sealed class Request
    {
        private readonly object sync = new();
        private readonly CancellationTokenSource source = new();
        private bool completed, canceling;

        internal Request() => Token = source.Token;
        internal CancellationToken Token { get; }

        internal void Cancel()
        {
            lock (sync)
            {
                if (completed || canceling) return;
                canceling = true;
            }

            try { source.Cancel(); }
            finally
            {
                lock (sync)
                {
                    canceling = false;
                    if (completed) source.Dispose();
                }
            }
        }

        internal void Complete()
        {
            // A dispatcher rejection can finish the request off-thread while a
            // cancellation callback is still running on the UI thread.
            lock (sync)
            {
                completed = true;
                if (!canceling) source.Dispose();
            }
        }
    }
}
