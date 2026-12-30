using ModernFormsNext.WindowKit.Threading;

namespace ModernFormsNext;

/// <summary>Describes the outcome of one review request. Faults travel through the command task.</summary>
public enum ReviewOutcome
{
    /// <summary>The owner was disposed or the initial availability check failed.</summary>
    Unavailable,
    /// <summary>Another invocation or availability query already owns this command.</summary>
    Busy,
    /// <summary>The reviewer declined the snapshot.</summary>
    Declined,
    /// <summary>Work was canceled before a confirmed application. This does not promise rollback.</summary>
    Canceled,
    /// <summary>The application detected a changed snapshot and made no change.</summary>
    Stale,
    /// <summary>Eligibility was lost or the application refused the change.</summary>
    Blocked,
    /// <summary>The application confirmed the change, even if cancellation was requested.</summary>
    Applied
}

/// <summary>Coordinates an explicit review of a single application snapshot before applying it.</summary>
/// <typeparam name="TPlan">An immutable reference containing the scope revision and preview.
/// The application must freeze nested data too. The adapter neither copies nor regenerates it.</typeparam>
/// <remarks>
/// Create, start, query, cancel and dispose on the UI thread. Each callback starts there, even
/// after background completion. Keep the dispatcher running until pending work settles. Sources
/// borrow <see cref="Command"/>. The application owns and disposes this adapter independently.
/// </remarks>
/// <example><code>
/// using var move = new ReviewCommand&lt;MovePlan&gt;(PrepareAsync, ReviewAsync, ValidateAndMoveAsync);
/// var result = await move.ExecuteAsync();
/// </code></example>
public sealed class ReviewCommand<TPlan> : IDisposable where TPlan : class
{
    private readonly int threadId = Environment.CurrentManagedThreadId;
    private readonly Dispatcher dispatcher = Dispatcher.UIThread;
    private readonly Func<CancellationToken, Task<TPlan>> prepare;
    private readonly Func<TPlan, CancellationToken, Task<bool>> review;
    private readonly Func<TPlan, CancellationToken, Task<ReviewOutcome>> validateAndCommit;
    private readonly Func<bool>? available;
    private bool querying;
    private bool disposed;
    private volatile Request? completed;

    /// <summary>Creates a review workflow without a default reviewer or transaction.</summary>
    /// <param name="prepare">Captures a non-null snapshot once per eligible operation.</param>
    /// <param name="review">Returns true to confirm that exact snapshot, false to decline.</param>
    /// <param name="validateAndCommit">Atomically check the original revision, eligibility and
    /// cancellation before side effects. Return Stale, Blocked or Canceled without changes, or
    /// Applied after success. Never signal cancellation after committing.</param>
    /// <param name="canExecute">Optional fast UI predicate, true by default. Rechecked before
    /// each stage. Notify sources via <see cref="AsyncCommand.RaiseCanExecuteChanged"/>.</param>
    /// <exception cref="ArgumentNullException">A required callback is null.</exception>
    public ReviewCommand(Func<CancellationToken, Task<TPlan>> prepare,
        Func<TPlan, CancellationToken, Task<bool>> review,
        Func<TPlan, CancellationToken, Task<ReviewOutcome>> validateAndCommit,
        Func<bool>? canExecute = null)
    {
        this.prepare = prepare ?? throw new ArgumentNullException(nameof(prepare));
        this.review = review ?? throw new ArgumentNullException(nameof(review));
        this.validateAndCommit = validateAndCommit ?? throw new ArgumentNullException(nameof(validateAndCommit));
        available = canExecute;
        Command = new AsyncCommand((parameter, token) => RunAsync(parameter, token).Unwrap(), _ => IsAvailable());
    }

    /// <summary>Gets the shared single-flight command for buttons, menus and input bindings.</summary>
    /// <value>Sources may pass any parameter. The snapshot comes from the preparation callback.</value>
    public AsyncCommand Command { get; }

    /// <summary>Gets the last completed workflow outcome, including starts through UI sources.</summary>
    /// <value>Null until a result is available. Rejected starts and stage faults leave it unchanged.</value>
    public ReviewOutcome? LastOutcome => completed?.Outcome;

    /// <summary>Runs the same command with caller-owned error observation.</summary>
    /// <returns>The result for this invocation, independent of later reentrant starts.
    /// A busy or unavailable request performs no work.</returns>
    /// <exception cref="InvalidOperationException">Wrong thread, null task or plan, or an
    /// unsupported application result.</exception>
    /// <remarks>Initial predicate and thread errors propagate synchronously. Other callback and
    /// observer failures propagate through the returned task. A canceled
    /// operation returns <see cref="ReviewOutcome.Canceled"/>. Do not block the UI waiting.</remarks>
    public Task<ReviewOutcome> ExecuteAsync()
    {
        VerifyAccess();
        if (Command.IsExecuting || querying) return Task.FromResult(ReviewOutcome.Busy);
        var request = new Request();
        return ObserveAsync(Command.ExecuteAsync(request), request).Unwrap();
    }

    // An async method would turn a faulted OperationCanceledException (e.g. from a
    // notification observer) into a canceled task. Preserve the command task's status.
    private static async Task<Task<ReviewOutcome>> ObserveAsync(Task execution, Request request)
    {
        try { await execution.ConfigureAwait(false); }
        catch (OperationCanceledException error) when (execution.IsFaulted)
        {
            return Task.FromException<ReviewOutcome>(error);
        }
        return Task.FromResult(request.Outcome);
    }

    /// <summary>Permanently disables starts and requests cancellation of active work.</summary>
    /// <remarks>Does not wait for callbacks or undo changes. Cancellation and notification
    /// exceptions propagate. Repeated disposal has no effect.</remarks>
    /// <exception cref="InvalidOperationException">Called outside the creating UI thread.</exception>
    public void Dispose()
    {
        VerifyAccess();
        if (disposed) return;
        disposed = true;
        if (Command.CanCancel) Command.Cancel();
        else Command.RaiseCanExecuteChanged();
    }

    private void VerifyAccess()
    {
        if (Environment.CurrentManagedThreadId != threadId)
            throw new InvalidOperationException("Review commands require their creating UI thread.");
    }

    private bool IsAvailable()
    {
        if (disposed || querying) return false;
        querying = true;
        try { return (available?.Invoke() ?? true) && !disposed; }
        finally { querying = false; }
    }

    private ReviewOutcome? StopReason(CancellationToken token)
    {
        VerifyAccess();
        if (disposed || token.IsCancellationRequested) return ReviewOutcome.Canceled;
        bool eligible;
        try { eligible = IsAvailable(); }
        catch (OperationCanceledException error) { throw new CallbackFault(error); }
        // The application predicate can cancel or dispose inline.
        if (disposed || token.IsCancellationRequested) return ReviewOutcome.Canceled;
        return eligible ? null : ReviewOutcome.Blocked;
    }

    private async Task<Task> RunAsync(object? parameter, CancellationToken token)
    {
        var request = parameter as Request ?? new Request();
        try { request.Outcome = await PrepareAsync(token).ConfigureAwait(false); }
        catch (CallbackFault fault) { return Task.FromException(fault.InnerException!); }
        catch (OperationCanceledException) { request.Outcome = ReviewOutcome.Canceled; }
        completed = request;
        return Task.CompletedTask;
    }

    private async Task<ReviewOutcome> PrepareAsync(CancellationToken token)
    {
        if (StopReason(token) is { } stop) return stop;
        var plan = await Required(prepare(token)).ConfigureAwait(false)
            ?? throw new InvalidOperationException("Preparation returned a null plan.");
        return await OnUI(() => ReviewAsync(plan, token)).ConfigureAwait(false);
    }

    private async Task<ReviewOutcome> ReviewAsync(TPlan plan, CancellationToken token)
    {
        if (StopReason(token) is { } stop) return stop;
        bool confirmed = await Required(review(plan, token)).ConfigureAwait(false);
        return await OnUI(() => ApplyAsync(plan, confirmed, token)).ConfigureAwait(false);
    }

    private async Task<ReviewOutcome> ApplyAsync(TPlan plan, bool confirmed, CancellationToken token)
    {
        if (token.IsCancellationRequested || disposed) return ReviewOutcome.Canceled;
        if (!confirmed) return ReviewOutcome.Declined;
        if (StopReason(token) is { } stop) return stop;
        // No await or user code between the final UI guard and handing control to the
        // application. Only the application knows whether an effect has taken place.
        var result = await Required(validateAndCommit(plan, token)).ConfigureAwait(false);
        return result switch {
            ReviewOutcome.Applied or ReviewOutcome.Stale or ReviewOutcome.Blocked or ReviewOutcome.Canceled => result,
            _ => throw new InvalidOperationException("Invalid validate-and-commit outcome.")
        };
    }

    private Task<ReviewOutcome> OnUI(Func<Task<ReviewOutcome>> stage)
        => Environment.CurrentManagedThreadId == threadId ? stage() : dispatcher.InvokeAsync(stage);

    private static async Task<T> Required<T>(Task<T>? task)
    {
        if (task is null) throw new InvalidOperationException("A review callback returned a null task.");
        try { return await task.ConfigureAwait(false); }
        catch (OperationCanceledException error) when (task.IsFaulted)
        {
            // Carry the original fault through async stages without treating it as a decline or cancellation.
            throw new CallbackFault(error);
        }
    }

    private sealed class CallbackFault(Exception error) : Exception("Review callback faulted.", error);

    private sealed class Request
    {
        internal ReviewOutcome Outcome = ReviewOutcome.Unavailable;
    }
}
