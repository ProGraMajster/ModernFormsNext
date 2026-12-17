using System.Runtime.InteropServices;
using ModernFormsNext.WindowKit.Platform;
using ModernFormsNext.WindowKit.Rendering;
using SkiaSharp;
using ResourceGeneration = ModernFormsNext.WindowKit.Rendering.RenderResourceBudget.Owner.Generation;

namespace ModernFormsNext.WindowKit.Backend.Windows.Win32;

// Owns the retained color texture explicitly so Skia's wrapper and cache lifetime cannot
// retire its charge. All calls run on the window thread while its GL context is current.
internal sealed class WindowsGlRetainedResources : IGpuCompositionTextures
{
    private const uint Texture2D = 0x0DE1, Rgba8 = 0x8058;
    private const uint Rgba = 0x1908, UnsignedByte = 0x1401;
    private readonly GRContext context;
    private const uint SyncGpuCommandsComplete = 0x9117;
    private readonly ResourceGeneration generation;
    private readonly GenTextures genTextures;
    private readonly DeleteTextures deleteTextures;
    private readonly BindTexture bindTexture;
    private readonly TexStorage2D texStorage;
    private readonly TexSubImage2D uploadTexture;
    private readonly BindBuffer bindBuffer;
    private readonly PixelStore setPixelStore;
    private readonly GetError getError;
    private readonly FenceSync fenceSync;
    private readonly ClientWaitSync clientWait;
    private readonly DeleteSync deleteSync;
    private readonly List<RetiredTexture> pending = new();
    private readonly Dictionary<SKImage, CachedTexture> images = new(ReferenceEqualityComparer.Instance);
    private readonly List<SKImage> unused = new();
    private readonly bool recycleCompatibleTextures;
    private ReusableTexture? spare;
    private uint frame;
    private bool keepCompatibleSpare;
    private bool quarantined;

    private WindowsGlRetainedResources(Func<string, nint> resolve, GRContext context, ResourceGeneration generation,
        bool recycleCompatibleTextures)
    {
        this.generation = generation;
        this.context = context;
        this.recycleCompatibleTextures = recycleCompatibleTextures;
        genTextures = Load<GenTextures>(resolve, "glGenTextures");
        deleteTextures = Load<DeleteTextures>(resolve, "glDeleteTextures");
        bindTexture = Load<BindTexture>(resolve, "glBindTexture");
        texStorage = Load<TexStorage2D>(resolve, "glTexStorage2D");
        uploadTexture = Load<TexSubImage2D>(resolve, "glTexSubImage2D");
        bindBuffer = Load<BindBuffer>(resolve, "glBindBuffer");
        setPixelStore = Load<PixelStore>(resolve, "glPixelStorei");
        getError = Load<GetError>(resolve, "glGetError");
        fenceSync = Load<FenceSync>(resolve, "glFenceSync");
        clientWait = Load<ClientWaitSync>(resolve, "glClientWaitSync");
        deleteSync = Load<DeleteSync>(resolve, "glDeleteSync");
    }

    internal static WindowsGlRetainedResources? TryCreate(Func<string, nint> resolve, GRContext context,
        RenderResourceBudget.Owner owner, string? deviceId = null, bool recycleCompatibleTextures = false)
    {
        try {
            return new WindowsGlRetainedResources(resolve, context, owner.OpenGeneration(deviceId), recycleCompatibleTextures);
        }
        catch (EntryPointNotFoundException) {
            return null;
        }
    }

    internal ColorBacking? TryCreateColorBacking(SKImageInfo info)
    {
        if (TryAllocateTexture(info) is not { } texture)
            return null;

        bool adopted = false;
        try {
            using var descriptor = Describe(texture, info);
            var surface = SKSurface.Create(context, descriptor, GRSurfaceOrigin.TopLeft, 0, info.ColorType);
            if (surface is null)
                return null;

            adopted = true;
            return new ColorBacking(texture.Id, surface, texture.Charge);
        }
        finally {
            if (!adopted)
                QueueRetirement(texture.Id, texture.Charge);
        }
    }

    public SKImage? GetTexture(SKImage image)
    {
        using var sample = CompositionQualification.Measure(CompositionQualification.Phase.ExplicitTextureLookup);
        if (quarantined) {
            CompositionQualification.Count(CompositionQualification.Phase.TextureCacheUnavailable);
            return null;
        }

        if (images.TryGetValue(image, out var cached)) {
            cached.Frame = frame;
            CompositionQualification.Count(CompositionQualification.Phase.TextureCacheHit);
            return cached.Image;
        }

        // Match the source alpha and color space at the GL boundary. A conversion
        // buffer is charged to the same owner while native code borrows its address.
        var info = image.Info.WithColorType(SKColorType.Rgba8888);
        using var pixmap = image.PeekPixels();
        if (pixmap is not null && pixmap.ColorType == SKColorType.Rgba8888 && pixmap.RowBytes == info.RowBytes)
            return Upload(image, info, pixmap.GetPixels());

        var cpu = generation.TryReserve(RenderResourceDomain.Cpu, info.BytesSize64);
        if (cpu is null || !cpu.TryBeginAllocation()) {
            cpu?.CancelAllocation();
            CompositionQualification.Count(CompositionQualification.Phase.TextureStagingDenied);
            return null;
        }

        bool allocated = false;
        try {
            using var staging = new SKBitmap(info);
            if (staging.GetPixels() == 0) {
                CompositionQualification.Count(CompositionQualification.Phase.TextureCacheUnavailable);
                return null;
            }

            cpu.MarkAllocated();
            allocated = true;
            bool converted;
            using (CompositionQualification.Measure(CompositionQualification.Phase.TextureConversion))
                converted = image.ReadPixels(info, staging.GetPixels(), staging.RowBytes);
            if (converted)
                return Upload(image, info, staging.GetPixels());
            CompositionQualification.Count(CompositionQualification.Phase.TextureCacheUnavailable);
            return null;
        }
        finally {
            if (allocated)
                cpu.ReleaseCpuOwnership();
            else
                cpu.CancelAllocation();
        }
    }

    private SKImage? Upload(SKImage source, SKImageInfo info, nint pixels)
    {
        var dimensions = new TextureSize(info.Width, info.Height);
        if ((TakeCompatibleSpare(dimensions) ?? TryAllocateTexture(info, snapshotTexture: true)) is not { } texture)
            return null;

        bool adopted = false;
        try {
            // CPU data uses contiguous RGBA rows and no pixel-unpack buffer.
            bindBuffer(0x88EC, 0); // GL_PIXEL_UNPACK_BUFFER
            setPixelStore(0x0CF5, 4); // GL_UNPACK_ALIGNMENT
            setPixelStore(0x0CF2, 0); // GL_UNPACK_ROW_LENGTH
            setPixelStore(0x0CF3, 0); // GL_UNPACK_SKIP_ROWS
            setPixelStore(0x0CF4, 0); // GL_UNPACK_SKIP_PIXELS
            using (CompositionQualification.Measure(CompositionQualification.Phase.TextureUploadWall))
                uploadTexture(Texture2D, 0, 0, 0, info.Width, info.Height, Rgba, UnsignedByte, pixels);
            CompositionQualification.Count(CompositionQualification.Phase.ExplicitTextureUpload,
                (long)info.Width * info.Height * 4);
            uint error = getError();
            context.ResetContext(GRBackendState.All);
            if (error != 0) {
                CompositionQualification.Count(CompositionQualification.Phase.TextureCacheUnavailable);
                return null;
            }

            using var descriptor = Describe(texture, info);
            var image = SKImage.FromTexture(context, descriptor, GRSurfaceOrigin.TopLeft, info.ColorType, info.AlphaType, info.ColorSpace);
            if (image is null) {
                CompositionQualification.Count(CompositionQualification.Phase.TextureCacheUnavailable);
                return null;
            }

            images.Add(source, new CachedTexture(image, texture, frame, dimensions));
            CompositionQualification.Count(CompositionQualification.Phase.TextureCacheCreated);
            adopted = true;
            return image;
        }
        finally {
            if (!adopted)
                QueueRetirement(texture.Id, texture.Charge);
        }
    }

    private OwnedTexture? TakeCompatibleSpare(TextureSize requested)
    {
        if (!keepCompatibleSpare || quarantined || spare is not { } ready)
            return null;

        spare = null;
        if (ready.Size != requested || IsUnderPressure) {
            DeleteSpare(ready.Texture);
            return null;
        }

        // All spares have completed their owning GL fence. The texture and its charge
        // remain within this generation. The new image wrapper supplies its alpha and color space.
        if (getError() != 0) {
            Quarantine();
            return null;
        }
        bindTexture(Texture2D, ready.Texture.Id);
        if (getError() != 0) {
            Quarantine();
            return null;
        }

        CompositionQualification.Count(CompositionQualification.Phase.TextureCompatibleReuse);
        return ready.Texture;
    }

    private void DeleteSpare(OwnedTexture texture)
    {
        texture.Charge.BeginGpuRetirement();
        uint id = texture.Id;
        deleteTextures(1, ref id);
        context.ResetContext(GRBackendState.All);
        if (getError() != 0) {
            Quarantine();
            return;
        }

        texture.Charge.ConfirmGpuRetirement();
        CompositionQualification.Count(CompositionQualification.Phase.TextureNativeDelete);
    }

    private OwnedTexture? TryAllocateTexture(SKImageInfo info, bool snapshotTexture = false)
    {
        if (quarantined || info.Width <= 0 || info.Height <= 0 || getError() != 0) {
            if (snapshotTexture)
                CompositionQualification.Count(CompositionQualification.Phase.TextureCacheUnavailable);
            return null;
        }

        var charge = generation.TryReserve(RenderResourceDomain.Gpu, checked((long)info.Width * info.Height * 4));
        if (charge is null || !charge.TryBeginAllocation()) {
            charge?.CancelAllocation();
            if (snapshotTexture) {
                CompositionQualification.Count(CompositionQualification.Phase.TextureGpuReservationDenied);
                if (CompositionQualification.IsActive && generation.IsGpuUnderPressure)
                    CompositionQualification.Count(CompositionQualification.Phase.TextureGpuPressure);
            }
            return null;
        }

        genTextures(1, out uint id);
        if (id == 0) {
            charge.CancelAllocation();
            return null;
        }

        charge.MarkAllocated();
        bindTexture(Texture2D, id);
        texStorage(Texture2D, 1, Rgba8, info.Width, info.Height);
        uint error = getError();
        context.ResetContext(GRBackendState.All);
        if (error == 0) {
            if (snapshotTexture)
                CompositionQualification.Count(CompositionQualification.Phase.TextureStorageAllocated, charge.Bytes);
            return new OwnedTexture(id, charge);
        }

        QueueRetirement(id, charge);
        return null;
    }

    private static GRBackendTexture Describe(OwnedTexture texture, SKImageInfo info)
        => new(info.Width, info.Height, false, new GRGlTextureInfo(Texture2D, texture.Id, Rgba8));

    internal bool IsUnderPressure => generation.IsGpuUnderPressure;
    internal bool IsQuarantined => quarantined;
    internal bool HasPendingRetirement => !quarantined && pending.Count != 0;

    internal void BeginFrame(bool useCache)
    {
        frame++;
        generation.RefreshCpuPressure();
        keepCompatibleSpare = recycleCompatibleTextures && useCache && !IsUnderPressure;
        if (!quarantined && !keepCompatibleSpare && spare is { } ready) {
            spare = null;
            DeleteSpare(ready.Texture);
        }
        Collect();
        if (quarantined)
            return;

        bool trim = !useCache || IsUnderPressure;
        foreach (var (source, cached) in images)
            if (trim || frame - cached.Frame > 1)
                unused.Add(source);

        if (unused.Count > 0) {
            context.Flush();
            context.Submit(false);
            foreach (var source in unused) {
                var cached = images[source];
                cached.Image.Dispose();
                QueueRetirement(cached.Texture.Id, cached.Texture.Charge,
                    keepCompatibleSpare ? cached.Size : null);
                CompositionQualification.Count(CompositionQualification.Phase.TextureCacheRetired,
                    frames: frame - cached.CreatedFrame);
                images.Remove(source);
            }
            unused.Clear();
        }
    }

    internal void Retire(ColorBacking backing, bool canSubmit)
    {
        if (canSubmit) {
            // Submit queued uses, including copies into the onscreen framebuffer.
            context.Flush();
            context.Submit(false);
        }

        backing.Surface.Dispose();
        if (canSubmit)
            QueueRetirement(backing.Id, backing.Charge);
        else
            Quarantine();
    }

    internal void Collect()
    {
        if (quarantined)
            return;

        for (int i = pending.Count - 1; i >= 0; i--) {
            var item = pending[i];
            uint status;
            using (CompositionQualification.Measure(CompositionQualification.Phase.TextureRetirementPoll))
                status = clientWait(item.Fence, item.Polled ? 0u : 1u, 0);
            if (status == 0x911B) { // GL_TIMEOUT_EXPIRED
                pending[i] = item with { Polled = true };
                continue;
            }

            if (status is not (0x911A or 0x911C)) { // GL_ALREADY_SIGNALED, GL_CONDITION_SATISFIED
                Quarantine();
                return;
            }

            bool keep = keepCompatibleSpare && !IsUnderPressure && spare is null && item.ReusableSize.HasValue;
            if (!keep) {
                if (item.ReusableSize.HasValue)
                    item.Charge.BeginGpuRetirement();
                uint id = item.Id;
                deleteTextures(1, ref id);
            }
            deleteSync(item.Fence);
            context.ResetContext(GRBackendState.All);
            if (getError() != 0) {
                Quarantine();
                return;
            }

            pending.RemoveAt(i);
            if (keep)
                spare = new ReusableTexture(new OwnedTexture(item.Id, item.Charge), item.ReusableSize!.Value);
            else {
                item.Charge.ConfirmGpuRetirement();
                CompositionQualification.Count(CompositionQualification.Phase.TextureNativeDelete);
            }
            CompositionQualification.Count(CompositionQualification.Phase.TextureRetirementCompleted,
                frames: frame - item.QueuedFrame);
        }
    }

    internal bool TryBeginOwnerTeardown() => generation.TryBeginGpuOwnerTeardown();

    internal void ReleaseCachedImageWrappers()
    {
        foreach (var cached in images.Values)
            cached.Image.Dispose();
        images.Clear();
    }

    internal void ConfirmOwnerDestroyed()
    {
        generation.ConfirmGpuOwnerDestroyed();
        pending.Clear();
        spare = null;
    }

    private void QueueRetirement(uint id, ResourceGeneration.Reservation charge, TextureSize? reusableSize = null)
    {
        if (!reusableSize.HasValue)
            charge.BeginGpuRetirement();
        // Reusable storage stays fully charged until its fence signals and the owner
        // either recycles it in the same generation or deletes it as a retired allocation.
        if (quarantined)
            return;

        nint fence = fenceSync(SyncGpuCommandsComplete, 0);
        if (fence == 0) {
            Quarantine();
            return;
        }

        pending.Add(new RetiredTexture(id, fence, charge, frame, Polled: false, reusableSize));
    }

    internal void Quarantine()
    {
        quarantined = true;
        generation.Quarantine();
    }

    private static T Load<T>(Func<string, nint> resolve, string name) where T : Delegate
    {
        nint address = resolve(name);
        return address != 0 ? Marshal.GetDelegateForFunctionPointer<T>(address) : throw new EntryPointNotFoundException(name);
    }

    private readonly record struct OwnedTexture(uint Id, ResourceGeneration.Reservation Charge);
    private readonly record struct TextureSize(int Width, int Height);
    private readonly record struct ReusableTexture(OwnedTexture Texture, TextureSize Size);
    private sealed class CachedTexture(SKImage image, OwnedTexture texture, uint frame, TextureSize size)
    {
        internal SKImage Image { get; } = image;
        internal OwnedTexture Texture { get; } = texture;
        internal uint CreatedFrame { get; } = frame;
        internal TextureSize Size { get; } = size;
        internal uint Frame { get; set; } = frame;
    }

    internal sealed record ColorBacking(uint Id, SKSurface Surface, ResourceGeneration.Reservation Charge);
    private readonly record struct RetiredTexture(uint Id, nint Fence, ResourceGeneration.Reservation Charge,
        uint QueuedFrame, bool Polled, TextureSize? ReusableSize);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void GenTextures(int count, out uint id);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void DeleteTextures(int count, ref uint id);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void BindTexture(uint target, uint id);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void TexStorage2D(uint target, int levels, uint format, int width, int height);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void TexSubImage2D(uint target, int level, int x, int y, int width, int height, uint format, uint type, nint pixels);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void BindBuffer(uint target, uint id);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void PixelStore(uint parameter, int value);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate uint GetError();
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint FenceSync(uint condition, uint flags);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate uint ClientWaitSync(nint sync, uint flags, ulong timeoutNs);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void DeleteSync(nint sync);
}
