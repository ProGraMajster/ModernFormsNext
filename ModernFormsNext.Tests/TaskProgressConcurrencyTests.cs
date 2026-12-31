using ModernFormsNext.Progress;
using Xunit;
using static ModernFormsNext.Progress.TaskProgressState;

namespace ModernFormsNext.Tests;

public sealed class TaskProgressConcurrencyTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    [Fact]
    public async Task ConcurrentDisposalDoesNotWaitForBlockedHandlerOrDeliverRemainingWork()
    {
        using var model = new TaskProgressModel();
        var sink = model.CreateReporter(model.Add("file"));
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int calls = 0;
        model.Changed += (_, _) =>
        {
            Interlocked.Increment(ref calls);
            entered.TrySetResult();
            Assert.True(release.Wait(Timeout));
        };
        model.Changed += (_, _) => Interlocked.Increment(ref calls);
        var publishing = Task.Run(() => sink.Report(new(1, 4)));
        try
        {
            await entered.Task.WaitAsync(Timeout);
            await Task.Run(() =>
            {
                sink.Report(new(2, 4));
                model.Dispose();
                sink.Report(new(3, 4));
            }).WaitAsync(Timeout);
        }
        finally { release.Set(); }
        await publishing.WaitAsync(Timeout);
        Assert.Equal(1, calls);
        Assert.Equal(0.5, model.Snapshot.Root.Fraction);
    }

    [Fact]
    public async Task BlockedObserverCoalescesTenThousandReportsOutsideMutationLock()
    {
        using var model = new TaskProgressModel();
        var sink = model.CreateReporter(model.Add("download"));
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var delivered = new List<TaskProgressSnapshot>();
        int publishingThread = 0;
        model.Changed += (_, snapshot) =>
        {
            Assert.Equal(publishingThread, Environment.CurrentManagedThreadId);
            delivered.Add(snapshot);
            entered.TrySetResult();
            Assert.True(release.Wait(Timeout));
        };
        var drain = Task.Run(() =>
        {
            publishingThread = Environment.CurrentManagedThreadId;
            sink.Report(new(0, 10_000));
        });
        try
        {
            await entered.Task.WaitAsync(Timeout);
            await Task.Run(() =>
            {
                for (int i = 1; i <= 10_000; i++)
                    sink.Report(new(i, State: i == 10_000 ? Succeeded : Running));
            }).WaitAsync(Timeout);
            Assert.Single(delivered);
            Assert.Equal(1, model.Snapshot.Root.Processed);
        }
        finally { release.Set(); }
        await drain.WaitAsync(Timeout);
        Assert.Equal(2, delivered.Count);
        Assert.Equal(0, delivered[0].Root.Fraction);
        Assert.Equal(10_000, delivered[1].Version - delivered[0].Version);
        Assert.Same(model.Snapshot, delivered[1]);
    }

    [Fact]
    public void ReentrantReportsPreserveOrderAndFirstFailureWithoutStrandingTheDrain()
    {
        using var model = new TaskProgressModel();
        var a = model.Add("a");
        var failure = new InvalidOperationException("first");
        var observed = new List<long>();
        void Reenter(object? sender, TaskProgressSnapshot change)
        {
            if (change.Version == 2)
            {
                model.TryReport(a, new(2, 4));
                model.TryReport(a, new(3, 4));
                throw failure;
            }
        }
        void Fail(object? sender, TaskProgressSnapshot change) => throw new ArgumentException();
        model.Changed += Reenter;
        model.Changed += Fail;
        model.Changed += (_, change) => observed.Add(change.Version);
        var thrown = Assert.Throws<InvalidOperationException>(() => model.TryReport(a, new(1, 4)));
        Assert.Same(failure, thrown);
        Assert.Contains(nameof(Reenter), thrown.StackTrace);
        model.Changed -= Fail;
        model.TryReport(a, new(4, 4, Succeeded));
        Assert.Equal(new long[] { 2, 4, 5 }, observed);
    }

    [Fact]
    public void DisposalDuringDeliveryDropsPendingPassAndStaleReports()
    {
        using var model = new TaskProgressModel();
        var leaf = model.Add("a");
        var sink = model.CreateReporter(leaf);
        int calls = 0;
        model.Changed += (_, _) =>
        {
            calls++;
            sink.Report(new(2));
            model.Dispose();
        };
        model.Changed += (_, _) => calls++;
        sink.Report(new(1));
        var last = model.Snapshot;
        sink.Report(new(3));
        Assert.False(model.TryReport(leaf, new(4)));
        Assert.Equal(2, last.Nodes["a"].Completed);
        Assert.Same(last, model.Snapshot);
        Assert.Equal(1, calls);
        Assert.Throws<ObjectDisposedException>(() => model.Add("b"));
        Assert.Throws<ObjectDisposedException>(() => model.Retry(leaf));
        Assert.Throws<ObjectDisposedException>(() => model.CreateReporter(leaf));
        Assert.Throws<ObjectDisposedException>(() => model.Changed += (_, _) => calls++);
    }

    [Fact]
    public async Task PauseCancelAndRetryAtBarrierCannotPolluteFreshGenerations()
    {
        using var model = new TaskProgressModel();
        var group = model.Add("group", group: true);
        model.Add("leaf", parent: group);
        using var barrier = new Barrier(3);
        const int rounds = 100;
        Task Race(Action<TaskProgressSnapshot> action) => Task.Factory.StartNew(() =>
        {
            for (int i = 0; i < rounds; i++)
            {
                var before = model.Snapshot;
                Assert.True(barrier.SignalAndWait(Timeout));
                action(before);
                Assert.True(barrier.SignalAndWait(Timeout));
                var after = model.Snapshot;
                Assert.Equal(i + 1, after.Nodes["leaf"].Attempt.Generation);
                Assert.Equal(Pending, after.Nodes["leaf"].State);
                Assert.False(after.Root.CancellationRequested);
                Assert.Equal(0, after.Root.Paused + after.Root.Canceled);
                Assert.False(model.TryReport(before.Nodes["leaf"].Attempt, new(1, 1, Succeeded)));
            }
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        await Task.WhenAll(
            Race(s => model.TryReport(s.Nodes["leaf"].Attempt, new(0, 1, Paused, true))),
            Race(s => model.TryReport(s.Nodes["leaf"].Attempt, new(0, 1, Canceled))),
            Race(s => model.Retry(s.Nodes["group"].Attempt))).WaitAsync(Timeout);
    }

    [Fact]
    public async Task SharedReporterAcceptsOneTerminalResultAndIgnoresAllLaterCallbacks()
    {
        using var model = new TaskProgressModel();
        var attempt = model.Add("shared");
        var sink = model.CreateReporter(attempt);
        await Task.WhenAll(Enumerable.Range(0, 8).Select(worker => Task.Run(() =>
        {
            for (int i = worker; i < 1000; i += 8)
                sink.Report(new(i, 1000));
        }))).WaitAsync(Timeout);
        Assert.Equal(999, model.Snapshot.Nodes["shared"].Completed);
        var version = model.Snapshot.Version;
        await Task.WhenAll(new[] { Succeeded, Failed, Canceled }.Select(state =>
            Task.Run(() => sink.Report(new(1000, State: state))))).WaitAsync(Timeout);
        var final = model.Snapshot;
        Assert.Equal(version + 1, final.Version);
        Assert.Equal(1, final.Root.Processed + final.Root.Canceled);
        for (int i = 0; i < 100; i++)
            sink.Report(new(1000, State: Running));
        Assert.Same(final, model.Snapshot);
    }

    [Fact]
    public async Task RandomParallelUpdatesPublishAtomicMonotonicTrees()
    {
        using var model = new TaskProgressModel();
        var group = model.Add("batch", group: true);
        var sinks = Enumerable.Range(0, 8).Select(i => model.CreateReporter(model.Add($"f{i}", parent: group))).ToArray();
        long version = 0, timestamp = 0;
        int active = 0;
        model.Changed += (_, view) =>
        {
            Assert.Equal(1, Interlocked.Increment(ref active));
            Assert.True(view.Version > version);
            Assert.True(view.Timestamp >= timestamp);
            version = view.Version;
            timestamp = view.Timestamp;
            var leaves = view.Nodes.Values.Where(n => n.State != null).ToArray();
            Assert.Equal(leaves.Count(n => n.State == Succeeded), view.Root.Succeeded);
            Assert.Equal(leaves.Count(n => n.State == Failed), view.Root.Failed);
            Assert.Equal(leaves.Count(n => n.State == Paused), view.Nodes["batch"].Paused);
            Assert.Equal(leaves.Sum(n => n.Completed) / 8000d, view.Root.KnownFraction, 12);
            Assert.Equal(view.Root.Fraction, view.Nodes["batch"].Fraction);
            Interlocked.Decrement(ref active);
        };
        await Task.WhenAll(sinks.Select((sink, index) => Task.Run(() =>
        {
            var random = new Random(212 + index);
            for (int i = 1; i < 1000; i += random.Next(1, 5))
                sink.Report(new(i, 1000, random.Next(4) == 0 ? Paused : Running));
            sink.Report(new(1000, 1000, index % 4 == 0 ? Failed : Succeeded));
        }))).WaitAsync(Timeout);
        Assert.Equal(model.Snapshot.Version, version);
        Assert.Equal(1, model.Snapshot.Root.Fraction);
        Assert.Equal(6, model.Snapshot.Root.Succeeded);
        Assert.Equal(2, model.Snapshot.Root.Failed);
    }
}
