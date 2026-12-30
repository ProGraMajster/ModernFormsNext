using System.Collections.Immutable;

namespace ModernFormsNext;

/// <summary>Describes one displayed row in a specific query revision.</summary>
/// <param name="Key">A nonblank stable identifier, compared ordinally. Never use a page index.</param>
/// <param name="IsEligible">True only for confirmed eligible members of that revision. Defaults to false.</param>
/// <remarks>Page operations validate keys, including those of disabled and unresolved rows.</remarks>
public readonly record struct QuerySelectionRow(string Key, bool IsEligible = false);

/// <summary>Reports page header state independently of the size or selection of the entire query.</summary>
/// <param name="EligibleCount">Number of confirmed eligible rows on this page.</param>
/// <param name="SelectedCount">Number of those rows selected.</param>
public readonly record struct QuerySelectionPage(int EligibleCount, int SelectedCount)
{
    /// <summary>Gets the state to display on the page selector.</summary>
    /// <value>Unchecked for zero selected, checked for all eligible rows, otherwise indeterminate.</value>
    /// <remarks>Disable the selector when <see cref="EligibleCount"/> is zero.</remarks>
    public CheckState State => SelectedCount == 0 ? CheckState.Unchecked
        : SelectedCount == EligibleCount ? CheckState.Checked : CheckState.Indeterminate;
}

/// <summary>Describes a proposed selection at a single immutable query revision.</summary>
/// <remarks>
/// The application owns stable tokens and membership. Before applying a proposal, the backend must
/// atomically validate both tokens, eligibility and authorization with the operation. Reject expired
/// revisions. Never resolve a saved query against the latest data. This descriptor performs no I/O.
/// </remarks>
public sealed class QuerySelectionSnapshot
{
    internal QuerySelectionSnapshot(string query, string revision, long? eligibleTotal, long version,
        bool allMatching, ImmutableHashSet<string> keys)
    {
        Query = query;
        Revision = revision;
        EligibleTotal = eligibleTotal;
        Version = version;
        AllMatching = allMatching;
        Keys = keys;
    }

    /// <summary>Gets the caller's immutable query identifier, including its filter and access scope.</summary>
    public string Query { get; }

    /// <summary>Gets the opaque token pinning exact eligible membership within <see cref="Query"/>.</summary>
    public string Revision { get; }

    /// <summary>Gets the eligible row count for this revision, or null if unknown.</summary>
    public long? EligibleTotal { get; }

    /// <summary>Gets the model-local change number, starting at zero. It is not a backend revision.</summary>
    public long Version { get; }

    /// <summary>Gets whether every eligible member except the excluded keys is selected.</summary>
    /// <value>False for explicit selection, including an initially empty selection.</value>
    public bool AllMatching { get; }

    /// <summary>Gets immutable ordinal keys included in explicit mode or excluded in all-matching mode.</summary>
    public ImmutableHashSet<string> Keys { get; }

    /// <summary>Gets the proposed count, or null for all-matching selection with an unknown total.</summary>
    public long? SelectedCount => AllMatching ? EligibleTotal - Keys.Count : Keys.Count;
}
