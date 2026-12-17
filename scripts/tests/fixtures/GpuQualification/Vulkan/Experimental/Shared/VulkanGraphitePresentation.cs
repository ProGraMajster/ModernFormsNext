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
        using var session = new PresentationSession(platformExtension, createSurface);
        var observations = new List<PresentedGeneration>();
        string status = "Not exercised";
        if (preflight) {
            var capabilities = session.GetCapabilities();
            Console.WriteLine($"Preflight: {session.DeviceName}, family {session.QueueFamily}, present fences available, usages {capabilities.SupportedUsageFlags}.");
            offscreen?.Invoke(session.GraphiteContext);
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

    internal sealed record PresentationDevice(Vk Vk, Instance Instance, PhysicalDevice PhysicalDevice, Device Device, Queue Queue,
        uint QueueFamily, uint ApiVersion, string[] InstanceExtensions, string[] DeviceExtensions)
    {
        internal nint Resolve(string symbol, nint instanceHandle, nint deviceHandle) => deviceHandle != 0
            ? Vk.GetDeviceProcAddr(new Device(deviceHandle), symbol)
            : Vk.GetInstanceProcAddr(new Instance(instanceHandle), symbol);
    }

    internal readonly record struct PresentationImageInfo(Image Image, ImageLayout InitialLayout, uint Family,
        Format Format, Extent2D Extent, ImageUsageFlags Usage, ulong AcquireSemaphore, ulong RenderSemaphore);

    internal readonly record struct TrackedImageState(uint Layout, uint QueueFamily);

    internal interface IPresentationBackend : IDisposable
    {
        ImageUsageFlags RequiredUsage { get; }
        void BeginGeneration();
        void EndGeneration();
        IPresentationImage Wrap(PresentationImageInfo info);
    }

    internal interface IPresentationImage : IDisposable
    {
        SKSurface Target { get; }
        TrackedImageState? StartState { get; }
        TrackedImageState? EndState { get; }
        void WaitForAcquire();
        void Submit(bool explicitState);
        bool PollGraphicsCompletion();
    }

    internal enum PresentationStep { Recreate, Acquire, Submit, Present }

    internal interface IQueuedFrame : IDisposable
    {
        bool TryRetire();
    }

    internal sealed class PresentationException(VkResult result, string operation)
        : InvalidOperationException($"{operation}: {result}.")
    {
        internal VkResult Result { get; } = result;

        internal static void Check(VkResult result, string operation)
        {
            if (result != VkResult.Success) throw new PresentationException(result, operation);
        }
    }

    internal sealed class RetirementUnprovenException(VkResult result, string scope)
        : InvalidOperationException($"Vulkan {scope} retirement is unproven: {result}.");

    // One UI-thread-owned queue and one Canvas recorder. The synchronous probes
    // retire each image immediately. The optional target bounds deferred image leases.
    internal sealed class PresentationSession : IDisposable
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
        private IPresentationBackend? backend;
        private int validationErrors;
        private bool disposed;
        private readonly Action<PresentationStep>? beforeOperation;
        private readonly Func<bool>? reportSuboptimal;
        private readonly bool retainUnprovenRetirement;
        private readonly bool useCoreDriverProperties;
        private Frame? unresolvedFrame;
        private readonly Stack<FrameSynchronization> pooledSynchronization = new(2);

        private readonly record struct FrameSynchronization(Silk.NET.Vulkan.Semaphore Acquired,
            Silk.NET.Vulkan.Semaphore Rendered, Fence AcquireFence, Fence GraphicsFence, Fence PresentFence);

        internal int SynchronizationReuses { get; private set; }

        internal bool HasUnresolvedRetirement => unresolvedFrame is not null;
        internal uint DriverVersion { get; private set; }
        internal uint DeviceApiVersion { get; private set; }
        internal uint ContextApiVersion => apiVersion;
        internal string? MaintenanceExtension { get; private set; }

        internal int SwapchainsCreated { get; private set; }
        internal int SwapchainsDestroyed { get; private set; }
        internal string DeviceName { get; private set; } = "";
        internal uint QueueFamily => family;
        internal SKGraphiteContext GraphiteContext => ((GraphitePresenter)backend!).Context;
        internal Extent2D Extent => extent;
        internal Format ImageFormat => format;
        internal int ImageCount => images.Length;
        internal int ValidationErrors => Volatile.Read(ref validationErrors);

        internal PresentationSession(string platformExtension, Func<Vk, Instance, SurfaceKHR> createSurface,
            Func<PresentationDevice, IPresentationBackend>? createBackend = null,
            Action<PresentationStep>? beforeOperation = null, Func<bool>? reportSuboptimal = null,
            bool retainUnprovenRetirement = false, bool useCoreDriverProperties = false)
        {
            this.beforeOperation = beforeOperation;
            this.reportSuboptimal = reportSuboptimal;
            this.retainUnprovenRetirement = retainUnprovenRetirement;
            this.useCoreDriverProperties = useCoreDriverProperties;
            try {
                Initialize(platformExtension, createSurface, createBackend);
            }
            catch {
                Dispose();
                throw;
            }
        }

        private void Initialize(string platformExtension, Func<Vk, Instance, SurfaceKHR> createSurface,
            Func<PresentationDevice, IPresentationBackend>? createBackend)
        {
            // Android's newer format probes require a Vulkan 1.3 application contract.
            uint minimumVersion = OperatingSystem.IsAndroid() ? Vk.Version13 : Vk.Version11;
            apiVersion = minimumVersion;
            // The pinned Graphite ABI has no enabled-extension list. Ask for the
            // core 1.2 driver-properties path where the loader and adapter allow it.
            uint loaderVersion;
            if (useCoreDriverProperties && !OperatingSystem.IsAndroid() &&
                vk.EnumerateInstanceVersion(&loaderVersion) == VkResult.Success && loaderVersion >= Vk.Version12)
                apiVersion = Vk.Version12;
            List<string> instanceExtensions = ["VK_KHR_surface", platformExtension,
                "VK_EXT_debug_utils", "VK_EXT_validation_features"];
            if (vk.IsInstanceExtensionPresent("VK_KHR_get_surface_capabilities2")) {
                instanceExtensions.Add("VK_KHR_get_surface_capabilities2");
                foreach (string extension in new[] { "VK_KHR_surface_maintenance1", "VK_EXT_surface_maintenance1" })
                    if (vk.IsInstanceExtensionPresent(extension)) instanceExtensions.Add(extension);
            }
            string[] extensions = instanceExtensions.ToArray();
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
            var available = new Dictionary<PhysicalDevice, string>();
            (physical, family, _) = SelectDevice(vk, instance, surfaceApi, surface, (adapter, version) =>
            {
                if (version < minimumVersion) return false;
                string? extension = SelectMaintenance1(instanceExtensions, GetDeviceExtensionNames(vk, adapter), feature: true);
                if (extension is null) return false;
                // The promoted KHR feature structure aliases EXT and both activate the same present fence.
                var candidate = new PhysicalDeviceSwapchainMaintenance1FeaturesEXT {
                    SType = StructureType.PhysicalDeviceSwapchainMaintenance1FeaturesExt
                };
                var query = new PhysicalDeviceFeatures2 { SType = StructureType.PhysicalDeviceFeatures2, PNext = &candidate };
                vk.GetPhysicalDeviceFeatures2(adapter, &query);
                if (!candidate.SwapchainMaintenance1) return false;
                available.Add(adapter, extension);
                return true;
            });
            MaintenanceExtension = available[physical];
            vk.GetPhysicalDeviceProperties(physical, out var properties);
            DeviceName = Marshal.PtrToStringUTF8((nint)properties.DeviceName)!;
            DriverVersion = properties.DriverVersion;
            DeviceApiVersion = properties.ApiVersion;
            apiVersion = Math.Min(apiVersion, properties.ApiVersion);
            float priority = 1;
            var queueInfo = new DeviceQueueCreateInfo {
                SType = StructureType.DeviceQueueCreateInfo, QueueCount = 1, QueueFamilyIndex = family, PQueuePriorities = &priority
            };
            var maintenance = new PhysicalDeviceSwapchainMaintenance1FeaturesEXT {
                SType = StructureType.PhysicalDeviceSwapchainMaintenance1FeaturesExt, SwapchainMaintenance1 = true
            };
            string[] deviceExtensions = ["VK_KHR_swapchain", MaintenanceExtension];
            names = SilkMarshal.StringArrayToPtr(deviceExtensions);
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
            var presentationDevice = new PresentationDevice(vk, instance, physical, device, queue,
                family, apiVersion, extensions, deviceExtensions);
            backend = createBackend is null ? new GraphitePresenter(presentationDevice) : createBackend(presentationDevice);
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

        internal void ReplaceSwapchain(Extent2D? requested = null)
        {
            beforeOperation?.Invoke(PresentationStep.Recreate);
            ReleaseSwapchain();
            PresentationException.Check(surfaceApi.GetPhysicalDeviceSurfaceCapabilities(physical, surface, out var caps), "vkGetPhysicalDeviceSurfaceCapabilitiesKHR");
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
            usage = backend!.RequiredUsage;
            if ((caps.SupportedUsageFlags & usage) != usage)
                throw new InvalidOperationException($"Required swapchain image usages are missing: {caps.SupportedUsageFlags}.");
            extent = caps.CurrentExtent;
            if (extent.Width == uint.MaxValue && extent.Height == uint.MaxValue && requested is { } drawable)
                extent = new(Math.Clamp(drawable.Width, caps.MinImageExtent.Width, caps.MaxImageExtent.Width),
                    Math.Clamp(drawable.Height, caps.MinImageExtent.Height, caps.MaxImageExtent.Height));
            if (extent.Width is 0 or uint.MaxValue || extent.Height is 0 or uint.MaxValue)
                throw new InvalidOperationException("The native surface did not report a usable extent.");
            uint imageCount = caps.MaxImageCount == 0 ? caps.MinImageCount + 1 : Math.Min(caps.MinImageCount + 1, caps.MaxImageCount);
            var create = new SwapchainCreateInfoKHR {
                SType = StructureType.SwapchainCreateInfoKhr, Surface = surface, MinImageCount = imageCount,
                ImageFormat = selected.Format, ImageColorSpace = selected.ColorSpace, ImageExtent = extent, ImageArrayLayers = 1,
                ImageUsage = usage, ImageSharingMode = SharingMode.Exclusive, PreTransform = caps.CurrentTransform,
                CompositeAlpha = alpha, PresentMode = PresentModeKHR.FifoKhr, Clipped = true
            };
            PresentationException.Check(swapchainApi.CreateSwapchain(device, &create, null, out swapchain), "vkCreateSwapchainKHR");
            SwapchainsCreated++;
            format = selected.Format;
            count = 0;
            Check(swapchainApi.GetSwapchainImages(device, swapchain, &count, null), "vkGetSwapchainImagesKHR");
            images = new Image[count];
            fixed (Image* values = images)
                Check(swapchainApi.GetSwapchainImages(device, swapchain, &count, values), "vkGetSwapchainImagesKHR");
            initialized = new bool[count];
            backend!.BeginGeneration();
        }

        internal Frame AcquireFrame() => !HasUnresolvedRetirement
            ? new(this, PresentTimeout, pooled: false) : throw new InvalidOperationException("The Vulkan session owns unresolved work.");

        internal Frame? TryAcquireFrame()
        {
            if (HasUnresolvedRetirement) throw new InvalidOperationException("The Vulkan session owns unresolved work.");
            var frame = new Frame(this, timeout: 0, pooled: true);
            if (frame.HasImage) return frame;
            frame.Dispose();
            return null;
        }

        private void DestroySynchronization(FrameSynchronization sync)
        {
            if (sync.AcquireFence.Handle != 0) vk.DestroyFence(device, sync.AcquireFence, null);
            if (sync.GraphicsFence.Handle != 0) vk.DestroyFence(device, sync.GraphicsFence, null);
            if (sync.PresentFence.Handle != 0) vk.DestroyFence(device, sync.PresentFence, null);
            if (sync.Rendered.Handle != 0) vk.DestroySemaphore(device, sync.Rendered, null);
            if (sync.Acquired.Handle != 0) vk.DestroySemaphore(device, sync.Acquired, null);
        }

        internal void ReleaseSwapchain()
        {
            // The caller establishes the graphics and presentation proofs for
            // all accepted leases before releasing this generation.
            backend?.EndGeneration();
            if (swapchain.Handle == 0) return;
            swapchainApi.DestroySwapchain(device, swapchain, null);
            swapchain = default;
            SwapchainsDestroyed++;
        }

        public void Dispose()
        {
            if (disposed || HasUnresolvedRetirement) return;
            disposed = true;
            ReleaseSwapchain();
            backend?.Dispose();
            while (pooledSynchronization.TryPop(out var sync)) DestroySynchronization(sync);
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

        internal sealed class Frame : IQueuedFrame
        {
            private readonly PresentationSession owner;
            private readonly bool pooled;
            private Silk.NET.Vulkan.Semaphore acquired, rendered;
            private Fence acquisition, graphics, presented;
            private IPresentationImage? image;
            private uint index;
            private bool imageAcquired, acquireUnavailable, mayHaveGpuWork, graphicsFenceQueued, graphicsRetired;
            private bool mayHavePresentWork, presentAccepted, retired, discard, disposed;

            internal bool Suboptimal { get; private set; }
            internal bool HasImage => imageAcquired;

            internal SKSurface Target => image!.Target;
            internal TrackedImageState? StartState => image!.StartState;
            internal TrackedImageState? EndState => image!.EndState;

            internal Frame(PresentationSession owner, ulong timeout, bool pooled)
            {
                this.owner = owner;
                this.pooled = pooled;
                try {
                    Acquire(timeout);
                }
                catch {
                    Dispose();
                    throw;
                }
            }

            private void Acquire(ulong timeout)
            {
                var vk = owner.vk;
                var device = owner.device;
                RentSynchronization();
                owner.beforeOperation?.Invoke(PresentationStep.Acquire);
                uint acquiredIndex;
                var result = owner.swapchainApi.AcquireNextImage(device, owner.swapchain, timeout, acquired, acquisition, &acquiredIndex);
                acquireUnavailable = result is VkResult.NotReady or VkResult.Timeout;
                if (pooled && acquireUnavailable) return;
                imageAcquired = result is VkResult.Success or VkResult.SuboptimalKhr;
                Suboptimal = result == VkResult.SuboptimalKhr;
                if (!Suboptimal) PresentationException.Check(result, "vkAcquireNextImageKHR");
                index = acquiredIndex;
                var layout = owner.initialized[index] ? ImageLayout.PresentSrcKhr : ImageLayout.Undefined;
                image = owner.backend!.Wrap(new(owner.images[index], layout, owner.family, owner.format,
                    owner.extent, owner.usage, acquired.Handle, rendered.Handle));
                // Ganesh accepts the borrowed acquire dependency before the canvas records any draw.
                image.WaitForAcquire();
            }

            private void RentSynchronization()
            {
                var vk = owner.vk;
                var device = owner.device;
                if (pooled && owner.pooledSynchronization.TryPop(out var sync))
                {
                    (acquired, rendered, acquisition, graphics, presented) = sync;
                    var fences = stackalloc Fence[3] { acquisition, graphics, presented };
                    PresentationException.Check(vk.ResetFences(device, 3, fences), "vkResetFences(retired slot)");
                    owner.SynchronizationReuses++;
                    return;
                }
                var sem = new SemaphoreCreateInfo { SType = StructureType.SemaphoreCreateInfo };
                var fenceInfo = new FenceCreateInfo { SType = StructureType.FenceCreateInfo };
                Check(vk.CreateSemaphore(device, &sem, null, out acquired), "vkCreateSemaphore(acquire)");
                Check(vk.CreateSemaphore(device, &sem, null, out rendered), "vkCreateSemaphore(render)");
                Check(vk.CreateFence(device, &fenceInfo, null, out acquisition), "vkCreateFence(acquisition)");
                Check(vk.CreateFence(device, &fenceInfo, null, out graphics), "vkCreateFence(graphics)");
                Check(vk.CreateFence(device, &fenceInfo, null, out presented), "vkCreateFence(present)");
            }

            internal uint SubmitAndPresent(bool explicitState = false)
            {
                uint imageIndex = QueuePresent(explicitState);
                var presentFence = presented;
                PresentationException.Check(owner.vk.WaitForFences(owner.device, 1, &presentFence, true, PresentTimeout),
                    "vkWaitForFences(presentation)");
                RetireGraphics();
                CompleteRetirement();
                return imageIndex;
            }

            internal uint QueuePresent(bool explicitState)
            {
                SubmitGraphics(explicitState);
                var renderedHandle = rendered;
                var presentFenceHandle = presented;
                var swapchain = owner.swapchain;
                var imageIndex = index;
                owner.initialized[index] = true;
                var presentFence = new SwapchainPresentFenceInfoEXT {
                    SType = StructureType.SwapchainPresentFenceInfoExt, SwapchainCount = 1, PFences = &presentFenceHandle
                };
                var present = new PresentInfoKHR {
                    SType = StructureType.PresentInfoKhr, PNext = &presentFence, WaitSemaphoreCount = 1,
                    PWaitSemaphores = &renderedHandle, SwapchainCount = 1, PSwapchains = &swapchain, PImageIndices = &imageIndex
                };
                owner.beforeOperation?.Invoke(PresentationStep.Present);
                var queued = owner.swapchainApi.QueuePresent(owner.queue, &present);
                // A WSI rejection such as surface loss can still enqueue the semaphore wait.
                mayHavePresentWork = queued is not (VkResult.ErrorOutOfHostMemory or VkResult.ErrorOutOfDeviceMemory or VkResult.ErrorDeviceLost);
                Suboptimal |= queued == VkResult.SuboptimalKhr;
                if (queued != VkResult.SuboptimalKhr) PresentationException.Check(queued, "vkQueuePresentKHR");
                presentAccepted = true;
                return index;
            }

            internal void QueueWithoutPresent() => SubmitGraphics(explicitState: true);

            public bool TryRetire()
            {
                if (retired) return true;
                if (!graphicsRetired) {
                    if (!FenceSignaled(acquisition, "acquisition") || !FenceSignaled(graphics, "graphics") ||
                        !image!.PollGraphicsCompletion()) return false;
                    graphicsRetired = true;
                }
                if (mayHavePresentWork && !FenceSignaled(presented, "presentation")) return false;
                CompleteRetirement();
                return true;
            }

            private bool FenceSignaled(Fence fence, string scope)
            {
                var result = owner.vk.GetFenceStatus(owner.device, fence);
                if (result == VkResult.NotReady) return false;
                if (result != VkResult.Success) throw new PresentationException(result, $"vkGetFenceStatus({scope})");
                return true;
            }

            private void CompleteRetirement()
            {
                retired = true;
                if (presentAccepted) Suboptimal |= owner.reportSuboptimal?.Invoke() == true;
                owner.CheckValidation();
            }

            internal void SubmitAndRetireWithoutPresent()
            {
                SubmitGraphics(explicitState: true);
                RetireGraphics();
                discard = true;
                retired = true;
                owner.CheckValidation();
            }

            private void SubmitGraphics(bool explicitState)
            {
                mayHaveGpuWork = true;
                image!.Submit(explicitState);
                var submit = new SubmitInfo { SType = StructureType.SubmitInfo };
                // The fence names this queue's already accepted Ganesh/Graphite work. Presentation has its own fence.
                PresentationException.Check(owner.vk.QueueSubmit(owner.queue, 1, &submit, graphics), "vkQueueSubmit(graphics fence)");
                graphicsFenceQueued = true;
            }

            private void RetireGraphics()
            {
                var graphicsFenceHandle = graphics;
                PresentationException.Check(owner.vk.WaitForFences(owner.device, 1, &graphicsFenceHandle, true, PresentTimeout), "vkWaitForFences(graphics)");
                long started = Stopwatch.GetTimestamp();
                while (!image!.PollGraphicsCompletion()) {
                    if (Stopwatch.GetElapsedTime(started) >= TimeSpan.FromSeconds(5))
                        throw new InvalidOperationException("The renderer did not confirm graphics retirement.");
                    Thread.Sleep(1);
                }
                graphicsRetired = true;
            }

            public void Dispose()
            {
                if (disposed) return;
                disposed = true;
                var vk = owner.vk;
                var device = owner.device;
                if (imageAcquired && !retired && pooled) {
                    // With another queued lease the session cannot discard the
                    // engine context to resolve a failed recording. Retain the
                    // entire ownership boundary and stop accepting new frames.
                    owner.unresolvedFrame ??= this;
                    throw new RetirementUnprovenException(VkResult.Timeout, "queued frame");
                }
                if (imageAcquired && !retired) {
                    // Acquisition is a WSI signal even if the recording never reached the queue.
                    WaitForTerminalFence(acquisition, "acquisition");
                    // Waiting for graphics idle does not prove that the presentation wait has retired.
                    if (mayHavePresentWork) WaitForTerminalFence(presented, "presentation");
                    if (graphicsFenceQueued) WaitForTerminalFence(graphics, "graphics");
                    else if (mayHaveGpuWork)
                    {
                        if (owner.retainUnprovenRetirement)
                        {
                            // Even when Skia could have partially submitted work, a new
                            // same-queue fence can establish graphics retirement without idle.
                            var submit = new SubmitInfo { SType = StructureType.SubmitInfo };
                            var result = vk.QueueSubmit(owner.queue, 1, &submit, graphics);
                            RequireTerminalResult(result, "graphics fence submission");
                            if (result == VkResult.Success) WaitForTerminalFence(graphics, "graphics");
                        }
                        else RequireTerminalResult(vk.DeviceWaitIdle(device), "graphics");
                    }
                }
                image?.Dispose();
                if (imageAcquired && !retired) {
                    // Destroy any native recording that can still reference the borrowed handles
                    // before returning them to Vulkan. An aborted session is never reused.
                    owner.backend?.Dispose();
                    owner.backend = null;
                    owner.ReleaseSwapchain();
                } else if (discard) {
                    owner.ReleaseSwapchain();
                }
                var sync = new FrameSynchronization(acquired, rendered, acquisition, graphics, presented);
                // A stale graphics-only frame may leave rendered signaled.
                // Recycle only when presentation consumed it, or acquire never signaled.
                if (pooled && (retired && presentAccepted || acquireUnavailable)) owner.pooledSynchronization.Push(sync);
                else owner.DestroySynchronization(sync);
            }

            private void WaitForTerminalFence(Fence fence, string scope) =>
                RequireTerminalResult(owner.vk.WaitForFences(owner.device, 1, &fence, true, PresentTimeout), scope);

            private void RequireTerminalResult(VkResult result, string scope)
            {
                if (result is VkResult.Success or VkResult.ErrorDeviceLost) return;
                if (owner.retainUnprovenRetirement)
                {
                    // The host can deactivate the renderer, but it must retain the
                    // session, surface and borrowed handles until retirement is proven.
                    owner.unresolvedFrame = this;
                    throw new RetirementUnprovenException(result, scope);
                }
                // Standalone probes have no host to transfer unresolved work to.
                Environment.FailFast($"Could not retire Vulkan {scope} during terminal cleanup: {result}.");
            }
        }
    }

    internal static string? SelectMaintenance1(IReadOnlyCollection<string> instanceExtensions,
        IReadOnlyCollection<string> deviceExtensions, bool feature)
    {
        if (!feature || !instanceExtensions.Contains("VK_KHR_get_surface_capabilities2") ||
            !deviceExtensions.Contains("VK_KHR_swapchain"))
            return null;
        if (instanceExtensions.Contains("VK_KHR_surface_maintenance1") &&
            deviceExtensions.Contains("VK_KHR_swapchain_maintenance1"))
            return "VK_KHR_swapchain_maintenance1";
        if (instanceExtensions.Contains("VK_EXT_surface_maintenance1") &&
            deviceExtensions.Contains("VK_EXT_swapchain_maintenance1"))
            return "VK_EXT_swapchain_maintenance1";
        return null;
    }

    private static HashSet<string> GetDeviceExtensionNames(Vk vk, PhysicalDevice device)
    {
        uint count = 0;
        Check(vk.EnumerateDeviceExtensionProperties(device, (byte*)null, &count, null), "vkEnumerateDeviceExtensionProperties");
        var properties = new ExtensionProperties[count];
        var names = new HashSet<string>(StringComparer.Ordinal);
        fixed (ExtensionProperties* values = properties) {
            Check(vk.EnumerateDeviceExtensionProperties(device, (byte*)null, &count, values), "vkEnumerateDeviceExtensionProperties");
            for (int i = 0; i < count; i++) names.Add(Marshal.PtrToStringUTF8((nint)values[i].ExtensionName)!);
        }
        return names;
    }

    internal sealed record GraphiteCacheReceipt(int Hits, int Misses, int Evictions, int PeakEntries,
        int EntriesBeforeDispose, int EntriesAfterDispose);

    internal static IPresentationBackend CreateGraphitePresenter(PresentationDevice device, Action? beforeSubmit = null,
        Action<GraphiteCacheReceipt>? reportCache = null)
        => new GraphitePresenter(device, beforeSubmit, reportCache);

    private sealed class GraphitePresenter : IPresentationBackend
    {
        private readonly SKGraphiteVkBackendContext backend;
        private SKGraphiteImageCache? cache;
        private SKGraphiteRecorder? recorder;

        private readonly Action? beforeSubmit;
        private readonly Action<GraphiteCacheReceipt>? reportCache;

        internal GraphitePresenter(PresentationDevice device, Action? beforeSubmit = null,
            Action<GraphiteCacheReceipt>? reportCache = null)
        {
            this.beforeSubmit = beforeSubmit;
            this.reportCache = reportCache;
            backend = new SKGraphiteVkBackendContext {
                VkInstance = device.Instance.Handle, VkPhysicalDevice = device.PhysicalDevice.Handle,
                VkDevice = device.Device.Handle, VkQueue = device.Queue.Handle, GraphicsQueueIndex = device.QueueFamily,
                MaxApiVersion = device.ApiVersion, GetProcedureAddress = device.Resolve
            };
            try {
                Context = SKGraphiteContext.CreateVulkan(backend)
                    ?? throw new InvalidOperationException("Could not create an experimental Graphite Vulkan context.");
            }
            catch {
                backend.Dispose();
                throw;
            }
        }

        internal SKGraphiteContext Context { get; }
        public ImageUsageFlags RequiredUsage => ImageUsageFlags.ColorAttachmentBit | ImageUsageFlags.InputAttachmentBit | ImageUsageFlags.SampledBit;

        public void BeginGeneration()
        {
            cache = new SKGraphiteImageCache();
            if (reportCache is { } report) {
                var probe = new GraphiteCacheProbe(cache, report);
                recorder = Context.CreateRecorder(32 * 1024 * 1024, probe.FindOrCreate, probe.Dispose);
            } else {
                recorder = Context.CreateRecorder(32 * 1024 * 1024, cache.FindOrCreate, cache.Dispose);
            }
            if (recorder is null)
                throw new InvalidOperationException("Could not create the Graphite recorder.");
        }

        public void EndGeneration()
        {
            recorder?.Dispose();
            recorder = null;
            cache?.Dispose();
            cache = null;
        }

        public IPresentationImage Wrap(PresentationImageInfo info) => new GraphiteImage(this, info);

        public void Dispose()
        {
            EndGeneration();
            Context.Dispose();
            backend.Dispose();
        }

        // The pinned experimental binding does not expose cache metrics. Read
        // its actual entries on the owning thread in the explicit soak only.
        // Leave the provider, eviction policy and ordinary render path alone.
        private sealed class GraphiteCacheProbe(SKGraphiteImageCache provider, Action<GraphiteCacheReceipt> report)
        {
            private readonly System.Collections.IDictionary entries =
                typeof(SKGraphiteImageCache).GetField("cache",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    ?.GetValue(provider) as System.Collections.IDictionary
                    ?? throw new InvalidOperationException("The pinned Graphite provider no longer exposes the expected cache storage.");
            private int hits, misses, evictions, peakEntries;

            internal SKImage FindOrCreate(SKGraphiteRecorder recorder, SKImage image, bool mipmapped)
            {
                var key = (image.UniqueId, mipmapped);
                bool hit = entries.Contains(key);
                int before = entries.Count;
                var result = provider.FindOrCreate(recorder, image, mipmapped);
                if (hit) hits++;
                else {
                    misses++;
                    if (result is not null && entries.Contains(key))
                        evictions += Math.Max(0, before + 1 - entries.Count);
                }
                peakEntries = Math.Max(peakEntries, entries.Count);
                // The pinned delegate accepts the provider's empty image as a null native handle.
                return result!;
            }

            internal void Dispose()
            {
                int before = entries.Count;
                provider.Dispose();
                report(new(hits, misses, evictions, peakEntries, before, entries.Count));
            }
        }

        private sealed class GraphiteImage : IPresentationImage
        {
            private readonly GraphitePresenter owner;
            private readonly PresentationImageInfo info;
            private readonly SKGraphiteBackendTexture texture;
            private int complete;

            internal GraphiteImage(GraphitePresenter owner, PresentationImageInfo info)
            {
                this.owner = owner;
                this.info = info;
                var textureInfo = new SKGraphiteVkTextureInfo {
                    SampleCount = 1, Format = (int)info.Format, ImageTiling = (int)ImageTiling.Optimal,
                    ImageUsageFlags = (uint)info.Usage, SharingMode = (int)SharingMode.Exclusive, AspectMask = (uint)ImageAspectFlags.ColorBit
                };
                texture = SKGraphiteBackendTexture.CreateVulkan(new SKSizeI((int)info.Extent.Width, (int)info.Extent.Height),
                    textureInfo, (int)info.InitialLayout, info.Family, info.Image.Handle)
                    ?? throw new InvalidOperationException("Could not wrap the acquired swapchain image.");
                var colorType = info.Format == Format.B8G8R8A8Unorm ? SKColorType.Bgra8888 : SKColorType.Rgba8888;
                try {
                    Target = SKSurface.Create(owner.recorder!, texture, colorType)
                        ?? throw new InvalidOperationException("Could not create a Graphite surface over the acquired image.");
                }
                catch {
                    texture.Dispose();
                    throw;
                }
            }

            public SKSurface Target { get; }
            public TrackedImageState? StartState => null;
            public TrackedImageState? EndState => null;
            public void WaitForAcquire() { } // Graphite attaches the dependency when inserting the finished recording.

            public void Submit(bool explicitState)
            {
                owner.beforeSubmit?.Invoke();
                using var recording = owner.recorder!.Snap() ?? throw new InvalidOperationException("Recorder.Snap failed.");
                using var wait = SKGraphiteBackendSemaphore.CreateVulkan(info.AcquireSemaphore)
                    ?? throw new InvalidOperationException("Could not wrap the acquire semaphore.");
                using var signal = SKGraphiteBackendSemaphore.CreateVulkan(info.RenderSemaphore)
                    ?? throw new InvalidOperationException("Could not wrap the render semaphore.");
                using var state = SKGraphiteMutableTextureState.CreateVulkan((int)ImageLayout.PresentSrcKhr, info.Family)
                    ?? throw new InvalidOperationException("Could not create the Vulkan final state descriptor.");
                var inserted = owner.Context.InsertRecording(recording, new SKGraphiteInsertRecordingOptions {
                    TargetSurface = Target, TargetTextureState = state, WaitSemaphores = [wait],
                    SignalSemaphores = [signal], Finished = result => Volatile.Write(ref complete, result ? 1 : -1)
                });
                if (inserted != SKGraphiteInsertStatus.Success || !owner.Context.Submit(new SKGraphiteSubmitInfo { Sync = false }))
                    throw new InvalidOperationException($"Graphite could not submit the native frame: {inserted}.");
            }

            public bool PollGraphicsCompletion()
            {
                owner.Context.CheckAsyncWorkCompletion();
                int result = Volatile.Read(ref complete);
                if (result < 0) throw new InvalidOperationException("Graphite reported failed graphics retirement.");
                return result == 1;
            }

            public void Dispose()
            {
                Target.Dispose();
                texture.Dispose();
            }
        }
    }
}
