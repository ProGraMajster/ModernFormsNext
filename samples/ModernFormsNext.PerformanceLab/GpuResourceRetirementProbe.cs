using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using ModernFormsNext.WindowKit.Backend.Windows.Win32;
using ModernFormsNext.WindowKit.Rendering;
using SkiaSharp;

namespace ModernFormsNext.PerformanceLab;

/// <summary>Qualifies conservative retirement of a real Ganesh texture on one GL context.</summary>
internal static class GpuResourceRetirementProbe
{
    private const int TextureSize = 512;
    private const int TargetSize = 256;
    private const long TextureBytes = TextureSize * TextureSize * 4;
    private const long TargetBytes = TargetSize * TargetSize * 4;

    internal static int Run(string backend, string path)
    {
        if (backend is not ("wgl" or "angle"))
            throw new ArgumentException("Choose wgl or angle.");

        using var output = new FileStream(path, FileMode.CreateNew);
        using var window = new QualificationWindow(show: false);
        using IQualificationGlContext native = backend == "wgl"
            ? new WglQualificationContext(window.Dc) : new AngleQualificationContext(window.Handle);
        var fences = new GlFences(native);
        using var api = native.UsesGles ? GRGlInterface.CreateGles(native.Resolve) : GRGlInterface.CreateOpenGl(native.Resolve);
        using var context = GRContext.CreateGl(api)
            ?? throw new InvalidOperationException("Ganesh context initialization failed.");

        var limits = new RenderResourceBytes(2 * TextureBytes, TextureBytes + TargetBytes);
        var budget = new RenderResourceBudget(new(limits, limits));
        var owner = budget.CreateOwner();
        var generation = owner.OpenGeneration();
        try {
            var proof = Exercise(context, fences, budget, owner, generation);
            var compositionResources = ExerciseCompositionResources(context, native.Resolve);
            JsonSerializer.Serialize(output, new {
                backend, fences.Version, fences.Renderer, limits,
                NativeSkia = SkiaSharpVersion.Native.ToString(),
                Runtime = RuntimeInformation.FrameworkDescription,
                Build = typeof(GpuResourceRetirementProbe).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
                proof, compositionResources,
                remaining = budget.Charged
            }, new JsonSerializerOptions { WriteIndented = true });
            return 0;
        }
        catch (Exception error) {
            // A failed probe exits the owning context. Keep the failed generation
            // charged throughout unwinding so it cannot make new work admissible.
            generation.Quarantine();
            JsonSerializer.Serialize(output, new {
                backend, fences.Version, fences.Renderer, remaining = budget.Charged, failure = error.Message
            }, new JsonSerializerOptions { WriteIndented = true });
            throw;
        }
    }

    internal static int RunRowTextureReuse(string backend, string mode, string path)
    {
        if (backend is not ("wgl" or "angle") || mode is not ("fresh" or "reuse"))
            throw new ArgumentException("Choose wgl or angle and fresh or reuse.");

        using var output = new FileStream(path, FileMode.CreateNew);
        using var window = new QualificationWindow(show: false);
        using IQualificationGlContext native = backend == "wgl"
            ? new WglQualificationContext(window.Dc) : new AngleQualificationContext(window.Handle);
        var fences = new GlFences(native);
        using var api = native.UsesGles ? GRGlInterface.CreateGles(native.Resolve) : GRGlInterface.CreateOpenGl(native.Resolve);
        using var context = GRContext.CreateGl(api)
            ?? throw new InvalidOperationException("Ganesh context initialization failed.");

        const int Height = 28, Width = 224, AlternateWidth = 240, Rows = 20;
        var limits = new RenderResourceBytes(2L * AlternateWidth * Height * 4, AlternateWidth * Height * 4);
        var budget = new RenderResourceBudget(new(limits, limits));
        var owner = budget.CreateOwner();
        bool reuse = mode == "reuse";
        var resources = WindowsGlRetainedResources.TryCreate(native.Resolve, context, owner, recycleCompatibleTextures: reuse)
            ?? throw new InvalidOperationException("The explicit GL texture owner is unavailable.");
        var readbackInfo = new SKImageInfo(AlternateWidth, Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var target = SKSurface.Create(context, true, readbackInfo)
            ?? throw new InvalidOperationException("Could not allocate the row verification target.");
        using var pixels = new SKBitmap(readbackInfo);
        using var process = Process.GetCurrentProcess();
        long peakChargedGpuBytes = 0, expectedTransferBytes = 0;
        var cpuStart = ProcessSample.Capture(process);
        var qualification = CompositionQualification.Start();
        try
        {
            for (int i = 0; i < Rows; i++)
            {
                int width = i == Rows / 2 ? AlternateWidth : Width;
                expectedTransferBytes += width * Height * 4L;
                var color = i % 2 == 0 ? SKColors.Crimson : SKColors.Lime;
                using var bitmap = new SKBitmap(new SKImageInfo(width, Height, SKColorType.Bgra8888, SKAlphaType.Premul));
                bitmap.Erase(color);
                using var immutable = SKImage.FromBitmap(bitmap)
                    ?? throw new InvalidOperationException("Could not create the row snapshot.");
                resources.BeginFrame(useCache: true);
                var texture = resources.GetTexture(immutable)
                    ?? throw new InvalidOperationException("Could not realize the row texture under the existing budget.");
                peakChargedGpuBytes = Math.Max(peakChargedGpuBytes, budget.Charged.Gpu);
                target.Canvas.Clear(SKColors.Navy);
                target.Canvas.DrawImage(texture, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest));
                context.Flush(target);
                context.Submit(false);
                Require(target.ReadPixels(pixels.Info, pixels.GetPixels(), pixels.RowBytes, 0, 0),
                    "The rendered row could not be read back.");
                for (int y = 0; y < Height; y++)
                    for (int x = 0; x < AlternateWidth; x++)
                        Require(pixels.GetPixel(x, y) == (x < width ? color : SKColors.Navy),
                            "A recolored or resized row retained stale pixels.");

                resources.BeginFrame(useCache: true);
                resources.BeginFrame(useCache: true);
                Require(budget.Charged.Gpu == width * Height * 4L,
                    "Retired storage stopped constraining the owner's GPU allocation before the fence.");
                using var afterRetirement = fences.Insert();
                afterRetirement.PollUntilSignaled();
                resources.Collect();
                Require(budget.Charged.Gpu == (reuse ? width * Height * 4L : 0L),
                    "The confirmed storage charge disagreed with the reuse policy.");
            }

            resources.BeginFrame(useCache: false);
            Require(!resources.IsQuarantined && budget.Charged == default, "The idle spare did not release its GPU charge.");
            var phases = qualification.Complete();
            Require(phases["ExplicitTextureUpload"].Calls == Rows &&
                    phases["ExplicitTextureUpload"].Bytes == expectedTransferBytes &&
                    phases["TextureStorageAllocated"].Calls == (reuse ? 3 : Rows) &&
                    phases["TextureCompatibleReuse"].Calls == (reuse ? Rows - 3 : 0),
                    "The row experiment's GL calls or allocation count did not match its constraints.");
            var timing = ProcessObservation.Compare(cpuStart, ProcessSample.Capture(process));
            JsonSerializer.Serialize(output, new {
                backend, mode, fences.Version, fences.Renderer, Rows, Height, Width, AlternateWidth,
                exactPixels = Rows * AlternateWidth * Height,
                peakChargedGpuBytes, remaining = budget.Charged, timing, phases,
                Build = typeof(GpuResourceRetirementProbe).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            }, new JsonSerializerOptions { WriteIndented = true });
            return 0;
        }
        catch
        {
            resources.Quarantine();
            if (CompositionQualification.IsActive) qualification.Complete();
            throw;
        }
    }

    private static ProbeResult Exercise(GRContext context, GlFences fences, RenderResourceBudget budget,
        RenderResourceBudget.Owner owner, RenderResourceBudget.Owner.Generation generation)
    {
        var bitmapCharge = generation.TryReserve(RenderResourceDomain.Cpu, TextureBytes)
            ?? throw new InvalidOperationException("Could not reserve mutable CPU pixels.");
        Require(bitmapCharge.TryBeginAllocation(), "The reserved resource generation closed before allocation.");
        using var bitmap = new SKBitmap(new SKImageInfo(TextureSize, TextureSize, SKColorType.Rgba8888, SKAlphaType.Premul));
        bitmapCharge.MarkAllocated();
        bitmap.Erase(SKColors.Crimson);

        var snapshotCharge = generation.TryReserve(RenderResourceDomain.Cpu, TextureBytes)
            ?? throw new InvalidOperationException("Could not reserve the CPU snapshot.");
        Require(snapshotCharge.TryBeginAllocation(), "The reserved resource generation closed before allocation.");
        using var snapshot = SKImage.FromBitmap(bitmap)
            ?? throw new InvalidOperationException("Could not snapshot the CPU bitmap.");
        snapshotCharge.MarkAllocated();

        var textureCharge = generation.TryReserve(RenderResourceDomain.Gpu, TextureBytes)
            ?? throw new InvalidOperationException("Could not reserve the GPU image.");
        Require(textureCharge.TryBeginAllocation(), "The reserved resource generation closed before allocation.");
        using var texture = snapshot.ToTextureImage(context, mipmapped: false, budgeted: true)
            ?? throw new InvalidOperationException("Ganesh did not create a texture image.");
        textureCharge.MarkAllocated();
        Require(texture.IsTextureBacked, "The image is not texture-backed.");

        var targetCharge = generation.TryReserve(RenderResourceDomain.Gpu, TargetBytes)
            ?? throw new InvalidOperationException("Could not reserve the GPU target.");
        Require(targetCharge.TryBeginAllocation(), "The reserved resource generation closed before allocation.");
        var targetInfo = new SKImageInfo(TargetSize, TargetSize, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var target = SKSurface.Create(context, true, targetInfo)
            ?? throw new InvalidOperationException("Ganesh did not create a GPU target.");
        targetCharge.MarkAllocated();

        var before = budget.Charged;
        target.Canvas.Clear(SKColors.White);
        target.Canvas.DrawImage(texture, 4, 4, new SKSamplingOptions(SKFilterMode.Nearest));
        context.Flush(target);
        context.Submit(false);
        textureCharge.BeginGpuRetirement();
        using var textureFence = fences.Insert();

        // A recreated target and a separate owner both see pending charges until
        // this owner has observed the completion of the texture's last queued use.
        bool replacementDenied = owner.OpenGeneration().TryReserve(RenderResourceDomain.Gpu, 4) is null;
        bool peerDenied = budget.CreateOwner().OpenGeneration().TryReserve(RenderResourceDomain.Gpu, 4) is null;
        Require(replacementDenied && peerDenied && budget.Charged == before,
            "The pending texture no longer constrains admission.");
        var textureWait = textureFence.PollUntilSignaled();
        texture.Dispose();
        textureCharge.ConfirmGpuRetirement();
        var afterTexture = budget.Charged;
        var replacement = owner.OpenGeneration().TryReserve(RenderResourceDomain.Gpu, TextureBytes)
            ?? throw new InvalidOperationException("The released texture credit was not available.");
        replacement.CancelAllocation();

        var readbackInfo = new SKImageInfo(1, 1, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var pixel = new SKBitmap(readbackInfo);
        Require(target.ReadPixels(readbackInfo, pixel.GetPixels(), pixel.RowBytes, 12, 12), "Could not read the target.");
        Require(pixel.GetPixel(0, 0) == SKColors.Crimson, "The texture draw changed the expected pixel.");

        // Readback is a use of the target as well. Fence its own last operation
        // before discarding the target and returning the independent allocation.
        context.Flush(target);
        context.Submit(false);
        targetCharge.BeginGpuRetirement();
        using var targetFence = fences.Insert();
        var targetWait = targetFence.PollUntilSignaled();
        target.Dispose();
        targetCharge.ConfirmGpuRetirement();
        snapshot.Dispose();
        snapshotCharge.ReleaseCpuOwnership();
        bitmap.Dispose();
        bitmapCharge.ReleaseCpuOwnership();
        Require(budget.Charged == default, "Resource charges remain after verified retirement.");
        return new(before, afterTexture, replacementDenied, peerDenied, textureWait, targetWait, pixel.GetPixel(0, 0).ToString());
    }

    private static CompositionResourceReceipt ExerciseCompositionResources(GRContext context, Func<string, nint> resolve)
    {
        const int Edge = 128;
        const int ImageBytes = Edge * Edge * 4;
        var budget = new RenderResourceBudget(new(new(ImageBytes, 2 * ImageBytes), new(ImageBytes, 2 * ImageBytes)));
        var resources = WindowsGlRetainedResources.TryCreate(resolve, context, budget.CreateOwner())
            ?? throw new InvalidOperationException("The live composition texture path is unavailable.");

        using var bitmap = new SKBitmap(new SKImageInfo(Edge, Edge, SKColorType.Bgra8888, SKAlphaType.Premul));
        using (var source = new SKCanvas(bitmap)) {
            source.Clear(SKColors.Crimson);
            using var paint = new SKPaint { Color = SKColors.Blue };
            source.DrawRect(0, Edge / 2, Edge, Edge / 2, paint);
        }
        using var immutable = SKImage.FromBitmap(bitmap)
            ?? throw new InvalidOperationException("Could not create an immutable source.");

        resources.BeginFrame(useCache: true);
        var target = resources.TryCreateColorBacking(new SKImageInfo(Edge, Edge, SKColorType.Rgba8888, SKAlphaType.Opaque))
            ?? throw new InvalidOperationException("Could not allocate the live color backing.");
        var texture = resources.GetTexture(immutable)
            ?? throw new InvalidOperationException("Could not upload the immutable image.");
        Require(texture.IsTextureBacked && ReferenceEquals(texture, resources.GetTexture(immutable)),
            "The live cache did not reuse the owner's native texture.");
        Require(budget.Charged == new RenderResourceBytes(0, 2 * ImageBytes),
            "The live cache or color backing was not charged, or staging failed to retire.");

        var targetInfo = new SKImageInfo(Edge, Edge, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using var reference = SKSurface.Create(context, true, targetInfo)
            ?? throw new InvalidOperationException("Could not allocate the reference backing.");
        DrawComposition(reference.Canvas, immutable);
        DrawComposition(target.Surface.Canvas, texture);
        using var expected = new SKBitmap(targetInfo.WithAlphaType(SKAlphaType.Premul));
        using var actual = new SKBitmap(expected.Info);
        Require(reference.ReadPixels(expected.Info, expected.GetPixels(), expected.RowBytes, 0, 0) &&
            target.Surface.ReadPixels(actual.Info, actual.GetPixels(), actual.RowBytes, 0, 0) &&
            expected.Bytes.AsSpan().SequenceEqual(actual.Bytes),
            "The live composition differs from the reference after blending and clipping.");

        using var pixels = new SKBitmap(new SKImageInfo(1, 1, SKColorType.Rgba8888, SKAlphaType.Premul));
        Require(target.Surface.ReadPixels(pixels.Info, pixels.GetPixels(), pixels.RowBytes, 4, Edge / 4) &&
            pixels.GetPixel(0, 0) == SKColors.Crimson, "The retained top pixel or upload orientation changed.");
        Require(target.Surface.ReadPixels(pixels.Info, pixels.GetPixels(), pixels.RowBytes, 4, 3 * Edge / 4) &&
            pixels.GetPixel(0, 0) == SKColors.Blue, "The retained bottom pixel or upload orientation changed.");

        resources.BeginFrame(useCache: false);
        resources.Retire(target, canSubmit: true);
        var pending = budget.Charged;
        Require(pending.Gpu == 2 * ImageBytes, "A live texture was uncharged before observing its completion.");
        var later = budget.CreateOwner().OpenGeneration();
        Require(later.TryReserve(RenderResourceDomain.Gpu, ImageBytes) is null,
            "An unrelated owner took credits from a pending texture.");
        var started = Stopwatch.StartNew();
        int polls = 0;
        while (budget.Charged.Gpu != 0 && started.Elapsed < TimeSpan.FromSeconds(2)) {
            polls++;
            resources.Collect();
            if (budget.Charged.Gpu != 0)
                Thread.Sleep(1);
        }
        Require(budget.Charged == default, "The live owner did not retire the two textures.");
        var recycled = later.TryReserve(RenderResourceDomain.Gpu, 2 * ImageBytes)
            ?? throw new InvalidOperationException("The confirmed GPU credit was not available.");
        recycled.CancelAllocation();
        return new(pending.Gpu, polls, started.Elapsed.TotalMilliseconds, "Crimson", "Blue", Edge * Edge, budget.Charged);
    }

    private static void DrawComposition(SKCanvas canvas, SKImage image)
    {
        canvas.Clear(SKColors.Black);
        canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest));
        using var tint = new SKPaint { Color = new SKColor(20, 200, 80, 110), IsAntialias = true };
        canvas.Save();
        canvas.ClipRect(new SKRect(17.25f, 18.5f, 115.25f, 110.75f), SKClipOperation.Intersect, antialias: true);
        canvas.DrawRoundRect(new SKRect(15.75f, 25.25f, 108.25f, 104.5f), 5, 5, tint);
        canvas.Restore();
    }

    private sealed record CompositionResourceReceipt(long PendingGpuBytes, int Polls, double ElapsedMs,
        string UpperPixel, string LowerPixel, int ExactPixelPairs, RenderResourceBytes Remaining);

    private static void Require(bool expected, string message)
    {
        if (!expected)
            throw new InvalidOperationException(message);
    }

    private sealed record ProbeResult(RenderResourceBytes BeforeRetirement, RenderResourceBytes AfterTexture,
        bool ReplacementDeniedBeforeObservedCompletion, bool PeerDeniedBeforeObservedCompletion, FenceReceipt TextureCompletion,
        FenceReceipt TargetCompletion, string ReadbackPixel);

    private sealed record FenceReceipt(int Calls, int Pending, double ElapsedMs);

    private sealed class GlFences
    {
        private readonly FenceSync insert;
        private readonly ClientWaitSync poll;
        private readonly DeleteSync delete;

        internal string Version { get; }
        internal string Renderer { get; }

        internal GlFences(IQualificationGlContext native)
        {
            var stringQuery = Load<GetString>(native, "glGetString");
            Version = Marshal.PtrToStringAnsi(stringQuery(0x1F02)) ?? "";
            Renderer = Marshal.PtrToStringAnsi(stringQuery(0x1F01)) ?? "";
            string number = (native.UsesGles ? Version.Replace("OpenGL ES ", "", StringComparison.Ordinal) : Version)
                .Split(' ', 2)[0];
            bool hasCoreSync = System.Version.TryParse(number, out var version) &&
                version >= (native.UsesGles ? new Version(3, 0) : new Version(3, 2));
            if (!hasCoreSync)
                throw new NotSupportedException($"This qualification requires core GL sync support. Reported version: {Version}.");

            insert = Load<FenceSync>(native, "glFenceSync");
            poll = Load<ClientWaitSync>(native, "glClientWaitSync");
            delete = Load<DeleteSync>(native, "glDeleteSync");
        }

        internal Fence Insert()
        {
            nint sync = insert(0x9117, 0); // GL_SYNC_GPU_COMMANDS_COMPLETE
            Require(sync != 0, "Could not insert a GL fence.");
            return new Fence(sync, poll, delete);
        }

        private static T Load<T>(IQualificationGlContext native, string name) where T : Delegate
        {
            nint proc = native.Resolve(name);
            return proc != 0 ? Marshal.GetDelegateForFunctionPointer<T>(proc) :
                throw new NotSupportedException($"Could not load {name}.");
        }

        [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate nint GetString(uint name);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate nint FenceSync(uint condition, uint flags);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)] internal delegate uint ClientWaitSync(nint sync, uint flags, ulong timeout);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)] internal delegate void DeleteSync(nint sync);
    }

    private sealed class Fence(nint handle, GlFences.ClientWaitSync poll, GlFences.DeleteSync delete) : IDisposable
    {
        internal FenceReceipt PollUntilSignaled()
        {
            var clock = Stopwatch.StartNew();
            int pending = 0;
            while (clock.Elapsed < TimeSpan.FromSeconds(2)) {
                // Publish this fence's command stream on the first observation.
                // ANGLE's D3D11 query honors this flag on GetData. Every poll still
                // has a zero timeout, including the first.
                const uint flushCommands = 0x0001; // GL_SYNC_FLUSH_COMMANDS_BIT
                uint status = poll(handle, flags: pending == 0 ? flushCommands : 0, timeout: 0);
                if (status is 0x911A or 0x911C) // GL_ALREADY_SIGNALED, GL_CONDITION_SATISFIED
                    return new(pending + 1, pending, clock.Elapsed.TotalMilliseconds);
                Require(status == 0x911B, $"GL poll failed with status 0x{status:X}.");
                pending++;
                // Only the isolated qualification loop yields. Production callers
                // would poll from a later frame while leaving the bytes charged.
                Thread.Sleep(1);
            }
            throw new TimeoutException("The GL fence remained unobserved within the qualification window.");
        }

        public void Dispose()
        {
            if (handle == 0)
                return;
            delete(handle);
            handle = 0;
        }
    }
}
