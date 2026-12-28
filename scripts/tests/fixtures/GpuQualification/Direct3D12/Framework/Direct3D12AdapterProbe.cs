using System.Diagnostics;
using System.Text.Json;
using SkiaSharp;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.Direct3D12.Debug;
using Vortice.DXGI;
using static Vortice.Direct3D12.D3D12;

namespace ModernFormsNext.GpuQualification;

internal static partial class Program
{
    private static int ProbeAdapter(Stream output, JsonSerializerOptions json, bool intel, int dredSettings)
    {
        string? adapterName = null;
        uint? vendorId = null, deviceId = null;
        string? failure = null, removal = null;
        bool pixels = false, timedOut = false, peerCompleted = false, lateCompleted = false;
        double? elapsedMilliseconds = null;
        var budgets = new List<object>();
        var debugMessages = new List<string>();
        int debugErrors = 0;
        try {
            using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory6>();
            using var adapter = Direct3D12Session.SelectHardware(factory, intel);
            var description = adapter.Description1;
            (adapterName, vendorId, deviceId) = (description.Description, (uint)description.VendorId, (uint)description.DeviceId);
            using var memory = adapter.QueryInterfaceOrNull<IDXGIAdapter3>();
            RecordBudget("before-device");
            using (var device = D3D12CreateDevice<ID3D12Device2>(adapter, FeatureLevel.Level_12_0))
            using (var info = device.QueryInterface<ID3D12InfoQueue>()) {
                try {
                    using var queue = device.CreateCommandQueue(new CommandQueueDescription(CommandListType.Direct));
                    using var options = new GRD3DBackendContext {
                        Adapter = adapter.NativePointer, Device = device.NativePointer, Queue = queue.NativePointer
                    };
                    using var ganesh = GRContext.CreateDirect3D(options) ?? throw new InvalidOperationException("Ganesh context creation failed.");
                    using var surface = SKSurface.Create(ganesh, true, new SKImageInfo(256, 256))
                        ?? throw new InvalidOperationException("Ganesh offscreen surface creation failed.");
                    surface.Canvas.Clear(SKColors.CornflowerBlue);
                    ganesh.Flush(surface);
                    Require(ganesh.TrySubmit(), "Offscreen submit failed.");
                    using var bitmap = new SKBitmap(1, 1);
                    pixels = surface.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 128, 128)
                        && bitmap.GetPixel(0, 0) == SKColors.CornflowerBlue;
                    Require(pixels, "Unexpected Direct3D offscreen readback.");
                    RecordBudget("ganesh-target-live");

                    // This fence has no GPU wait and is deliberately unsignalled by the test.
                    // A separate real queue signal witnesses that the device still makes progress.
                    using var completion = new AutoResetEvent(false);
                    using var held = device.CreateFence(0);
                    try {
                        long start = Stopwatch.GetTimestamp();
                        timedOut = !Direct3D12Session.WaitForFence(device, held, 1, completion, TimeSpan.FromMilliseconds(120));
                        elapsedMilliseconds = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                        Require(timedOut && held.CompletedValue == 0, "The unsignalled fence did not time out.");
                        using var peerReached = new AutoResetEvent(false);
                        using var peerFence = device.CreateFence(0);
                        queue.Signal(peerFence, 1).CheckError();
                        peerCompleted = Direct3D12Session.WaitForFence(device, peerFence, 1, peerReached, TimeSpan.FromSeconds(2));
                        Require(peerCompleted, "The healthy queue did not complete its independent fence.");
                        held.Signal(1);
                        lateCompleted = Direct3D12Session.WaitForFence(device, held, 1, completion, TimeSpan.FromSeconds(2));
                        Require(lateCompleted, "The held owner did not obtain late completion.");
                    }
                    finally {
                        // Complete the test registration before disposing its event, even on assertion failure.
                        if (device.DeviceRemovedReason.Success && held.CompletedValue == 0)
                            held.Signal(1);
                    }
                }
                finally {
                    var reason = device.DeviceRemovedReason;
                    removal = $"0x{reason.Code:X8}";
                    if (reason.Failure) {
                        using var dred = device.QueryInterfaceOrNull<ID3D12DeviceRemovedExtendedData1>();
                        if (dred is not null) {
                            var breadcrumbs = dred.GetAutoBreadcrumbsOutput1(out _);
                            var pageFault = dred.GetPageFaultAllocationOutput1(out _);
                            removal += $", DRED breadcrumbs 0x{breadcrumbs.Code:X8}, page fault 0x{pageFault.Code:X8}";
                        }
                    }
                    for (ulong i = 0; i < info.NumStoredMessages; i++) {
                        var message = info.GetMessage(i);
                        debugMessages.Add($"{message.Severity} {message.Id}: {message.Description.TrimEnd('\0')}");
                        if (message.Severity is MessageSeverity.Error or MessageSeverity.Corruption) debugErrors++;
                    }
                }
            }
            RecordBudget("after-device-dispose");
            Require(debugErrors == 0, "Direct3D validation reported errors.");
            VerifyLoadedNative();

            void RecordBudget(string phase)
            {
                if (memory is null) {
                    budgets.Add(new { Phase = phase, Status = "IDXGIAdapter3 unavailable" });
                    return;
                }
                try {
                    budgets.Add(new {
                        Phase = phase,
                        Local = ReadBudget(memory, MemorySegmentGroup.Local),
                        NonLocal = ReadBudget(memory, MemorySegmentGroup.NonLocal)
                    });
                }
                catch (SharpGen.Runtime.SharpGenException error) {
                    budgets.Add(new { Phase = phase, Status = $"0x{error.ResultCode.Code:X8}" });
                }
            }
        }
        catch (Exception error) {
            failure = error.ToString();
            Console.Error.WriteLine(error);
        }
        JsonSerializer.Serialize(output, new {
            Passed = failure is null, Failure = failure, Adapter = adapterName, VendorId = vendorId, DeviceId = deviceId,
            NativeSha256 = NativeHash, ManagedSha256 = ManagedHash,
            DredSettings = $"0x{dredSettings:X8}", DeviceRemovedReason = removal, Pixels = pixels,
            TimedOut = timedOut, WaitMilliseconds = elapsedMilliseconds, PeerCompleted = peerCompleted,
            LateCompleted = lateCompleted, Budgets = budgets, DebugErrors = debugErrors, DebugMessages = debugMessages
        }, json);
        return failure is null ? 0 : 1;
    }

    private static object ReadBudget(IDXGIAdapter3 adapter, MemorySegmentGroup segment)
    {
        var value = adapter.QueryVideoMemoryInfo(0, segment);
        return new { value.Budget, value.CurrentUsage, value.AvailableForReservation, value.CurrentReservation };
    }
}
