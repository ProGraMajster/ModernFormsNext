using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using ModernFormsNext.GpuQualification;
using SkiaSharp;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.Direct3D12.Debug;
using Vortice.DXGI;
using static Vortice.Direct3D12.D3D12;

if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64 ||
    args.Length is < 1 or > 2 || (args.Length == 2 && args[1] is not ("--debug" or "--gpu-validation" or "--probe-debug"))) {
    Console.Error.WriteLine("Usage: Direct3D12PresentationQualification <unused evidence.json> [--debug|--gpu-validation|--probe-debug]");
    return 2;
}

try {
    using var output = new FileStream(args[0], FileMode.CreateNew);
    bool debugRequested = args.Length == 2;
    bool gpuValidation = debugRequested && args[1] == "--gpu-validation";
    if (debugRequested) {
        var result = D3D12GetDebugInterface<ID3D12Debug>(out var debug);
        if (result.Failure || debug is null) {
            JsonSerializer.Serialize(output, new { DebugLayer = "Unavailable", GpuValidation = false, HResult = $"0x{result.Code:X8}" });
            return 3;
        }
        using (debug) {
            if (args[1] == "--probe-debug") {
                JsonSerializer.Serialize(output, new { DebugLayer = "Available", HResult = $"0x{result.Code:X8}" });
                return 0;
            }
            debug.EnableDebugLayer();
            if (gpuValidation) {
                using var settings = debug.QueryInterface<ID3D12Debug1>();
                settings.SetEnableGPUBasedValidation(true);
            }
        }
    }

    using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory6>();
    using var adapter = SelectHardware(factory);
    var adapterInfo = adapter.Description1;
    using var device = D3D12CreateDevice<ID3D12Device2>(adapter, FeatureLevel.Level_12_0);
    using var infoQueue = debugRequested ? device.QueryInterface<ID3D12InfoQueue>() : null;
    using var queue = device.CreateCommandQueue(new CommandQueueDescription(CommandListType.Direct));
    var generations = QualifyWindow(factory, adapter, device, queue);
    var messages = new List<string>();
    var errors = new List<string>();
    if (infoQueue is not null) {
        for (ulong i = 0; i < infoQueue.NumStoredMessages; i++) {
            var message = infoQueue.GetMessage(i);
            string entry = $"{message.Severity} {message.Id}: {message.Description}";
            messages.Add(entry);
            if (message.Severity is MessageSeverity.Error or MessageSeverity.Corruption) errors.Add(entry);
        }
    }

    using var process = Process.GetCurrentProcess();
    string path = process.Modules.Cast<ProcessModule>()
        .Single(x => x.ModuleName.Equals("libSkiaSharp.dll", StringComparison.OrdinalIgnoreCase)).FileName;
    if (!Path.GetFullPath(path).Equals(Path.Combine(AppContext.BaseDirectory, "libSkiaSharp.dll"), StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("The experimental native library was not loaded from the fixture directory.");
    JsonSerializer.Serialize(output, new {
        Adapter = adapterInfo.Description, adapterInfo.VendorId, adapterInfo.DeviceId,
        Backend = "Ganesh Direct3D 12", SwapEffect = "FlipDiscard", SyncInterval = 1, BufferCount = 2,
        Runtime = RuntimeInformation.FrameworkDescription, Skia = SkiaSharpVersion.Native,
        NativeSha256 = HashFile(path), ManagedSha256 = HashFile(typeof(GRContext).Assembly.Location),
        DebugLayer = debugRequested ? "Enabled" : "Disabled", GpuValidation = gpuValidation,
        DebugErrors = infoQueue is null ? null : errors, DebugMessages = infoQueue is null ? null : messages,
        Generations = generations
    }, new JsonSerializerOptions { WriteIndented = true });
    return errors.Count == 0 ? 0 : 1;
}
catch (Exception error) {
    Console.Error.WriteLine(error);
    return 1;
}

static IDXGIAdapter1 SelectHardware(IDXGIFactory6 factory)
{
    for (int i = 0; factory.EnumAdapterByGpuPreference(i, GpuPreference.HighPerformance, out IDXGIAdapter1? candidate).Success; i++) {
        if (candidate is null) break;
        var info = candidate.Description1;
        if (!info.Flags.HasFlag(AdapterFlags.Software) && info.VendorId == 0x10DE &&
            info.Description.Contains("RTX 5090", StringComparison.OrdinalIgnoreCase)) return candidate;
        candidate.Dispose();
    }
    throw new InvalidOperationException("The requested NVIDIA GeForce RTX 5090 adapter was not found.");
}

static object[] QualifyWindow(IDXGIFactory6 factory, IDXGIAdapter1 adapter, ID3D12Device2 device, ID3D12CommandQueue queue)
{
    const Format format = Format.R8G8B8A8_UNorm;
    using var window = new PresentationWindow(448, 336);
    var (width, height) = window.Extent;
    var description = new SwapChainDescription1 {
        Width = width, Height = height, Format = format,
        BufferCount = 2, BufferUsage = Usage.RenderTargetOutput,
        SampleDescription = new SampleDescription(1, 0), Scaling = Scaling.Stretch,
        SwapEffect = SwapEffect.FlipDiscard, AlphaMode = AlphaMode.Ignore
    };
    using var initialChain = factory.CreateSwapChainForHwnd(queue, window.Handle, description);
    using var swapchain = initialChain.QueryInterface<IDXGISwapChain3>();
    factory.MakeWindowAssociation(window.Handle, WindowAssociationFlags.IgnoreAltEnter).CheckError();
    using var options = new GRD3DBackendContext { Adapter = adapter.NativePointer, Device = device.NativePointer, Queue = queue.NativePointer };
    using var ganesh = GRContext.CreateDirect3D(options) ?? throw new InvalidOperationException("Ganesh context creation failed.");
    if (ganesh.Backend != GRBackend.Direct3D) throw new InvalidOperationException("Unexpected Ganesh backend.");
    using (var raster = SKSurface.Create(new SKImageInfo(16, 16))) {
        var rejected = ganesh.FlushForPresent(raster);
        if (rejected.Succeeded || rejected.SemaphoresScheduled)
            throw new InvalidOperationException("The native binding accepted a raster surface for GPU presentation.");
    }
    using var scene = new QualificationScene(16);
    using var retirement = new QueueRetirement(device, queue);

    object initial = PresentGeneration(swapchain, window, ganesh, scene, retirement, 0);
    window.Resize(560, 400);
    var (newWidth, newHeight) = window.Extent;
    if (newWidth == width || newHeight == height) throw new InvalidOperationException("The client size did not change.");
    swapchain.ResizeBuffers(2, newWidth, newHeight, format, SwapChainFlags.None).CheckError();
    object resized = PresentGeneration(swapchain, window, ganesh, scene, retirement, 1);
    return [initial, resized];
}

static object PresentGeneration(IDXGISwapChain3 swapchain, PresentationWindow window, GRContext ganesh,
    QualificationScene scene, QueueRetirement retirement, int generation)
{
    var (width, height) = window.Extent;
    using var first = new BackBuffer(ganesh, swapchain, 0, width, height);
    using var second = new BackBuffer(ganesh, swapchain, 1, width, height);
    BackBuffer[] buffers = [first, second];
    var frames = new List<object>();
    SKColor marker = new(238, 70, 32);
    SKColor anchor = new(33, 220, 111);
    try {
        for (int frame = 0; frame < 4; frame++) {
            int index = swapchain.CurrentBackBufferIndex;
            var buffer = buffers[index];
            // DXGI chooses the current buffer. Only wait if our earlier use of that slot is still outstanding.
            retirement.Wait(buffer.LastUseFence);
            if (!buffer.Target.TryGetDirect3DResourceState(out uint acquired) || acquired != (uint)ResourceStates.Present)
                throw new InvalidOperationException($"Unexpected Ganesh state at buffer acquire: {acquired}.");
            scene.Draw(buffer.Surface.Canvas, width, height, frame + 1);
            marker = new SKColor((byte)(238 - 70 * generation - 16 * frame), (byte)(70 + 27 * frame), (byte)(32 + 68 * generation));
            anchor = new SKColor((byte)(33 + generation * 68), (byte)(220 - 16 * frame), (byte)(111 + 28 * frame));
            using var paint = new SKPaint { Color = marker };
            buffer.Surface.Canvas.DrawRect(4, 4, 16, 16, paint);
            paint.Color = anchor;
            buffer.Surface.Canvas.DrawRect(width - 20, height - 20, 16, 16, paint);

            var flush = ganesh.FlushForPresent(buffer.Surface);
            if (!flush.Succeeded || flush.SemaphoresScheduled)
                throw new InvalidOperationException("Unexpected native flush outcome for semaphore-free Direct3D presentation.");
            if (!buffer.Target.TryGetDirect3DResourceState(out uint state) || state != (uint)ResourceStates.Present)
                throw new InvalidOperationException($"Ganesh did not transition the buffer to PRESENT: {state}.");
            if (!ganesh.TrySubmit()) throw new InvalidOperationException("Ganesh rejected queue submission.");
            var present = swapchain.Present(1, PresentFlags.None);
            present.CheckError();
            if (present.Code != 0) throw new InvalidOperationException($"DXGI present returned status 0x{present.Code:X8}.");
            buffer.LastUseFence = retirement.Signal();
            frames.Add(new { Frame = frame + 1, Buffer = index, State = state, flush.Succeeded, flush.SemaphoresScheduled,
                CheckedSubmit = true, PresentHResult = present.Code, Fence = buffer.LastUseFence });
        }
        if (first.LastUseFence == 0 || second.LastUseFence == 0)
            throw new InvalidOperationException("DXGI did not use both swapchain buffers.");
        var pixels = window.VerifyMarkers(marker, anchor);
        return new { Generation = generation, Width = width, Height = height, Frames = frames, ComposedPixels = pixels };
    }
    finally {
        // Retire outstanding graphics work and release every wrapper before ResizeBuffers or window teardown.
        retirement.Wait(retirement.Signal());
        ganesh.CheckAsyncWorkCompletion();
        foreach (var buffer in buffers) buffer.Dispose();
        ganesh.PurgeResources();
    }
}

static string HashFile(string path)
{
    using var file = File.OpenRead(path);
    return Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant();
}
