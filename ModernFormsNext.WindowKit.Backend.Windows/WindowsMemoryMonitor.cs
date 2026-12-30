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
        return new WindowsMemoryMonitor(new NotificationHandle(handle), () =>
        {
            if (!QueryMemoryResourceNotification(handle, out bool low))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            return low;
        }, post, notify, TimeSpan.FromSeconds(5));
    }

    // Takes ownership of the wait handle. A manual-reset event drives the same path in tests.
    internal WindowsMemoryMonitor(WaitHandle low, Func<bool> query, Action<Action> post,
        Action notify, TimeSpan interval)
    {
        this.low = low;
        this.query = query;
        this.post = post;
        this.notify = notify;
        this.interval = interval;
        try { lock (gate) Arm(); }
        catch { low.Dispose(); throw; }
    }

    internal SafeWaitHandle Notification => low.SafeWaitHandle;

    private void Arm()
    {
        registration = ThreadPool.UnsafeRegisterWaitForSingleObject(low, (_, _) => Enter(),
            null, Timeout.Infinite, executeOnlyOnce: true);
    }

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
        lock (gate)
        {
            if (disposed || recovery is null) return;
            try
            {
                if (query())
                {
                    recovery.Change(interval, Timeout.InfiniteTimeSpan);
                    return;
                }
            }
            catch (Win32Exception error)
            {
                Dispose();
                System.Diagnostics.Trace.TraceError("Memory notification query failed: {0}", error);
                return;
            }
            episode++;
            recovery.Dispose();
            recovery = null;
            Arm();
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
            registration?.Unregister(null);
            registration = null;
            recovery?.Dispose();
            recovery = null;
            low.Dispose();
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
