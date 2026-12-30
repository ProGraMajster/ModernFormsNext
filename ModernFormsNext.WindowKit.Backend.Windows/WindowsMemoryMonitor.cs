using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace ModernFormsNext.WindowKit.Backend.Windows;

// Windows signals a level, not an edge. While low, query at a bounded rate instead
// of waiting on a signaled object. Neutral (neither low nor high) also ends an episode.
internal sealed class WindowsMemoryMonitor : IDisposable
{
    private readonly object gate = new();
    private readonly WaitHandle low;
    private readonly Func<bool> query;
    private readonly Action<Action> post;
    private readonly Action notify;
    private readonly TimeSpan interval;
    private readonly Func<WaitHandle, WaitOrTimerCallback, RegisteredWaitHandle> register;
    private readonly Action<Exception> diagnostic;
    private RegisteredWaitHandle? registration;
    private Timer? recovery;
    private bool disposed;
    private long episode;

    internal static WindowsMemoryMonitor? TryCreate(Action<Action> post, Action notify)
    {
        SafeWaitHandle handle = CreateMemoryResourceNotification(0); // LowMemoryResourceNotification
        if (handle.IsInvalid)
        {
            int error = Marshal.GetLastWin32Error();
            handle.Dispose();
            System.Diagnostics.Trace.TraceWarning("Memory notification unavailable: {0}", error);
            return null;
        }
        return TryStart(new NotificationHandle(handle), () =>
        {
            if (!QueryMemoryResourceNotification(handle, out bool low))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            return low;
        }, post, notify, TimeSpan.FromSeconds(5));
    }

    internal static WindowsMemoryMonitor? TryStart(WaitHandle low, Func<bool> query, Action<Action> post,
        Action notify, TimeSpan interval, Func<WaitHandle, WaitOrTimerCallback, RegisteredWaitHandle>? register = null,
        Action<Exception>? diagnostic = null)
    {
        try { return new WindowsMemoryMonitor(low, query, post, notify, interval, register, diagnostic); }
        catch (Exception error) when (IsPlatformFailure(error))
        {
            (diagnostic ?? Report)(error);
            return null;
        }
    }

    private static bool IsPlatformFailure(Exception error) =>
        error is Win32Exception or PlatformNotSupportedException or UnauthorizedAccessException;

    private static void Report(Exception error) =>
        System.Diagnostics.Trace.TraceError("Memory monitoring stopped: {0}", error);

    // Takes ownership of the wait handle. A manual-reset event drives the same path in tests.
    internal WindowsMemoryMonitor(WaitHandle low, Func<bool> query, Action<Action> post,
        Action notify, TimeSpan interval, Func<WaitHandle, WaitOrTimerCallback, RegisteredWaitHandle>? register = null,
        Action<Exception>? diagnostic = null)
    {
        this.low = low;
        this.query = query;
        this.post = post;
        this.notify = notify;
        this.interval = interval;
        this.register = register ?? Register;
        this.diagnostic = diagnostic ?? Report;
        try { lock (gate) Arm(); }
        catch { low.Dispose(); throw; }
    }

    internal SafeWaitHandle Notification => low.SafeWaitHandle;

    private static RegisteredWaitHandle Register(WaitHandle handle, WaitOrTimerCallback callback) =>
        ThreadPool.UnsafeRegisterWaitForSingleObject(handle, callback, null, Timeout.Infinite, executeOnlyOnce: true);

    private void Arm() => registration = register(low, (_, _) => Enter());

    private void Enter()
    {
        long current;
        lock (gate)
        {
            if (disposed) return;
            registration = null;
            current = ++episode;
            recovery = new Timer(_ => CheckRecovery(), null, interval, Timeout.InfiniteTimeSpan);
        }

        // The dispatcher can be shutting down. Never hold the resource lock across a post
        // or invoke application code from the wait thread.
        try
        {
            post(() =>
            {
                lock (gate)
                {
                    if (disposed || current != episode) return;
                }
                notify();
            });
        }
        catch (InvalidOperationException error)
        {
            System.Diagnostics.Trace.TraceError("Memory notification dispatch failed: {0}", error);
        }
    }

    internal void CheckRecovery()
    {
        try
        {
            lock (gate)
            {
                if (disposed || recovery is null) return;
                if (query())
                {
                    recovery.Change(interval, Timeout.InfiniteTimeSpan);
                    return;
                }
                episode++;
                recovery.Dispose();
                recovery = null;
                Arm();
            }
        }
        catch (Exception error) when (IsPlatformFailure(error))
        {
            // The old one-shot registration is spent. Retire rather than retry a failed
            // query or rearm on the timer thread. Keep diagnostic listeners outside the lock.
            Dispose();
            diagnostic(error);
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            // Unregister is nonblocking. The registered wait pins the SafeWaitHandle until
            // released by the pool. Queued callbacks check disposed before querying or rearming.
            try { registration?.Unregister(null); }
            finally
            {
                registration = null;
                try { recovery?.Dispose(); }
                finally
                {
                    recovery = null;
                    low.Dispose();
                }
            }
        }
    }

    private sealed class NotificationHandle : WaitHandle
    {
        internal NotificationHandle(SafeWaitHandle handle) => SafeWaitHandle = handle;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeWaitHandle CreateMemoryResourceNotification(int notificationType);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryMemoryResourceNotification(SafeWaitHandle handle,
        [MarshalAs(UnmanagedType.Bool)] out bool signaled);
}
