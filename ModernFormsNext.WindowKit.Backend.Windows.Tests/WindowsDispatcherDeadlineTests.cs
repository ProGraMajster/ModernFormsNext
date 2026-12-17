using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using ModernFormsNext.WindowKit.Backend.Windows.Win32;
using ModernFormsNext.WindowKit.Backend.Windows.Win32.Interop;
using ModernFormsNext.WindowKit.Threading;
using Xunit;
using Xunit.Abstractions;
using static ModernFormsNext.WindowKit.Backend.Windows.Win32.Interop.UnmanagedMethods;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

[Collection(WindowsUiCollection.Name)]
public sealed class WindowsDispatcherDeadlineTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1500, 0)]
    [InlineData(20, 0)]
    [InlineData(350, 300)]
    public void AbsoluteDeadlineBecomesARelativeNativeWait(int offset, int minimum)
    {
        using var native = new NativeTimerWindow();
        long started = native.Now;
        long first = -1;
        native.Timer += () => {
            first = native.Now - started;
            native.UpdateTimer(null);
        };
        native.UpdateTimer(started + offset);
        native.Pump(1100, () => first >= 0);
        output.WriteLine($"offset={offset} first={first} set={native.SetRequests} kill={native.KillRequests} wakes={native.TimerMessages}");

        Assert.InRange(first, minimum, 1050);
        Assert.Equal(1, native.SetRequests);
        Assert.Equal(1, native.KillRequests);
        Assert.Equal(1, native.TimerMessages);
    }

    [Theory]
    [InlineData(0L, 200L, 1u)]
    [InlineData(long.MinValue, 200L, 1u)]
    [InlineData(200L, 200L, 1u)]
    [InlineData(201L, 200L, 1u)]
    [InlineData(550L, 200L, 350u)]
    [InlineData(long.MaxValue, 200L, 2147483647u)]
    public void NativeDelayFitsTheWindowsTimerRange(long dueTime, long now, uint expected)
        => Assert.Equal(expected, Win32DispatcherImpl.GetTimerIntervalMilliseconds(dueTime, now));

    [Fact]
    public void ALongPendingDeadlineLeavesTheNativeDispatcherIdle()
    {
        using var native = new NativeTimerWindow();
        // This probe measures one native deadline. The dispatcher integration tests below
        // also arm deadlines for queue processing when the Win32 thread has pending input.
        native.UpdateTimer(native.Now + 3000);
        long beforeCpu = ReadThreadCpu();
        native.Pump(450, static () => false);
        double cpuMs = (ReadThreadCpu() - beforeCpu) / 10_000d;
        native.UpdateTimer(null);
        output.WriteLine($"idle window=450ms uiCpu={cpuMs:F3} set={native.SetRequests} kill={native.KillRequests} wakes={native.TimerMessages}");

        Assert.Equal(0, native.TimerMessages);
        Assert.Equal(1, native.SetRequests);
        Assert.Equal(1, native.KillRequests);
    }

    [Fact]
    public void MultipleTimersRespectIntervalChangesAndStopBeforeRestart()
    {
        using var native = new NativeTimerWindow();
        var dispatcher = new Dispatcher(native);
        var first = new DispatcherTimer(DispatcherPriority.Normal, dispatcher) { Interval = TimeSpan.FromMilliseconds(85) };
        var second = new DispatcherTimer(DispatcherPriority.Normal, dispatcher) { Interval = TimeSpan.FromMilliseconds(425) };
        var ticks = new List<(string Name, long Time)>();
        first.Tick += (_, _) => {
            ticks.Add(("first", native.Now));
            first.Stop();
        };
        second.Tick += (_, _) => {
            ticks.Add(("second", native.Now));
            second.Stop();
        };

        long start = native.Now;
        first.Start();
        second.Start();
        first.Interval = TimeSpan.FromMilliseconds(220);
        native.Pump(140, static () => false);
        int ticksBeforeNewInterval = ticks.Count;
        int earlyWakesBeforeNewInterval = native.FarEarlyMessages;
        native.Pump(1400, () => ticks.Count >= 2);
        int wakesAfterBothStopped = native.TimerMessages;
        native.Pump(70, static () => false);
        int wakesBeforeRestart = native.TimerMessages;
        long restart = native.Now;
        first.Interval = TimeSpan.FromMilliseconds(65);
        first.Start();
        native.Pump(1000, () => ticks.Count >= 3);

        output.WriteLine($"ticks={string.Join(",", ticks)} set={native.SetRequests} kill={native.KillRequests} wakes={native.TimerMessages}");
        Assert.Equal(0, ticksBeforeNewInterval);
        Assert.Equal(0, earlyWakesBeforeNewInterval);
        Assert.Equal(new[] { "first", "second", "first" }, ticks.Select(tick => tick.Name));
        Assert.True(ticks[0].Time - start >= 180);
        Assert.True(ticks[1].Time - start >= 375);
        Assert.True(ticks[2].Time - restart >= 45);
        Assert.Equal(wakesAfterBothStopped, wakesBeforeRestart);
        Assert.True(native.TimerMessages >= ticks.Count);
    }

    [Fact]
    public void RepeatingSixteenMillisecondTimerPromotesOnlyAfterItsDeadlines()
    {
        using var native = new NativeTimerWindow();
        var dispatcher = new Dispatcher(native);
        var timer = new DispatcherTimer(DispatcherPriority.Normal, dispatcher) { Interval = TimeSpan.FromMilliseconds(16) };
        var gaps = new List<long>();
        long previous = native.Now;
        timer.Tick += (_, _) => {
            long now = native.Now;
            gaps.Add(now - previous);
            previous = now;
            if (gaps.Count == 24)
                timer.Stop();
        };
        timer.Start();
        native.Pump(3000, () => gaps.Count >= 24);

        Assert.Equal(24, gaps.Count);
        long median = gaps.Order().ElementAt(gaps.Count / 2);
        output.WriteLine($"16ms requested median={median}ms set={native.SetRequests} kill={native.KillRequests} wakes={native.TimerMessages} beforeDue={native.EarlyMessages}");
        Assert.All(gaps, gap => Assert.True(gap >= 16, $"A timer callback ran after only {gap} ms."));
    }

    private static long ReadThreadCpu()
    {
        if (!GetThreadTimes(GetCurrentThread(), out _, out _, out long kernel, out long user))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        return kernel + user;
    }

    [DllImport("kernel32.dll")]
    private static extern nint GetCurrentThread();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetThreadTimes(nint thread, out long created, out long exited, out long kernel, out long user);

    private sealed class NativeTimerWindow : IDispatcherImplWithPendingInput, IDisposable
    {
        private readonly nint hwnd;
        private readonly Win32DispatcherImpl impl;
        private long? dueTime;
        internal int EarlyMessages { get; private set; }
        internal int FarEarlyMessages { get; private set; }
        internal int TimerMessages { get; private set; }
        internal int SetRequests { get; private set; }
        internal int KillRequests { get; private set; }

        internal NativeTimerWindow()
        {
            hwnd = CreateWindowExW(0, "STATIC", null, 0, 0, 0, 0, 0, new nint(-3), 0, 0, 0);
            if (hwnd == 0)
                throw new Win32Exception(Marshal.GetLastWin32Error());
            impl = new Win32DispatcherImpl(hwnd);
        }

        public bool CurrentThreadIsLoopThread => impl.CurrentThreadIsLoopThread;
        public bool CanQueryPendingInput => impl.CanQueryPendingInput;
        public bool HasPendingInput => impl.HasPendingInput;
        public long Now => impl.Now;
        public void Signal() => impl.Signal();
        public event Action? Signaled { add => impl.Signaled += value; remove => impl.Signaled -= value; }
        public event Action? Timer { add => impl.Timer += value; remove => impl.Timer -= value; }

        public void UpdateTimer(long? dueTimeInMs)
        {
            if (dueTimeInMs.HasValue)
                SetRequests++;
            else
                KillRequests++;
            dueTime = dueTimeInMs;
            impl.UpdateTimer(dueTimeInMs);
        }

        internal void Pump(int milliseconds, Func<bool> until)
        {
            long end = Now + milliseconds;
            while (!until() && Now < end)
            {
                if (!PeekMessage(out var message, hwnd, 0, 0, 1)) {
                    var remaining = (int)Math.Max(0, end - Now);
                    // The fixture only removes messages for its private HWND. Old, unrelated
                    // thread messages must not make every wait return immediately.
                    MsgWaitForMultipleObjectsEx(0, null, remaining, QueueStatusFlags.QS_TIMER | QueueStatusFlags.QS_POSTMESSAGE, 0);
                    continue;
                }

                // Forward only the two messages handled by the real dispatcher window.
                if (message.message == (uint)WindowsMessage.WM_TIMER && message.wParam == new nint(Win32Platform.TIMERID_DISPATCHER)) {
                    TimerMessages++;
                    if (dueTime is { } due && Now < due) {
                        EarlyMessages++;
                        // Short background requests and native tick rounding are separate
                        // from waking tens of milliseconds before an active user deadline.
                        if (due - Now > 50)
                            FarEarlyMessages++;
                    }
                    impl.FireTimer();
                }
                else if (message.message == (uint)WindowsMessage.WM_DISPATCH_WORK_ITEM &&
                         message.wParam == new nint(Win32DispatcherImpl.SignalW) && message.lParam == new nint(Win32DispatcherImpl.SignalL)) {
                    impl.DispatchWorkItem();
                }
            }
        }

        public void Dispose()
        {
            impl.UpdateTimer(null);
            DestroyWindow(hwnd);
        }

        [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern nint CreateWindowExW(uint exStyle, string className, string? windowName, uint style,
            int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);
    }
}
