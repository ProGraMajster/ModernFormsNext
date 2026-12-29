using System.Reflection;
using ModernFormsNext.WindowKit.Threading;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class DispatcherTimerTests
{
    private static readonly TimeSpan Period = TimeSpan.FromMilliseconds(10);

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    public void FailedTickFaultsOperationAndAllowsImmediateRestart(int milliseconds)
    {
        using var host = ModernFormsTestHost.Create();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        var failure = new InvalidOperationException();
        int calls = 0;
        timer.Tick += (_, _) =>
        {
            if (++calls == 1)
                throw failure;
            timer.Stop();
        };
        timer.Start();

        // Observe the lazy task before dispatch. The timer has no public operation handle.
        var field = typeof(DispatcherTimer).GetField("_operation", BindingFlags.Instance | BindingFlags.NonPublic);
        Task first = Assert.IsType<DispatcherOperation>(field!.GetValue(timer)).GetTask();
        host.Clock.Advance(Period);

        Assert.True(first.IsFaulted);
        Assert.Same(failure, Assert.Single(first.Exception!.InnerExceptions));
        Assert.Empty(host.Dispatcher.UnhandledExceptions);
        Assert.False(timer.IsEnabled);
        Assert.Equal(0, host.Dispatcher.PendingWorkCount);
        host.Clock.Advance(Period);
        Assert.Equal(1, calls);

        timer.Start();
        host.Clock.Advance(Period);
        Assert.Equal(2, calls);
        Assert.False(timer.IsEnabled);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, true)]
    public void FailedWrapperTickRespectsHandlerStopAndStart(bool stop, bool start, bool continues)
    {
        using var host = ModernFormsTestHost.Create();
        using var timer = new ModernFormsNext.Timer { Interval = 10 };
        int calls = 0;
        int laterHandlerCalls = 0;
        timer.Tick += (_, _) =>
        {
            if (++calls != 1)
                return;
            if (stop)
                timer.Stop();
            timer.Interval = 20;
            if (start)
                timer.Start();
            throw new InvalidOperationException();
        };
        timer.Tick += (_, _) => laterHandlerCalls++;
        timer.Start();
        host.Clock.Advance(Period);

        Assert.Equal(continues, timer.Enabled);
        Assert.Equal(continues ? 1 : 0, host.Dispatcher.PendingWorkCount);
        Assert.Equal(0, laterHandlerCalls);
        timer.Start();
        host.Clock.Advance(Period);
        Assert.Equal(1, calls);
        host.Clock.Advance(Period);
        Assert.Equal(2, calls);
        Assert.Equal(1, laterHandlerCalls);
        Assert.Equal(1, host.Dispatcher.PendingWorkCount);

        timer.Interval = 10;
        host.Clock.Advance(Period);
        Assert.Equal(3, calls);
        timer.Dispose();
        host.Clock.Advance(Period);
        Assert.Equal(3, calls);
        Assert.False(timer.Enabled);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RunOnceNeverRepeatsEvenAfterFailure(bool throws)
    {
        using var host = ModernFormsTestHost.Create();
        int calls = 0;
        using var once = DispatcherTimer.RunOnce(() =>
        {
            calls++;
            if (throws)
                throw new InvalidOperationException();
        }, Period);
        host.Clock.Advance(Period);
        Assert.Equal(0, host.Dispatcher.PendingWorkCount);
        host.Clock.Advance(Period);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void CancellationAndReturningFalsePreventFurtherTicks()
    {
        using var host = ModernFormsTestHost.Create();
        int calls = 0;
        DispatcherTimer.RunOnce(() => calls++, Period).Dispose();
        using var repeating = DispatcherTimer.Run(() => ++calls < 2, Period);

        host.Clock.Advance(Period);
        Assert.Equal(1, calls);
        host.Clock.Advance(Period);
        host.Clock.Advance(Period);
        Assert.Equal(2, calls);
        Assert.Equal(0, host.Dispatcher.PendingWorkCount);
    }
}
