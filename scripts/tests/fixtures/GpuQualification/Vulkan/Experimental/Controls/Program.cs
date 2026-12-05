using System.Drawing;
using System.Text.Json;
using ModernFormsNext;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.GpuQualification;
using ModernFormsNext.Rendering;
using SkiaSharp;
using KitRect = ModernFormsNext.WindowKit.Rect;
using KitSize = ModernFormsNext.WindowKit.Size;

if (args.Length != 1 || File.Exists(args[0])) throw new ArgumentException("Supply an unused results JSON path.");
using var window = new Win32PresentWindow();
VulkanProbe.RunGraphitePresentation("VK_KHR_win32_surface", window.CreateSurface, 0, preflight: true, offscreen: context => {
    var info = new SKImageInfo(350, 180, SKColorType.Rgba8888, SKAlphaType.Premul);
    const long budget = 32 * 1024 * 1024;
    context.MaxBudgetedBytes = budget;
    using var panel = new OffscreenPanel { Size = new Size(350, 180) };
    using var button = new Button { Bounds = new Rectangle(12, 12, 180, 48), Text = "Save" };
    using var label = new Label { Bounds = new Rectangle(12, 72, 270, 34), Text = "ModernFormsNext" };
    panel.Controls.Add(button);
    panel.Controls.Add(label);
    var seen = new HashSet<(uint Id, bool Mipmapped)>();
    var counters = new List<ControlRenderObservation>();
    int requests = 0, repeatedIds = 0;
    SKBitmap? previousReference = null;
    byte[]? initial = null;
    bool contentChanged = false;
    bool resizedBuffer = false;
    using (var cache = new SKGraphiteImageCache())
    using (var recorder = context.CreateRecorder(budget, (owner, image, mipmapped) => {
        requests++;
        if (!seen.Add((image.UniqueId, mipmapped))) repeatedIds++;
        return cache.FindOrCreate(owner, image, mipmapped);
    }, cache.Dispose) ?? throw new InvalidOperationException("Could not create the control renderer recorder.")) {
        for (int frame = 0; frame < 4; frame++) {
            if (frame == 2) button.Text = "Save changes";
            if (frame == 3) button.Width = 210;
            using var raster = new SKBitmap(info);
            using (var canvas = new SKCanvas(raster)) Draw(canvas);
            var buffer = button.GetBackBuffer();
            bool reused = ReferenceEquals(previousReference, buffer);
            if (frame == 3) resizedBuffer = !reused && buffer.Width == 210;
            previousReference = buffer;
            var expected = raster.GetPixelSpan().ToArray();
            if (frame == 0) initial = expected;
            if (frame == 2) contentChanged = !initial!.AsSpan().SequenceEqual(expected);

            int pixelDifferences = 0, max = 0;
            requests = 0;
            repeatedIds = 0;
            using (IRenderFrame lease = new GraphiteControlFrame(context, recorder, info, actual => {
                var pixels = actual.GetPixelSpan();
                for (int i = 0; i < pixels.Length; i += 4) {
                    int delta = 0;
                    for (int c = 0; c < 4; c++) delta = Math.Max(delta, Math.Abs(expected[i + c] - pixels[i + c]));
                    if (delta > 16) pixelDifferences++;
                    max = Math.Max(max, delta);
                }
            })) {
                Draw(lease.Canvas);
                lease.Complete();
            }
            counters.Add(new(frame, reused, requests, repeatedIds, pixelDifferences, max, context.CurrentBudgetedBytes));
        }
    }

    context.PerformDeferredCleanup(TimeSpan.Zero);
    context.FreeGpuResources();
    File.WriteAllText(args[0], JsonSerializer.Serialize(new {
        contentChanged, resizedBuffer, panelSize = panel.Size, buttonSize = button.Size,
        panelVisible = panel.Visible, buttonVisible = button.Visible, controls = counters, budgetAfterCleanupBytes = context.CurrentBudgetedBytes
    }, new JsonSerializerOptions { WriteIndented = true }));
    if (!contentChanged || !resizedBuffer || !counters[1].ReusedCpuBitmap || counters.Any(x => x.ImageProviderRequests == 0))
        throw new InvalidOperationException("The framework control invalidation or image-provider path was not exercised.");

    void Draw(SKCanvas canvas) {
        canvas.Clear(new SKColor(32, 38, 53));
        panel.PaintChildren(new PaintEventArgs(info, canvas, 1));
    }
});

// Children of a detached root are otherwise invisible to the real paint pipeline.
internal sealed class OffscreenPanel : Panel
{
    public override bool Visible { get => true; set => base.Visible = value; }
}

internal sealed record ControlRenderObservation(int Frame, bool ReusedCpuBitmap, int ImageProviderRequests,
    int RepeatedInputIds, int PixelsDifferingOver16, int MaxDifference, long ContextBudgetedBytes);

/// <summary>Adapts private Graphite drawing to the framework's existing internal frame contract.</summary>
internal sealed class GraphiteControlFrame : IRenderFrame
{
    private readonly SKGraphiteContext context;
    private readonly SKGraphiteRecorder recorder;
    private readonly SKSurface surface;
    private readonly Action<SKBitmap> verify;
    private bool complete, disposed;

    internal GraphiteControlFrame(SKGraphiteContext context, SKGraphiteRecorder recorder,
        SKImageInfo info, Action<SKBitmap> verify)
    {
        this.context = context;
        this.recorder = recorder;
        this.verify = verify;
        ImageInfo = info;
        surface = SKSurface.Create(recorder, info) ?? throw new InvalidOperationException("Could not create the Graphite lease surface.");
    }

    public SKCanvas Canvas => !complete && !disposed ? surface.Canvas : throw new InvalidOperationException("The frame is sealed.");
    public SKImageInfo ImageInfo { get; }
    public KitSize LogicalSize => new(ImageInfo.Width, ImageInfo.Height);
    public double Scale => 1;
    public KitRect Damage => new(LogicalSize);
    public PerformanceRenderInfo RenderInfo => default;

    public void Complete()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        complete = true;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        try {
            using var recording = recorder.Snap();
            if (!complete) return;
            if (recording is null || context.InsertRecording(recording) != SKGraphiteInsertStatus.Success)
                throw new InvalidOperationException("Could not record the framework control scene.");
            SKBitmap? result = null;
            Exception? copyError = null;
            try {
                context.RequestReadPixels(surface, ImageInfo, new SKRectI(0, 0, ImageInfo.Width, ImageInfo.Height),
                    pixels => {
                        try { result = pixels?.ToBitmap(); }
                        catch (Exception error) { copyError = error; }
                    });
                if (!context.Submit(new SKGraphiteSubmitInfo { Sync = true }))
                    throw new InvalidOperationException("Could not submit the framework control scene.");
                context.CheckAsyncWorkCompletion();
                verify(result ?? throw new InvalidOperationException("The readback callback did not produce pixels.", copyError));
            }
            finally { result?.Dispose(); }
        }
        finally { surface.Dispose(); }
    }
}
