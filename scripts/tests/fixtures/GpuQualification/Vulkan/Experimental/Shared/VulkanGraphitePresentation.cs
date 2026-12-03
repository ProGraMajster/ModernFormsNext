using System.Diagnostics;
using System.Runtime.InteropServices;
using Silk.NET.Core;
using Silk.NET.Core.Native;
using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.EXT;
using Silk.NET.Vulkan.Extensions.KHR;
using SkiaSharp;
using VkResult = Silk.NET.Vulkan.Result;

namespace ModernFormsNext.GpuQualification;

internal static unsafe partial class VulkanProbe
{
    private const ulong PresentTimeout = 5_000_000_000;
    private static int validationErrors;

    internal sealed record PresentedGeneration(uint Width, uint Height, string Format, uint[] AcquiredImages,
        bool FinishedCallbacks, bool PresentFences, bool? ComposedMarker);
    internal sealed record PresentObservation(string Device, uint QueueFamily, string SurfaceStatusAfterClose,
        PresentedGeneration[] Generations, int ValidationErrors);

    internal static PresentObservation RunGraphitePresentation(string platformExtension,
        Func<Vk, Instance, SurfaceKHR> createSurface, int initialGeneration, bool preflight = false,
        Action? show = null, Action? resize = null, Action? close = null, Func<byte, byte, byte, bool>? verifyMarker = null,
        Action<SKGraphiteContext>? offscreen = null)
    {
        validationErrors = 0;
        using var vk = new Vk(new SystemLoader());
        // Android's newer format probes require a Vulkan 1.3 application contract.
        uint apiVersion = OperatingSystem.IsAndroid() ? Vk.Version13 : Vk.Version11;
        string[] extensions = ["VK_KHR_surface", platformExtension, "VK_KHR_get_surface_capabilities2",
            "VK_EXT_surface_maintenance1", "VK_EXT_debug_utils", "VK_EXT_validation_features"];
        var names = SilkMarshal.StringArrayToPtr(extensions);
        var layers = SilkMarshal.StringArrayToPtr(["VK_LAYER_KHRONOS_validation"]);
        var enabled = ValidationFeatureEnableEXT.SynchronizationValidationExt;
        var features = new ValidationFeaturesEXT {
            SType = StructureType.ValidationFeaturesExt, EnabledValidationFeatureCount = 1,
            PEnabledValidationFeatures = &enabled
        };
        using var callback = new PfnDebugUtilsMessengerCallbackEXT(DebugMessage);
        var debug = new DebugUtilsMessengerCreateInfoEXT {
            SType = StructureType.DebugUtilsMessengerCreateInfoExt, PNext = &features,
            MessageSeverity = DebugUtilsMessageSeverityFlagsEXT.ErrorBitExt | DebugUtilsMessageSeverityFlagsEXT.WarningBitExt,
            MessageType = DebugUtilsMessageTypeFlagsEXT.GeneralBitExt | DebugUtilsMessageTypeFlagsEXT.ValidationBitExt
                | DebugUtilsMessageTypeFlagsEXT.PerformanceBitExt,
            PfnUserCallback = callback
        };
        Instance instance;
        try {
            var application = new ApplicationInfo { SType = StructureType.ApplicationInfo, ApiVersion = apiVersion };
            var create = new InstanceCreateInfo {
                SType = StructureType.InstanceCreateInfo, PApplicationInfo = &application, PNext = &debug,
                EnabledExtensionCount = (uint)extensions.Length, PpEnabledExtensionNames = (byte**)names,
                EnabledLayerCount = 1, PpEnabledLayerNames = (byte**)layers
            };
            Check(vk.CreateInstance(&create, null, out instance), "vkCreateInstance with synchronization validation");
        }
        finally { SilkMarshal.Free(layers); SilkMarshal.Free(names); }

        PresentObservation observation;
        try {
            vk.CurrentInstance = instance;
            if (!vk.TryGetInstanceExtension(instance, out ExtDebugUtils debugApi))
                throw new InvalidOperationException("VK_EXT_debug_utils could not be loaded.");
            using (debugApi) {
                debug.PNext = null;
                Check(debugApi.CreateDebugUtilsMessenger(instance, &debug, null, out var messenger), "vkCreateDebugUtilsMessengerEXT");
                try {
                    if (!vk.TryGetInstanceExtension(instance, out KhrSurface surfaceApi))
                        throw new InvalidOperationException("VK_KHR_surface could not be loaded.");
                    using (surfaceApi) {
                        var surface = createSurface(vk, instance);
                        try { observation = PresentToSurface(vk, instance, surfaceApi, surface, apiVersion, initialGeneration, preflight, show, resize, close, verifyMarker, offscreen); }
                        finally { surfaceApi.DestroySurface(instance, surface, null); }
                    }
                }
                finally { debugApi.DestroyDebugUtilsMessenger(instance, messenger, null); }
            }
        }
        finally { vk.DestroyInstance(instance, null); }
        if (validationErrors != 0) throw new InvalidOperationException("Vulkan validation reported an error during the probe.");
        return observation with { ValidationErrors = validationErrors };
    }

    private static uint DebugMessage(DebugUtilsMessageSeverityFlagsEXT severity, DebugUtilsMessageTypeFlagsEXT types,
        DebugUtilsMessengerCallbackDataEXT* data, void* user) {
        if ((severity & DebugUtilsMessageSeverityFlagsEXT.ErrorBitExt) != 0) Interlocked.Increment(ref validationErrors);
        Console.Error.WriteLine(Marshal.PtrToStringUTF8((nint)data->PMessage));
        return 0;
    }

    private static PresentObservation PresentToSurface(Vk vk, Instance instance, KhrSurface surfaceApi, SurfaceKHR surface,
        uint apiVersion, int initialGeneration, bool preflight, Action? show, Action? resize, Action? close,
        Func<byte, byte, byte, bool>? verifyMarker, Action<SKGraphiteContext>? offscreen)
    {
        var (physical, family, _) = SelectDevice(vk, instance, surfaceApi, surface);
        vk.GetPhysicalDeviceProperties(physical, out var properties);
        string name = Marshal.PtrToStringUTF8((nint)properties.DeviceName)!;
        if (properties.ApiVersion < apiVersion) throw new InvalidOperationException($"{name} does not expose the requested Vulkan API version.");
        float priority = 1;
        var queueInfo = new DeviceQueueCreateInfo {
            SType = StructureType.DeviceQueueCreateInfo, QueueCount = 1, QueueFamilyIndex = family, PQueuePriorities = &priority
        };
        var maintenance = new PhysicalDeviceSwapchainMaintenance1FeaturesEXT {
            SType = StructureType.PhysicalDeviceSwapchainMaintenance1FeaturesExt
        };
        var features = new PhysicalDeviceFeatures2 { SType = StructureType.PhysicalDeviceFeatures2, PNext = &maintenance };
        vk.GetPhysicalDeviceFeatures2(physical, &features);
        if (!maintenance.SwapchainMaintenance1)
            throw new InvalidOperationException("Physical device lacks swapchainMaintenance1 present fences.");
        var names = SilkMarshal.StringArrayToPtr(["VK_KHR_swapchain", "VK_EXT_swapchain_maintenance1"]);
        Device device;
        try {
            var create = new DeviceCreateInfo {
                SType = StructureType.DeviceCreateInfo, PNext = &maintenance, PQueueCreateInfos = &queueInfo,
                QueueCreateInfoCount = 1, EnabledExtensionCount = 2, PpEnabledExtensionNames = (byte**)names
            };
            Check(vk.CreateDevice(physical, &create, null, out device), "vkCreateDevice with present fences");
        }
        finally { SilkMarshal.Free(names); }

        try {
            vk.CurrentDevice = device;
            vk.GetDeviceQueue(device, family, 0, out var queue);
            if (!vk.TryGetDeviceExtension(instance, device, out KhrSwapchain swapchainApi))
                throw new InvalidOperationException("VK_KHR_swapchain could not be loaded.");
            using (swapchainApi) {
                nint Resolve(string symbol, nint instanceHandle, nint deviceHandle) => deviceHandle != 0
                    ? vk.GetDeviceProcAddr(new Device(deviceHandle), symbol)
                    : vk.GetInstanceProcAddr(new Instance(instanceHandle), symbol);
                using var backend = new SKGraphiteVkBackendContext {
                    VkInstance = instance.Handle, VkPhysicalDevice = physical.Handle, VkDevice = device.Handle,
                    VkQueue = queue.Handle, GraphicsQueueIndex = family, MaxApiVersion = apiVersion,
                    GetProcedureAddress = Resolve
                };
                using var context = SKGraphiteContext.CreateVulkan(backend)
                    ?? throw new InvalidOperationException("Could not create an experimental Graphite Vulkan context.");
                if (preflight) {
                    Check(surfaceApi.GetPhysicalDeviceSurfaceCapabilities(physical, surface, out var capabilities), "vkGetPhysicalDeviceSurfaceCapabilitiesKHR");
                    Console.WriteLine($"Preflight: {name}, family {family}, present fences available, usages {capabilities.SupportedUsageFlags}.");
                    offscreen?.Invoke(context);
                    if (validationErrors != 0) throw new InvalidOperationException("Vulkan validation reported an error.");
                    return new(name, family, "Not exercised", [], validationErrors);
                }
                show?.Invoke();
                var first = PresentGeneration(vk, surfaceApi, swapchainApi, physical, device, surface, queue, family, context,
                    initialGeneration, verifyMarker);
                if (resize is null) return new(name, family, "Owned by native host", [first], validationErrors);
                resize();
                var second = PresentGeneration(vk, surfaceApi, swapchainApi, physical, device, surface, queue, family, context,
                    initialGeneration + 1, verifyMarker);
                if (first.Width == second.Width) throw new InvalidOperationException("The native resize retained the previous extent.");
                close!();
                var closedStatus = surfaceApi.GetPhysicalDeviceSurfaceCapabilities(physical, surface, out _);
                if (closedStatus != VkResult.ErrorSurfaceLostKhr)
                    throw new InvalidOperationException($"Expected surface loss after closing the HWND, observed {closedStatus}.");
                return new(name, family, closedStatus.ToString(), [first, second], validationErrors);
            }
        }
        finally { vk.DestroyDevice(device, null); }
    }

    private static PresentedGeneration PresentGeneration(Vk vk, KhrSurface surfaceApi, KhrSwapchain api,
        PhysicalDevice physical, Device device, SurfaceKHR surface, Queue queue, uint family, SKGraphiteContext context,
        int generation, Func<byte, byte, byte, bool>? verifyMarker)
    {
        Check(surfaceApi.GetPhysicalDeviceSurfaceCapabilities(physical, surface, out var caps), "vkGetPhysicalDeviceSurfaceCapabilitiesKHR");
        uint count = 0;
        Check(surfaceApi.GetPhysicalDeviceSurfaceFormats(physical, surface, &count, null), "vkGetPhysicalDeviceSurfaceFormatsKHR");
        var formats = new SurfaceFormatKHR[count];
        fixed (SurfaceFormatKHR* values = formats)
            Check(surfaceApi.GetPhysicalDeviceSurfaceFormats(physical, surface, &count, values), "vkGetPhysicalDeviceSurfaceFormatsKHR");
        var format = formats.FirstOrDefault(x => (x.Format is Format.B8G8R8A8Unorm or Format.R8G8B8A8Unorm)
            && x.ColorSpace == ColorSpaceKHR.SpaceSrgbNonlinearKhr);
        if (format.Format == Format.Undefined) throw new InvalidOperationException("The native surface lacks an RGBA8 or BGRA8 UNORM format.");
        var alpha = caps.SupportedCompositeAlpha.HasFlag(CompositeAlphaFlagsKHR.OpaqueBitKhr)
            ? CompositeAlphaFlagsKHR.OpaqueBitKhr : CompositeAlphaFlagsKHR.InheritBitKhr;
        if ((caps.SupportedCompositeAlpha & alpha) == 0)
            throw new InvalidOperationException("The native surface lacks a supported opaque composition mode.");
        var usage = ImageUsageFlags.ColorAttachmentBit | ImageUsageFlags.InputAttachmentBit | ImageUsageFlags.SampledBit;
        if ((caps.SupportedUsageFlags & usage) != usage)
            throw new InvalidOperationException($"Swapchain usages required by Graphite are missing: {caps.SupportedUsageFlags}.");
        var extent = caps.CurrentExtent;
        if (extent.Width is 0 or uint.MaxValue || extent.Height is 0 or uint.MaxValue)
            throw new InvalidOperationException("The native surface did not report a usable extent.");
        uint imageCount = caps.MaxImageCount == 0 ? caps.MinImageCount + 1 : Math.Min(caps.MinImageCount + 1, caps.MaxImageCount);
        var create = new SwapchainCreateInfoKHR {
            SType = StructureType.SwapchainCreateInfoKhr, Surface = surface, MinImageCount = imageCount,
            ImageFormat = format.Format, ImageColorSpace = format.ColorSpace, ImageExtent = extent, ImageArrayLayers = 1,
            ImageUsage = usage, ImageSharingMode = SharingMode.Exclusive, PreTransform = caps.CurrentTransform,
            CompositeAlpha = alpha, PresentMode = PresentModeKHR.FifoKhr, Clipped = true
        };
        Check(api.CreateSwapchain(device, &create, null, out var swapchain), "vkCreateSwapchainKHR");
        try {
            count = 0;
            Check(api.GetSwapchainImages(device, swapchain, &count, null), "vkGetSwapchainImagesKHR");
            var images = new Image[count];
            fixed (Image* values = images) Check(api.GetSwapchainImages(device, swapchain, &count, values), "vkGetSwapchainImagesKHR");
            var initialized = new bool[count];
            var indices = new uint[count + 1];
            using var scene = new QualificationScene(32);
            using var cache = new SKGraphiteImageCache();
            using var recorder = context.CreateRecorder(32 * 1024 * 1024, cache.FindOrCreate, cache.Dispose)
                ?? throw new InvalidOperationException("Could not create the Graphite recorder.");
            for (int frame = 0; frame < indices.Length; frame++)
                indices[frame] = PresentFrame(vk, api, device, queue, family, context, recorder, scene, swapchain, extent,
                    images, initialized, generation, frame, usage, format.Format);
            bool? visible = generation == 0 ? verifyMarker?.Invoke(238, 70, 32) : verifyMarker?.Invoke(38, 208, 120);
            if (visible == false) throw new InvalidOperationException($"Composed marker was not visible for generation {generation}.");
            return new(extent.Width, extent.Height, format.Format.ToString(), indices, true, true, visible);
        }
        finally { api.DestroySwapchain(device, swapchain, null); }
    }

    private static uint PresentFrame(Vk vk, KhrSwapchain api, Device device, Queue queue, uint family,
        SKGraphiteContext context, SKGraphiteRecorder recorder, QualificationScene scene, SwapchainKHR swapchain,
        Extent2D extent, Image[] images, bool[] initialized, int generation, int frame, ImageUsageFlags usage, Format format)
    {
        var sem = new SemaphoreCreateInfo { SType = StructureType.SemaphoreCreateInfo };
        var fenceInfo = new FenceCreateInfo { SType = StructureType.FenceCreateInfo };
        Silk.NET.Vulkan.Semaphore acquired = default, rendered = default;
        Fence acquisition = default, presented = default;
        bool gpuRetired = false;
        bool requiresDrain = false;
        try {
            Check(vk.CreateSemaphore(device, &sem, null, out acquired), "vkCreateSemaphore(acquire)");
            Check(vk.CreateSemaphore(device, &sem, null, out rendered), "vkCreateSemaphore(render)");
            Check(vk.CreateFence(device, &fenceInfo, null, out acquisition), "vkCreateFence(acquisition)");
            Check(vk.CreateFence(device, &fenceInfo, null, out presented), "vkCreateFence(present)");
            uint index = 0;
            var acquiredImage = api.AcquireNextImage(device, swapchain, PresentTimeout, acquired, acquisition, &index);
            requiresDrain = acquiredImage is VkResult.Success or VkResult.SuboptimalKhr;
            if (acquiredImage != VkResult.SuboptimalKhr) Check(acquiredImage, "vkAcquireNextImageKHR");
            var layout = initialized[index] ? ImageLayout.PresentSrcKhr : ImageLayout.Undefined;
            var textureInfo = new SKGraphiteVkTextureInfo {
                SampleCount = 1, Format = (int)format, ImageTiling = (int)ImageTiling.Optimal,
                ImageUsageFlags = (uint)usage, SharingMode = (int)SharingMode.Exclusive, AspectMask = (uint)ImageAspectFlags.ColorBit
            };
            using var texture = SKGraphiteBackendTexture.CreateVulkan(new SKSizeI((int)extent.Width, (int)extent.Height),
                textureInfo, (int)layout, family, images[index].Handle)
                ?? throw new InvalidOperationException("Could not wrap the acquired swapchain image.");
            var colorType = format == Format.B8G8R8A8Unorm ? SKColorType.Bgra8888 : SKColorType.Rgba8888;
            using var target = SKSurface.Create(recorder, texture, colorType)
                ?? throw new InvalidOperationException("Could not create a Graphite surface over the acquired image.");
            scene.Draw(target.Canvas, (int)extent.Width, (int)extent.Height, frame);
            using var marker = new SKPaint { Color = generation == 0 ? new(238, 70, 32) : new(38, 208, 120) };
            target.Canvas.DrawRect(4, 4, 12, 12, marker);
            using var recording = recorder.Snap() ?? throw new InvalidOperationException("Recorder.Snap failed.");
            using var wait = SKGraphiteBackendSemaphore.CreateVulkan(acquired.Handle)
                ?? throw new InvalidOperationException("Could not wrap the acquire semaphore.");
            using var signal = SKGraphiteBackendSemaphore.CreateVulkan(rendered.Handle)
                ?? throw new InvalidOperationException("Could not wrap the render semaphore.");
            using var state = SKGraphiteMutableTextureState.CreateVulkan((int)ImageLayout.PresentSrcKhr, family)
                ?? throw new InvalidOperationException("Could not create the Vulkan final state descriptor.");
            int complete = 0;
            var inserted = context.InsertRecording(recording, new SKGraphiteInsertRecordingOptions {
                TargetSurface = target, TargetTextureState = state, WaitSemaphores = [wait],
                SignalSemaphores = [signal], Finished = result => Volatile.Write(ref complete, result ? 1 : -1)
            });
            if (inserted != SKGraphiteInsertStatus.Success || !context.Submit(new SKGraphiteSubmitInfo { Sync = false }))
                throw new InvalidOperationException($"Graphite could not submit the native frame: {inserted}.");
            initialized[index] = true;
            var presentFence = new SwapchainPresentFenceInfoEXT {
                SType = StructureType.SwapchainPresentFenceInfoExt, SwapchainCount = 1, PFences = &presented
            };
            var present = new PresentInfoKHR {
                SType = StructureType.PresentInfoKhr, PNext = &presentFence, WaitSemaphoreCount = 1,
                PWaitSemaphores = &rendered, SwapchainCount = 1, PSwapchains = &swapchain, PImageIndices = &index
            };
            var queued = api.QueuePresent(queue, &present);
            if (queued != VkResult.SuboptimalKhr) Check(queued, "vkQueuePresentKHR");
            Check(vk.WaitForFences(device, 1, &presented, true, PresentTimeout), "vkWaitForFences(presentation)");
            long started = Stopwatch.GetTimestamp();
            while (Volatile.Read(ref complete) == 0 && Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(5)) {
                context.CheckAsyncWorkCompletion();
                if (Volatile.Read(ref complete) == 0) Thread.Sleep(1);
            }
            if (Volatile.Read(ref complete) != 1)
                throw new InvalidOperationException("Graphite did not report successful graphics retirement.");
            gpuRetired = true;
            if (validationErrors != 0) throw new InvalidOperationException("Vulkan validation reported an error.");
            return index;
        }
        finally {
            // Terminal error cleanup only. Successful frames retire via Graphite completion and present fences.
            if (requiresDrain && !gpuRetired) {
                // Acquire is a WSI signal, even if a recording was rejected before queue submission.
                vk.WaitForFences(device, 1, &acquisition, true, PresentTimeout);
                vk.DeviceWaitIdle(device);
            }
            if (acquisition.Handle != 0) vk.DestroyFence(device, acquisition, null);
            if (presented.Handle != 0) vk.DestroyFence(device, presented, null);
            if (rendered.Handle != 0) vk.DestroySemaphore(device, rendered, null);
            if (acquired.Handle != 0) vk.DestroySemaphore(device, acquired, null);
        }
    }
}
