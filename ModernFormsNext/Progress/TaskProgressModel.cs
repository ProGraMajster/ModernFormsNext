using System.Collections.Immutable;
using System.Runtime.ExceptionServices;

namespace ModernFormsNext.Progress;

/// <summary>Collects concurrent reports into one weighted tree without running or controlling operations.</summary>
/// <remarks>
/// All members are thread-safe. Each accepted change publishes one immutable snapshot before notification.
/// No UI dispatcher, execution context or cancellation source is captured. Mutations that start notification
/// can rethrow an observer's original exception after publication. Read <see cref="Snapshot"/> before retrying.
/// Version and generation overflow throws <see cref="OverflowException"/> without publication.
/// </remarks>
/// <example><code>
/// using var model = new TaskProgressModel();
/// var file = model.Add("file");
/// IProgress&lt;TaskProgressReport&gt; sink = model.CreateReporter(file);
/// sink.Report(new(4, 10));
/// sink.Report(new(4, State: TaskProgressState.Failed));
/// // Snapshot.Root.Processed is 1 and Snapshot.Root.Succeeded is 0.
/// </code></example>
public sealed class TaskProgressModel : IDisposable
{
    private readonly Lock sync = new();
    private TaskProgressSnapshot current;
    private EventHandler<TaskProgressSnapshot>? changed;
    private bool notifying;
    private bool disposed;

    /// <summary>Creates a model containing only an empty root group.</summary>
    public TaskProgressModel()
    {
        var root = new TaskProgressNode(new(string.Empty, 0), null, 1, true);
        current = new(0, ImmutableDictionary.Create<string, TaskProgressNode>(StringComparer.Ordinal)
            .Add(string.Empty, root));
    }

    /// <summary>Gets the latest committed tree, also available after disposal.</summary>
    public TaskProgressSnapshot Snapshot => Volatile.Read(ref current);

    /// <summary>Occurs on the publishing thread in subscription order, outside the mutation lock.</summary>
    /// <remarks>
    /// One caller drains notifications. Concurrent and reentrant changes coalesce into the latest
    /// snapshot for the next pass. Versions increase but may skip. After all passes, the first
    /// observer exception is rethrown on the draining caller with its stack preserved. Remaining
    /// observers still run. Removing a subscription takes effect on the next pass.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">A handler is added after disposal.</exception>
    public event EventHandler<TaskProgressSnapshot> Changed
    {
        add
        {
            lock (sync)
            {
                ObjectDisposedException.ThrowIf(disposed, this);
                changed += value;
            }
        }
        remove { lock (sync) changed -= value; }
    }

    /// <summary>Discovers a leaf or an empty group and recomputes ancestor shares atomically.</summary>
    /// <param name="id">Unique, nonblank, ordinal ID for the lifetime of this model.</param>
    /// <param name="weight">Finite nonnegative weight relative to siblings. Defaults to one.</param>
    /// <param name="parent">Current group attempt, or null for the current root.</param>
    /// <param name="group">True for a container that cannot report its own work.</param>
    /// <returns>The initial attempt of the new node.</returns>
    /// <exception cref="ArgumentException">The ID is blank or taken, or the parent is missing, stale or a leaf.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The weight is negative or nonfinite.</exception>
    /// <exception cref="ObjectDisposedException">The model was disposed.</exception>
    public TaskProgressAttempt Add(string id, double weight = 1, TaskProgressAttempt? parent = null, bool group = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (!double.IsFinite(weight) || weight < 0)
            throw new ArgumentOutOfRangeException(nameof(weight));

        var attempt = new TaskProgressAttempt(id, 0);
        bool drain;
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            var container = RequireCurrent(parent ?? current.Root.Attempt);
            if (container.State != null)
                throw new ArgumentException("Only groups can contain children.", nameof(parent));
            if (current.Nodes.ContainsKey(id))
                throw new ArgumentException("The ID is already in use.", nameof(id));

            var child = new TaskProgressNode(attempt, container.Attempt.Id, weight, group)
            {
                TaskCount = group ? 0 : 1
            };
            var nodes = current.Nodes.Add(id, child).SetItem(container.Attempt.Id,
                container with { Children = container.Children.Add(id) });
            drain = Publish(nodes, container.Attempt.Id);
        }
        if (drain) Notify();
        return attempt;
    }

    /// <summary>Binds an <see cref="IProgress{T}"/> sink to a specific leaf attempt.</summary>
    /// <param name="attempt">The current leaf identity and generation.</param>
    /// <returns>A concurrent, synchronous reporter using <see cref="TryReport"/>. Rejected late reports are ignored.</returns>
    /// <exception cref="ArgumentException">The attempt is stale, missing or belongs to a group.</exception>
    /// <exception cref="ObjectDisposedException">The model was disposed.</exception>
    public IProgress<TaskProgressReport> CreateReporter(TaskProgressAttempt attempt)
    {
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (RequireCurrent(attempt).State == null)
                throw new ArgumentException("Groups do not accept reports.", nameof(attempt));
            return new Reporter(this, attempt);
        }
    }

    /// <summary>Applies one absolute report to a current, nonterminal leaf.</summary>
    /// <param name="attempt">The attempt captured by the producer.</param>
    /// <param name="report">Measurement and state. A revised total can lower the processed fraction.</param>
    /// <returns>True for a published change. False after disposal or for a missing, stale, group,
    /// terminal, duplicate or regressive report. Equal measurements can change state in arrival order.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A current report has negative units, a nonpositive
    /// or insufficient total, or an undefined or pending state.</exception>
    public bool TryReport(TaskProgressAttempt attempt, TaskProgressReport report)
    {
        bool drain;
        lock (sync)
        {
            if (disposed || attempt.Id == null || !current.Nodes.TryGetValue(attempt.Id, out var leaf)
                || leaf.Attempt != attempt || leaf.State is null or TaskProgressState.Succeeded
                    or TaskProgressState.Failed or TaskProgressState.Canceled)
                return false;

            if (report.Completed < 0 || report.State is < TaskProgressState.Running or > TaskProgressState.Canceled)
                throw new ArgumentOutOfRangeException(nameof(report));
            if (report.Completed < leaf.Completed)
                return false;

            long? total = report.Total ?? leaf.Total;
            if (total is <= 0 || report.Completed > total)
                throw new ArgumentOutOfRangeException(nameof(report));

            bool requested = leaf.CancellationRequested || report.CancellationRequested;
            if (leaf.Completed == report.Completed && leaf.State == report.State &&
                leaf.Total == total && leaf.CancellationRequested == requested)
                return false;

            var state = report.State;
            double? fraction = state is TaskProgressState.Succeeded or TaskProgressState.Failed
                ? 1 : (double)report.Completed / total;
            var updated = leaf with
            {
                State = state, Completed = report.Completed, Total = total,
                CancellationRequested = requested, Fraction = fraction, KnownFraction = fraction ?? 0,
                Succeeded = state == TaskProgressState.Succeeded ? 1 : 0,
                Failed = state == TaskProgressState.Failed ? 1 : 0,
                Canceled = state == TaskProgressState.Canceled ? 1 : 0,
                Paused = state == TaskProgressState.Paused ? 1 : 0
            };
            drain = Publish(current.Nodes.SetItem(attempt.Id, updated), leaf.ParentId);
        }
        if (drain) Notify();
        return true;
    }

    /// <summary>Starts fresh attempts for a leaf or an entire subtree, retaining IDs, order and weights.</summary>
    /// <param name="attempt">Current attempt, including an active one or the root.</param>
    /// <returns>The new attempt. Read descendants from one new snapshot before restarting producers.</returns>
    /// <exception cref="ArgumentException">The attempt is missing or stale.</exception>
    /// <exception cref="ObjectDisposedException">The model was disposed.</exception>
    public TaskProgressAttempt Retry(TaskProgressAttempt attempt)
    {
        bool drain;
        TaskProgressAttempt next;
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            var node = RequireCurrent(attempt);
            var nodes = current.Nodes.ToBuilder();
            var pending = new Stack<TaskProgressNode>();
            pending.Push(node);
            while (pending.TryPop(out var item))
            {
                foreach (string id in item.Children)
                    pending.Push(nodes[id]);

                var fresh = new TaskProgressAttempt(item.Attempt.Id, checked(item.Attempt.Generation + 1));
                nodes[fresh.Id] = new(fresh, item.ParentId, item.Weight, item.State == null)
                {
                    Children = item.Children, TaskCount = item.TaskCount
                };
            }
            next = nodes[attempt.Id].Attempt;
            drain = Publish(nodes.ToImmutable(), node.ParentId);
        }
        if (drain) Notify();
        return next;
    }

    /// <summary>Detaches observers and ignores future reports without canceling work.</summary>
    /// <remarks>Idempotent. Does not wait for a callback already admitted for delivery, including
    /// when called from that callback. Outstanding reporters retain this model until released.</remarks>
    public void Dispose()
    {
        lock (sync)
        {
            disposed = true;
            changed = null;
        }
    }

    private TaskProgressNode RequireCurrent(TaskProgressAttempt attempt)
    {
        if (attempt.Id == null || !current.Nodes.TryGetValue(attempt.Id, out var node) || node.Attempt != attempt)
            throw new ArgumentException("Expected a current attempt from this model.", nameof(attempt));
        return node;
    }

    // Only the changed path is rebuilt. A reader sees either the old tree or all new ancestors.
    private bool Publish(ImmutableDictionary<string, TaskProgressNode> nodes, string? parent)
    {
        while (parent != null)
        {
            var group = nodes[parent];
            nodes = nodes.SetItem(parent, Aggregate(nodes, group));
            parent = group.ParentId;
        }
        Volatile.Write(ref current, new(checked(current.Version + 1), nodes));
        if (notifying || changed == null) return false;
        notifying = true;
        return true;
    }

    private static TaskProgressNode Aggregate(ImmutableDictionary<string, TaskProgressNode> nodes, TaskProgressNode group)
    {
        double scale = 0;
        foreach (string id in group.Children)
            scale = Math.Max(scale, nodes[id].Weight);

        int count = 0, succeeded = 0, failed = 0, canceled = 0, paused = 0;
        bool requested = false, known = scale > 0;
        int shift = known ? -Math.ILogB(scale) : 0;
        double numerator = 0, denominator = 0;
        foreach (string id in group.Children)
        {
            var child = nodes[id];
            count += child.TaskCount;
            succeeded += child.Succeeded;
            failed += child.Failed;
            canceled += child.Canceled;
            paused += child.Paused;
            requested |= child.CancellationRequested;
            if (child.Weight == 0) continue;

            // Scale by an exact power of two to avoid overflow without rounding ordinary integer weights.
            // A tiny positive share can round to zero but still blocks a determinate result.
            known &= child.Fraction.HasValue;
            double share = Math.ScaleB(child.Weight, shift);
            numerator += share * child.KnownFraction;
            denominator += share;
        }
        double fraction = denominator == 0 ? 0 : numerator / denominator;
        return group with
        {
            TaskCount = count, Succeeded = succeeded, Failed = failed, Canceled = canceled,
            Paused = paused, CancellationRequested = requested,
            KnownFraction = fraction, Fraction = known ? fraction : null
        };
    }

    private void Notify()
    {
        ExceptionDispatchInfo? firstFailure = null;
        while (true)
        {
            TaskProgressSnapshot snapshot;
            EventHandler<TaskProgressSnapshot>? handlers;
            lock (sync)
            {
                snapshot = current;
                handlers = changed;
            }
            foreach (var handler in Delegate.EnumerateInvocationList(handlers))
            {
                lock (sync)
                {
                    if (disposed) break;
                }
                try { handler(this, snapshot); }
                catch (Exception error) { firstFailure ??= ExceptionDispatchInfo.Capture(error); }
            }

            lock (sync)
            {
                // Release drain ownership atomically with checking for a newer version.
                if (!disposed && current != snapshot) continue;
                notifying = false;
                break;
            }
        }
        firstFailure?.Throw();
    }

    private sealed class Reporter(TaskProgressModel owner, TaskProgressAttempt attempt) : IProgress<TaskProgressReport>
    {
        public void Report(TaskProgressReport value) => owner.TryReport(attempt, value);
    }
}
