using SkiaSharp;

namespace ModernFormsNext;

/// <summary>Identifies the outcome of an explicit, local control export.</summary>
public enum CaptureStatus
{
    /// <summary>The caller owns the complete PNG.</summary>
    Success,
    /// <summary>The mounted tree contains private content. No pixels are returned.</summary>
    Protected,
    /// <summary>The requested extent, presentation or native content cannot be isolated safely.</summary>
    Unsupported,
    /// <summary>The target is detached, closed, hidden or outside its viewport.</summary>
    Unavailable,
    /// <summary>A size, traversal or allocation budget would be exceeded.</summary>
    LimitExceeded,
    /// <summary>Another capture is in progress. The request was not queued.</summary>
    Busy,
    /// <summary>Presentation or authorization changed before publication. Discard the frame.</summary>
    Stale
}

/// <summary>Defines immutable per-call limits and presentation for a local PNG export.</summary>
public sealed class CaptureOptions
{
    /// <summary>Creates transparent, viewport-only options at one pixel per logical unit.</summary>
    public CaptureOptions() { }

    /// <summary>Gets the desired pixels per logical unit, greater than zero and at most four.</summary>
    /// <value>One by default. Resamples the current device raster, rounding dimensions up.</value>
    public double Scale { get; init; } = 1;

    /// <summary>Gets the sRGB color behind the isolated subtree. Defaults to transparent.</summary>
    public SKColor Background { get; init; } = SKColors.Transparent;

    /// <summary>Gets the output area ceiling, from one through 2,097,152 pixels (default).</summary>
    public int MaximumPixels { get; init; } = 2_097_152;

    /// <summary>Gets the maximum returned PNG length, from one through 8,388,608 bytes (default).</summary>
    public int MaximumBytes { get; init; } = 8_388_608;

    /// <summary>Requests the entire scroll extent. Currently returns Unsupported without realizing any items.</summary>
    /// <value>False captures only the mounted viewport.</value>
    public bool FullContent { get; init; }

    internal Action? EncodedForTesting { get; init; }
}

/// <summary>Owns a detached sRGB PNG until disposed. Failures never contain pixels.</summary>
/// <remarks>Use on one thread at a time. Copy bytes before disposal if longer ownership is needed.</remarks>
public sealed class CaptureResult : IDisposable
{
    private byte[]? bytes;
    internal CaptureResult(CaptureStatus status, byte[]? png = null, int width = 0, int height = 0)
        => (Status, bytes, PixelWidth, PixelHeight) = (status, png, width, height);

    /// <summary>Gets the immutable outcome.</summary>
    public CaptureStatus Status { get; }
    /// <summary>Gets the output width in pixels, or zero on failure.</summary>
    public int PixelWidth { get; }
    /// <summary>Gets the output height in pixels, or zero on failure.</summary>
    public int PixelHeight { get; }
    /// <summary>Gets the borrowed encoded bytes, empty on failure or after disposal.</summary>
    public ReadOnlyMemory<byte> Png => bytes;

    /// <summary>Clears the owned PNG, including previously borrowed views. Safe to repeat.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref bytes, null) is { } data) Array.Clear(data);
    }
}

/// <summary>Exports explicitly selected, application-owned managed visuals without reading a display.</summary>
public static class ControlCapture
{
    private static readonly Lock Publication = new();
    private static CaptureFrame? active;

    // A custom painter can rebuild PaintEventArgs before calling base.OnPaint. A lost
    // capture context must never send that traversal into the live bitmap cache.
    [ThreadStatic] internal static CaptureFrame? Painting;

    /// <summary>Repaints the visible part of a mounted control and its descendants into an isolated PNG.</summary>
    /// <param name="control">A control on the calling UI thread, mounted in a window or Skia surface.</param>
    /// <param name="options">Explicit output and budget choices. Never saved or transmitted by this API.</param>
    /// <param name="cancellationToken">Checked before and between paints and after worker encoding.</param>
    /// <returns>A caller-owned result. Check <see cref="CaptureResult.Status"/> before using the PNG.</returns>
    /// <remarks>
    /// Call after layout. Painting is synchronous on the UI thread. Scaling and encoding run on a worker.
    /// The entire host is refused for marked subtrees, password editors or native hosts, even if hidden.
    /// Custom painters are trusted application code and must mark any privately sourced content in advance.
    /// Independent windows, siblings, outer shadows, interaction and focus overlays are excluded.
    /// Controls that generate pages or update interactive geometry during paint can return
    /// <see cref="CaptureStatus.Unsupported"/>. Use the original paint arguments for base calls.
    /// Report custom privacy changes through <see cref="Control.IsCaptureProtected"/> or
    /// synchronous accessibility notifications on the owning UI thread.
    /// No scrolling, layout, animation advancement or virtualization requests are made.
    /// Up to 2,048 mounted nodes, depth 64, 512 paints, 4,194,304 aggregate source pixels and
    /// 8,192 pixels per dimension are supported. These limits exclude application allocations.
    /// An invalidation on the calling thread may revoke a pending frame. Painter errors fault the task.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Either required argument is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A limit or scale is outside its documented range.</exception>
    /// <exception cref="InvalidOperationException">Called off the owning thread or PNG encoding failed.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was observed before completion.</exception>
    /// <example><code>
    /// using var image = await ControlCapture.CaptureAsync(label, new CaptureOptions { Scale = 2 });
    /// if (image.Status == CaptureStatus.Success) ShowLocalPreview(image.Png);
    /// </code></example>
    public static Task<CaptureResult> CaptureAsync(Control control, CaptureOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(control);
        ArgumentNullException.ThrowIfNull(options);
        if (!double.IsFinite(options.Scale) || options.Scale is <= 0 or > 4 ||
            options.MaximumPixels is < 1 or > 2_097_152 || options.MaximumBytes is < 1 or > 8_388_608)
            throw new ArgumentOutOfRangeException(nameof(options));
        control.VerifyCaptureThread();
        if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<CaptureResult>(cancellationToken);
        if (options.FullContent) return Task.FromResult(new CaptureResult(CaptureStatus.Unsupported));

        var frame = new CaptureFrame(cancellationToken);
        lock (Publication)
        {
            if (active != null) return Task.FromResult(new CaptureResult(CaptureStatus.Busy));
            Volatile.Write(ref active, frame);
        }
        try
        {
            var viewport = control.CaptureViewport(frame);
            var size = frame.OutputSize(viewport, options, control.Scaling);
            SKBitmap source;
            Painting = frame;
            try { source = frame.Paint(control); }
            finally { Painting = null; }
            try
            {
                // Do not flow the caller's execution context or a control reference to the encoder.
                if (!ThreadPool.UnsafeQueueUserWorkItem(static job =>
                    job.frame.Encode(job.source, job.viewport, job.size, job.options),
                    (frame, source, viewport, size, options), preferLocal: false))
                    throw new InvalidOperationException("Cannot schedule PNG encoding.");
            }
            catch { source.Dispose(); throw; }
        }
        catch (Exception error) { frame.Complete(null, error); }
        return frame.Completion.Task;
    }

    // A UI-thread mutation also invalidates a frame that is already encoding. The ticket retains
    // no controls. Conservative invalidation includes changes in other windows on that thread.
    internal static void Revoke()
    {
        if (Volatile.Read(ref active) is { } frame && frame.ThreadId == Environment.CurrentManagedThreadId)
            frame.Revoke();
    }

    internal static SKData EncodeBitmap(SKBitmap bitmap)
    {
        using var image = SKImage.FromBitmap(bitmap);
        return image.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new InvalidOperationException("Skia could not encode the snapshot as PNG.");
    }

    internal sealed class Refusal(CaptureStatus status) : Exception
    {
        internal CaptureStatus Status => status;
    }

    internal sealed class CaptureFrame(CancellationToken token)
    {
        internal readonly int ThreadId = Environment.CurrentManagedThreadId;
        internal readonly TaskCompletionSource<CaptureResult> Completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private volatile bool revoked;
        private long remaining = 4_194_304;
        private int paints;

        internal void Revoke() { lock (Publication) revoked = true; }

        internal void Check()
        {
            token.ThrowIfCancellationRequested();
            if (revoked) throw new Refusal(CaptureStatus.Stale);
        }

        internal SKSizeI OutputSize(SKRectI viewport, CaptureOptions options, double density)
        {
            double w = Math.Ceiling(viewport.Width * options.Scale / density);
            double h = Math.Ceiling(viewport.Height * options.Scale / density);
            if (!(w is >= 1 and <= 8192 && h is >= 1 and <= 8192 && w * h <= options.MaximumPixels))
                throw new Refusal(CaptureStatus.LimitExceeded);
            return new((int)w, (int)h);
        }

        private Control? currentPainter;

        internal void VerifyPainter(Control control, PaintEventArgs args)
        {
            Check();
            if (ReferenceEquals(currentPainter, control) && ReferenceEquals(args.Capture, this)) return;
            Revoke();
            throw new Refusal(CaptureStatus.Stale);
        }

        internal SKBitmap Paint(Control control)
        {
            Check();
            control.CheckCapturePrivacy();
            int w = control.ScaledWidth, h = control.ScaledHeight;
            if (++paints > 512 || w is < 1 or > 8192 || h is < 1 or > 8192 || (remaining -= (long)w * h) < 0)
                throw new Refusal(CaptureStatus.LimitExceeded);
            Check();
            var bitmap = new SKBitmap(w, h, SKImageInfo.PlatformColorType, SKAlphaType.Premul);
            try
            {
                using var canvas = new SKCanvas(bitmap);
                canvas.Clear(SKColors.Transparent);
                var args = new PaintEventArgs(bitmap.Info, canvas, control.Scaling) { Capture = this };
                // Keep the identity only for the synchronous paint stack. No control
                // reference crosses into the encoding job, including on callback failure.
                var previous = currentPainter;
                currentPainter = control;
                try { control.RaisePaint(args, includeBackground: true); }
                finally { currentPainter = previous; }
                Check();
                canvas.Flush();
                return bitmap;
            }
            catch { bitmap.Dispose(); throw; }
        }

        private CaptureResult EncodePng(SKBitmap source, SKRectI viewport, SKSizeI size, CaptureOptions options)
        {
            Check();
            using var color = SKColorSpace.CreateSrgb();
            using var output = new SKBitmap(new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul, color));
            using (var canvas = new SKCanvas(output))
            {
                canvas.Clear(options.Background);
                canvas.DrawBitmap(source, viewport, SKRect.Create(size.Width, size.Height), new SKSamplingOptions(SKFilterMode.Nearest));
                canvas.Flush();
            }
            Check();
            using var data = EncodeBitmap(output);
            options.EncodedForTesting?.Invoke();
            Check();
            if (data.Size > options.MaximumBytes) throw new Refusal(CaptureStatus.LimitExceeded);
            return new(CaptureStatus.Success, data.ToArray(), size.Width, size.Height);
        }

        internal void Encode(SKBitmap source, SKRectI viewport, SKSizeI size, CaptureOptions options)
        {
            CaptureResult? result = null;
            try
            {
                using (source) result = EncodePng(source, viewport, size, options);
                Complete(result, null);
            }
            catch (Exception error) { Complete(result, error); }
        }

        internal void Complete(CaptureResult? result, Exception? error)
        {
            lock (Publication)
            {
                // Linearize publication against UI revocation. Cancellation may arrive even
                // during the last managed copy. Never expose the discarded array.
                if (revoked || error != null) result?.Dispose();
                if (token.IsCancellationRequested) { result?.Dispose(); Completion.SetCanceled(token); }
                else if (revoked) Completion.SetResult(new(CaptureStatus.Stale));
                else if (error is Refusal denied) Completion.SetResult(new(denied.Status));
                else if (error != null) Completion.SetException(error);
                else Completion.SetResult(result!);
                // Continuations run asynchronously and admission takes this same lock.
                Volatile.Write(ref active, null);
            }
        }
    }
}
