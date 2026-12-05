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

    internal sealed record PresentedGeneration(uint Width, uint Height, string Format, uint[] AcquiredImages,
        bool FinishedCallbacks, bool PresentFences, bool? ComposedMarker);
    internal sealed record PresentObservation(string Device, uint QueueFamily, string SurfaceStatusAfterClose,
        PresentedGeneration[] Generations, int ValidationErrors);

    internal static PresentObservation RunGraphitePresentation(string platformExtension,
        Func<Vk, Instance, SurfaceKHR> createSurface, int initialGeneration, bool preflight = false,
        Action? show = null, Action? resize = null, Action? close = null, Func<byte, byte, byte, bool>? verifyMarker = null,
        Action<SKGraphiteContext>? offscreen = null)
    {
        using var session = new GraphiteSession(platformExtension, createSurface);
        var observations = new List<PresentedGeneration>();
        string status = "Not exercised";
        if (preflight) {
            var capabilities = session.GetCapabilities();
            Console.WriteLine($"Preflight: {session.DeviceName}, family {session.QueueFamily}, present fences available, usages {capabilities.SupportedUsageFlags}.");
            offscreen?.Invoke(session.Context);
        } else {
            show?.Invoke();
            observations.Add(PresentGeneration(initialGeneration));
            status = "Owned by native host";
            if (resize is not null) {
                resize();
                observations.Add(PresentGeneration(initialGeneration + 1));
                if (observations[0].Width == observations[1].Width)
                    throw new InvalidOperationException("The native resize retained the previous extent.");
                close!();
                var result = session.GetSurfaceStatus();
                if (result != VkResult.ErrorSurfaceLostKhr)
                    throw new InvalidOperationException($"Expected surface loss after closing the HWND, observed {result}.");
                status = result.ToString();
            }
        }
        session.Dispose();
        session.CheckValidation();
        return new(session.DeviceName, session.QueueFamily, status, [.. observations], session.ValidationErrors);

        PresentedGeneration PresentGeneration(int generation)
        {
            session.ReplaceSwapchain();
            var size = session.Extent;
            var indices = new uint[session.ImageCount + 1];
            using var scene = new QualificationScene(32);
            using var marker = new SKPaint { Color = generation == 0 ? new(238, 70, 32) : new(38, 208, 120) };
            for (int i = 0; i < indices.Length; i++) {
                using var frame = session.AcquireFrame();
                scene.Draw(frame.Target.Canvas, (int)size.Width, (int)size.Height, i);
                frame.Target.Canvas.DrawRect(4, 4, 12, 12, marker);
                indices[i] = frame.SubmitAndPresent();
            }
            bool? visible = verifyMarker?.Invoke(marker.Color.Red, marker.Color.Green, marker.Color.Blue);
            if (visible == false) throw new InvalidOperationException($"Composed marker was not visible for generation {generation}.");
            return new(size.Width, size.Height, session.ImageFormat.ToString(), indices, true, true, visible);
        }
    }

    // One UI-thread-owned queue and one borrowed swapchain image at a time. Both the
    // platform smoke fixture and the real framework target use this ownership boundary.
    internal sealed class GraphiteSession : IDisposable
    {
        private readonly Vk vk = new(new SystemLoader());
        private Instance instance;
        private ExtDebugUtils debugApi = null!;
        private DebugUtilsMessengerEXT messenger;
        private PfnDebugUtilsMessengerCallbackEXT callback;
        private KhrSurface surfaceApi = null!;
        private SurfaceKHR surface;
        private PhysicalDevice physical;
        private Device device;
        private Queue queue;
        private uint family, apiVersion;
        private KhrSwapchain swapchainApi = null!;
        private SwapchainKHR swapchain;
        private Format format;
        private Extent2D extent;
        private ImageUsageFlags usage;
        private Image[] images = [];
        private bool[] initialized = [];
        private SKGraphiteImageCache? cache;
        private SKGraphiteRecorder? recorder;
        private SKGraphiteVkBackendContext? backend;
        private int validationErrors;
        private bool disposed;

        internal string DeviceName { get; private set; } = "";
        internal uint QueueFamily => family;
        internal SKGraphiteContext Context { get; private set; } = null!;
        internal Extent2D Extent => extent;
        internal Format ImageFormat => format;
        internal int ImageCount => images.Length;
        internal int ValidationErrors => Volatile.Read(ref validationErrors);

        internal GraphiteSession(string platformExtension, Func<Vk, Instance, SurfaceKHR> createSurface)
        {
            try {
                Initialize(platformExtension, createSurface);
            }
            catch {
                Dispose();
                throw;
            }
        }

        private void Initialize(string platformExtension, Func<Vk, Instance, SurfaceKHR> createSurface)
        {
            // Android's newer format probes require a Vulkan 1.3 application contract.
            apiVersion = OperatingSystem.IsAndroid() ? Vk.Version13 : Vk.Version11;
            string[] extensions = ["VK_KHR_surface", platformExtension, "VK_KHR_get_surface_capabilities2",
                "VK_EXT_surface_maintenance1", "VK_EXT_debug_utils", "VK_EXT_validation_features"];
            var names = SilkMarshal.StringArrayToPtr(extensions);
            var layers = SilkMarshal.StringArrayToPtr(["VK_LAYER_KHRONOS_validation"]);
            var enabled = ValidationFeatureEnableEXT.SynchronizationValidationExt;
            var features = new ValidationFeaturesEXT {
                SType = StructureType.ValidationFeaturesExt, EnabledValidationFeatureCount = 1,
                PEnabledValidationFeatures = &enabled
            };
            callback = new PfnDebugUtilsMessengerCallbackEXT(DebugMessage);
            var debug = new DebugUtilsMessengerCreateInfoEXT {
                SType = StructureType.DebugUtilsMessengerCreateInfoExt, PNext = &features,
                MessageSeverity = DebugUtilsMessageSeverityFlagsEXT.ErrorBitExt | DebugUtilsMessageSeverityFlagsEXT.WarningBitExt,
                MessageType = DebugUtilsMessageTypeFlagsEXT.GeneralBitExt | DebugUtilsMessageTypeFlagsEXT.ValidationBitExt
                    | DebugUtilsMessageTypeFlagsEXT.PerformanceBitExt,
                PfnUserCallback = callback
            };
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


            vk.CurrentInstance = instance;
            if (!vk.TryGetInstanceExtension(instance, out debugApi))
                throw new InvalidOperationException("VK_EXT_debug_utils could not be loaded.");
            debug.PNext = null;
            Check(debugApi.CreateDebugUtilsMessenger(instance, &debug, null, out messenger), "vkCreateDebugUtilsMessengerEXT");
            if (!vk.TryGetInstanceExtension(instance, out surfaceApi))
                throw new InvalidOperationException("VK_KHR_surface could not be loaded.");
            surface = createSurface(vk, instance);
            (physical, family, _) = SelectDevice(vk, instance, surfaceApi, surface);
            vk.GetPhysicalDeviceProperties(physical, out var properties);
            DeviceName = Marshal.PtrToStringUTF8((nint)properties.DeviceName)!;
            if (properties.ApiVersion < apiVersion) throw new InvalidOperationException($"{DeviceName} does not expose the requested Vulkan API version.");
            float priority = 1;
            var queueInfo = new DeviceQueueCreateInfo {
                SType = StructureType.DeviceQueueCreateInfo, QueueCount = 1, QueueFamilyIndex = family, PQueuePriorities = &priority
            };
            var maintenance = new PhysicalDeviceSwapchainMaintenance1FeaturesEXT {
                SType = StructureType.PhysicalDeviceSwapchainMaintenance1FeaturesExt
            };
            var deviceFeatures = new PhysicalDeviceFeatures2 { SType = StructureType.PhysicalDeviceFeatures2, PNext = &maintenance };
            vk.GetPhysicalDeviceFeatures2(physical, &deviceFeatures);
            if (!maintenance.SwapchainMaintenance1)
                throw new InvalidOperationException("Physical device lacks swapchainMaintenance1 present fences.");
            names = SilkMarshal.StringArrayToPtr(["VK_KHR_swapchain", "VK_EXT_swapchain_maintenance1"]);
            try {
                var create = new DeviceCreateInfo {
                    SType = StructureType.DeviceCreateInfo, PNext = &maintenance, PQueueCreateInfos = &queueInfo,
                    QueueCreateInfoCount = 1, EnabledExtensionCount = 2, PpEnabledExtensionNames = (byte**)names
                };
                Check(vk.CreateDevice(physical, &create, null, out device), "vkCreateDevice with present fences");
            }
            finally { SilkMarshal.Free(names); }


            vk.CurrentDevice = device;
            vk.GetDeviceQueue(device, family, 0, out queue);
            if (!vk.TryGetDeviceExtension(instance, device, out swapchainApi))
                throw new InvalidOperationException("VK_KHR_swapchain could not be loaded.");
            backend = new SKGraphiteVkBackendContext {
                VkInstance = instance.Handle, VkPhysicalDevice = physical.Handle, VkDevice = device.Handle,
                VkQueue = queue.Handle, GraphicsQueueIndex = family, MaxApiVersion = apiVersion,
                GetProcedureAddress = Resolve
            };
            Context = SKGraphiteContext.CreateVulkan(backend)
                ?? throw new InvalidOperationException("Could not create an experimental Graphite Vulkan context.");

            nint Resolve(string symbol, nint instanceHandle, nint deviceHandle) => deviceHandle != 0
                ? vk.GetDeviceProcAddr(new Device(deviceHandle), symbol)
                : vk.GetInstanceProcAddr(new Instance(instanceHandle), symbol);
        }

        private uint DebugMessage(DebugUtilsMessageSeverityFlagsEXT severity, DebugUtilsMessageTypeFlagsEXT types,
            DebugUtilsMessengerCallbackDataEXT* data, void* user)
        {
            if ((severity & DebugUtilsMessageSeverityFlagsEXT.ErrorBitExt) != 0) Interlocked.Increment(ref validationErrors);
            Console.Error.WriteLine(Marshal.PtrToStringUTF8((nint)data->PMessage));
            return 0;
        }

        internal void CheckValidation()
        {
            if (ValidationErrors != 0) throw new InvalidOperationException("Vulkan validation reported an error during the probe.");
        }

        internal VkResult GetSurfaceStatus() => surfaceApi.GetPhysicalDeviceSurfaceCapabilities(physical, surface, out _);

        internal SurfaceCapabilitiesKHR GetCapabilities()
        {
            Check(surfaceApi.GetPhysicalDeviceSurfaceCapabilities(physical, surface, out var caps), "vkGetPhysicalDeviceSurfaceCapabilitiesKHR");
            return caps;
        }

        internal void ReplaceSwapchain()
        {
            ReleaseSwapchain();
            Check(surfaceApi.GetPhysicalDeviceSurfaceCapabilities(physical, surface, out var caps), "vkGetPhysicalDeviceSurfaceCapabilitiesKHR");
            uint count = 0;
            Check(surfaceApi.GetPhysicalDeviceSurfaceFormats(physical, surface, &count, null), "vkGetPhysicalDeviceSurfaceFormatsKHR");
            var formats = new SurfaceFormatKHR[count];
            fixed (SurfaceFormatKHR* values = formats)
                Check(surfaceApi.GetPhysicalDeviceSurfaceFormats(physical, surface, &count, values), "vkGetPhysicalDeviceSurfaceFormatsKHR");
            var selected = formats.FirstOrDefault(x => (x.Format is Format.B8G8R8A8Unorm or Format.R8G8B8A8Unorm)
                && x.ColorSpace == ColorSpaceKHR.SpaceSrgbNonlinearKhr);
            if (selected.Format == Format.Undefined) throw new InvalidOperationException("The native surface lacks an RGBA8 or BGRA8 UNORM format.");
            var alpha = caps.SupportedCompositeAlpha.HasFlag(CompositeAlphaFlagsKHR.OpaqueBitKhr)
                ? CompositeAlphaFlagsKHR.OpaqueBitKhr : CompositeAlphaFlagsKHR.InheritBitKhr;
            if ((caps.SupportedCompositeAlpha & alpha) == 0)
                throw new InvalidOperationException("The native surface lacks a supported opaque composition mode.");
            usage = ImageUsageFlags.ColorAttachmentBit | ImageUsageFlags.InputAttachmentBit | ImageUsageFlags.SampledBit;
            if ((caps.SupportedUsageFlags & usage) != usage)
                throw new InvalidOperationException($"Swapchain usages required by Graphite are missing: {caps.SupportedUsageFlags}.");
            extent = caps.CurrentExtent;
            if (extent.Width is 0 or uint.MaxValue || extent.Height is 0 or uint.MaxValue)
                throw new InvalidOperationException("The native surface did not report a usable extent.");
            uint imageCount = caps.MaxImageCount == 0 ? caps.MinImageCount + 1 : Math.Min(caps.MinImageCount + 1, caps.MaxImageCount);
            var create = new SwapchainCreateInfoKHR {
                SType = StructureType.SwapchainCreateInfoKhr, Surface = surface, MinImageCount = imageCount,
                ImageFormat = selected.Format, ImageColorSpace = selected.ColorSpace, ImageExtent = extent, ImageArrayLayers = 1,
                ImageUsage = usage, ImageSharingMode = SharingMode.Exclusive, PreTransform = caps.CurrentTransform,
                CompositeAlpha = alpha, PresentMode = PresentModeKHR.FifoKhr, Clipped = true
            };
            Check(swapchainApi.CreateSwapchain(device, &create, null, out swapchain), "vkCreateSwapchainKHR");
            format = selected.Format;
            count = 0;
            Check(swapchainApi.GetSwapchainImages(device, swapchain, &count, null), "vkGetSwapchainImagesKHR");
            images = new Image[count];
            fixed (Image* values = images)
                Check(swapchainApi.GetSwapchainImages(device, swapchain, &count, values), "vkGetSwapchainImagesKHR");
            initialized = new bool[count];
            cache = new SKGraphiteImageCache();
            recorder = Context.CreateRecorder(32 * 1024 * 1024, cache.FindOrCreate, cache.Dispose)
                ?? throw new InvalidOperationException("Could not create the Graphite recorder.");

        }

        internal Frame AcquireFrame() => new(this);

        internal void ReleaseSwapchain()
        {
            // Each normally submitted frame waits for graphics and presentation independently.
            recorder?.Dispose();
            recorder = null;
            cache?.Dispose();
            cache = null;
            if (swapchain.Handle == 0) return;
            swapchainApi.DestroySwapchain(device, swapchain, null);
            swapchain = default;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            ReleaseSwapchain();
            Context?.Dispose();
            backend?.Dispose();
            swapchainApi?.Dispose();
            if (device.Handle != 0) vk.DestroyDevice(device, null);
            if (surface.Handle != 0) surfaceApi.DestroySurface(instance, surface, null);
            surfaceApi?.Dispose();
            if (messenger.Handle != 0) debugApi.DestroyDebugUtilsMessenger(instance, messenger, null);
            debugApi?.Dispose();
            if (instance.Handle != 0) vk.DestroyInstance(instance, null);
            callback.Dispose();
            vk.Dispose();
        }

        internal sealed class Frame : IDisposable
        {
            private readonly GraphiteSession owner;
            private Silk.NET.Vulkan.Semaphore acquired, rendered;
            private Fence acquisition, presented;
            private SKGraphiteBackendTexture? texture;
            private uint index;
            private bool imageAcquired, mayHaveGpuWork, mayHavePresentWork, retired, disposed;

            internal SKSurface Target { get; private set; } = null!;

            internal Frame(GraphiteSession owner)
            {
                this.owner = owner;
                try {
                    Acquire();
                }
                catch {
                    Dispose();
                    throw;
                }
            }

            private void Acquire()
            {
                var vk = owner.vk;
                var device = owner.device;
                var sem = new SemaphoreCreateInfo { SType = StructureType.SemaphoreCreateInfo };
                var fenceInfo = new FenceCreateInfo { SType = StructureType.FenceCreateInfo };
                Check(vk.CreateSemaphore(device, &sem, null, out acquired), "vkCreateSemaphore(acquire)");
                Check(vk.CreateSemaphore(device, &sem, null, out rendered), "vkCreateSemaphore(render)");
                Check(vk.CreateFence(device, &fenceInfo, null, out acquisition), "vkCreateFence(acquisition)");
                Check(vk.CreateFence(device, &fenceInfo, null, out presented), "vkCreateFence(present)");
                uint acquiredIndex;
                var result = owner.swapchainApi.AcquireNextImage(device, owner.swapchain, PresentTimeout, acquired, acquisition, &acquiredIndex);
                imageAcquired = result is VkResult.Success or VkResult.SuboptimalKhr;
                if (result != VkResult.SuboptimalKhr) Check(result, "vkAcquireNextImageKHR");
                index = acquiredIndex;
                var layout = owner.initialized[index] ? ImageLayout.PresentSrcKhr : ImageLayout.Undefined;
                var textureInfo = new SKGraphiteVkTextureInfo {
                    SampleCount = 1, Format = (int)owner.format, ImageTiling = (int)ImageTiling.Optimal,
                    ImageUsageFlags = (uint)owner.usage, SharingMode = (int)SharingMode.Exclusive, AspectMask = (uint)ImageAspectFlags.ColorBit
                };
                texture = SKGraphiteBackendTexture.CreateVulkan(new SKSizeI((int)owner.extent.Width, (int)owner.extent.Height),
                    textureInfo, (int)layout, owner.family, owner.images[index].Handle)
                    ?? throw new InvalidOperationException("Could not wrap the acquired swapchain image.");
                var colorType = owner.format == Format.B8G8R8A8Unorm ? SKColorType.Bgra8888 : SKColorType.Rgba8888;
                Target = SKSurface.Create(owner.recorder!, texture, colorType)
                    ?? throw new InvalidOperationException("Could not create a Graphite surface over the acquired image.");

            }

            internal uint SubmitAndPresent()
            {
                using var recording = owner.recorder!.Snap() ?? throw new InvalidOperationException("Recorder.Snap failed.");
                using var wait = SKGraphiteBackendSemaphore.CreateVulkan(acquired.Handle)
                    ?? throw new InvalidOperationException("Could not wrap the acquire semaphore.");
                using var signal = SKGraphiteBackendSemaphore.CreateVulkan(rendered.Handle)
                    ?? throw new InvalidOperationException("Could not wrap the render semaphore.");
                using var state = SKGraphiteMutableTextureState.CreateVulkan((int)ImageLayout.PresentSrcKhr, owner.family)
                    ?? throw new InvalidOperationException("Could not create the Vulkan final state descriptor.");
                var renderedHandle = rendered;
                var presentFenceHandle = presented;
                var swapchain = owner.swapchain;
                var imageIndex = index;
                int complete = 0;
                var inserted = owner.Context.InsertRecording(recording, new SKGraphiteInsertRecordingOptions {
                    TargetSurface = Target, TargetTextureState = state, WaitSemaphores = [wait],
                    SignalSemaphores = [signal], Finished = result => Volatile.Write(ref complete, result ? 1 : -1)
                });
                mayHaveGpuWork = true;
                if (inserted != SKGraphiteInsertStatus.Success || !owner.Context.Submit(new SKGraphiteSubmitInfo { Sync = false }))
                    throw new InvalidOperationException($"Graphite could not submit the native frame: {inserted}.");
                owner.initialized[index] = true;
                var presentFence = new SwapchainPresentFenceInfoEXT {
                    SType = StructureType.SwapchainPresentFenceInfoExt, SwapchainCount = 1, PFences = &presentFenceHandle
                };
                var present = new PresentInfoKHR {
                    SType = StructureType.PresentInfoKhr, PNext = &presentFence, WaitSemaphoreCount = 1,
                    PWaitSemaphores = &renderedHandle, SwapchainCount = 1, PSwapchains = &swapchain, PImageIndices = &imageIndex
                };
                var queued = owner.swapchainApi.QueuePresent(owner.queue, &present);
                // A WSI rejection such as surface loss can still enqueue the semaphore wait.
                mayHavePresentWork = queued is not (VkResult.ErrorOutOfHostMemory or VkResult.ErrorOutOfDeviceMemory or VkResult.ErrorDeviceLost);
                if (queued != VkResult.SuboptimalKhr) Check(queued, "vkQueuePresentKHR");
                Check(owner.vk.WaitForFences(owner.device, 1, &presentFenceHandle, true, PresentTimeout), "vkWaitForFences(presentation)");
                long started = Stopwatch.GetTimestamp();
                while (Volatile.Read(ref complete) == 0 && Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(5)) {
                    owner.Context.CheckAsyncWorkCompletion();
                    if (Volatile.Read(ref complete) == 0) Thread.Sleep(1);
                }
                if (Volatile.Read(ref complete) != 1)
                    throw new InvalidOperationException("Graphite did not report successful graphics retirement.");

                retired = true;
                owner.CheckValidation();
                return index;
            }

            public void Dispose()
            {
                if (disposed) return;
                disposed = true;
                var vk = owner.vk;
                var device = owner.device;
                if (imageAcquired && !retired) {
                    // Acquisition is a WSI signal even if the recording never reached the queue.
                    WaitForTerminalFence(acquisition, "acquisition");
                    // Waiting for graphics idle does not prove that the presentation wait has retired.
                    if (mayHavePresentWork) WaitForTerminalFence(presented, "presentation");
                    if (mayHaveGpuWork) RequireTerminalResult(vk.DeviceWaitIdle(device), "graphics");
                }
                Target?.Dispose();
                texture?.Dispose();
                if (imageAcquired && !retired) owner.ReleaseSwapchain();
                if (acquisition.Handle != 0) vk.DestroyFence(device, acquisition, null);
                if (presented.Handle != 0) vk.DestroyFence(device, presented, null);
                if (rendered.Handle != 0) vk.DestroySemaphore(device, rendered, null);
                if (acquired.Handle != 0) vk.DestroySemaphore(device, acquired, null);
            }

            private void WaitForTerminalFence(Fence fence, string scope) =>
                RequireTerminalResult(owner.vk.WaitForFences(owner.device, 1, &fence, true, PresentTimeout), scope);

            private static void RequireTerminalResult(VkResult result, string scope)
            {
                if (result is VkResult.Success or VkResult.ErrorDeviceLost) return;
                // The standalone fixture must stop before freeing unresolved borrowed work.
                Environment.FailFast($"Could not retire Graphite {scope} during terminal cleanup: {result}.");
            }
        }
    }
}
