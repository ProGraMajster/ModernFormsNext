using ControlGallery.Panels;
using ModernFormsNext.Accessibility;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class ReviewCommandHostTests
{
    private sealed record Plan(int Revision, object Scope);
    private static readonly Plan Snapshot = new(4, new object());

    [Theory]
    [InlineData(4, true, ReviewOutcome.Applied, 1)]
    [InlineData(5, true, ReviewOutcome.Stale, 0)]
    [InlineData(4, false, ReviewOutcome.Blocked, 0)]
    public void SameSnapshotAndTokenReachOneAuthoritativeCheckOnUI(
        int revision, bool allowed, ReviewOutcome expected, int effects)
    {
        using var host = ModernFormsTestHost.Create();
        var prepare = new TaskCompletionSource<Plan>();
        var review = new TaskCompletionSource<bool>();
        int currentRevision = Snapshot.Revision;
        int preparations = 0, reviews = 0, validations = 0, changes = 0;
        CancellationToken original = default;
        using var move = new ReviewCommand<Plan>(token => {
            preparations++;
            original = token;
            return prepare.Task;
        }, (plan, token) => {
            Assert.True(host.Dispatcher.CheckAccess());
            Assert.Same(Snapshot, plan);
            Assert.Equal(original, token);
            reviews++;
            return review.Task;
        }, (plan, token) => {
            Assert.True(host.Dispatcher.CheckAccess());
            Assert.Same(Snapshot, plan);
            Assert.Equal(original, token);
            validations++;
            if (plan.Revision != currentRevision) return Task.FromResult(ReviewOutcome.Stale);
            if (!allowed) return Task.FromResult(ReviewOutcome.Blocked);
            changes++;
            return Task.FromResult(ReviewOutcome.Applied);
        });
        var result = move.ExecuteAsync();
        Background(() => prepare.SetResult(Snapshot));
        DrainUntil(host, () => reviews == 1);
        Assert.False(move.Command.CanExecute(null));
        Assert.Equal(ReviewOutcome.Busy, Done(move.ExecuteAsync()));
        currentRevision = revision;
        Background(() => review.SetResult(true));
        DrainUntil(host, () => result.IsCompleted);
        Assert.Equal(expected, Done(result));
        Assert.Equal(expected, move.LastOutcome);
        Assert.Equal((1, 1, 1, effects), (preparations, reviews, validations, changes));
    }

    [Theory]
    [InlineData("decline", ReviewOutcome.Declined)]
    [InlineData("cancel", ReviewOutcome.Canceled)]
    [InlineData("dispose", ReviewOutcome.Canceled)]
    [InlineData("queued", ReviewOutcome.Canceled)]
    [InlineData("predicate", ReviewOutcome.Canceled)]
    [InlineData("blocked", ReviewOutcome.Blocked)]
    public void ReviewBoundariesPreventEntry(string action, ReviewOutcome expected)
    {
        using var host = ModernFormsTestHost.Create();
        var review = new TaskCompletionSource<bool>();
        int commits = 0;
        bool available = true, disposeInQuery = false;
        ReviewCommand<Plan>? owner = null;
        using var move = owner = new ReviewCommand<Plan>(_ => Task.FromResult(Snapshot),
            (_, _) => review.Task, (_, _) => {
                commits++;
                return Task.FromResult(ReviewOutcome.Applied);
            }, () => {
                if (disposeInQuery) owner!.Dispose();
                return available;
            });
        var result = move.ExecuteAsync();
        if (action == "cancel") move.Command.Cancel();
        if (action == "dispose") move.Dispose();
        if (action == "blocked") available = false;
        if (action == "predicate") disposeInQuery = true;
        Assert.False(result.IsCompleted);
        Background(() => review.SetResult(action != "decline"));
        if (action == "queued") move.Dispose();
        DrainUntil(host, () => result.IsCompleted);
        Assert.Equal(expected, Done(result));
        Assert.Equal(0, commits);
        Assert.False(move.Command.IsExecuting);
        if (action == "cancel")
        {
            Assert.Equal(ReviewOutcome.Applied, Done(move.ExecuteAsync()));
            Assert.Equal(1, commits);
        }
        else if (action != "decline")
            Assert.Equal(ReviewOutcome.Unavailable, Done(move.ExecuteAsync()));
    }

    [Fact]
    public void CancellationDuringPreparationAndBeforeStartSkipsReview()
    {
        using var host = ModernFormsTestHost.Create();
        var pending = new TaskCompletionSource<Plan>();
        int starts = 0;
        using var move = new ReviewCommand<Plan>(token => {
            starts++;
            token.Register(() => pending.SetResult(Snapshot));
            return pending.Task;
        }, (_, _) => throw new Exception("unexpected review"), (_, _) => throw new Exception("unexpected apply"));
        var result = move.ExecuteAsync();
        move.Command.Cancel();
        DrainUntil(host, () => result.IsCompleted);
        Assert.Equal(ReviewOutcome.Canceled, Done(result));
        move.Dispose();
        Assert.Equal(ReviewOutcome.Unavailable, Done(move.ExecuteAsync()));
        Assert.Equal(1, starts);
    }

    [Fact]
    public void LateCancellationAndDisposalCannotRewriteConfirmedEffect()
    {
        using var host = ModernFormsTestHost.Create();
        var confirmation = new TaskCompletionSource<ReviewOutcome>();
        int changes = 0;
        using var move = new ReviewCommand<Plan>(_ => Task.FromResult(Snapshot), (_, _) => Task.FromResult(true),
            (_, token) => {
                token.ThrowIfCancellationRequested();
                changes++;
                return confirmation.Task;
            });
        var result = move.ExecuteAsync();
        Assert.Equal(1, changes);
        move.Command.Cancel();
        move.Dispose();
        confirmation.SetResult(ReviewOutcome.Applied);
        DrainUntil(host, () => result.IsCompleted);
        Assert.Equal(ReviewOutcome.Applied, Done(result));
        Assert.Equal(1, changes);
    }

    [Theory]
    [InlineData("throw")]
    [InlineData("fault")]
    [InlineData("nullTask")]
    [InlineData("nullPlan")]
    [InlineData("unknown")]
    [InlineData("invalid")]
    [InlineData("canceled")]
    public void InvalidOrFailedStageReleasesSlot(string action)
    {
        using var host = ModernFormsTestHost.Create();
        var error = new ApplicationException();
        using var move = new ReviewCommand<Plan>(_ => action switch {
            "throw" => throw error,
            "nullPlan" => Task.FromResult<Plan>(null!),
            _ => Task.FromResult(Snapshot)
        }, (_, _) => action switch {
            "fault" => Task.FromException<bool>(error),
            "nullTask" => null!,
            "canceled" => Task.FromCanceled<bool>(new CancellationToken(true)),
            _ => Task.FromResult(true)
        }, (_, _) => Task.FromResult(action switch {
            "unknown" => (ReviewOutcome)700,
            "invalid" => ReviewOutcome.Declined,
            _ => ReviewOutcome.Applied
        }));
        var result = move.ExecuteAsync();
        if (action == "canceled") Assert.Equal(ReviewOutcome.Canceled, Done(result));
        else if (action is "throw" or "fault") Assert.Same(error, result.Exception!.InnerException);
        else Assert.IsType<InvalidOperationException>(result.Exception!.InnerException);
        Assert.False(move.Command.IsExecuting);
        action = "retry";
        Assert.Equal(ReviewOutcome.Applied, Done(move.ExecuteAsync()));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FaultedCancellationExceptionIsNotACanceledTask(bool observer)
    {
        using var host = ModernFormsTestHost.Create();
        var fault = new OperationCanceledException("fault");
        using var move = new ReviewCommand<Plan>(_ => Task.FromResult(Snapshot),
            (_, _) => Task.FromException<bool>(fault), (_, _) => throw new Exception("unexpected apply"));
        if (observer) move.Command.Diagnostic += (_, e) => {
            if (e.Kind == AsyncCommandDiagnosticKind.Started) throw fault;
        };
        var task = move.ExecuteAsync();
        Assert.True(task.IsFaulted);
        Assert.Same(fault, task.Exception!.InnerException);
        Assert.False(move.Command.IsExecuting);
        Assert.Null(move.LastOutcome);
    }

    [Fact]
    public void RecheckFaultReachesSupervisedDispatcherAndNeverCommits()
    {
        using var host = ModernFormsTestHost.Create();
        var error = new OperationCanceledException("predicate");
        bool reviewed = false;
        using var move = new ReviewCommand<Plan>(_ => Task.FromResult(Snapshot),
            (_, _) => Task.FromResult(reviewed = true),
            (_, _) => throw new Exception("unexpected apply"),
            () => reviewed ? throw error : true);
        move.Command.Execute(null);
        host.Dispatcher.Drain();
        Assert.Same(error, Assert.Single(host.Dispatcher.UnhandledExceptions));
        Assert.False(move.Command.IsExecuting);
        Assert.Null(move.LastOutcome);
    }

    [Fact]
    public void CancellationCallbackCanWaitForWorkerCompletionWithoutHoldingCommandLock()
    {
        using var host = ModernFormsTestHost.Create();
        var pending = new TaskCompletionSource();
        var command = new AsyncCommand((_, token) => {
            token.Register(() => {
                var worker = new Thread(() => pending.SetResult());
                worker.Start();
                Assert.True(worker.Join(TimeSpan.FromSeconds(5)));
            });
            return pending.Task;
        });
        var task = command.ExecuteAsync();
        command.Cancel();
        Assert.True(task.IsCompletedSuccessfully);
        Assert.False(command.IsExecuting);
    }

    [Fact]
    public void ReentrantQueriesAndObserversCannotStealInvocationResult()
    {
        using var host = ModernFormsTestHost.Create();
        int count = 0;
        ReviewCommand<Plan>? owner = null;
        using var move = owner = new ReviewCommand<Plan>(_ => Task.FromResult(Snapshot),
            (_, _) => Task.FromResult(++count == 1), (_, _) => Task.FromResult(ReviewOutcome.Applied),
            () => { Assert.Equal(ReviewOutcome.Busy, Done(owner!.ExecuteAsync())); return true; });
        move.Command.CanExecuteChanged += (_, _) => {
            if (move.Command.IsExecuting) Assert.Equal(ReviewOutcome.Busy, Done(move.ExecuteAsync()));
            else if (count == 1) Assert.Equal(ReviewOutcome.Declined, Done(move.ExecuteAsync()));
        };
        Assert.Equal(ReviewOutcome.Applied, Done(move.ExecuteAsync()));
        Assert.Equal(ReviewOutcome.Declined, move.LastOutcome);
        Assert.Equal(2, count);
    }

    [Fact]
    public void GalleryFormReviewsDeclinesRejectsChangesAndMovesThroughRealButtons()
    {
        using var host = ModernFormsTestHost.Create();
        using var form = new Form();
        var page = form.Controls.Add(new CommandRoutingPanel(form) { Width = 800, Height = 630 });
        host.Show(form, 860, 720);
        Button Find(string text) => page.Controls.OfType<Button>().Single(button => button.Text == text);
        void Click(string text) => Assert.True(Find(text).AccessibilityObject.PerformAction(AccessibleActions.Invoke));
        void Expect(string text) => Assert.Contains(page.Controls.OfType<Label>(), label => label.Text == text);
        var start = Find("Review move");
        var command = Assert.IsType<AsyncCommand>(start.Command);
        Click("Review move");
        Expect("Move two rows (selection 0) to Archive?");
        Assert.False(start.Enabled);
        Click("Decline");
        DrainUntil(host, () => start.Enabled);
        Expect("Declined. No rows moved.");
        Click("Review move");
        Click("Change selection");
        Click("Confirm");
        DrainUntil(host, () => start.Enabled);
        Expect("Stale selection. No rows moved. Review again.");
        Click("Review move");
        Click("Confirm");
        DrainUntil(host, () => start.Enabled);
        Expect("Moved two simulated rows to Archive.");
        Click("Review move");
        Expect("Move two rows (selection 2) to Inbox?");
        start.Dispose();
        Assert.True(command.IsExecuting);
        page.UnloadPanel();
        DrainUntil(host, () => !command.IsExecuting);
        Assert.False(command.CanExecute(null));
        Assert.Empty(host.Dispatcher.UnhandledExceptions);
    }

    private static ReviewOutcome Done(Task<ReviewOutcome> result)
    {
        Assert.True(result.IsCompletedSuccessfully, result.Exception?.ToString());
        return result.GetAwaiter().GetResult();
    }

    private static void Background(Action action)
    {
        var thread = new Thread(() => action());
        thread.Start();
        thread.Join();
    }

    private static void DrainUntil(ModernFormsTestHost host, Func<bool> done)
    {
        Assert.True(SpinWait.SpinUntil(() => {
            host.Dispatcher.Drain();
            return done();
        }, TimeSpan.FromSeconds(5)));
    }
}
