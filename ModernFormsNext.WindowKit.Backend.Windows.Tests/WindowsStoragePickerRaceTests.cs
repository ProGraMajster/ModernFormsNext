using ModernFormsNext.WindowKit.Backend.Windows.Win32;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

public sealed class WindowsStoragePickerRaceTests
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task PreCanceledTokenPreventsWorkerLaunch()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        bool launched = false;
        var task = Win32StorageProvider.RunStaDialogAsync(source.Token, () => {
            launched = true;
            return [];
        });
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.Equal(source.Token, error.CancellationToken);
        Assert.False(launched);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancellationWinsWhileWorkerStillOwnsResultOrFault(bool fault)
    {
        if (!OperatingSystem.IsWindows()) return;
        using var source = new CancellationTokenSource();
        var entered = new TaskCompletionSource<Thread>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        bool cleaned = false;
        var task = Win32StorageProvider.RunStaDialogAsync(source.Token, () => {
            entered.SetResult(Thread.CurrentThread);
            try {
                if (!release.Wait(Deadline)) throw new TimeoutException();
                if (fault) throw new InvalidOperationException("Late picker failure");
                return ["late.txt"];
            }
            finally { cleaned = true; }
        });
        var worker = await entered.Task.WaitAsync(Deadline);
        try {
            Assert.Equal(ApartmentState.STA, worker.GetApartmentState());
            source.Cancel();
            var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => task.WaitAsync(TimeSpan.FromSeconds(2)));
            Assert.Equal(source.Token, error.CancellationToken);
            Assert.True(task.IsCanceled);
            Assert.False(cleaned);
        }
        finally {
            release.Set();
            Assert.True(worker.Join(Deadline));
        }
        Assert.True(cleaned);
        Assert.True(task.IsCanceled);
    }

    [Fact]
    public async Task WorkerSeesCancellationWhileAnotherCallbackDelaysNotification()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var source = new CancellationTokenSource();
        using var releaseWorker = new ManualResetEventSlim();
        using var releaseCallback = new ManualResetEventSlim();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var task = Win32StorageProvider.RunStaDialogAsync(source.Token, () => {
            started.SetResult();
            if (!releaseWorker.Wait(Deadline)) throw new TimeoutException();
            return ["late.txt"];
        });
        await started.Task.WaitAsync(Deadline);
        // Cancellation callbacks run in reverse registration order.
        using var blocker = source.Token.Register(() => {
            releaseWorker.Set();
            if (!releaseCallback.Wait(Deadline)) throw new TimeoutException();
        });
        var cancellation = Task.Run(() => source.Cancel());
        try {
            var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task.WaitAsync(Deadline));
            Assert.True(task.IsCanceled);
            Assert.Equal(source.Token, error.CancellationToken);
        }
        finally {
            releaseCallback.Set();
            await cancellation.WaitAsync(Deadline);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompletedResultOrFaultSurvivesLaterCancellation(bool fault)
    {
        if (!OperatingSystem.IsWindows()) return;
        using var source = new CancellationTokenSource();
        var failure = new InvalidOperationException("Picker failure");
        var task = Win32StorageProvider.RunStaDialogAsync(source.Token, () => {
            if (fault) throw failure;
            return ["selected.txt"];
        });
        if (fault)
            Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => task.WaitAsync(Deadline)));
        else
            Assert.Equal("selected.txt", Assert.Single(await task.WaitAsync(Deadline)));
        source.Cancel();
        Assert.Equal(fault ? TaskStatus.Faulted : TaskStatus.RanToCompletion, task.Status);
    }
}
