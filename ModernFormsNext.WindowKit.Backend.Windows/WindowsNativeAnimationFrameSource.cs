using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using ModernFormsNext.WindowKit.Threading;

namespace ModernFormsNext.WindowKit.Backend.Windows;

/// <summary>Experimental process-wide animation signal driven by the foreground window's output.</summary>
/// <remarks>
/// The single worker owns DXGI even if a driver stalls. An independent one-shot timer can keep
/// the scheduler ticking without replacing the worker or releasing its in-flight reference.
/// </remarks>
internal sealed class WindowsNativeAnimationFrameSource : IPlatformAnimationFrameSource, IDisposable
{
    internal const string EnableSwitch = "ModernFormsNext.Windows.ExperimentalNativeAnimationClock";
    private const int FallbackMs = 16;
    private const int NativeWaitTimeoutMs = 125;
    private const int RetryMs = 250;

    private readonly object sync = new();
    private readonly AutoResetEvent work = new(false);
    private readonly Timer timer;
    private readonly Func<nint> selectOutput;
    private readonly Func<Action, Task> post;
    private readonly Func<nint, IWindowsAnimationFrameWait> openOutput;
    private Thread? worker;
    private Action? callback;
    private long generation;
    private long nativeGeneration;
    private long nextDelivery;
    private long scheduledDelivery;
    private long timerDue;
    private bool nativeRequested;
    private bool nativePending;
    private bool nativeStalled;
    private bool disposed;
    private long nativeSignals, fallbackSignals, nativeTimeouts, rejectedPosts, invalidBursts;

    internal WindowsNativeAnimationFrameSource()
        : this(SelectForegroundOutput,
            action => Dispatcher.UIThread.InvokeAsync(action, DispatcherPriority.Background).GetTask(),
            static monitor => new DxgiAnimationFrameWait(monitor))
    {
    }

    internal WindowsNativeAnimationFrameSource(Func<nint> selectOutput, Func<Action, Task> post,
        Func<nint, IWindowsAnimationFrameWait> openOutput)
    {
        (this.selectOutput, this.post, this.openOutput) = (selectOutput, post, openOutput);
        timer = new(static state => ((WindowsNativeAnimationFrameSource)state!).OnTimer(), this,
            Timeout.Infinite, Timeout.Infinite);
    }

    public bool IsCallbackPending
    {
        get { lock (sync) return callback is not null && (nativePending || scheduledDelivery != 0 || timerDue != 0); }
    }

    internal AnimationFrameSourceObservation GetObservation()
    {
        lock (sync)
            return new(nativeSignals, fallbackSignals, nativeTimeouts, rejectedPosts, invalidBursts,
                nativePending, scheduledDelivery != 0);
    }

    public void Start(Action frameRequested)
    {
        ArgumentNullException.ThrowIfNull(frameRequested);
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            bool alreadyActive = callback is not null;
            callback = frameRequested;
            if (worker is null)
            {
                worker = new(Run) { IsBackground = true, Name = "ModernFormsNext DXGI animation clock" };
                worker.SetApartmentState(ApartmentState.MTA);
                worker.Start();
            }
            if (!alreadyActive)
                RequestNextLocked();
        }
    }

    public void Stop()
    {
        lock (sync)
        {
            if (disposed || callback is null)
                return;
            callback = null;
            generation++;
            CancelTimerLocked();
            work.Set();
        }
    }

    public void Dispose()
    {
        lock (sync)
        {
            if (disposed)
                return;
            disposed = true;
            callback = null;
            generation++;
            timerDue = 0;
            timer.Dispose();
            if (worker is null)
                work.Dispose();
            else
                work.Set();
        }
    }

    private void RequestNextLocked()
    {
        if (disposed || callback is null || scheduledDelivery != 0)
            return;

        if (nativePending)
        {
            if (nativeStalled || nativeGeneration != generation)
                ArmTimerLocked(FallbackMs);
            return;
        }

        nativePending = nativeRequested = true;
        nativeGeneration = generation;
        nativeStalled = false;
        ArmTimerLocked(NativeWaitTimeoutMs);
        work.Set();
    }

    private void ArmTimerLocked(int milliseconds)
    {
        timerDue = Stopwatch.GetTimestamp() + (long)milliseconds * Stopwatch.Frequency / 1000;
        timer.Change(milliseconds, Timeout.Infinite);
    }

    private void CancelTimerLocked()
    {
        timerDue = 0;
        timer.Change(Timeout.Infinite, Timeout.Infinite);
    }

    private void OnTimer()
    {
        Delivery delivery;
        lock (sync)
        {
            if (disposed || callback is null || timerDue == 0 || scheduledDelivery != 0)
                return;
            long now = Stopwatch.GetTimestamp();
            if (now < timerDue)
            {
                // Timer callbacks already queued before a rearm must respect the new deadline.
                timer.Change(Math.Max(1, (int)Math.Ceiling(Stopwatch.GetElapsedTime(now, timerDue).TotalMilliseconds)),
                    Timeout.Infinite);
                return;
            }

            if (nativePending && !nativeStalled)
            {
                nativeStalled = true;
                if (nativeGeneration == generation)
                    nativeTimeouts++;
            }
            fallbackSignals++;
            delivery = ReserveDeliveryLocked();
        }
        Post(delivery);
    }

    private Delivery ReserveDeliveryLocked()
    {
        CancelTimerLocked();
        scheduledDelivery = ++nextDelivery;
        return new(scheduledDelivery, generation);
    }

    private void Run()
    {
        nint selected = 0;
        nint failed = 0;
        long retryAfter = 0, lastSignal = 0;
        int rapid = 0;
        IWindowsAnimationFrameWait? output = null;
        try
        {
            while (work.WaitOne())
            {
                bool idle;
                long version;
                lock (sync)
                {
                    if (disposed)
                        return;
                    version = nativeGeneration;
                    idle = callback is null;
                    if (nativeRequested)
                    {
                        nativeRequested = false;
                        if (idle || version != generation)
                        {
                            nativePending = false;
                            RequestNextLocked();
                            if (!idle)
                                continue;
                        }
                    }
                    else if (!idle)
                        continue;
                }

                if (idle)
                {
                    output?.Dispose();
                    output = null;
                    selected = failed = 0;
                    lastSignal = 0;
                    rapid = 0;
                    continue;
                }

                nint monitor = selectOutput();
                long before = Stopwatch.GetTimestamp();
                bool signaled = false;
                try
                {
                    if (selected != monitor)
                    {
                        output?.Dispose();
                        output = null;
                        selected = monitor;
                        lastSignal = 0;
                        rapid = 0;
                    }
                    if (selected != 0 && (selected != failed || before >= retryAfter))
                    {
                        output ??= openOutput(selected);
                        before = Stopwatch.GetTimestamp();
                        signaled = output.WaitForFrame();
                        if (!signaled)
                            ReleaseFailedOutput();
                    }
                }
                catch (Exception exception) when (exception is ExternalException or InvalidOperationException)
                {
                    ReleaseFailedOutput();
                    Trace.TraceWarning($"The experimental Windows animation output failed: {exception.Message}");
                }

                if (signaled)
                {
                    long now = Stopwatch.GetTimestamp();
                    rapid = UpdateRapidSignalStreak(rapid,
                        lastSignal == 0 ? double.PositiveInfinity : Stopwatch.GetElapsedTime(lastSignal, now).TotalMilliseconds,
                        Stopwatch.GetElapsedTime(before, now).TotalMilliseconds);
                    lastSignal = now;
                    if (rapid >= 3)
                    {
                        signaled = false;
                        ReleaseFailedOutput();
                        lock (sync) invalidBursts++;
                    }
                }
                FinishNativeWait(version, signaled);
            }
        }
        finally
        {
            // A blocked wait keeps its reference here until the call returns. Dispose never
            // joins this background worker and no replacement worker can be created.
            output?.Dispose();
            lock (sync) work.Dispose();
        }

        void ReleaseFailedOutput()
        {
            output?.Dispose();
            output = null;
            failed = selected;
            retryAfter = Stopwatch.GetTimestamp() + (long)RetryMs * Stopwatch.Frequency / 1000;
            lastSignal = 0;
            rapid = 0;
        }
    }

    internal static int UpdateRapidSignalStreak(int previous, double intervalMs, double waitMs)
        => intervalMs < 1 && waitMs < 0.1 ? previous + 1 : 0;

    private void FinishNativeWait(long version, bool signaled)
    {
        Delivery delivery;
        lock (sync)
        {
            nativePending = false;
            if (disposed)
                return;
            if (callback is null)
            {
                work.Set();
                return;
            }
            if (version != generation)
            {
                RequestNextLocked();
                return;
            }
            if (scheduledDelivery != 0)
                return;
            if (!signaled)
            {
                ArmTimerLocked(FallbackMs);
                return;
            }
            nativeSignals++;
            delivery = ReserveDeliveryLocked();
        }
        Post(delivery);
    }

    private async void Post(Delivery delivery)
    {
        try
        {
            // Observe an aborted DispatcherOperation as well as a synchronous rejection.
            await post(() => Deliver(delivery)).ConfigureAwait(false);
            RejectIfPending(delivery, "The dispatcher operation completed without delivering its callback.");
        }
        catch (Exception exception)
        {
            RejectIfPending(delivery, exception.Message);
        }
    }

    private void RejectIfPending(Delivery delivery, string message)
    {
        lock (sync)
        {
            if (disposed || scheduledDelivery != delivery.Id)
                return;
            scheduledDelivery = 0;
            rejectedPosts++;
            if (callback is not null)
                ArmTimerLocked(RetryMs);
        }
        Trace.TraceWarning($"The experimental animation tick was not dispatched: {message}");
    }

    private void Deliver(Delivery delivery)
    {
        Action? frameRequested;
        lock (sync)
        {
            if (scheduledDelivery != delivery.Id)
                return;
            frameRequested = delivery.Generation == generation ? callback : null;
        }
        try { frameRequested?.Invoke(); }
        finally
        {
            lock (sync)
            {
                scheduledDelivery = 0;
                RequestNextLocked();
            }
        }
    }

    private readonly record struct Delivery(long Id, long Generation);

    private static nint SelectForegroundOutput()
    {
        const int RemoteSession = 0x1000;
        const uint NearestMonitor = 2;
        nint foreground = GetForegroundWindow();
        if (foreground == 0 || GetSystemMetrics(RemoteSession) != 0 || IsIconic(foreground))
            return 0;
        GetWindowThreadProcessId(foreground, out uint process);
        return process == Environment.ProcessId ? MonitorFromWindow(foreground, NearestMonitor) : 0;
    }

    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint process);
    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint hwnd, uint flags);
}

internal readonly record struct AnimationFrameSourceObservation(long NativeSignals, long FallbackSignals,
    long NativeTimeouts, long RejectedPosts, long InvalidBursts, bool NativeWaitPending, bool DeliveryPending);

internal interface IWindowsAnimationFrameWait : IDisposable
{
    bool WaitForFrame();
}
