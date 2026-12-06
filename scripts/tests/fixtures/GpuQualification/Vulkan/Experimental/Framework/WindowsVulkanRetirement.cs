using System.Diagnostics;
using VulkanFrame = ModernFormsNext.GpuQualification.VulkanProbe.PresentationSession.Frame;

namespace ModernFormsNext.GpuQualification;

// Used only by the optional Windows qualification target. Everything here runs
// on the window dispatcher, including Skia completion polling.
internal sealed class WindowsVulkanRetirement
{
    internal readonly record struct Observation(int Limit, int PeakPending, int Retired,
        int Backpressure, int NoImage, int Wakeups, int GenerationDeferrals, int SynchronizationReuses,
        bool Unresolved, double ShutdownMilliseconds);
    private readonly record struct Pending(VulkanFrame Frame, long Submitted);
    private static readonly TimeSpan frameTimeout = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan closeBudget = TimeSpan.FromMilliseconds(250);
    private readonly List<Pending> pending;
    private readonly Timer timer = new() { Interval = 4 };
    private readonly Action requestPaint;
    private readonly int limit;
    private int peakPending, retired, backpressure, noImage, wakeups, generationDeferrals;
    private bool waitingForPaint, waitingForGeneration;
    private InvalidOperationException? failure;
    private long imageUnavailableSince;

    internal WindowsVulkanRetirement(int limit, Action requestPaint)
    {
        if (limit is not (1 or 2)) throw new ArgumentOutOfRangeException(nameof(limit));
        this.limit = limit;
        this.requestPaint = requestPaint;
        pending = new(limit);
        timer.Tick += Tick;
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
        imageUnavailableSince = imageUnavailableSince == 0 ? Stopwatch.GetTimestamp() : imageUnavailableSince;
        if (Stopwatch.GetElapsedTime(imageUnavailableSince) >= frameTimeout)
            throw new VulkanProbe.PresentationException(Silk.NET.Vulkan.Result.Timeout, "nonblocking swapchain acquisition");
        Defer();
    }

    internal void ResetAcquisitionTimeout() => imageUnavailableSince = 0;

    internal void Add(VulkanFrame frame)
    {
        pending.Add(new(frame, Stopwatch.GetTimestamp()));
        peakPending = Math.Max(peakPending, pending.Count);
        timer.Start();
    }

    private void Defer(bool waitForGeneration = false)
    {
        waitingForPaint = true;
        waitingForGeneration |= waitForGeneration;
        timer.Start();
    }

    private void Tick(object? sender, EventArgs e)
    {
        try {
            Poll();
            if (waitingForPaint && (waitingForGeneration ? pending.Count == 0 : pending.Count < limit)) {
                waitingForPaint = waitingForGeneration = false;
                wakeups++;
                requestPaint();
            }
            if (pending.Count == 0 && !waitingForPaint) timer.Stop();
        }
        catch (InvalidOperationException error) {
            failure = error;
            timer.Stop();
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
            if (item.Frame.TryRetire()) {
                pending.RemoveAt(i);
                item.Frame.Dispose();
                retired++;
            }
            else if (Stopwatch.GetElapsedTime(item.Submitted) >= frameTimeout) {
                throw new VulkanProbe.RetirementUnprovenException(Silk.NET.Vulkan.Result.Timeout, "queued frame");
            }
        }
    }

    internal Observation Close(int synchronizationReuses, bool unresolved)
    {
        timer.Dispose();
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
