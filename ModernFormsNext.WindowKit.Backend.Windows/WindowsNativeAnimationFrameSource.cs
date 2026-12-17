using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using ModernFormsNext.WindowKit.Threading;

namespace ModernFormsNext.WindowKit.Backend.Windows;

/// <summary>Experimental process-wide animation signal driven by the foreground window's output.</summary>
/// <remarks>
/// One worker owns the DXGI reference. One delivery is outstanding through the end of the UI
/// callback. The animation scheduler still owns time, foreground policy and invalidation.
/// </remarks>
internal sealed class WindowsNativeAnimationFrameSource : IPlatformAnimationFrameSource, IDisposable
{
    internal const string EnableSwitch = "ModernFormsNext.Windows.ExperimentalNativeAnimationClock";
    private readonly object sync = new();
    private readonly AutoResetEvent work = new(false);
    private readonly Func<nint> selectOutput;
    private readonly Action<Action> post;
    private readonly Func<nint, IWindowsAnimationFrameWait> openOutput;
    private Thread? worker;
    private Action? callback;
    private int generation;
    private bool pending;
    private bool waitRequested;
    private bool disposed;

    internal WindowsNativeAnimationFrameSource()
        : this(SelectForegroundOutput, action => Dispatcher.UIThread.Post(action, DispatcherPriority.Background),
            static monitor => new DxgiAnimationFrameWait(monitor))
    {
    }

    internal WindowsNativeAnimationFrameSource(Func<nint> selectOutput, Action<Action> post,
        Func<nint, IWindowsAnimationFrameWait> openOutput)
        => (this.selectOutput, this.post, this.openOutput) = (selectOutput, post, openOutput);

    public bool IsCallbackPending
    {
        get { lock (sync) return callback is not null && pending; }
    }

    public void Start(Action frameRequested)
    {
        ArgumentNullException.ThrowIfNull(frameRequested);
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            callback = frameRequested;
            if (worker is null)
            {
                worker = new(Run) { IsBackground = true, Name = "ModernFormsNext DXGI animation clock" };
                worker.SetApartmentState(ApartmentState.MTA);
                worker.Start();
            }
            QueueIfReady();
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
            if (worker is null)
                work.Dispose();
            else
                work.Set();
        }
    }

    private void QueueIfReady()
    {
        if (disposed || callback is null || pending)
            return;
        pending = true;
        waitRequested = true;
        work.Set();
    }

    private void Run()
    {
        nint selected = 0;
        IWindowsAnimationFrameWait? output = null;
        try
        {
            while (work.WaitOne())
            {
                int version;
                lock (sync)
                {
                    if (disposed)
                        return;
                    version = generation;
                    if (callback is null)
                    {
                        if (waitRequested)
                            pending = false;
                        waitRequested = false;
                        version = -1;
                    }
                    else if (!waitRequested)
                        continue;
                    waitRequested = false;
                }

                if (version == -1)
                {
                    // Release the worker-owned reference outside the source lock.
                    output?.Dispose();
                    output = null;
                    selected = 0;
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
                        if (selected != 0)
                            output = openOutput(selected);
                    }
                    signaled = output?.WaitForFrame() == true;
                }
                catch (Exception exception) when (exception is ExternalException or InvalidOperationException)
                {
                    output?.Dispose();
                    output = null;
                    // Retry on a monitor change or the next idle-to-active transition.
                    Trace.TraceWarning($"The experimental Windows animation clock lost its DXGI output: {exception.Message}");
                }
                if (!signaled || Stopwatch.GetElapsedTime(before).TotalMilliseconds < 0.1)
                    Thread.Sleep(16);

                lock (sync)
                {
                    if (disposed)
                        return;
                    if (version != generation)
                    {
                        pending = false;
                        QueueIfReady();
                        if (callback is null)
                            work.Set();
                        continue;
                    }
                }

                try { post(() => Deliver(version)); }
                catch (InvalidOperationException exception)
                {
                    Trace.TraceWarning($"The animation clock could not post to the UI dispatcher: {exception.Message}");
                    lock (sync)
                    {
                        pending = false;
                        if (version == generation)
                            callback = null;
                        QueueIfReady();
                        if (!disposed && callback is null)
                            work.Set();
                    }
                }
            }
        }
        finally
        {
            output?.Dispose();
            lock (sync)
            {
                work.Dispose();
                disposed = true;
                callback = null;
                pending = false;
            }
        }
    }

    private void Deliver(int version)
    {
        Action? frameRequested;
        lock (sync)
            frameRequested = version == generation ? callback : null;
        try { frameRequested?.Invoke(); }
        finally
        {
            lock (sync)
            {
                pending = false;
                QueueIfReady();
            }
        }
    }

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

internal interface IWindowsAnimationFrameWait : IDisposable
{
    bool WaitForFrame();
}
