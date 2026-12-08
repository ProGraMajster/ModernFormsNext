using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.KHR;
using SkiaSharp;

namespace ModernFormsNext.GpuQualification;

internal static unsafe partial class VulkanProbe
{
    internal sealed record GaneshFrame(uint Image, TrackedImageState AcquireState, TrackedImageState PresentState, bool ExplicitState);
    internal sealed record GaneshGeneration(uint Width, uint Height, string Format, GaneshFrame[] Frames, bool? ComposedMarker);
    internal sealed record GaneshObservation(string Device, uint QueueFamily, string SurfaceStatusAfterClose,
        GaneshGeneration[] Generations, int ValidationErrors, bool TeardownAfterGraphicsSubmit, string[] AbiChecks);

    internal static GaneshObservation RunGaneshPresentation(string platformExtension,
        Func<Vk, Instance, SurfaceKHR> createSurface, int initialGeneration, Action? show = null,
        Action? resize = null, Action? close = null, Func<byte, byte, byte, bool>? verifyMarker = null)
    {
        var checks = new GaneshChecks();
        using var session = new PresentationSession(platformExtension, createSurface, device => new GaneshPresenter(device, checks));
        string requiredDevice = OperatingSystem.IsAndroid() ? "Adreno" : "RTX 5090";
        if (!session.DeviceName.Contains(requiredDevice, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Expected {requiredDevice}; used {session.DeviceName}.");

        var results = new List<GaneshGeneration>();
        show?.Invoke();
        results.Add(PresentGeneration(initialGeneration));
        if (resize is not null) {
            resize();
            results.Add(PresentGeneration(initialGeneration + 1));
            if (results[0].Width == results[1].Width || results[0].Height == results[1].Height)
                throw new InvalidOperationException("The native resize retained a previous dimension.");
        }

        // Exercise an acquired image and a real checked submission without enqueuing a present consumer.
        // Perform this after the marker check so the unpresented image cannot influence composition evidence.
        using (var frame = session.AcquireFrame()) {
            frame.Target.Canvas.Clear(SKColors.DarkBlue);
            frame.SubmitAndRetireWithoutPresent();
        }
        string status = "Owned by native host";
        if (close is not null) {
            close();
            var result = session.GetSurfaceStatus();
            if (result != Silk.NET.Vulkan.Result.ErrorSurfaceLostKhr)
                throw new InvalidOperationException($"Expected surface loss after closing the HWND, observed {result}.");
            status = result.ToString();
        }

        session.Dispose();
        session.CheckValidation();
        if (!checks.NoSignalFlush) throw new InvalidOperationException("The no-signal flush path was not exercised.");
        return new(session.DeviceName, session.QueueFamily, status, [.. results], session.ValidationErrors, true,
            ["Zero semaphore handles rejected", "Non-Vulkan render-target state query rejected",
                "Foreign surface owner rejected", "Wait rejected by abandoned context", "Checked submit rejected by abandoned context",
                "Successful no-signal flush kept semaphore scheduling false", "First-use layout and presentation state verified"]);

        GaneshGeneration PresentGeneration(int generation)
        {
            session.ReplaceSwapchain();
            var size = session.Extent;
            var observed = new List<GaneshFrame>();
            using var scene = new QualificationScene(32);
            using var marker = new SKPaint { Color = generation % 2 == 0 ? new(238, 70, 32) : new(38, 208, 120) };
            for (int i = 0; i <= session.ImageCount; i++) {
                using var frame = session.AcquireFrame();
                scene.Draw(frame.Target.Canvas, (int)size.Width, (int)size.Height, i);
                frame.Target.Canvas.DrawRect(4, 4, 12, 12, marker);
                bool explicitState = i % 2 != 0;
                uint index = frame.SubmitAndPresent(explicitState);
                observed.Add(new(index, frame.StartState!.Value, frame.EndState!.Value, explicitState));
            }
            if (!observed.Any(frame => frame.AcquireState.Layout == (uint)ImageLayout.Undefined) ||
                !observed.Any(frame => frame.AcquireState.Layout == (uint)ImageLayout.PresentSrcKhr))
                throw new InvalidOperationException("The generation did not exercise first use and image reuse.");
            bool? visible = verifyMarker?.Invoke(marker.Color.Red, marker.Color.Green, marker.Color.Blue);
            if (visible == false) throw new InvalidOperationException($"Composed marker was not visible for generation {generation}.");
            return new(size.Width, size.Height, session.ImageFormat.ToString(), [.. observed], visible);
        }
    }

    internal static IPresentationBackend CreateGaneshPresenter(PresentationDevice device, Action? beforeSubmit = null) =>
        new GaneshPresenter(device, null, beforeSubmit);

    private sealed class GaneshChecks
    {
        internal bool NoSignalFlush { get; set; }
    }

    private sealed class GaneshPresenter : IPresentationBackend
    {
        private readonly GRContext context;
        private readonly GRVkExtensions extensions;
        private readonly GaneshChecks? checks;
        private readonly Action? beforeSubmit;

        internal GaneshPresenter(PresentationDevice device, GaneshChecks? checks, Action? beforeSubmit = null)
        {
            this.checks = checks;
            this.beforeSubmit = beforeSubmit;
            extensions = GRVkExtensions.Create(device.Resolve, device.Instance.Handle, device.PhysicalDevice.Handle,
                device.InstanceExtensions, device.DeviceExtensions);
            GRContext? primary = null;
            try {
                primary = CreateContext();
                if (checks is not null) VerifyAbi(primary);
                context = primary;
            }
            catch {
                primary?.Dispose();
                extensions.Dispose();
                throw;
            }

            void VerifyAbi(GRContext current)
            {
                using var other = CreateContext();
                Silk.NET.Vulkan.Semaphore semaphore = default;
                try {
                    using var foreign = SKSurface.Create(other, false, new SKImageInfo(16, 16))
                        ?? throw new InvalidOperationException("Could not create the foreign Vulkan surface.");
                    using var gl = new GRBackendRenderTarget(16, 16, 1, 0,
                        new GRGlFramebufferInfo(0, 0x8058)); // A description only. No GL commands are issued.
                    var info = new SemaphoreCreateInfo { SType = StructureType.SemaphoreCreateInfo };
                    Check(device.Vk.CreateSemaphore(device.Device, &info, null, out semaphore), "vkCreateSemaphore(ABI)");
                    if (current.TryWaitForVulkanSemaphore(0) || gl.TryGetVulkanImageState(out _, out _))
                        throw new InvalidOperationException("Vulkan binding accepted a zero semaphore or a non-Vulkan target.");
                    var wrong = current.FlushForPresent(foreign, semaphore.Handle);
                    if (wrong.Succeeded || wrong.SemaphoresScheduled)
                        throw new InvalidOperationException("The present flush accepted a surface from a foreign context.");
                    foreign.Dispose();
                    other.AbandonContext();
                    if (other.TryWaitForVulkanSemaphore(semaphore.Handle) || other.TrySubmit())
                        throw new InvalidOperationException("An abandoned context accepted a Vulkan wait or submit.");
                }
                finally {
                    if (semaphore.Handle != 0) device.Vk.DestroySemaphore(device.Device, semaphore, null);
                }
            }

            GRContext CreateContext()
            {
                var features = new PhysicalDeviceFeatures();
                using var backend = new GRVkBackendContext {
                    VkInstance = device.Instance.Handle, VkPhysicalDevice = device.PhysicalDevice.Handle,
                    VkDevice = device.Device.Handle, VkQueue = device.Queue.Handle, GraphicsQueueIndex = device.QueueFamily,
                    MaxAPIVersion = device.ApiVersion, Extensions = extensions,
                    VkPhysicalDeviceFeatures = (nint)(&features), GetProcedureAddress = device.Resolve
                };
                return GRContext.CreateVulkan(backend) ?? throw new InvalidOperationException("Could not create Ganesh Vulkan.");
            }
        }

        // The pinned Ganesh import validates both transfer usages, even for a borrowed render target.
        public ImageUsageFlags RequiredUsage => ImageUsageFlags.ColorAttachmentBit | ImageUsageFlags.TransferSrcBit | ImageUsageFlags.TransferDstBit;
        public void BeginGeneration() { }
        public void EndGeneration() => context.PurgeResources();
        public IPresentationImage Wrap(PresentationImageInfo info) => new GaneshImage(context, info, checks, beforeSubmit);

        public void Dispose()
        {
            context.Dispose();
            extensions.Dispose();
        }

        private sealed class GaneshImage : IPresentationImage
        {
            private readonly GRContext context;
            private readonly PresentationImageInfo info;
            private readonly GaneshChecks? checks;
            private readonly GRBackendRenderTarget target;
            private readonly Action? beforeSubmit;

            internal GaneshImage(GRContext context, PresentationImageInfo info, GaneshChecks? checks, Action? beforeSubmit)
            {
                this.context = context;
                this.info = info;
                this.checks = checks;
                this.beforeSubmit = beforeSubmit;
                var image = new GRVkImageInfo {
                    Image = info.Image.Handle, ImageTiling = (uint)ImageTiling.Optimal, ImageLayout = (uint)info.InitialLayout,
                    Format = (uint)info.Format, ImageUsageFlags = (uint)info.Usage, SampleCount = 1, LevelCount = 1,
                    CurrentQueueFamily = info.Family, SharingMode = (uint)SharingMode.Exclusive
                };
                target = new GRBackendRenderTarget((int)info.Extent.Width, (int)info.Extent.Height, image);
                try {
                    StartState = ReadState(info.InitialLayout);
                    var colorType = info.Format == Format.B8G8R8A8Unorm ? SKColorType.Bgra8888 : SKColorType.Rgba8888;
                    Target = SKSurface.Create(context, target, GRSurfaceOrigin.TopLeft, colorType)
                        ?? throw new InvalidOperationException("Could not wrap the acquired swapchain image in Ganesh.");
                }
                catch {
                    target.Dispose();
                    throw;
                }
            }

            public SKSurface Target { get; }
            public TrackedImageState? StartState { get; }
            public TrackedImageState? EndState { get; private set; }

            public void WaitForAcquire()
            {
                if (!context.TryWaitForVulkanSemaphore(info.AcquireSemaphore))
                    throw new InvalidOperationException("Ganesh rejected the borrowed acquire semaphore.");
            }

            public void Submit(bool explicitState)
            {
                if (checks is { NoSignalFlush: false }) {
                    var zero = context.FlushForPresent(Target, 0);
                    if (zero.Succeeded || zero.SemaphoresScheduled)
                        throw new InvalidOperationException("The Vulkan signal overload accepted a zero handle.");
                    var noSignal = context.FlushForPresent(Target);
                    if (!noSignal.Succeeded || noSignal.SemaphoresScheduled)
                        throw new InvalidOperationException("Unexpected no-signal flush result.");
                    checks.NoSignalFlush = true;
                }

                var flush = explicitState
                    ? context.FlushToVulkanImageState(Target, info.RenderSemaphore, (uint)ImageLayout.PresentSrcKhr, info.Family)
                    : context.FlushForPresent(Target, info.RenderSemaphore);
                if (!flush.Succeeded || !flush.SemaphoresScheduled)
                    throw new InvalidOperationException($"Ganesh flush={flush.Succeeded}, scheduled={flush.SemaphoresScheduled}.");
                EndState = ReadState(ImageLayout.PresentSrcKhr);
                beforeSubmit?.Invoke();
                if (!context.TrySubmit()) throw new InvalidOperationException("Ganesh Vulkan submit failed.");
            }

            private TrackedImageState ReadState(ImageLayout expected)
            {
                if (!target.TryGetVulkanImageState(out uint layout, out uint family) ||
                    layout != (uint)expected || family != info.Family)
                    throw new InvalidOperationException($"Unexpected Ganesh image state {layout}/{family}; expected {(uint)expected}/{info.Family}.");
                return new(layout, family);
            }

            public bool PollGraphicsCompletion()
            {
                context.CheckAsyncWorkCompletion();
                return true;
            }

            public void Dispose()
            {
                Target.Dispose();
                target.Dispose();
            }
        }
    }
}
