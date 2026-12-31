using System.Collections.Immutable;

namespace ModernFormsNext.Progress;

/// <summary>Identifies an attempt within one <see cref="TaskProgressModel"/>.</summary>
/// <param name="Id">Stable, case-sensitive node name. The empty string denotes the root.</param>
/// <param name="Generation">Zero initially. Each retry of this node or an ancestor increments it.</param>
/// <remarks>Capture the attempt before starting work. Looking it up again inside a late callback would target the new work.</remarks>
public readonly record struct TaskProgressAttempt(string Id, long Generation);

/// <summary>Describes the reported state of one leaf. Groups expose counts instead.</summary>
public enum TaskProgressState
{
    /// <summary>No report has been received in this attempt.</summary>
    Pending,
    /// <summary>The operation is active, including after resuming.</summary>
    Running,
    /// <summary>The producer acknowledges a pause. Work can resume.</summary>
    Paused,
    /// <summary>The attempt finished successfully and counts as processed.</summary>
    Succeeded,
    /// <summary>The attempt finished with an error and counts as processed.</summary>
    Failed,
    /// <summary>The producer confirmed cancellation. Measured work is retained.</summary>
    Canceled
}

/// <summary>An absolute measurement and state for one leaf, in caller-defined units.</summary>
/// <param name="Completed">Nonnegative measured units, never decreasing during an attempt.</param>
/// <param name="Total">Positive total at least as large as completed, or null to retain the current total (initially unknown).</param>
/// <param name="State">Current state. Pending is reserved for initialization and retry.</param>
/// <param name="CancellationRequested">True to latch a request until retry. This does not signal a token or confirm cancellation.</param>
/// <remarks>Reporting a terminal outcome does not invent missing units. Validation occurs when the report is applied.</remarks>
public readonly record struct TaskProgressReport(long Completed, long? Total = null,
    TaskProgressState State = TaskProgressState.Running, bool CancellationRequested = false);

/// <summary>Immutable measurements and aggregate outcomes for a node and its descendants.</summary>
public sealed record TaskProgressNode
{
    internal TaskProgressNode(TaskProgressAttempt attempt, string? parentId, double weight, bool group)
    {
        Attempt = attempt;
        ParentId = parentId;
        Weight = weight;
        State = group ? null : TaskProgressState.Pending;
    }

    /// <summary>Gets the current identity and generation.</summary>
    public TaskProgressAttempt Attempt { get; internal init; }

    /// <summary>Gets the containing group ID, or null for the root.</summary>
    public string? ParentId { get; }

    /// <summary>Gets the relative sibling weight. The root has nominal weight one.</summary>
    public double Weight { get; }

    /// <summary>Gets child IDs in discovery order. Leaves and empty groups have no children.</summary>
    public ImmutableArray<string> Children { get; internal init; } = [];

    /// <summary>Gets the reported state, or null for a group, including an empty group.</summary>
    public TaskProgressState? State { get; internal init; }

    /// <summary>Gets measured leaf units, or zero for groups. Different units are never added.</summary>
    public long Completed { get; internal init; }

    /// <summary>Gets the latest known leaf total, or null for unknown totals and groups.</summary>
    public long? Total { get; internal init; }

    /// <summary>Gets whether any current attempt in this subtree has reported a cancellation request.</summary>
    public bool CancellationRequested { get; internal init; }

    /// <summary>Gets the known contribution on a zero-to-one scale, assigning zero to unresolved shares.</summary>
    public double KnownFraction { get; internal init; }

    /// <summary>Gets the processed fraction from zero through one, or null if unresolved.</summary>
    /// <remarks>Success and failure contribute one. Cancellation retains the measured ratio.
    /// A group requires positive weight and determinate fractions for all positive-weight children.</remarks>
    /// <value>A normalized ratio, independent of the number of successful outcomes.</value>
    public double? Fraction { get; internal init; }

    /// <summary>Gets the number of leaves, including zero-weight leaves.</summary>
    public int TaskCount { get; internal init; }

    /// <summary>Gets the number of processed leaves, irrespective of weight.</summary>
    public int Processed => Succeeded + Failed;

    /// <summary>Gets the number of successful leaves.</summary>
    public int Succeeded { get; internal init; }

    /// <summary>Gets the number of failed leaves.</summary>
    public int Failed { get; internal init; }

    /// <summary>Gets the number of confirmed cancellations, excluded from processed outcomes.</summary>
    public int Canceled { get; internal init; }

    /// <summary>Gets the number of paused leaves.</summary>
    public int Paused { get; internal init; }
}

/// <summary>A consistent immutable view of a progress tree, safe to retain on any thread.</summary>
public sealed class TaskProgressSnapshot
{
    internal TaskProgressSnapshot(long version, ImmutableDictionary<string, TaskProgressNode> nodes)
    {
        Version = version;
        Timestamp = System.Diagnostics.Stopwatch.GetTimestamp();
        Nodes = nodes;
    }

    /// <summary>Gets the strictly increasing change number, starting at zero.</summary>
    public long Version { get; }

    /// <summary>Gets a monotonic timestamp in <see cref="System.Diagnostics.Stopwatch"/> ticks.
    /// Ties are possible. Use <see cref="Version"/> for ordering.</summary>
    public long Timestamp { get; }

    /// <summary>Gets all nodes by ordinal ID, including the root at the empty string.</summary>
    public ImmutableDictionary<string, TaskProgressNode> Nodes { get; }

    /// <summary>Gets the group summarizing the entire model.</summary>
    public TaskProgressNode Root => Nodes[string.Empty];
}
