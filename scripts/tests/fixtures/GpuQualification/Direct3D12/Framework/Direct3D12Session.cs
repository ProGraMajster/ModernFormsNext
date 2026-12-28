using System.Diagnostics;
using ModernFormsNext.WindowKit.Platform;
using SharpGen.Runtime;
using SkiaSharp;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.Direct3D12.Debug;
using Vortice.DXGI;
using static Vortice.Direct3D12.D3D12;

namespace ModernFormsNext.GpuQualification;

/// <summary>Owns the Direct3D queue, Ganesh context and borrowed DXGI buffers on the Form's UI thread.</summary>
internal sealed class Direct3D12Session : IDisposable
{
    private const Format BackBufferFormat = Format.R8G8B8A8_UNorm;
    private const int BufferCount = 2;
    private const int DeviceRemoved = unchecked((int)0x887A0005);
    private const int DeviceReset = unchecked((int)0x887A0007);
    private const int Occluded = 0x087A0001;
    private static readonly TimeSpan FenceTimeout = TimeSpan.FromSeconds(2);
    // A diagnostic process retains a timed-out healthy device session until exit. A timeout does not
    // authorize its releasing commands or resources that the device could still use.
    private static readonly List<Direct3D12Session> RetainedSessions = [];

    private readonly Direct3D12Qualification qualification;
    private IDXGIFactory6? factory;
    private IDXGIAdapter1? adapter;
    private ID3D12Device2? device;
    private ID3D12InfoQueue? infoQueue;
    private ID3D12CommandQueue? queue;
    private ID3D12Fence? fence;
    private IDXGISwapChain3? swapchain;
    private GRContext? context;
    private BackBuffer[] buffers = [];
    private readonly AutoResetEvent fenceReached = new(false);
    private ulong nextFence;
    private int currentIndex;
    private bool disposed;

    internal Direct3D12Session(nint drawable, int width, int height, Direct3D12Qualification qualification)
    {
        this.qualification = qualification;
        try {
            factory = DXGI.CreateDXGIFactory1<IDXGIFactory6>();
            adapter = SelectHardware(factory, qualification.Intel);
            DeviceName = adapter.Description1.Description;
            qualification.DeviceName = DeviceName;
            device = D3D12CreateDevice<ID3D12Device2>(adapter, FeatureLevel.Level_12_0);
            infoQueue = qualification.Debug ? device.QueryInterface<ID3D12InfoQueue>() : null;
            queue = device.CreateCommandQueue(new CommandQueueDescription(CommandListType.Direct));
            fence = device.CreateFence(0);
            var description = new SwapChainDescription1 {
                Width = width, Height = height, Format = BackBufferFormat, BufferCount = BufferCount,
                BufferUsage = Usage.RenderTargetOutput, SampleDescription = new SampleDescription(1, 0),
                Scaling = Scaling.Stretch, SwapEffect = SwapEffect.FlipDiscard, AlphaMode = AlphaMode.Ignore
            };
            using var initialChain = factory.CreateSwapChainForHwnd(queue, drawable, description);
            swapchain = initialChain.QueryInterface<IDXGISwapChain3>();
            factory.MakeWindowAssociation(drawable, WindowAssociationFlags.IgnoreAltEnter).CheckError();
            using var options = new GRD3DBackendContext {
                Adapter = adapter.NativePointer, Device = device.NativePointer, Queue = queue.NativePointer
            };
            context = GRContext.CreateDirect3D(options) ?? throw new InvalidOperationException("Ganesh context creation failed.");
            if (context.Backend != GRBackend.Direct3D) throw new InvalidOperationException("Unexpected Ganesh backend.");
            CreateBuffers(width, height);
            qualification.InitializedSessions++;
        }
        catch (Exception error) {
            var failure = MapFailure(GpuTargetFailure.InitializationFailed, error.Message, error);
            Dispose();
            throw failure;
        }
    }

    internal string DeviceName { get; }

    internal BackBuffer Acquire()
    {
        currentIndex = swapchain!.CurrentBackBufferIndex;
        var buffer = buffers[currentIndex];
        Wait(buffer.LastUseFence);
        if (!buffer.Target.TryGetDirect3DResourceState(out uint state) || state != (uint)ResourceStates.Present)
            throw MapFailure(GpuTargetFailure.PresentationFailed, $"Unexpected tracked resource state at acquire: {state}.");
        return buffer;
    }

    internal PresentResult Finish(BackBuffer buffer, bool present)
    {
        var ganesh = context!;
        var flush = ganesh.FlushForPresent(buffer.Surface);
        if (!flush.Succeeded)
            throw MapFailure(GpuTargetFailure.PresentationFailed, "Ganesh present flush failed.");
        if (!buffer.Target.TryGetDirect3DResourceState(out uint state) || state != (uint)ResourceStates.Present)
            throw MapFailure(GpuTargetFailure.PresentationFailed, $"Unexpected tracked resource state after flush: {state}.");
        if (!ganesh.TrySubmit())
            throw MapFailure(GpuTargetFailure.PresentationFailed, "Ganesh queue submission failed.");

        int presentResult = 0;
        if (present) {
            // Faults here exercise teardown of real submitted work without resetting the driver.
            qualification.Inject(FaultPoint.Drawable);
            qualification.Inject(FaultPoint.Present);
            Result result = swapchain!.Present(1, PresentFlags.None);
            presentResult = result.Code;
            if (result.Failure) throw MapFailure(GpuTargetFailure.PresentationFailed, "DXGI Present failed.", result: result);
            if (presentResult is not (0 or Occluded))
                throw MapFailure(GpuTargetFailure.PresentationFailed, $"Unexpected DXGI present status 0x{presentResult:X8}.");
        }
        buffer.LastUseFence = Signal();
        return new(currentIndex, state, flush.Succeeded, flush.SemaphoresScheduled, true, presentResult, buffer.LastUseFence);
    }

    internal void Resize(int width, int height)
    {
        Wait(Signal());
        ReleaseBuffers();
        qualification.Inject(FaultPoint.Resize);
        Result result = swapchain!.ResizeBuffers(BufferCount, width, height, BackBufferFormat, SwapChainFlags.None);
        if (result.Failure) throw MapFailure(GpuTargetFailure.SurfaceLost, "DXGI ResizeBuffers failed.", result: result);
        CreateBuffers(width, height);
    }

    internal GpuTargetException MapFailure(GpuTargetFailure fallback, string detail, Exception? inner = null, Result? result = null)
    {
        int native = result?.Code ?? (inner is SharpGenException exception ? exception.ResultCode.Code : 0);
        Result reason = device?.DeviceRemovedReason ?? Result.Ok;
        if (reason.Failure || native is DeviceRemoved or DeviceReset)
            return new(GpuTargetFailure.ContextLost, $"{detail} Operation 0x{native:X8}, device 0x{reason.Code:X8}.", inner);
        return new(fallback, native == 0 ? detail : $"{detail} HRESULT 0x{native:X8}.", inner);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;

        // A queue fence recorded after all submitted work protects native references at close and fallback.
        // On confirmed device removal, abandon Ganesh before destroying wrappers and collect DRED.
        bool lost = device?.DeviceRemovedReason.Failure == true;
        if (!lost && queue is not null && fence is not null) {
            try { Wait(Signal()); }
            catch (GpuTargetException failure) {
                lost = device?.DeviceRemovedReason.Failure == true;
                if (!lost) {
                    ReadDebugMessages();
                    qualification.RetainedSessions++;
                    qualification.RetirementDiagnostics.Add($"Retained a live device session after retirement failed: {failure.Message}");
                    lock (RetainedSessions) RetainedSessions.Add(this);
                    return;
                }
            }
        }

        if (lost) {
            ReadRemovalDiagnostics();
            context?.AbandonContext();
        }
        ReleaseBuffers(lost);
        context?.Dispose();
        swapchain?.Dispose();
        queue?.Dispose();
        fence?.Dispose();
        ReadDebugMessages();
        infoQueue?.Dispose();
        device?.Dispose();
        adapter?.Dispose();
        factory?.Dispose();
        fenceReached.Dispose();
        qualification.RetiredSessions++;
    }

    private void CreateBuffers(int width, int height)
    {
        var first = new BackBuffer(context!, swapchain!, 0, width, height);
        try { buffers = [first, new BackBuffer(context!, swapchain!, 1, width, height)]; }
        catch { first.Dispose(); throw; }
    }

    private void ReleaseBuffers(bool lost = false)
    {
        if (!lost) context?.CheckAsyncWorkCompletion();
        foreach (var buffer in buffers) buffer.Dispose();
        buffers = [];
        if (!lost) context?.PurgeResources();
    }

    private ulong Signal()
    {
        ulong value = ++nextFence;
        var result = queue!.Signal(fence!, value);
        if (result.Failure) throw MapFailure(GpuTargetFailure.PresentationFailed, "D3D12 queue Signal failed.", result: result);
        return value;
    }

    private void Wait(ulong value)
    {
        try {
            if (WaitForFence(device!, fence!, value, fenceReached, FenceTimeout)) return;
        }
        catch (SharpGenException error) {
            throw MapFailure(GpuTargetFailure.PresentationFailed, "D3D12 fence wait failed.", error);
        }
        throw MapFailure(GpuTargetFailure.PresentationFailed, $"Timed out retiring D3D12 fence {value}.");
    }

    // Keep the fence and its registered event alive together, including after a timeout.
    internal static bool WaitForFence(ID3D12Device device, ID3D12Fence fence, ulong value,
        AutoResetEvent reached, TimeSpan timeout)
    {
        device.DeviceRemovedReason.CheckError();
        if (fence.CompletedValue >= value) {
            device.DeviceRemovedReason.CheckError();
            return true;
        }
        fence.SetEventOnCompletion(value, reached.SafeWaitHandle.DangerousGetHandle()).CheckError();
        long started = Stopwatch.GetTimestamp();
        while (fence.CompletedValue < value) {
            TimeSpan remaining = timeout - Stopwatch.GetElapsedTime(started);
            if (remaining <= TimeSpan.Zero || !reached.WaitOne(remaining)) break;
            device.DeviceRemovedReason.CheckError();
        }
        ulong completed = fence.CompletedValue;
        device.DeviceRemovedReason.CheckError();
        return completed >= value;
    }

    private void ReadRemovalDiagnostics()
    {
        qualification.ActualDeviceRemovals++;
        var reason = device!.DeviceRemovedReason;
        using var dred = device.QueryInterfaceOrNull<ID3D12DeviceRemovedExtendedData1>();
        if (dred is null) {
            qualification.RetirementDiagnostics.Add($"Device 0x{reason.Code:X8}: DRED query unavailable.");
            return;
        }
        var breadcrumbs = dred.GetAutoBreadcrumbsOutput1(out _);
        var pageFault = dred.GetPageFaultAllocationOutput1(out _);
        qualification.RetirementDiagnostics.Add(
            $"Device 0x{reason.Code:X8}: DRED breadcrumbs 0x{breadcrumbs.Code:X8}, page fault 0x{pageFault.Code:X8}.");
    }

    private void ReadDebugMessages()
    {
        if (infoQueue is null) return;
        for (ulong i = 0; i < infoQueue.NumStoredMessages; i++) {
            var message = infoQueue.GetMessage(i);
            qualification.DebugMessages.Add($"{message.Severity} {message.Id}: {message.Description.TrimEnd('\0')}");
            if (message.Severity is Vortice.Direct3D12.Debug.MessageSeverity.Error or Vortice.Direct3D12.Debug.MessageSeverity.Corruption)
                qualification.DebugErrors++;
        }
    }

    internal static IDXGIAdapter1 SelectHardware(IDXGIFactory6 factory, bool intel)
    {
        int vendor = intel ? 0x8086 : 0x10DE;
        string model = intel ? "UHD Graphics 770" : "RTX 5090";
        for (int i = 0; factory.EnumAdapterByGpuPreference(i, GpuPreference.HighPerformance, out IDXGIAdapter1? candidate).Success; i++) {
            if (candidate is null) break;
            var info = candidate.Description1;
            if (!info.Flags.HasFlag(AdapterFlags.Software) && info.VendorId == vendor &&
                info.Description.Contains(model, StringComparison.OrdinalIgnoreCase)) return candidate;
            candidate.Dispose();
        }
        throw new GpuTargetException(GpuTargetFailure.HardwareUnavailable, $"The qualification adapter {model} was not found.");
    }

    internal readonly record struct PresentResult(int Index, uint State, bool FlushSucceeded, bool SemaphoresScheduled,
        bool Submitted, int PresentHResult, ulong Fence);
}
