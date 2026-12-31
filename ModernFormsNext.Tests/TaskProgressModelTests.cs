using System.Numerics;
using ModernFormsNext.Progress;
using Xunit;
using static ModernFormsNext.Progress.TaskProgressState;

namespace ModernFormsNext.Tests;

[Collection(AccessibilitySemanticCollection.Name)]
public sealed class TaskProgressModelTests
{
    [Theory]
    [InlineData("add-root")]
    [InlineData("add-group")]
    [InlineData("retry-root")]
    [InlineData("retry-group")]
    [InlineData("retry-leaf")]
    [InlineData("reporter")]
    [InlineData("report")]
    [InlineData("equality")]
    [InlineData("forged")]
    [InlineData("default")]
    public void MatchingIdsAndGenerationsCannotAuthorizeForeignAttempts(string operation)
    {
        using var source = new TaskProgressModel();
        using var target = new TaskProgressModel();
        foreach (var model in new[] { source, target })
        {
            var container = model.Add("stage", group: true);
            model.Add("leaf", parent: container);
            model.Retry(model.Snapshot.Root.Attempt);
        }
        var foreign = source.Snapshot;
        var root = foreign.Root.Attempt;
        var group = foreign.Nodes["stage"].Attempt;
        var leaf = foreign.Nodes["leaf"].Attempt;
        var before = target.Snapshot;
        var local = before.Nodes["leaf"].Attempt;
        int changes = 0;
        target.Changed += (_, _) => changes++;
        switch (operation)
        {
            case "add-root": Assert.Throws<ArgumentException>(() => target.Add("bad", parent: root)); break;
            case "add-group": Assert.Throws<ArgumentException>(() => target.Add("bad", parent: group)); break;
            case "retry-root": Assert.Throws<ArgumentException>(() => target.Retry(root)); break;
            case "retry-group": Assert.Throws<ArgumentException>(() => target.Retry(group)); break;
            case "retry-leaf": Assert.Throws<ArgumentException>(() => target.Retry(leaf)); break;
            case "reporter": Assert.Throws<ArgumentException>(() => target.CreateReporter(leaf)); break;
            case "report": Assert.False(target.TryReport(leaf, new(1, 2))); break;
            case "equality": Assert.NotEqual(local, leaf); break;
            case "forged": Assert.False(target.TryReport(new(local.Id, local.Generation), new(1, 2))); break;
            case "default":
                Assert.False(target.TryReport(default, new(1, 2)));
                Assert.Throws<ArgumentException>(() => target.CreateReporter(default));
                Assert.Throws<ArgumentException>(() => target.Retry(default));
                Assert.Throws<ArgumentException>(() => target.Add("bad", parent: default(TaskProgressAttempt)));
                break;
            default: throw new InvalidOperationException();
        }
        Assert.Same(before, target.Snapshot);
        Assert.Equal(0, changes);
        Assert.Equal((local.Id, local.Generation), (leaf.Id, leaf.Generation));
        var fresh = target.Retry(local);
        Assert.Equal(fresh, target.Snapshot.Nodes["leaf"].Attempt);
        Assert.False(target.TryReport(local, new(1, 2)));
        target.CreateReporter(fresh).Report(new(1, 2));
        Assert.Equal(0.5, target.Snapshot.Root.Fraction);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void DynamicExtremeWeightsMatchAnIndependentIntegerOracleAfterEveryChange()
    {
        using var model = new TaskProgressModel();
        var group = model.Add("group", 3, group: true);
        model.TryReport(model.Add("fixed", 1), new(1, 4));
        var leaves = new List<(string Id, BigInteger Weight, int? Quarters)>();
        var random = new Random(212);
        // Exact weight units are multiples of double.Epsilon. No floating-point sums,
        // exponent rescaling, or intermediate rounded child fractions in the oracle.
        var weights = new (double Value, BigInteger Units)[]
        {
            (0, 0), (double.Epsilon, 1), (double.Epsilon * 3, 3),
            (1, BigInteger.One << 1074), (7, new BigInteger(7) << 1074),
            (double.MaxValue, ((BigInteger.One << 53) - 1) << 2045)
        };

        void Verify()
        {
            var view = model.Snapshot;
            var node = view.Nodes["group"];
            BigInteger sum = 0, done = 0;
            bool known = true;
            foreach (var (_, weight, quarters) in leaves)
            {
                sum += weight;
                done += weight * (quarters ?? 0);
                if (weight > 0 && quarters == null) known = false;
            }
            known &= sum > 0;
            double fraction = sum == 0 ? 0 : (double)((done << 54) / (4 * sum)) / (1L << 54);
            Assert.Equal(fraction, node.KnownFraction, 13);
            Assert.Equal((3 * fraction + 0.25) / 4, view.Root.KnownFraction, 13);
            Assert.Equal(known, node.Fraction.HasValue);
            Assert.Equal(known, view.Root.Fraction.HasValue);
            Assert.Equal(leaves.Count, node.TaskCount);
            Assert.Equal(leaves.Count(i => i.Quarters == 4), view.Root.Failed);
        }

        void Report(int index, int quarters)
        {
            var (id, weight, _) = leaves[index];
            var attempt = model.Snapshot.Nodes[id].Attempt;
            Assert.True(model.TryReport(attempt, quarters == 4 ? new(3, 4, Failed) : new(quarters, 4)));
            leaves[index] = (id, weight, quarters);
            Verify();
        }

        for (int i = 0; i < 129; i++)
        {
            var weight = weights[i < weights.Length ? i : random.Next(weights.Length)];
            var leaf = model.Add($"item-{i}", weight.Value, group);
            leaves.Add((leaf.Id, weight.Units, null));
            Verify();
            Report(i, random.Next(4));
        }
        for (int pass = 0; pass < 2; pass++)
        {
            foreach (int index in Enumerable.Range(0, leaves.Count).OrderBy(_ => random.Next()))
                Report(index, 4);
            var prior = model.Snapshot;
            group = model.Retry(group);
            for (int i = 0; i < leaves.Count; i++)
                leaves[i] = (leaves[i].Id, leaves[i].Weight, null);
            Verify();
            Assert.Equal(leaves.Count, prior.Root.Processed);
            Assert.False(model.TryReport(prior.Nodes["item-1"].Attempt, new(1, 4)));
        }
    }

    [Fact]
    public void FullyMeasuredCancellationCanFillTheRangeWithoutProcessingAnyOutcome()
    {
        using var model = new TaskProgressModel();
        var a = model.Add("a");
        var b = model.Add("b");
        model.TryReport(a, new(5, 5, Canceled));
        model.TryReport(b, new(2, State: Canceled));
        Assert.Null(model.Snapshot.Root.Fraction);
        Assert.Equal(0.5, model.Snapshot.Root.KnownFraction);
        Assert.Equal(2, model.Snapshot.Root.Canceled);
        model.TryReport(model.Retry(b), new(2, 2, Canceled));
        Assert.Equal(1, model.Snapshot.Root.Fraction);
        Assert.Equal(0, model.Snapshot.Root.Processed);
        Assert.Equal(2, model.Snapshot.Root.Canceled);
    }

    [Fact]
    public void GuidePipelineCountsFailuresAsProcessedWithoutInventingBytes()
    {
        using var model = new TaskProgressModel();
        var sync = model.Add("sync", 30);
        var downloads = model.Add("downloads", 50, group: true);
        var save = model.Add("save", 20);
        model.TryReport(sync, new(1, 1, Succeeded));
        model.TryReport(save, new(0, 1));
        for (int i = 0; i < 10; i++)
        {
            var file = model.Add($"file-{i}", parent: downloads);
            IProgress<TaskProgressReport> progress = model.CreateReporter(file);
            progress.Report(i < 8 ? new(100, 100, Succeeded) : new(12, State: Failed));
        }
        var snapshot = model.Snapshot;
        var results = snapshot.Nodes["downloads"];
        Assert.Equal((10, 8, 2), (results.Processed, results.Succeeded, results.Failed));
        Assert.Equal(12, snapshot.Nodes["file-9"].Completed);
        Assert.Null(snapshot.Nodes["file-9"].Total);
        Assert.Equal(0.8, snapshot.Root.Fraction!.Value, 12);
        Assert.True(model.TryReport(save, new(1, 1, Succeeded)));
        Assert.Equal(1, model.Snapshot.Root.Fraction);
        Assert.Equal(10, model.Snapshot.Root.Succeeded);
        Assert.Equal(12, model.Snapshot.Root.Processed);
    }

    [Fact]
    public void FiveDiscoveredTasksReopenACompleteGroupWithoutChangingClassicProgressBar()
    {
        using var control = new ProgressBar();
        using var model = new TaskProgressModel();
        for (int i = 0; i < 10; i++)
            model.TryReport(model.Add($"file-{i}"), new(0, State: Succeeded));
        Assert.Equal(1, model.Snapshot.Root.Fraction);
        var added = Enumerable.Range(10, 5).Select(i => model.Add($"file-{i}")).ToArray();
        Assert.Null(model.Snapshot.Root.Fraction);
        Assert.Equal(2d / 3, model.Snapshot.Root.KnownFraction);
        foreach (var task in added)
            model.TryReport(task, new(0, 100));
        Assert.Equal(2d / 3, model.Snapshot.Root.Fraction);
        Assert.Equal((0, 100, 0, 10), (control.Minimum, control.Maximum, control.Value, control.Step));
        control.Increment();
        Assert.Equal(10, control.Value);
        Assert.Equal(10, model.Snapshot.Root.Processed);
    }

    [Fact]
    public void DiscoveryPreservesKnownContributionsAndCanLowerTheFraction()
    {
        using var model = new TaskProgressModel();
        Assert.Null(model.Snapshot.Root.Fraction);
        var group = model.Add("stage", 3, group: true);
        var a = model.Add("a", parent: group);
        model.TryReport(a, new(1, 2));
        var before = model.Snapshot;
        var b = model.Add("b", 3, group);
        var c = model.Add("c");
        model.TryReport(c, new(0, State: Succeeded));
        model.TryReport(b, new(10));
        Assert.Null(model.Snapshot.Root.Fraction);
        Assert.Equal(0.34375, model.Snapshot.Root.KnownFraction);
        model.TryReport(b, new(10, 20));
        Assert.Equal(0.625, model.Snapshot.Root.Fraction);
        model.TryReport(b, new(10, 40));
        Assert.Equal(0.484375, model.Snapshot.Root.Fraction);
        Assert.False(model.TryReport(b, new(9, 40)));
        Assert.Equal(0.5, before.Root.Fraction);
        Assert.Single(before.Nodes["stage"].Children);
        Assert.False(before.Nodes.ContainsKey("b"));
        Assert.Equal(new[] { "a", "b" }, model.Snapshot.Nodes["stage"].Children);
    }

    [Fact]
    public void ZeroWeightsAndExtremeValuesKeepCountsAndDefinedRatios()
    {
        using var model = new TaskProgressModel();
        var ignored = model.Add("ignored", 0);
        model.TryReport(ignored, new(0, State: Failed));
        Assert.Null(model.Snapshot.Root.Fraction);
        Assert.Equal(1, model.Snapshot.Root.Failed);
        var big = model.Add("big", double.MaxValue);
        var other = model.Add("other", double.MaxValue);
        model.TryReport(big, new(long.MaxValue, long.MaxValue));
        model.TryReport(other, new(0, long.MaxValue));
        Assert.Equal(0.5, model.Snapshot.Root.Fraction);
        Assert.Equal(1, model.Snapshot.Root.Processed);
        var tiny = model.Add("tiny", double.Epsilon);
        Assert.Null(model.Snapshot.Root.Fraction);
        model.TryReport(tiny, new(0, State: Failed));
        Assert.Equal(0.5, model.Snapshot.Root.Fraction);
        Assert.Equal(2, model.Snapshot.Root.Failed);
        var subgroup = model.Add("empty", 1, group: true);
        model.Add("zero", 0, subgroup);
        Assert.Null(model.Snapshot.Root.Fraction);
        Assert.Null(model.Snapshot.Nodes["empty"].Fraction);
    }

    [Fact]
    public void CancellationIsSeparateFromRequestPauseAndCompletion()
    {
        using var model = new TaskProgressModel();
        var a = model.Add("a");
        model.TryReport(a, new(2, 8, Paused, true));
        Assert.Equal(1, model.Snapshot.Root.Paused);
        Assert.Equal(0, model.Snapshot.Root.Canceled);
        model.TryReport(a, new(2));
        Assert.Equal(0, model.Snapshot.Root.Paused);
        Assert.True(model.Snapshot.Root.CancellationRequested);
        model.TryReport(a, new(3, State: Canceled));
        Assert.Equal(0.375, model.Snapshot.Root.Fraction);
        Assert.Equal(1, model.Snapshot.Root.Canceled);
        Assert.Equal(0, model.Snapshot.Root.Processed);
        Assert.False(model.TryReport(a, new(8, State: Succeeded)));
        var retry = model.Retry(a);
        Assert.False(model.Snapshot.Root.CancellationRequested);
        model.TryReport(retry, new(4, State: Canceled));
        Assert.Null(model.Snapshot.Root.Fraction);
        model.TryReport(model.Retry(retry), new(0, State: Succeeded, CancellationRequested: true));
        Assert.Equal(1, model.Snapshot.Root.Succeeded);
        Assert.Equal(0, model.Snapshot.Root.Canceled);
    }

    [Fact]
    public void RetryInvalidatesEveryDescendantAndPreservesSiblingAndOldSnapshot()
    {
        using var model = new TaskProgressModel();
        var stage = model.Add("stage", group: true);
        var group = model.Add("group", parent: stage, group: true);
        var a = model.Add("a", 3, group);
        var b = model.Add("b");
        model.TryReport(b, new(1, 1, Succeeded));
        var stale = model.CreateReporter(a);
        stale.Report(new(1, 2, Failed));
        var before = model.Snapshot;
        for (int i = 1; i <= 3; i++)
        {
            stage = model.Retry(stage);
            var after = model.Snapshot;
            Assert.Equal(before.Version + i, after.Version);
            Assert.Equal(i, after.Nodes["a"].Attempt.Generation);
            Assert.Equal(Pending, after.Nodes["a"].State);
            Assert.Equal(3, after.Nodes["a"].Weight);
            Assert.Null(after.Nodes["a"].Total);
            Assert.Equal(1, after.Root.Processed);
            Assert.Same(before.Nodes["b"], after.Nodes["b"]);
            stale.Report(new(2, 2, Succeeded));
            Assert.False(model.TryReport(a, new(0, State: Failed)));
            Assert.Throws<ArgumentException>(() => model.Retry(group));
            Assert.Throws<ArgumentException>(() => model.Add("late", parent: group));
            Assert.Same(after, model.Snapshot);
        }
        Assert.Equal(2, before.Root.Processed);
        Assert.Equal(1, before.Root.Failed);
        Assert.True(model.TryReport(model.Snapshot.Nodes["a"].Attempt, new(0, State: Succeeded)));
        model.Retry(model.Snapshot.Root.Attempt);
        Assert.Equal(0, model.Snapshot.Root.Processed);
        Assert.False(model.TryReport(b, new(0)));
    }

    [Fact]
    public void NestedInvalidInputsNeverPublishPartialChanges()
    {
        using var model = new TaskProgressModel();
        var group = model.Add("group", group: true);
        var leaf = model.Add("leaf", parent: group);
        var before = model.Snapshot;
        foreach (double weight in new[] { -1, double.NaN, double.NegativeInfinity, double.PositiveInfinity })
            Assert.Throws<ArgumentOutOfRangeException>(() => model.Add("bad", weight, group));
        Assert.Throws<ArgumentException>(() => model.Add(" ", parent: group));
        Assert.Throws<ArgumentException>(() => model.Add("group", parent: group));
        Assert.Throws<ArgumentException>(() => model.Add("child", parent: leaf));
        Assert.Throws<ArgumentException>(() => model.Add("child", parent: new TaskProgressAttempt("missing", 0)));
        Assert.Throws<ArgumentException>(() => model.CreateReporter(group));
        Assert.False(model.TryReport(group, new(1, 2)));
        Assert.False(model.TryReport(default, new(1, 2)));
        foreach (var invalid in new TaskProgressReport[] { new(-1), new(0, 0), new(0, -1), new(3, 2),
            new(0, State: Pending), new(0, State: (TaskProgressState)99) })
            Assert.Throws<ArgumentOutOfRangeException>(() => model.TryReport(leaf, invalid));
        Assert.Same(before, model.Snapshot);
        model.TryReport(leaf, new(1, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => model.TryReport(leaf, new(3)));
    }

    [Fact]
    public void GeneratedTreesMatchExactRationalLeafPathOracle()
    {
        // Flatten each path to its global share. No intermediate group fractions or
        // floating point normalization enter the reference calculation.
        var random = new Random(212);
        for (int tree = 0; tree < 20; tree++)
        {
            using var model = new TaskProgressModel();
            BigInteger numerator = 0, denominator = 1;
            int id = 0;
            void Discover(TaskProgressAttempt parent, int depth, BigInteger n, BigInteger d)
            {
                int[] weights = Enumerable.Range(0, random.Next(2, 5)).Select(_ => random.Next(1, 10)).ToArray();
                foreach (int weight in weights)
                {
                    bool branch = depth > 0 && (depth == 3 || random.Next(2) == 0);
                    var item = model.Add($"n{++id}", weight, parent, branch);
                    BigInteger share = n * weight, divisor = d * weights.Sum();
                    if (branch) Discover(item, depth - 1, share, divisor);
                    else
                    {
                        int total = random.Next(1, 100), done = random.Next(total + 1);
                        model.TryReport(item, new(done, total));
                        numerator = numerator * divisor * total + denominator * share * done;
                        denominator *= divisor * total;
                        var gcd = BigInteger.GreatestCommonDivisor(numerator, denominator);
                        numerator /= gcd;
                        denominator /= gcd;
                    }
                }
            }
            Discover(model.Snapshot.Root.Attempt, 3, 1, 1);
            Assert.Equal((double)numerator / (double)denominator, model.Snapshot.Root.Fraction!.Value, 12);
        }
    }
}
