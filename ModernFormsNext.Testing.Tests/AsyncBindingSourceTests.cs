using ModernFormsNext.DataBinding;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class AsyncBindingSourceTests
{
    [Fact]
    public void WorkerCompletionUpdatesExistingOneWayBindingOnTheUiDispatcher()
    {
        using var host = ModernFormsTestHost.Create();
        using var source = new AsyncBindingSource<string>();
        var label = new Label { BindingContext = new BindingContext() };
        var binding = label.DataBindings.Add(nameof(Label.Text), source, nameof(source.Value),
            true, DataSourceUpdateMode.Never, string.Empty);
        using var window = host.Show(label, 240, 80);
        Assert.True(binding.IsBinding);
        var changes = new List<AsyncBindingState>();
        source.PropertyChanged += (_, _) =>
        {
            Assert.True(host.Dispatcher.CheckAccess());
            changes.Add(source.State);
        };

        // Let the provider continuation queue its result inline on the controlled worker.
        var provider = new TaskCompletionSource<string>();
        var operation = source.LoadAsync(_ => new(provider.Task));
        Assert.Equal(AsyncBindingState.Loading, source.State);
        OnWorker(() => provider.SetResult("available"));
        Assert.Null(source.Value);
        Assert.Equal(string.Empty, label.Text);

        Complete(host.Dispatcher, operation);
        Assert.Equal(AsyncBindingState.Loaded, source.State);
        Assert.Equal("available", source.Value);
        Assert.Equal("available", label.Text);
        Assert.Equal([AsyncBindingState.Loading, AsyncBindingState.Loaded], changes);

        label.Text = "local edit";
        binding.WriteValue();
        Assert.Equal("available", source.Value);
    }

    [Fact]
    public void QueuedResultCannotPublishAfterReplacement()
    {
        using var host = ModernFormsTestHost.Create();
        using var source = new AsyncBindingSource<string>();
        CancellationToken earlierToken = default;
        var earlier = new TaskCompletionSource<string>();
        var first = source.LoadAsync(token =>
        {
            earlierToken = token;
            return new(earlier.Task);
        });
        OnWorker(() => earlier.SetResult("stale"));
        Assert.True(host.Dispatcher.PendingWorkCount > 0);

        var second = source.LoadAsync(_ => ValueTask.FromResult("latest"));
        Assert.True(earlierToken.IsCancellationRequested);
        Complete(host.Dispatcher, first, second);

        Assert.Equal("latest", source.Value);
        Assert.Equal(AsyncBindingState.Loaded, source.State);
        Assert.Null(source.Error);
    }

    [Fact]
    public void NullResultsAndProviderErrorsPublishConsistentSnapshots()
    {
        using var host = ModernFormsTestHost.Create();
        using var source = new AsyncBindingSource<string?>();
        var steps = new List<(AsyncBindingState State, string? Value, Exception? Error)>();
        source.PropertyChanged += (_, _) => steps.Add((source.State, source.Value, source.Error));
        var error = new InvalidOperationException("The provider failed.");

        Complete(host.Dispatcher, source.LoadAsync(_ => ValueTask.FromResult<string?>("original")));
        Complete(host.Dispatcher, source.LoadAsync(_ => throw error));
        Complete(host.Dispatcher, source.LoadAsync(_ => ValueTask.FromResult<string?>(null)));

        Assert.Equal([
            (AsyncBindingState.Loading, null, null),
            (AsyncBindingState.Loaded, "original", null),
            (AsyncBindingState.Loading, null, null),
            (AsyncBindingState.Error, null, error),
            (AsyncBindingState.Loading, null, null),
            (AsyncBindingState.Empty, null, null)
        ], steps);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellationAndDisposalDiscardLateFaults(bool dispose)
    {
        using var host = ModernFormsTestHost.Create();
        using var source = new AsyncBindingSource<int>();
        var provider = new TaskCompletionSource<int>();
        CancellationToken cancellation = default;
        int notifications = 0;
        source.PropertyChanged += (_, _) => notifications++;

        var operation = source.LoadAsync(token =>
        {
            cancellation = token;
            return new(provider.Task);
        });
        if (dispose) source.Dispose();
        else source.Cancel();

        Assert.True(cancellation.IsCancellationRequested);
        int notificationsAtCancellation = notifications;
        OnWorker(() => provider.SetException(new InvalidOperationException("A stale failure.")));
        Complete(host.Dispatcher, operation);

        Assert.Equal(notificationsAtCancellation, notifications);
        Assert.Equal(AsyncBindingState.Empty, source.State);
        Assert.Equal(0, source.Value);
        Assert.Null(source.Error);
        if (dispose)
            Assert.Throws<ObjectDisposedException>(() => { _ = source.LoadAsync(_ => ValueTask.FromResult(1)); });
    }

    [Fact]
    public void LoadingObserverCanCancelBeforeProviderStarts()
    {
        using var host = ModernFormsTestHost.Create();
        using var source = new AsyncBindingSource<int>();
        source.PropertyChanged += (_, _) =>
        {
            if (source.State == AsyncBindingState.Loading) source.Cancel();
        };

        var operation = source.LoadAsync(_ => throw new InvalidOperationException("Canceled provider should not start."));
        Assert.True(operation.IsCompletedSuccessfully);
        Assert.Equal(AsyncBindingState.Empty, source.State);
        Assert.Null(source.Error);
    }

    [Fact]
    public void CancellationCallbackCanFinishProviderBeforeCallbackReturns()
    {
        using var host = ModernFormsTestHost.Create();
        using var source = new AsyncBindingSource<int>();
        var provider = new TaskCompletionSource<int>();
        CancellationTokenRegistration registration = default;
        var operation = source.LoadAsync(token =>
        {
            registration = token.Register(() =>
            {
                provider.SetCanceled(token);
                Assert.True(token.WaitHandle.WaitOne(0));
            });
            return new(provider.Task);
        });
        using (registration)
        {
            source.Cancel();
            Complete(host.Dispatcher, operation);
        }

        Assert.Equal(AsyncBindingState.Empty, source.State);
        Assert.Null(source.Error);
    }

    [Fact]
    public void ThrowingCancellationCallbackRetiresItsLoadAndNotifiesEmptyState()
    {
        using var host = ModernFormsTestHost.Create();
        using var source = new AsyncBindingSource<int>();
        var provider = new TaskCompletionSource<int>();
        var callbackFailure = new InvalidOperationException("The cancellation callback failed.");
        CancellationTokenRegistration registration = default;
        AsyncBindingState lastNotification = AsyncBindingState.Empty;
        source.PropertyChanged += (_, _) => lastNotification = source.State;
        var operation = source.LoadAsync(token =>
        {
            registration = token.Register(() => throw callbackFailure);
            return new(provider.Task);
        });
        using (registration)
        {
            var failure = Assert.Throws<AggregateException>(() =>
            {
                _ = source.LoadAsync(_ => ValueTask.FromResult(123));
            });
            Assert.Same(callbackFailure, failure.InnerException);
            Assert.Equal(AsyncBindingState.Empty, source.State);
            Assert.Equal(AsyncBindingState.Empty, lastNotification);
            provider.SetResult(42);
            Complete(host.Dispatcher, operation);
        }

        Assert.Equal(0, source.Value);
        Assert.Equal(AsyncBindingState.Empty, source.State);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void CancelRetiresTheLoadAndPreservesCallbackFailures(bool observerThrows, bool cancellationThrows)
    {
        using var host = ModernFormsTestHost.Create();
        using var source = new AsyncBindingSource<int>();
        var observerFailure = new InvalidOperationException("The state observer failed.");
        var cancellationFailure = new InvalidOperationException("The cancellation callback failed.");
        var provider = new TaskCompletionSource<int>();
        CancellationToken token = default;
        CancellationTokenRegistration registration = default;
        var operation = source.LoadAsync(loadToken =>
        {
            token = loadToken;
            registration = token.Register(() =>
            {
                if (cancellationThrows) throw cancellationFailure;
            });
            return new(provider.Task);
        });
        source.PropertyChanged += (_, _) =>
        {
            if (observerThrows && source.State == AsyncBindingState.Empty)
                throw observerFailure;
        };

        using (registration)
        {
            var failure = Record.Exception(source.Cancel);
            Assert.True(token.IsCancellationRequested);
            Assert.Equal(AsyncBindingState.Empty, source.State);
            Assert.Equal(default, source.Value);
            Assert.Null(source.Error);

            var replacement = source.LoadAsync(_ => ValueTask.FromResult(23));
            provider.SetResult(42);
            Complete(host.Dispatcher, operation, replacement);
            Assert.Equal(AsyncBindingState.Loaded, source.State);
            Assert.Equal(23, source.Value);
            Assert.Null(source.Error);

            if (observerThrows && cancellationThrows)
                Assert.Equal(new[] { observerFailure, cancellationFailure },
                    Assert.IsType<AggregateException>(failure).Flatten().InnerExceptions);
            else if (observerThrows)
                Assert.Same(observerFailure, failure);
            else
                Assert.Same(cancellationFailure, Assert.Single(Assert.IsType<AggregateException>(failure).InnerExceptions));
        }
    }

    private static void Complete(UiTestDispatcher dispatcher, params Task[] operations)
    {
        dispatcher.Drain();
        Task.WhenAll(operations).WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
        dispatcher.ThrowUnhandledExceptions();
    }

    private static void OnWorker(Action action)
    {
        Exception? failure = null;
        var worker = new Thread(() =>
        {
            try { action(); }
            catch (Exception error) { failure = error; }
        }) { IsBackground = true };
        worker.Start();
        Assert.True(worker.Join(TimeSpan.FromSeconds(5)));
        Assert.Null(failure);
    }
}
