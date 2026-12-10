using System.Diagnostics;

namespace ModernFormsNext.GpuQualification;

// Used only by the optional Windows qualification target. Everything here runs
// on the window dispatcher, including Skia completion polling.
internal sealed class WindowsVulkanRetirement
{
    internal readonly record struct Observation(int Limit, int PeakPending, int Retired,
        int Backpressure, int NoImage, int Wakeups, int GenerationDeferrals, int SynchronizationReuses,
        bool Unresolved, double ShutdownMilliseconds);
    private readonly record struct Pending(VulkanProbe.IQueuedFrame Frame, long Submitted);
    private static readonly TimeSpan frameTimeout = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan closeBudget = TimeSpan.FromMilliseconds(250);
    private readonly List<Pending> pending;
    private readonly Action requestPaint;
    private readonly Action<bool> setWakeTimer;
    private readonly TimeProvider time;
    private readonly Func<bool>? observeRetirement;
    private readonly int limit;
    private int peakPending, retired, backpressure, noImage, wakeups, generationDeferrals;
    private bool waitingForPaint, waitingForGeneration;
    private InvalidOperationException? failure;
    private long? imageUnavailableSince;

    internal WindowsVulkanRetirement(int limit, Action requestPaint, Action<bool> setWakeTimer,
        TimeProvider? time = null, Func<bool>? observeRetirement = null)
    {
        if (limit is not (1 or 2)) throw new ArgumentOutOfRangeException(nameof(limit));
        this.limit = limit;
        this.requestPaint = requestPaint;
        this.setWakeTimer = setWakeTimer;
        this.time = time ?? TimeProvider.System;
        this.observeRetirement = observeRetirement;
        pending = new(limit);
    }

    internal bool CanAcquire(bool replacingGeneration)
    {
        if (failure is not null) throw failure;
        Poll();
        if (replacingGeneration && pending.Count != 0) {
            generationDeferrals++;
            Defer(waitForGeneration: true);
            return false;
        }
        if (pending.Count == limit) {
            backpressure++;
            Defer();
            return false;
        }
        waitingForPaint = waitingForGeneration = false;
        return true;
    }

    internal void ImageUnavailable()
    {
        noImage++;
        imageUnavailableSince ??= time.GetTimestamp();
        if (time.GetElapsedTime(imageUnavailableSince.Value) >= frameTimeout)
            throw new VulkanProbe.PresentationException(Silk.NET.Vulkan.Result.Timeout, "nonblocking swapchain acquisition");
        Defer();
    }

    internal void ResetAcquisitionTimeout() => imageUnavailableSince = null;

    internal void Add(VulkanProbe.IQueuedFrame frame)
    {
        pending.Add(new(frame, time.GetTimestamp()));
        peakPending = Math.Max(peakPending, pending.Count);
        setWakeTimer(true);
    }

    private void Defer(bool waitForGeneration = false)
    {
        waitingForPaint = true;
        waitingForGeneration |= waitForGeneration;
        setWakeTimer(true);
    }

    internal void Tick()
    {
        try {
            Poll();
            if (waitingForPaint && (waitingForGeneration ? pending.Count == 0 : pending.Count < limit)) {
                waitingForPaint = waitingForGeneration = false;
                wakeups++;
                requestPaint();
            }
            if (pending.Count == 0 && !waitingForPaint) setWakeTimer(false);
        }
        catch (InvalidOperationException error) {
            failure = error;
            setWakeTimer(false);
            // The next paint uses the existing rendering diagnostics and fallback path.
            requestPaint();
        }
    }

    // Poll each pending slot once. A slow presentation does not prevent the
    // other slot's engine and fence proof from being consumed.
    private void Poll()
    {
        for (int i = pending.Count - 1; i >= 0; i--) {
            var item = pending[i];
            if (observeRetirement?.Invoke() != false && item.Frame.TryRetire()) {
                pending.RemoveAt(i);
                item.Frame.Dispose();
                retired++;
            }
            else if (time.GetElapsedTime(item.Submitted) >= frameTimeout) {
                throw new VulkanProbe.RetirementUnprovenException(Silk.NET.Vulkan.Result.Timeout, "queued frame");
            }
        }
    }

    internal Observation Close(int synchronizationReuses, bool unresolved)
    {
        long started = Stopwatch.GetTimestamp();
        // Final teardown has a separate, bounded budget because the HWND is
        // about to close. Normal painting and retry ticks never wait for fences.
        while (!unresolved && pending.Count != 0) {
            try { Poll(); }
            catch (InvalidOperationException) { unresolved = true; break; }
            if (pending.Count == 0) break;
            if (Stopwatch.GetElapsedTime(started) >= closeBudget) { unresolved = true; break; }
            Thread.Sleep(1);
        }
        return new(limit, peakPending, retired, backpressure, noImage, wakeups, generationDeferrals,
            synchronizationReuses, unresolved, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }
}
