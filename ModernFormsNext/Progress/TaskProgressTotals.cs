namespace ModernFormsNext.Progress;

// Persistent reduction tree in discovery order. Each left branch is a full power-of-two
// block. Appends and replacements copy only a logarithmic path, even in a flat group.
// Entries store measurements only, never a reference to an earlier snapshot or child.
internal sealed class TaskProgressTotals
{
    private readonly TaskProgressTotals? left, right;
    private readonly int size, taskCount, succeeded, failed, canceled, paused;
    private readonly bool requested, unknown;
    private readonly double weight, contribution;
    private readonly int exponent;

    private TaskProgressTotals(TaskProgressNode child)
    {
        size = 1;
        taskCount = child.TaskCount;
        succeeded = child.Succeeded;
        failed = child.Failed;
        canceled = child.Canceled;
        paused = child.Paused;
        requested = child.CancellationRequested;
        if (child.Weight == 0) return;

        unknown = child.Fraction == null;
        exponent = Math.ILogB(child.Weight);
        weight = Math.ScaleB(child.Weight, -exponent);
        contribution = weight * child.KnownFraction;
    }

    private TaskProgressTotals(TaskProgressTotals left, TaskProgressTotals right)
    {
        this.left = left;
        this.right = right;
        size = left.size + right.size;
        taskCount = left.taskCount + right.taskCount;
        succeeded = left.succeeded + right.succeeded;
        failed = left.failed + right.failed;
        canceled = left.canceled + right.canceled;
        paused = left.paused + right.paused;
        requested = left.requested || right.requested;
        unknown = left.unknown || right.unknown;

        // Keep a common binary exponent for each block. This avoids both overflowing sums
        // and subtracting rounded values on replacement. Zero weights must not set the scale.
        exponent = left.weight == 0 ? right.exponent : right.weight == 0 ? left.exponent :
            Math.Max(left.exponent, right.exponent);
        weight = Math.ScaleB(left.weight, left.exponent - exponent)
            + Math.ScaleB(right.weight, right.exponent - exponent);
        contribution = Math.ScaleB(left.contribution, left.exponent - exponent)
            + Math.ScaleB(right.contribution, right.exponent - exponent);
    }

    private TaskProgressTotals(TaskProgressTotals original)
    {
        size = original.size;
        taskCount = original.taskCount;
        weight = original.weight;
        exponent = original.exponent;
        unknown = weight > 0;
        left = original.left?.Reset();
        right = original.right?.Reset();
    }

    // A subtree retry makes every positive share unresolved, retaining topology and weights.
    internal TaskProgressTotals Reset() => new(this);

    internal static TaskProgressTotals Update(TaskProgressTotals? tree, int index, TaskProgressNode child)
    {
        if (tree == null || (tree.size == 1 && index == 0))
            return new(child);
        if (index == tree.size && int.IsPow2(tree.size))
            return new(tree, new(child));

        var left = tree.left!;
        var right = tree.right!;
        return index < left.size
            ? new(Update(left, index, child), right)
            : new(left, Update(right, index - left.size, child));
    }

    internal TaskProgressNode ApplyTo(TaskProgressNode group)
    {
        double fraction = weight == 0 ? 0 : contribution / weight;
        return group with
        {
            Totals = this, TaskCount = taskCount, Succeeded = succeeded, Failed = failed,
            Canceled = canceled, Paused = paused, CancellationRequested = requested,
            KnownFraction = fraction, Fraction = unknown || weight == 0 ? null : fraction
        };
    }
}
