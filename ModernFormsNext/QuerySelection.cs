using System.Collections.Immutable;

namespace ModernFormsNext;

/// <summary>Tracks explicit keys or all eligible matches with exclusions without loading hidden rows.</summary>
/// <remarks>
/// Own the model on one thread (the UI thread when bound). Capture <see cref="Current"/> before
/// requesting a page and pass that same snapshot back with its results. Any intervening change
/// invalidates the request. Use stable ordinal keys and never reuse a query/revision pair for
/// different membership. No control, pager, event subscription to a source or disposal is required.
/// </remarks>
/// <example>
/// <code>
/// var selection = new QuerySelection("open", "v7", 100000);
/// selection.SelectAllMatching(selection.Current);
/// selection.SetPage(selection.Current, [new QuerySelectionRow("42", true)], false);
/// var review = selection.Current;
/// </code>
/// </example>
public sealed class QuerySelection
{
    private static readonly ImmutableHashSet<string> Empty = ImmutableHashSet.Create<string>(StringComparer.Ordinal);
    private bool notifying;

    /// <summary>Creates an empty explicit selection.</summary>
    /// <param name="query">Stable query identifier including filter and access scope.</param>
    /// <param name="revision">Immutable identifier for exact eligible membership within the query.</param>
    /// <param name="eligibleTotal">Nonnegative eligible count, or null when unknown.</param>
    /// <exception cref="ArgumentException">Either token is null, empty or whitespace.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The total is negative.</exception>
    public QuerySelection(string query, string revision, long? eligibleTotal = null)
    {
        Current = CreateEmpty(query, revision, eligibleTotal, 0);
    }

    /// <summary>Gets the immutable proposal and concurrency token for the next operation.</summary>
    public QuerySelectionSnapshot Current { get; private set; }

    /// <summary>Occurs synchronously once after a change, in increasing version order.</summary>
    /// <remarks>
    /// The argument is the newly published snapshot. No-ops and validation failures are silent.
    /// Read-only projection is allowed during notification. Nested writes throw. Handler exceptions
    /// propagate after publication and stop further handlers. Unsubscribe when the observer retires.
    /// </remarks>
    public event EventHandler<QuerySelectionSnapshot>? Changed;

    /// <summary>Discards selection and invalidates outstanding requests, even for identical tokens.</summary>
    /// <param name="expected">The current snapshot captured before requesting the change.</param>
    /// <param name="query">Stable identifier for the new query.</param>
    /// <param name="revision">Exact membership revision for that query.</param>
    /// <param name="eligibleTotal">Nonnegative eligible count, or null when unknown.</param>
    /// <exception cref="ArgumentException">Either token is null, empty or whitespace.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The total is negative.</exception>
    /// <exception cref="InvalidOperationException">The snapshot is stale, foreign or null, or a handler is running.</exception>
    public void Reset(QuerySelectionSnapshot expected, string query, string revision, long? eligibleTotal = null)
    {
        RequireCurrent(expected, write: true);
        Publish(CreateEmpty(query, revision, eligibleTotal, checked(expected.Version + 1)));
    }

    /// <summary>Supplies a previously unknown eligible count without loading rows or changing membership.</summary>
    /// <param name="expected">Snapshot captured before requesting the count for its exact query and revision.</param>
    /// <param name="eligibleTotal">Authoritative nonnegative count, at least the number of stored keys.</param>
    /// <exception cref="ArgumentOutOfRangeException">The count is negative or smaller than the stored set.</exception>
    /// <exception cref="InvalidOperationException">The snapshot is null, foreign or stale, a handler is running,
    /// or the count conflicts with a known total.</exception>
    /// <remarks>
    /// Resolution publishes one new version. Repeating the same known count is a no-op.
    /// Changed membership or a different known count requires a new revision and <see cref="Reset"/>.
    /// </remarks>
    public void ResolveEligibleTotal(QuerySelectionSnapshot expected, long eligibleTotal)
    {
        RequireCurrent(expected, write: true);
        ArgumentOutOfRangeException.ThrowIfLessThan(eligibleTotal, (long)expected.Keys.Count);
        if (expected.EligibleTotal == eligibleTotal)
            return;
        if (expected.EligibleTotal.HasValue)
            throw new InvalidOperationException("Changing a known total requires a new revision.");

        Publish(new QuerySelectionSnapshot(expected.Query, expected.Revision, eligibleTotal,
            checked(expected.Version + 1), expected.AllMatching, expected.Keys));
    }

    /// <summary>Selects the whole pinned eligible set and removes exclusions without reading rows.</summary>
    /// <param name="expected">The snapshot the user acted on.</param>
    /// <exception cref="InvalidOperationException">The snapshot is stale, foreign or null, or a handler is running.</exception>
    public void SelectAllMatching(QuerySelectionSnapshot expected) => Apply(expected, true, Empty);

    /// <summary>Returns to empty explicit selection in the same revision.</summary>
    /// <param name="expected">The snapshot the user acted on.</param>
    /// <exception cref="InvalidOperationException">The snapshot is stale, foreign or null, or a handler is running.</exception>
    public void Clear(QuerySelectionSnapshot expected) => Apply(expected, false, Empty);

    /// <summary>Projects one displayed row against the current proposal.</summary>
    /// <param name="expected">Snapshot captured before loading this row.</param>
    /// <param name="row">A row whose membership and eligibility the caller determined for that exact scope.</param>
    /// <returns>True for a confirmed eligible row included by this proposal.</returns>
    /// <exception cref="ArgumentException">The key is blank or the row contradicts the known total.</exception>
    /// <exception cref="InvalidOperationException">The snapshot is null, foreign or stale.</exception>
    public bool IsSelected(QuerySelectionSnapshot expected, QuerySelectionRow row)
    {
        RequireCurrent(expected);
        ArgumentException.ThrowIfNullOrWhiteSpace(row.Key);
        if (!row.IsEligible)
            return false;

        bool stored = expected.Keys.Contains(row.Key);
        if (!stored && expected.Keys.Count == expected.EligibleTotal)
            throw new ArgumentException("Key exceeds the eligible total for this revision.", nameof(row));
        return expected.AllMatching != stored;
    }

    /// <summary>Projects a page against the current proposal without changing it.</summary>
    /// <param name="expected">Snapshot captured before loading these rows.</param>
    /// <param name="rows">One page for that exact scope, enumerated once.</param>
    /// <returns>Eligible and selected counts and their tri-state header.</returns>
    /// <exception cref="ArgumentException">The page is null, contains blank or duplicate keys, or contradicts the total.</exception>
    /// <exception cref="InvalidOperationException">The snapshot is null, foreign or stale, including during enumeration.</exception>
    public QuerySelectionPage ProjectPage(QuerySelectionSnapshot expected, IEnumerable<QuerySelectionRow> rows)
    {
        var page = ReadPage(expected, rows);
        int selected = page.Count(key => expected.AllMatching != expected.Keys.Contains(key));
        return new QuerySelectionPage(page.Count, selected);
    }

    /// <summary>Atomically selects or deselects eligible rows while preserving mode and other pages.</summary>
    /// <param name="expected">Snapshot captured before loading these rows.</param>
    /// <param name="rows">One page or a single row for that scope, enumerated once. Unconfirmed rows are ignored.</param>
    /// <param name="selected">True to include the eligible rows, false to exclude them.</param>
    /// <exception cref="ArgumentException">The page is null, contains blank or duplicate keys, or contradicts the total.</exception>
    /// <exception cref="InvalidOperationException">The snapshot is null, foreign or stale, or a handler is running.</exception>
    /// <remarks>Enumeration exceptions propagate. An intervening change survives and this operation is discarded.</remarks>
    public void SetPage(QuerySelectionSnapshot expected, IEnumerable<QuerySelectionRow> rows, bool selected)
    {
        RequireCurrent(expected, write: true);
        var page = ReadPage(expected, rows);
        var keys = selected != expected.AllMatching ? expected.Keys.Union(page) : expected.Keys.Except(page);
        Apply(expected, expected.AllMatching, keys);
    }

    private static QuerySelectionSnapshot CreateEmpty(string query, string revision, long? eligibleTotal, long version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        ArgumentException.ThrowIfNullOrWhiteSpace(revision);
        ArgumentOutOfRangeException.ThrowIfNegative(eligibleTotal.GetValueOrDefault(), nameof(eligibleTotal));
        return new QuerySelectionSnapshot(query, revision, eligibleTotal, version, false, Empty);
    }

    private List<string> ReadPage(QuerySelectionSnapshot expected, IEnumerable<QuerySelectionRow> rows)
    {
        RequireCurrent(expected);
        ArgumentNullException.ThrowIfNull(rows);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var eligible = new List<string>();
        long confirmed = expected.Keys.Count;
        // Acquiring, advancing, reading and disposing the iterator can all run caller code.
        using (var iterator = rows.GetEnumerator())
        {
            RequireCurrent(expected);
            while (iterator.MoveNext())
            {
                RequireCurrent(expected);
                var row = iterator.Current;
                RequireCurrent(expected);
                ArgumentException.ThrowIfNullOrWhiteSpace(row.Key);
                if (!seen.Add(row.Key))
                    throw new ArgumentException("Each page key must be unique.", nameof(rows));
                if (!row.IsEligible)
                    continue;

                // Stored inclusions or exclusions and the page must fit in the same eligible set.
                if (!expected.Keys.Contains(row.Key) && ++confirmed > expected.EligibleTotal)
                    throw new ArgumentException("Keys exceed the eligible total for this revision.", nameof(rows));
                eligible.Add(row.Key);
            }
        }

        // Even disposing the caller's iterator can synchronously install a newer revision.
        RequireCurrent(expected);
        return eligible;
    }

    private void RequireCurrent(QuerySelectionSnapshot expected, bool write = false)
    {
        if (expected != Current)
            throw new InvalidOperationException("The selection snapshot is no longer current.");
        if (write && notifying)
            throw new InvalidOperationException("Cannot change selection during notification.");
    }

    private void Apply(QuerySelectionSnapshot expected, bool allMatching, ImmutableHashSet<string> keys)
    {
        RequireCurrent(expected, write: true);
        // Each operation only adds keys, only removes keys or clears the set.
        if (allMatching == expected.AllMatching && keys.Count == expected.Keys.Count)
            return;

        Publish(new QuerySelectionSnapshot(expected.Query, expected.Revision, expected.EligibleTotal,
            checked(expected.Version + 1), allMatching, keys));
    }

    private void Publish(QuerySelectionSnapshot next)
    {
        Current = next;
        notifying = true;
        try
        {
            Changed?.Invoke(this, next);
        }
        finally
        {
            notifying = false;
        }
    }
}
