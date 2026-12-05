using Vortice.Direct3D12;

namespace ModernFormsNext.GpuQualification;

internal sealed class QueueRetirement(ID3D12Device device, ID3D12CommandQueue queue) : IDisposable
{
    private readonly ID3D12Fence fence = device.CreateFence(0);
    private readonly AutoResetEvent completion = new(false);
    private ulong sequence;

    internal ulong Signal()
    {
        ulong value = ++sequence;
        queue.Signal(fence, value).CheckError();
        return value;
    }

    internal void Wait(ulong value)
    {
        device.DeviceRemovedReason.CheckError();
        if (fence.CompletedValue >= value) return;
        fence.SetEventOnCompletion(value, completion.SafeWaitHandle.DangerousGetHandle()).CheckError();
        if (!completion.WaitOne(TimeSpan.FromSeconds(10)))
            Environment.FailFast($"Direct3D fixture retirement timed out for fence {value}: {device.DeviceRemovedReason}.");
        device.DeviceRemovedReason.CheckError();
    }

    public void Dispose()
    {
        completion.Dispose();
        fence.Dispose();
    }
}
