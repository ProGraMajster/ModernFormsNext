using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using ModernFormsNext.GpuQualification;
using SkiaSharp;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.Direct3D12.Debug;
using Vortice.DXGI;
using static Vortice.Direct3D12.D3D12;

if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64
    || args.Length is < 1 or > 2 || (args.Length == 2 && args[1] is not ("--debug" or "--gpu-validation"))) {
    Console.Error.WriteLine("Usage: Direct3D12Qualification <unused evidence.json> [--debug|--gpu-validation]");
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
    using var fence = device.CreateFence(0);
    using var completion = new AutoResetEvent(false);
    var observation = Render(adapter, device, queue, fence, completion);
    var diagnostics = new List<string>();
    var errors = new List<string>();
    if (infoQueue is not null) {
        for (ulong i = 0; i < infoQueue.NumStoredMessages; i++) {
            var message = infoQueue.GetMessage(i);
            string entry = $"{message.Severity} {message.Id}: {message.Description}";
            diagnostics.Add(entry);
            if (message.Severity is MessageSeverity.Error or MessageSeverity.Corruption) errors.Add(entry);
        }
    }
    JsonSerializer.Serialize(output, new {
        Adapter = adapterInfo.Description, adapterInfo.VendorId, adapterInfo.DeviceId,
        SoftwareAdapter = adapterInfo.Flags.HasFlag(AdapterFlags.Software),
        FeatureLevel = "12_0", NativeApi = "Direct3D12", Engine = "Ganesh",
        Runtime = RuntimeInformation.FrameworkDescription, Skia = SkiaSharpVersion.Native,
        SkiaManaged = typeof(GRContext).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
        Systems = VerifySystemModules(),
        DebugLayer = debugRequested ? "Enabled" : "Disabled", GpuValidation = gpuValidation,
        DebugErrors = infoQueue is null ? null : errors, DebugMessages = infoQueue is null ? null : diagnostics,
        Offscreen = observation
    }, new JsonSerializerOptions { WriteIndented = true });
    if (errors.Count != 0) throw new InvalidOperationException(string.Join(Environment.NewLine, errors));
    return 0;
}
catch (Exception error) {
    Console.Error.WriteLine(error);
    return 1;
}

static string[] VerifySystemModules()
{
    using var process = Process.GetCurrentProcess();
    var modules = process.Modules.Cast<ProcessModule>().ToArray();
    string[] names = ["d3d12.dll", "dxgi.dll"];
    foreach (string name in names) {
        string loaded = modules.Single(module => module.ModuleName.Equals(name, StringComparison.OrdinalIgnoreCase)).FileName;
        if (!string.Equals(loaded, Path.Combine(Environment.SystemDirectory, name), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Unexpected system library path for {name}.");
    }
    return names;
}

static IDXGIAdapter1 SelectHardware(IDXGIFactory6 factory)
{
    for (int i = 0; factory.EnumAdapterByGpuPreference(i, GpuPreference.HighPerformance, out IDXGIAdapter1? candidate).Success; i++) {
        if (candidate is null) break;
        if (!candidate.Description1.Flags.HasFlag(AdapterFlags.Software)) return candidate;
        candidate.Dispose();
    }
    throw new InvalidOperationException("DXGI did not report a hardware adapter.");
}

static object Render(IDXGIAdapter1 adapter, ID3D12Device2 device, ID3D12CommandQueue queue,
    ID3D12Fence fence, AutoResetEvent completion)
{
    const int width = 448;
    const int height = 336;
    using var options = new GRVorticeD3DBackendContext { Adapter = adapter, Device = device, Queue = queue };
    using var ganesh = GRContext.CreateDirect3D(options)
        ?? throw new InvalidOperationException("The released SkiaSharp native library did not create its Direct3D context.");
    using var texture = device.CreateCommittedResource(
        new HeapProperties(HeapType.Default), HeapFlags.None,
        ResourceDescription.Texture2D(Format.R8G8B8A8_UNorm, width, height, 1, 1, 1, 0, ResourceFlags.AllowRenderTarget),
        ResourceStates.Common);
    using var textureInfo = new GRVorticeD3DTextureResourceInfo {
        Resource = texture, Format = texture.Description.Format, ResourceState = ResourceStates.Common,
        SampleCount = (uint)texture.Description.SampleDescription.Count, LevelCount = texture.Description.MipLevels,
        SampleQualityPattern = (uint)texture.Description.SampleDescription.Quality
    };
    using var target = new GRBackendRenderTarget(width, height, textureInfo);
    using var surface = SKSurface.Create(ganesh, target, GRSurfaceOrigin.TopLeft, SKColorType.Rgba8888)
        ?? throw new InvalidOperationException("Ganesh did not wrap the Direct3D 12 render target.");
    if (ganesh.Backend != GRBackend.Direct3D || surface.Canvas is null)
        throw new InvalidOperationException("The surface did not use the Direct3D Ganesh backend.");

    using var scene = new QualificationScene(16);
    scene.Draw(surface.Canvas, width, height, 1);
    var markerColor = new SKColor(238, 70, 32);
    using var paint = new SKPaint { Color = markerColor };
    surface.Canvas.DrawRect(4, 4, 12, 12, paint);
    ganesh.Flush(surface);
    ganesh.Submit(false);
    WaitForQueue(device, queue, fence, completion, 1);

    // Ganesh owns the texture-state transitions for this readback. The fixture
    // issues no external barriers against a resource whose post-draw state is unknown.
    using var result = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
    if (!surface.ReadPixels(result.Info, result.GetPixels(), result.RowBytes, 0, 0))
        throw new InvalidOperationException("Direct3D Ganesh readback failed.");
    WaitForQueue(device, queue, fence, completion, 2);
    var marker = result.GetPixel(8, 8);
    if (marker != markerColor || result.GetPixel(8, height - 8) == markerColor)
        throw new InvalidOperationException($"Unexpected GPU readback marker or orientation: {marker}.");

    var module = Process.GetCurrentProcess().Modules.Cast<ProcessModule>()
        .Single(x => x.ModuleName.Equals("libSkiaSharp.dll", StringComparison.OrdinalIgnoreCase));
    nint library = NativeLibrary.Load(module.FileName);
    try {
        string[] required = ["gr_direct_context_make_direct3d", "gr_backendrendertarget_new_direct3d",
            "gr_direct_context_flush_surface", "gr_direct_context_submit"];
        if (required.Any(name => !NativeLibrary.TryGetExport(library, name, out _)))
            throw new InvalidOperationException("The loaded native library lacks a required Direct3D export.");
        return new {
            Width = width, Height = height, Backend = ganesh.Backend.ToString(), Format = "RGBA8888",
            Marker = marker.ToString(), FenceValue = 2,
            NativeSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(module.FileName))).ToLowerInvariant(),
            PixelSha256 = Convert.ToHexString(SHA256.HashData(result.GetPixelSpan())).ToLowerInvariant(),
            Exports = required
        };
    }
    finally { NativeLibrary.Free(library); }
}

static void WaitForQueue(ID3D12Device device, ID3D12CommandQueue queue, ID3D12Fence fence,
    AutoResetEvent completion, ulong value)
{
    queue.Signal(fence, value).CheckError();
    fence.SetEventOnCompletion(value, completion.SafeWaitHandle.DangerousGetHandle()).CheckError();
    if (!completion.WaitOne(TimeSpan.FromSeconds(10)))
        Environment.FailFast($"Direct3D queue did not retire the fixture: {device.DeviceRemovedReason}.");
    device.DeviceRemovedReason.CheckError();
}
