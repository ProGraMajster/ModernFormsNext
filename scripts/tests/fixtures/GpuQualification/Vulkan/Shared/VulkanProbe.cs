using System.Diagnostics;
using System.Runtime.InteropServices;
using Silk.NET.Core.Contexts;
using Silk.NET.Core.Native;
using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.KHR;
using SkiaSharp;
using VkResult = Silk.NET.Vulkan.Result;

namespace ModernFormsNext.GpuQualification;

internal sealed record VulkanObservation(string Device, string DeviceType, string VendorDevice,
    uint ApiVersion, uint DriverVersion, uint GraphicsFamily, bool SwapchainExtension,
    string[] SurfaceFormats, string[] PresentModes, uint TimestampValidBits, double TimestampPeriodNs,
    string NativeSkia, double InitializationMs, double FirstVerifiedReadbackMs, bool GaneshVerified, bool WrappedTargetVerified,
    int CacheResources, long CacheBytes)
{
    public bool ValidationEnabled { get; init; }
    public GraphiteObservation? Graphite { get; init; }
}

/// <summary>Qualifies a private Vulkan image under Ganesh, plus independent WSI capabilities.</summary>
internal static unsafe partial class VulkanProbe
{
    internal static VulkanObservation Run(string surfaceExtension, Func<Vk, Instance, SurfaceKHR> createSurface,
        Action<SKData>? saveImage = null, bool validation = false, Action<string, SKData>? saveGraphite = null)
    {
        long started = Stopwatch.GetTimestamp();
        using var vk = new Vk(new SystemLoader());
        string[] instanceExtensions = ["VK_KHR_surface", surfaceExtension];
        var names = SilkMarshal.StringArrayToPtr(instanceExtensions);
        var layers = validation ? SilkMarshal.StringArrayToPtr(["VK_LAYER_KHRONOS_validation"]) : 0;
        Instance instance = default;
        try {
            var app = new ApplicationInfo { SType = StructureType.ApplicationInfo, ApiVersion = Vk.Version11 };
            var create = new InstanceCreateInfo {
                SType = StructureType.InstanceCreateInfo, PApplicationInfo = &app,
                EnabledExtensionCount = (uint)instanceExtensions.Length, PpEnabledExtensionNames = (byte**)names,
                EnabledLayerCount = validation ? 1u : 0, PpEnabledLayerNames = (byte**)layers
            };
            Check(vk.CreateInstance(&create, null, &instance), "vkCreateInstance");
        }
        finally {
            SilkMarshal.Free(names);
            if (layers != 0) SilkMarshal.Free(layers);
        }

        try {
            vk.CurrentInstance = instance;
            if (!vk.TryGetInstanceExtension(instance, out KhrSurface surfaceApi))
                throw new InvalidOperationException("Vulkan did not expose the requested surface API.");
            using (surfaceApi) {
                var surface = createSurface(vk, instance);
                try {
                    var (physical, family, timestampBits) = SelectDevice(vk, instance, surfaceApi, surface);
                    vk.GetPhysicalDeviceProperties(physical, out var properties);
                    bool swapchain = SupportsSwapchain(vk, physical);
                    var formats = ReadSurfaceFormats(surfaceApi, physical, surface);
                    var modes = ReadPresentModes(surfaceApi, physical, surface);
                    return Draw(vk, instance, instanceExtensions, physical, family, timestampBits, properties,
                        swapchain, formats, modes, started, saveImage, saveGraphite) with { ValidationEnabled = validation };
                }
                finally { surfaceApi.DestroySurface(instance, surface, null); }
            }
        }
        finally { vk.DestroyInstance(instance, null); }
    }

    private static VulkanObservation Draw(Vk vk, Instance instance, string[] instanceExtensions,
        PhysicalDevice physical, uint family, uint timestampBits, PhysicalDeviceProperties properties,
        bool swapchain, string[] formats, string[] modes, long started, Action<SKData>? saveImage, Action<string, SKData>? saveGraphite)
    {
        float priority = 1;
        var queueInfo = new DeviceQueueCreateInfo {
            SType = StructureType.DeviceQueueCreateInfo, QueueCount = 1, QueueFamilyIndex = family, PQueuePriorities = &priority
        };
        var features = new PhysicalDeviceFeatures();
        if (saveGraphite != null) vk.GetPhysicalDeviceFeatures(physical, &features);
        var create = new DeviceCreateInfo {
            SType = StructureType.DeviceCreateInfo, QueueCreateInfoCount = 1,
            PQueueCreateInfos = &queueInfo, PEnabledFeatures = &features
        };
        Check(vk.CreateDevice(physical, &create, null, out var device), "vkCreateDevice");
        try {
            vk.CurrentDevice = device;
            vk.GetDeviceQueue(device, family, 0, out var queue);
            nint Resolve(string name, nint instanceHandle, nint deviceHandle) => deviceHandle != 0
                ? vk.GetDeviceProcAddr(new Device(deviceHandle), name)
                : vk.GetInstanceProcAddr(new Instance(instanceHandle), name);
            if (saveGraphite != null) {
                using var graphiteBackend = new SKGraphiteVkBackendContext {
                    VkInstance = instance.Handle, VkPhysicalDevice = physical.Handle, VkDevice = device.Handle,
                    VkQueue = queue.Handle, GraphicsQueueIndex = family, MaxApiVersion = Vk.Version11,
                    GetProcedureAddress = Resolve
                };
                var graphite = GraphiteProbe.Run(graphiteBackend, started, saveGraphite);
                return new(Marshal.PtrToStringUTF8((nint)properties.DeviceName)!, properties.DeviceType.ToString(),
                    $"{properties.VendorID:x4}:{properties.DeviceID:x4}", properties.ApiVersion, properties.DriverVersion,
                    family, swapchain, formats, modes, timestampBits, properties.Limits.TimestampPeriod,
                    SkiaSharpVersion.Native.ToString(), graphite.InitializationMs, graphite.SubmissionAndReadbackMs,
                    false, false, 0, 0) { Graphite = graphite };
            }
            using var extensions = GRVkExtensions.Create(Resolve, instance.Handle, physical.Handle, instanceExtensions, []);
            using var backend = new GRVkBackendContext {
                VkInstance = instance.Handle, VkPhysicalDevice = physical.Handle, VkDevice = device.Handle,
                VkQueue = queue.Handle, GraphicsQueueIndex = family, MaxAPIVersion = Vk.Version11,
                Extensions = extensions, VkPhysicalDeviceFeatures = (nint)(&features), GetProcedureAddress = Resolve
            };
            var info = new SKImageInfo(512, 512, SKColorType.Rgba8888, SKAlphaType.Premul);
            using var owned = new VulkanImage(vk, physical, device, family);
            using var context = GRContext.CreateVulkan(backend);
            if (context?.Backend != GRBackend.Vulkan)
                throw new InvalidOperationException("The released SkiaSharp asset did not create a Ganesh Vulkan context.");

            try {
                return VerifyDrawing(context, owned.Info, properties, family, timestampBits,
                    swapchain, formats, modes, started, saveImage, info);
            }
            finally {
                // Drain offscreen work before disposing the context and its borrowed image.
                if (!context.IsAbandoned) context.Flush(submit: true, synchronous: true);
            }
        }
        finally { vk.DestroyDevice(device, null); }
    }

    private static VulkanObservation VerifyDrawing(GRContext context, GRVkImageInfo imageInfo,
        PhysicalDeviceProperties properties, uint family, uint timestampBits, bool swapchain,
        string[] formats, string[] modes, long started, Action<SKData>? saveImage, SKImageInfo info)
    {
        using var scene = new QualificationScene(32);
        using var image = SKSurface.Create(context, true, info)
            ?? throw new InvalidOperationException("Ganesh could not allocate a private Vulkan render target.");
        double initialization = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        long first = Stopwatch.GetTimestamp();
        scene.Draw(image.Canvas, info.Width, info.Height, 0);
        const int smile = 0x1F642;
        using var emojiTypeface = SKFontManager.Default.MatchCharacter(smile)
            ?? throw new InvalidOperationException("The platform emoji glyph is unavailable.");
        using var emojiFont = new SKFont(emojiTypeface, 24);
        if (emojiFont.GetGlyph(smile) == 0) throw new InvalidOperationException("The emoji font returned a missing glyph.");
        using var emojiPaint = new SKPaint { Color = SKColors.White, IsAntialias = true };
        image.Canvas.DrawText(char.ConvertFromUtf32(smile), 12, 465, SKTextAlign.Left, emojiFont, emojiPaint);
        QualificationScene.VerifyTarget(image);
        double readback = Stopwatch.GetElapsedTime(first).TotalMilliseconds;
        using var snapshot = image.Snapshot();
        if (!snapshot.IsTextureBacked || context.IsAbandoned)
            throw new InvalidOperationException("The verified snapshot was not backed by a live GPU context.");
        if (saveImage != null) {
            using var png = snapshot.Encode(SKEncodedImageFormat.Png, 100)
                ?? throw new InvalidOperationException("Could not encode the verified GPU image.");
            saveImage(png);
        }
        context.GetResourceCacheUsage(out var resources, out var cacheBytes);
        VerifyWrappedTarget(context, imageInfo, scene);

        return new(Marshal.PtrToStringUTF8((nint)properties.DeviceName)!, properties.DeviceType.ToString(),
            $"{properties.VendorID:x4}:{properties.DeviceID:x4}", properties.ApiVersion, properties.DriverVersion,
            family, swapchain, formats, modes, timestampBits, properties.Limits.TimestampPeriod,
            SkiaSharpVersion.Native.ToString(), initialization, readback, true, true, resources, cacheBytes);
    }

    private static void VerifyWrappedTarget(GRContext context, GRVkImageInfo imageInfo, QualificationScene scene)
    {
        using var target = new GRBackendRenderTarget(256, 256, imageInfo);
        if (!target.IsValid || target.Backend != GRBackend.Vulkan)
            throw new InvalidOperationException("The private VkImage could not be described as a Vulkan render target.");
        using var surface = SKSurface.Create(context, target, GRSurfaceOrigin.TopLeft, SKColorType.Rgba8888)
            ?? throw new InvalidOperationException("Ganesh could not wrap the private Vulkan render target.");
        try {
            scene.Draw(surface.Canvas, 256, 256, 1);
            QualificationScene.VerifyTarget(surface);
        }
        finally {
            // Complete any pending writes before returning the borrowed image to its owner.
            context.Flush(submit: true, synchronous: true);
        }
    }

    private static (PhysicalDevice Device, uint Family, uint TimestampValidBits) SelectDevice(
        Vk vk, Instance instance, KhrSurface surfaceApi, SurfaceKHR surface,
        Func<PhysicalDevice, uint, bool>? compatible = null)
    {
        uint count = 0;
        Check(vk.EnumeratePhysicalDevices(instance, &count, null), "vkEnumeratePhysicalDevices");
        var devices = new PhysicalDevice[count];
        fixed (PhysicalDevice* values = devices)
            Check(vk.EnumeratePhysicalDevices(instance, &count, values), "vkEnumeratePhysicalDevices");
        var candidate = default((PhysicalDevice Device, uint Family, uint TimestampValidBits));
        foreach (var device in devices.AsSpan(0, (int)count)) {
            vk.GetPhysicalDeviceProperties(device, out var props);
            if (props.ApiVersion < (uint)Vk.Version11 ||
                props.DeviceType is not (PhysicalDeviceType.DiscreteGpu or PhysicalDeviceType.IntegratedGpu))
                continue;
            uint families = 0;
            vk.GetPhysicalDeviceQueueFamilyProperties(device, &families, null);
            var queues = new QueueFamilyProperties[families];
            fixed (QueueFamilyProperties* q = queues) vk.GetPhysicalDeviceQueueFamilyProperties(device, &families, q);
            for (uint family = 0; family < families; family++) {
                if (queues[family].QueueCount == 0 || !queues[family].QueueFlags.HasFlag(QueueFlags.GraphicsBit)) continue;
                Check(surfaceApi.GetPhysicalDeviceSurfaceSupport(device, family, surface, out var present), "vkGetPhysicalDeviceSurfaceSupportKHR");
                if (!present) continue;
                if (compatible is not null && !compatible(device, props.ApiVersion)) break;
                var result = (device, family, queues[family].TimestampValidBits);
                if (props.DeviceType == PhysicalDeviceType.DiscreteGpu) return result;
                if (candidate.Device.Handle == 0) candidate = result;
                break;
            }
        }
        if (candidate.Device.Handle == 0)
            throw new InvalidOperationException(compatible is null
                ? "No hardware Vulkan 1.1 graphics/present queue is available."
                : "No hardware Vulkan graphics/present queue exposes the required API and an enabled EXT or KHR swapchain maintenance1 profile.");
        return candidate;
    }

    private static bool SupportsSwapchain(Vk vk, PhysicalDevice device)
    {
        uint count = 0;
        Check(vk.EnumerateDeviceExtensionProperties(device, (byte*)null, &count, null), "vkEnumerateDeviceExtensionProperties");
        var properties = new ExtensionProperties[count];
        fixed (ExtensionProperties* values = properties) {
            Check(vk.EnumerateDeviceExtensionProperties(device, (byte*)null, &count, values), "vkEnumerateDeviceExtensionProperties");
            for (int i = 0; i < count; i++) {
                if (Marshal.PtrToStringUTF8((nint)values[i].ExtensionName) == "VK_KHR_swapchain") return true;
            }
        }
        return false;
    }

    private static string[] ReadSurfaceFormats(KhrSurface api, PhysicalDevice device, SurfaceKHR surface)
    {
        uint count = 0;
        Check(api.GetPhysicalDeviceSurfaceFormats(device, surface, &count, null), "vkGetPhysicalDeviceSurfaceFormatsKHR");
        var values = new SurfaceFormatKHR[count];
        fixed (SurfaceFormatKHR* p = values)
            Check(api.GetPhysicalDeviceSurfaceFormats(device, surface, &count, p), "vkGetPhysicalDeviceSurfaceFormatsKHR");
        return values.Take((int)count).Select(item => $"{item.Format}/{item.ColorSpace}").ToArray();
    }

    private static string[] ReadPresentModes(KhrSurface api, PhysicalDevice device, SurfaceKHR surface)
    {
        uint count = 0;
        Check(api.GetPhysicalDeviceSurfacePresentModes(device, surface, &count, null), "vkGetPhysicalDeviceSurfacePresentModesKHR");
        var values = new PresentModeKHR[count];
        fixed (PresentModeKHR* p = values)
            Check(api.GetPhysicalDeviceSurfacePresentModes(device, surface, &count, p), "vkGetPhysicalDeviceSurfacePresentModesKHR");
        return values.Take((int)count).Select(item => item.ToString()).ToArray();
    }

    internal static void Check(VkResult result, string operation)
    {
        if (result != VkResult.Success) throw new InvalidOperationException($"{operation}: {result} ({(int)result}).");
    }

    // Restrict Windows loading to the platform loader. Android uses its app-visible system loader.
    private sealed class SystemLoader : INativeContext
    {
        private readonly nint module = OperatingSystem.IsWindows()
            ? NativeLibrary.Load(System.IO.Path.Combine(Environment.SystemDirectory, "vulkan-1.dll"),
                typeof(SystemLoader).Assembly, DllImportSearchPath.System32)
            : NativeLibrary.Load("libvulkan.so");

        public nint GetProcAddress(string proc, int? slot = null) =>
            TryGetProcAddress(proc, out var address, slot) ? address : 0;

        public bool TryGetProcAddress(string proc, out nint addr, int? slot = null) =>
            NativeLibrary.TryGetExport(module, proc, out addr);

        public void Dispose() => NativeLibrary.Free(module);
    }
}
