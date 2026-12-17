using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace ModernFormsNext.PerformanceLab;

internal static class PhaseCpuProbe
{
    private static Sample? beginning;

    internal static void Start()
    {
        if (Environment.GetEnvironmentVariable("MFN_LAB_PHASE_OUTPUT") is null) return;
        var sample = Capture();
        beginning = sample;
        LabPhaseEventSource.Log.MeasurementStarted(sample.Qpc, sample.ThreadId, sample.Kernel + sample.User);
    }

    internal static void Stop()
    {
        if (beginning is not { } start ||
            Environment.GetEnvironmentVariable("MFN_LAB_PHASE_OUTPUT") is not { } output) return;
        var end = Capture();
        if (start.ThreadId != end.ThreadId)
            throw new InvalidOperationException("The measurement moved to a different UI thread.");

        LabPhaseEventSource.Log.MeasurementStopped(end.Qpc, end.ThreadId, end.Kernel + end.User);
        using var stream = File.Open(output, FileMode.CreateNew);
        JsonSerializer.Serialize(stream, new {
            ProcessId = Environment.ProcessId, start.ThreadId,
            StartQpc = start.Qpc, EndQpc = end.Qpc, QpcFrequency = Stopwatch.Frequency,
            UiKernelMs = (end.Kernel - start.Kernel) / 10_000d,
            UiUserMs = (end.User - start.User) / 10_000d
        });
    }

    private static Sample Capture()
    {
        if (!GetThreadTimes(GetCurrentThread(), out _, out _, out long kernel, out long user))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        return new(Stopwatch.GetTimestamp(), GetCurrentThreadId(), kernel, user);
    }

    [DllImport("kernel32.dll")]
    private static extern nint GetCurrentThread();

    [DllImport("kernel32.dll")]
    private static extern int GetCurrentThreadId();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetThreadTimes(nint thread, out long creation, out long exit, out long kernel, out long user);

    private readonly record struct Sample(long Qpc, int ThreadId, long Kernel, long User);
}

[EventSource(Name = "ModernFormsNext-Lab-Phase")]
internal sealed class LabPhaseEventSource : EventSource
{
    internal static readonly LabPhaseEventSource Log = new();

    [Event(1)]
    public void MeasurementStarted(long qpc, int threadId, long uiCpu100ns) => WriteEvent(1, qpc, threadId, uiCpu100ns);

    [Event(2)]
    public void MeasurementStopped(long qpc, int threadId, long uiCpu100ns) => WriteEvent(2, qpc, threadId, uiCpu100ns);
}
