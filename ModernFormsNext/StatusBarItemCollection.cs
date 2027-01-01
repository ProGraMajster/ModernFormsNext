using System.Collections.ObjectModel;

namespace ModernFormsNext;

/// <summary>Ordered, single-owner sections of a <see cref="StatusBar"/>.</summary>
/// <remarks>
/// Mutate on the UI thread. Nulls, disposed items, existing attachments and duplicate ordinal
/// IDs are rejected before mutation. Removing or replacing detaches without disposing.
/// Ownership is committed before command predicates and notifications run. A callback may
/// make another change; an exception from a callback does not undo a committed change.
/// </remarks>
public sealed class StatusBarItemCollection : Collection<StatusBarItem>
{
    private readonly StatusBar owner;
    private readonly HashSet<string> keys = new(StringComparer.Ordinal);

    internal StatusBarItemCollection(StatusBar owner) => this.owner = owner;

    private void Validate(StatusBarItem item, StatusBarItem? replacing = null)
    {
        ArgumentNullException.ThrowIfNull(item);
        ObjectDisposedException.ThrowIf(owner.Retired || item.Disposed, item);
        if (item.Owner != null || (item.Id != replacing?.Id && keys.Contains(item.Id)))
            throw new ArgumentException("An item must be detached and its ID unique.", nameof(item));
    }

    /// <inheritdoc/>
    protected override void InsertItem(int index, StatusBarItem item)
    {
        Validate(item);
        base.InsertItem(index, item);
        Commit(null, item);
    }

    /// <inheritdoc/>
    protected override void SetItem(int index, StatusBarItem item)
    {
        var previous = this[index];
        if (item == previous) return;
        Validate(item, previous);
        base.SetItem(index, item);
        Commit(previous, item);
    }

    /// <inheritdoc/>
    protected override void RemoveItem(int index)
    {
        var previous = this[index];
        base.RemoveItem(index);
        Commit(previous, null);
    }

    private void Commit(StatusBarItem? previous, StatusBarItem? next)
    {
        if (previous != null) { keys.Remove(previous.Id); previous.Attach(null); }
        if (next != null) { keys.Add(next.Id); next.Attach(owner); }
        owner.ResetLayoutCache();
        StatusBarFailures failures = default;
        try { previous?.Refresh(); }
        catch (Exception error) { failures.Add(error); }
        try { if (next?.Owner == owner) next.Refresh(); }
        catch (Exception error) { failures.Add(error); }
        try { owner.Changed(null, true); }
        catch (Exception error) { failures.Add(error); }
        failures.ThrowIfAny();
    }

    /// <inheritdoc/>
    protected override void ClearItems() => ReplaceAll([]);

    internal void ReplaceAll(StatusBarItem[] items)
    {
        ObjectDisposedException.ThrowIf(owner.Retired && items.Length != 0, owner);
        var previous = this.ToArray();
        base.ClearItems();
        keys.Clear();
        foreach (var item in previous) item.Attach(null);
        foreach (var item in items) {
            base.InsertItem(Count, item);
            keys.Add(item.Id);
            item.Attach(owner);
        }
        owner.ResetLayoutCache();
        StatusBarFailures failures = default;
        foreach (var item in previous) {
            try {
                if (owner.Retired) item.Dispose();
                else if (item.Owner == null) item.Refresh();
            } catch (Exception ex) { failures.Add(ex); }
        }
        failures.Run(() => owner.Changed(null, true));
        failures.ThrowIfAny();
    }
}

// A mutation can invoke several independent observers. Finish ownership and retirement
// before propagating failures, preserving the original stack for a single exception.
internal struct StatusBarFailures
{
    private List<Exception>? errors;
    internal void Add(Exception error) => (errors ??= []).Add(error);
    internal void Run(Action action)
    {
        try { action(); }
        catch (Exception error) { Add(error); }
    }
    internal readonly void ThrowIfAny()
    {
        if (errors is { Count: 1 }) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(errors[0]).Throw();
        if (errors != null) throw new AggregateException(errors);
    }
}
