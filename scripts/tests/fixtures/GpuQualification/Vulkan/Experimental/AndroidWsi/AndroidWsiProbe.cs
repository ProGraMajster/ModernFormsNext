using System.Text.Json;
using Silk.NET.Vulkan;
using Result = Silk.NET.Vulkan.Result;
using Semaphore = Silk.NET.Vulkan.Semaphore;

namespace ModernFormsNext.GpuQualification;

internal sealed unsafe partial class AndroidWsiProbe
{
    private enum Phase { Idle, Acquiring, Submitted }
    private sealed class ImageSlot(Image image)
    {
        internal readonly Image Image = image;
        internal Semaphore Rendered;
        internal long PendingPresent;
        internal bool Initialized;
    }

    private sealed class Generation(int number, int requestedWidth, int requestedHeight)
    {
        internal readonly int Number = number;
        internal readonly int RequestedWidth = requestedWidth, RequestedHeight = requestedHeight;
        internal SwapchainKHR Chain;
        internal Extent2D Extent;
        internal ImageSlot[] Images = [];
        internal long FirstPresent;
    }

    private CommandPool commandPool;
    private CommandBuffer command;
    private Semaphore acquired;
    private Fence acquireFence, graphicsFence, presentFence;
    private Generation? active, previous;
    private Phase phase;
    private uint index;
    private int generations, destroyed, reacquired, graphicsProofs, presentProofs, peakGenerations;
    private bool waitingForPresentFence, invalidated, unsafeSubmission, disposed;
    private long stalledSince = System.Diagnostics.Stopwatch.GetTimestamp();
    private long retainedSince;
    private int outOfDateAttempts;

    internal int Presents { get; private set; }
    internal int RecreatedAndRetired { get; private set; }
    internal bool IsSettled => phase == Phase.Idle;

    internal AndroidWsiProbe(nint window, bool maintenance)
    {
        try {
            Initialize(window, maintenance);
            var pool = new CommandPoolCreateInfo {
                SType = StructureType.CommandPoolCreateInfo, QueueFamilyIndex = family,
                Flags = CommandPoolCreateFlags.ResetCommandBufferBit
            };
            Check(vk.CreateCommandPool(device, &pool, null, out commandPool), "vkCreateCommandPool");
            var buffer = new CommandBufferAllocateInfo {
                SType = StructureType.CommandBufferAllocateInfo, CommandPool = commandPool,
                Level = CommandBufferLevel.Primary, CommandBufferCount = 1
            };
            Check(vk.AllocateCommandBuffers(device, &buffer, out command), "vkAllocateCommandBuffers");
            var semaphore = new SemaphoreCreateInfo { SType = StructureType.SemaphoreCreateInfo };
            var fence = new FenceCreateInfo { SType = StructureType.FenceCreateInfo };
            Check(vk.CreateSemaphore(device, &semaphore, null, out acquired), "vkCreateSemaphore(acquire)");
            Check(vk.CreateFence(device, &fence, null, out acquireFence), "vkCreateFence(acquire)");
            Check(vk.CreateFence(device, &fence, null, out graphicsFence), "vkCreateFence(graphics)");
            if (maintenanceExtension is not null)
                Check(vk.CreateFence(device, &fence, null, out presentFence), "vkCreateFence(present)");
        }
        catch {
            DisposeProven();
            throw;
        }
    }

    internal void Step(int width, int height)
    {
        if (validationErrors != 0) throw new InvalidOperationException("Vulkan validation reported errors.");
        if (previous is not null && System.Diagnostics.Stopwatch.GetElapsedTime(retainedSince) >= TimeSpan.FromSeconds(2))
            throw new InvalidOperationException("The successor did not prove retirement of the previous swapchain within two seconds.");
        if (phase == Phase.Submitted) {
            if (!ConfirmSubmission()) { CheckDeadline(); return; }
            phase = Phase.Idle;
            Progress();
            return;
        }
        if (phase == Phase.Acquiring) {
            if (!IsSignaled(acquireFence)) { CheckDeadline(); return; }
            var generation = active!;
            var image = generation.Images[index];
            if (image.PendingPresent != 0) {
                // Acquisition of this index and the completed acquire signal prove the
                // previous same-image presentation stopped using its binary semaphore.
                long proof = image.PendingPresent;
                image.PendingPresent = 0;
                reacquired++;
                if (previous is { } old && proof == generation.FirstPresent) {
                    DestroyGeneration(old);
                    previous = null;
                    RecreatedAndRetired++;
                    Log("successor-proof", new { OldGeneration = old.Number, NewGeneration = generation.Number, proof });
                }
            }

            // A resize can arrive during an asynchronous acquire. Consume the acquire
            // signal without touching the old native image before replacing its chain.
            // If one old generation is still held, acquire and present on the active
            // generation until its first present is proven. Stop if WSI rejects it.
            bool discard = previous is null && ExtentChanged(generation, width, height);
            Submit(generation, image, discard);
            Progress();
            return;
        }
        if (width <= 0 || height <= 0) return;
        if (active is null || (previous is null && (invalidated || ExtentChanged(active, width, height)))) {
            Replace(width, height);
            invalidated = false;
            Progress();
        }

        Reset(acquireFence);
        uint acquiredIndex;
        var acquire = swapchains!.AcquireNextImage(device, active!.Chain, 0, acquired, acquireFence, &acquiredIndex);
        if (acquire is Result.NotReady or Result.Timeout) { CheckDeadline(); return; }
        if (acquire == Result.ErrorOutOfDateKhr && previous is null && outOfDateAttempts++ == 0)
        {
            invalidated = true;
            return;
        }
        if (acquire is not (Result.Success or Result.SuboptimalKhr)) Check(acquire, "vkAcquireNextImageKHR");
        index = acquiredIndex;
        phase = Phase.Acquiring;
        Progress();
    }

    private static bool ExtentChanged(Generation gen, int width, int height) =>
        gen.RequestedWidth != width || gen.RequestedHeight != height;

    private void Replace(int width, int height)
    {
        var old = active;
        var next = new Generation(++generations, width, height);
        try {
            Check(surfaceApi!.GetPhysicalDeviceSurfaceCapabilities(physical, surface, out var caps), "vkGetPhysicalDeviceSurfaceCapabilitiesKHR");
            if (!caps.SupportedUsageFlags.HasFlag(ImageUsageFlags.TransferDstBit))
                throw new InvalidOperationException("The selected Android surface does not support transfer-destination swapchain images.");
            uint count = 0;
            Check(surfaceApi.GetPhysicalDeviceSurfaceFormats(physical, surface, &count, null), "vkGetPhysicalDeviceSurfaceFormatsKHR(count)");
            var formats = new SurfaceFormatKHR[count];
            fixed (SurfaceFormatKHR* values = formats)
                Check(surfaceApi.GetPhysicalDeviceSurfaceFormats(physical, surface, &count, values), "vkGetPhysicalDeviceSurfaceFormatsKHR");
            var format = formats.FirstOrDefault(x => x.Format is Format.R8G8B8A8Unorm or Format.B8G8R8A8Unorm
                or Format.R8G8B8A8Srgb or Format.B8G8R8A8Srgb);
            if (format.Format == Format.Undefined) throw new InvalidOperationException("No Android RGBA8/BGRA8 surface format was enumerated.");
            next.Extent = caps.CurrentExtent;
            if (next.Extent.Width == uint.MaxValue)
                next.Extent = new(Math.Clamp((uint)width, caps.MinImageExtent.Width, caps.MaxImageExtent.Width),
                    Math.Clamp((uint)height, caps.MinImageExtent.Height, caps.MaxImageExtent.Height));
            if (next.Extent.Width == 0 || next.Extent.Height == 0)
                throw new InvalidOperationException("The Android surface became unavailable before creation.");
            uint imageCount = caps.MaxImageCount == 0 ? caps.MinImageCount + 1 : Math.Min(caps.MinImageCount + 1, caps.MaxImageCount);
            var alpha = new[] { CompositeAlphaFlagsKHR.OpaqueBitKhr, CompositeAlphaFlagsKHR.InheritBitKhr,
                CompositeAlphaFlagsKHR.PreMultipliedBitKhr, CompositeAlphaFlagsKHR.PostMultipliedBitKhr }
                .First(x => caps.SupportedCompositeAlpha.HasFlag(x));
            var create = new SwapchainCreateInfoKHR {
                SType = StructureType.SwapchainCreateInfoKhr, Surface = surface, MinImageCount = imageCount,
                ImageFormat = format.Format, ImageColorSpace = format.ColorSpace, ImageExtent = next.Extent,
                ImageUsage = ImageUsageFlags.TransferDstBit, ImageSharingMode = SharingMode.Exclusive,
                ImageArrayLayers = 1, PreTransform = caps.CurrentTransform, CompositeAlpha = alpha,
                PresentMode = PresentModeKHR.FifoKhr, Clipped = true, OldSwapchain = old?.Chain ?? default
            };
            Check(swapchains!.CreateSwapchain(device, &create, null, out next.Chain), "vkCreateSwapchainKHR");
            count = 0;
            Check(swapchains.GetSwapchainImages(device, next.Chain, &count, null), "vkGetSwapchainImagesKHR(count)");
            var images = new Image[count];
            fixed (Image* values = images)
                Check(swapchains.GetSwapchainImages(device, next.Chain, &count, values), "vkGetSwapchainImagesKHR");
            next.Images = images.Select(image => new ImageSlot(image)).ToArray();
            var semaphore = new SemaphoreCreateInfo { SType = StructureType.SemaphoreCreateInfo };
            foreach (var image in next.Images)
                Check(vk.CreateSemaphore(device, &semaphore, null, out image.Rendered), "vkCreateSemaphore(rendered image)");
            active = next;
            if (old is not null) {
                if (old.Images.Any(image => image.PendingPresent != 0)) {
                    previous = old;
                    retainedSince = System.Diagnostics.Stopwatch.GetTimestamp();
                }
                else {
                    DestroyGeneration(old);
                    RecreatedAndRetired++;
                }
            }
            peakGenerations = Math.Max(peakGenerations, previous is null ? 1 : 2);
            Log("generation", new { next.Number, Width = next.Extent.Width, Height = next.Extent.Height, ImageCount = count,
                Retained = previous?.Number });
        }
        catch {
            DestroyGeneration(next);
            throw;
        }
    }

    private void Submit(Generation generation, ImageSlot image, bool discard)
    {
        var wait = acquired;
        var signal = image.Rendered;
        var waitStage = PipelineStageFlags.AllCommandsBit;
        var buffer = command;
        if (!discard) Record(image);
        var submit = new SubmitInfo {
            SType = StructureType.SubmitInfo, WaitSemaphoreCount = 1, PWaitSemaphores = &wait, PWaitDstStageMask = &waitStage,
            CommandBufferCount = discard ? 0u : 1u, PCommandBuffers = &buffer,
            SignalSemaphoreCount = discard ? 0u : 1u, PSignalSemaphores = &signal
        };
        Reset(graphicsFence);
        unsafeSubmission = true;
        Check(vk.QueueSubmit(queue, 1, &submit, graphicsFence), "vkQueueSubmit");
        phase = Phase.Submitted;
        unsafeSubmission = false;
        if (discard) return;

        var chain = generation.Chain;
        uint item = index;
        var fence = presentFence;
        var proof = new SwapchainPresentFenceInfoEXT {
            SType = StructureType.SwapchainPresentFenceInfoExt, SwapchainCount = 1, PFences = &fence
        };
        var present = new PresentInfoKHR {
            SType = StructureType.PresentInfoKhr, PNext = maintenanceExtension is null ? null : &proof,
            WaitSemaphoreCount = 1, PWaitSemaphores = &signal, SwapchainCount = 1, PSwapchains = &chain, PImageIndices = &item
        };
        if (presentFence.Handle != 0) Reset(presentFence);
        var outcome = swapchains!.QueuePresent(queue, &present);
        if (outcome is not (Result.Success or Result.SuboptimalKhr)) {
            // A WSI rejection can still enqueue the wait. Keep ownership after a
            // rejected present because the fixture has no proof for that branch.
            unsafeSubmission = true;
            Check(outcome, "vkQueuePresentKHR");
        }
        image.Initialized = true;
        outOfDateAttempts = 0;
        image.PendingPresent = ++Presents;
        if (generation.FirstPresent == 0) generation.FirstPresent = Presents;
        waitingForPresentFence = maintenanceExtension is not null;
    }

    private void Record(ImageSlot image)
    {
        Check(vk.ResetCommandBuffer(command, 0), "vkResetCommandBuffer");
        var begin = new CommandBufferBeginInfo {
            SType = StructureType.CommandBufferBeginInfo, Flags = CommandBufferUsageFlags.OneTimeSubmitBit
        };
        Check(vk.BeginCommandBuffer(command, &begin), "vkBeginCommandBuffer");
        var range = new ImageSubresourceRange(ImageAspectFlags.ColorBit, 0, 1, 0, 1);
        var layout = new ImageMemoryBarrier {
            SType = StructureType.ImageMemoryBarrier, OldLayout = image.Initialized ? ImageLayout.PresentSrcKhr : ImageLayout.Undefined,
            NewLayout = ImageLayout.TransferDstOptimal, SrcQueueFamilyIndex = Vk.QueueFamilyIgnored,
            DstQueueFamilyIndex = Vk.QueueFamilyIgnored, Image = image.Image, SubresourceRange = range,
            DstAccessMask = AccessFlags.TransferWriteBit
        };
        vk.CmdPipelineBarrier(command, PipelineStageFlags.AllCommandsBit, PipelineStageFlags.TransferBit, 0, 0, null, 0, null, 1, &layout);
        var color = new ClearColorValue(float32_0: 0.06f, float32_1: Presents % 2 == 0 ? 0.8f : 0.2f,
            float32_2: 0.4f, float32_3: 1.0f);
        vk.CmdClearColorImage(command, image.Image, ImageLayout.TransferDstOptimal, &color, 1, &range);
        layout.OldLayout = ImageLayout.TransferDstOptimal;
        layout.NewLayout = ImageLayout.PresentSrcKhr;
        layout.SrcAccessMask = AccessFlags.TransferWriteBit;
        layout.DstAccessMask = 0;
        vk.CmdPipelineBarrier(command, PipelineStageFlags.TransferBit, PipelineStageFlags.BottomOfPipeBit, 0, 0, null, 0, null, 1, &layout);
        Check(vk.EndCommandBuffer(command), "vkEndCommandBuffer");
    }

    private bool ConfirmSubmission()
    {
        if (!IsSignaled(graphicsFence) || (waitingForPresentFence && !IsSignaled(presentFence))) return false;
        graphicsProofs++;
        if (waitingForPresentFence) {
            active!.Images[index].PendingPresent = 0;
            presentProofs++;
            waitingForPresentFence = false;
        }
        return true;
    }

    internal bool Close()
    {
        // The last core-only present has no generic host proof. Retain the
        // generation and native window if no authorized witness has arrived.
        bool proven = false;
        try {
            proven = !unsafeSubmission && (phase switch {
                Phase.Acquiring => IsSignaled(acquireFence),
                Phase.Submitted => ConfirmSubmission(),
                _ => true
            }) && previous is null && (active?.Images.All(image => image.PendingPresent == 0) ?? true);
        }
        catch (InvalidOperationException) { }
        int pendingPresents = (active?.Images.Count(image => image.PendingPresent != 0) ?? 0)
            + (previous?.Images.Count(image => image.PendingPresent != 0) ?? 0);
        if (proven) DisposeProven();
        Log("terminal", new { Result = proven ? "Retired" : "Unproven", Presents, graphicsProofs, presentProofs, reacquired,
            RecreatedAndRetired, peakGenerations, destroyed, PendingPresents = pendingPresents, phase, unsafeSubmission, validationErrors });
        return proven;
    }

    private void DestroyGeneration(Generation generation)
    {
        foreach (var image in generation.Images)
            if (image.Rendered.Handle != 0) vk.DestroySemaphore(device, image.Rendered, null);
        if (generation.Chain.Handle != 0) {
            swapchains!.DestroySwapchain(device, generation.Chain, null);
            destroyed++;
        }
    }

    private void DisposeProven()
    {
        if (disposed) return;
        disposed = true;
        if (active is not null) DestroyGeneration(active);
        if (device.Handle != 0) {
            if (presentFence.Handle != 0) vk.DestroyFence(device, presentFence, null);
            if (graphicsFence.Handle != 0) vk.DestroyFence(device, graphicsFence, null);
            if (acquireFence.Handle != 0) vk.DestroyFence(device, acquireFence, null);
            if (acquired.Handle != 0) vk.DestroySemaphore(device, acquired, null);
            if (commandPool.Handle != 0) vk.DestroyCommandPool(device, commandPool, null);
            swapchains?.Dispose();
            vk.DestroyDevice(device, null);
        }
        if (surface.Handle != 0) surfaceApi!.DestroySurface(instance, surface, null);
        surfaceApi?.Dispose();
        if (messenger.Handle != 0) debugApi!.DestroyDebugUtilsMessenger(instance, messenger, null);
        debugApi?.Dispose();
        if (reportMessenger.Handle != 0) debugReportApi!.DestroyDebugReportCallback(instance, reportMessenger, null);
        debugReportApi?.Dispose();
        if (instance.Handle != 0) vk.DestroyInstance(instance, null);
        debugCallback.Dispose();
        reportCallback.Dispose();
        vk.Dispose();
    }

    private void Reset(Fence fence) => Check(vk.ResetFences(device, 1, &fence), "vkResetFences");

    private bool IsSignaled(Fence fence)
    {
        var result = vk.GetFenceStatus(device, fence);
        if (result == Result.NotReady) return false;
        Check(result, "vkGetFenceStatus");
        return true;
    }

    private void Progress() => stalledSince = System.Diagnostics.Stopwatch.GetTimestamp();

    private void CheckDeadline()
    {
        if (System.Diagnostics.Stopwatch.GetElapsedTime(stalledSince) >= TimeSpan.FromSeconds(2))
            throw new InvalidOperationException("Vulkan WSI progress exceeded the two-second deadline.");
    }

    private static void Check(Result result, string call)
    {
        if (result != Result.Success) throw new InvalidOperationException($"{call}: {result}.");
    }

    internal static void Log(string kind, object details) => Android.Util.Log.Info("MfnWsiProbe", $"{kind} {JsonSerializer.Serialize(details)}");
}
