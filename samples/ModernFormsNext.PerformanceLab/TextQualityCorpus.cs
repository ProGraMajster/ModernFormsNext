using System.Drawing;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using SkiaSharp;
using Topten.RichTextKit;
using IOPath = System.IO.Path;

namespace ModernFormsNext.PerformanceLab;

// Extends the hidden-target comparison from the #663 glyph probe to real framework shaping.
// The corpus does not change framework rendering policy or approve image tolerances.
internal static class TextQualityCorpus
{
    private static readonly SKColor Outer = new(35, 43, 61);
    private static readonly SKColor Blue = new(63, 91, 157);
    private static readonly SKColor Light = new(246, 245, 239);
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static readonly Case[] Cases =
    [
        new("latin-small", "Segoe UI", "Ág. Zażółć ﬁ fl e\u0301", 9, SKColors.White, Blue),
        new("latin-serif", "Times New Roman", "Office AV — 0123", 16, new(29, 38, 48), Light),
        new("mono-dark", "Consolas", "A0() <> != 0xff", 12, new(223, 239, 191), new(19, 25, 30)),
        new("latin-large", "Segoe UI", "Rendered at 24", 24, SKColors.White, Blue),
        new("arabic-rtl", "Arial", "العَرَبِيَّة لا 123", 16, SKColors.White, Blue),
        new("hebrew-bidi", "Arial", "שלום עולם ABC 123", 16, new(29, 38, 48), Light),
        new("devanagari", "Nirmala UI", "नमस्ते हिन्दी क्षि", 17, SKColors.White, Blue),
        new("cjk-fallback", "Segoe UI", "日本語 中文 한글", 16, new(29, 38, 48), Light),
        new("color-emoji", "Segoe UI", "Test 🙂 👩‍💻 ❤️", 16, SKColors.White, Blue, ExactOnly: true),
        new("decoration", "Segoe UI", "Underline and strike", 13, SKColors.White, Blue,
            Style: FontStyle.Underline | FontStyle.Strikeout, ExactOnly: true),
        new("selection", "Segoe UI", "Select text here", 15, new(29, 38, 48), Light, Selection: true, ExactOnly: true),
        new("disabled", "Segoe UI", "Disabled help", 12, Theme.ForegroundDisabledColor, Light),
        new("wrapped", "Segoe UI", "Two wrapped lines of labeled text with safe clipping.", 14, SKColors.White, Blue, Wrapped: true),
        new("clip-ellipsis", "Segoe UI", "A long clipped label with an ellipsis", 16, SKColors.White, Blue, Tight: true, Ellipsis: true, ExactOnly: true),
        new("clip-partial", "Segoe UI", "ABCDEFG boundary", 17, SKColors.White, Blue, Tight: true, ExactOnly: true),
        new("fractional", "Segoe UI", "Ág. Fractional phase", 13, SKColors.White, Blue, Fractional: true, ExactOnly: true),
        new("translucent", "Segoe UI", "Overlay over pixels", 15, new(250, 225, 160, 185),
            new(63, 91, 157, 145), ExactOnly: true),
        new("srgb-matched", "Segoe UI", "Matched sRGB text", 15, SKColors.White, Blue, Profile: "srgb", ExactOnly: true),
        new("linear-matched", "Segoe UI", "Matched linear text", 15, SKColors.White, Blue, Profile: "linear", ExactOnly: true)
    ];

    internal static int Run(string backend, string output)
    {
        if (backend is not ("software" or "wgl" or "angle"))
            throw new ArgumentException("Choose software, wgl, or angle.");
        if (Directory.Exists(output) || File.Exists(output))
            throw new ArgumentException("Choose a new output directory.");

        CheckComparator();
        Directory.CreateDirectory(output);
        using var window = backend == "software" ? null : new QualificationWindow(show: false);
        using IQualificationGlContext? device = backend switch
        {
            "wgl" => new WglQualificationContext(window!.Dc),
            "angle" => new AngleQualificationContext(window!.Handle),
            _ => null
        };
        using var gl = device is null ? null : device.UsesGles
            ? GRGlInterface.CreateGles(device.Resolve)
            : GRGlInterface.CreateOpenGl(device.Resolve);
        using var context = gl is null ? null : GRContext.CreateGl(gl);
        if (device is not null && context is null)
            throw new InvalidOperationException("The selected Ganesh context could not be created.");

        var rows = new List<Result>();
        foreach (Case scene in Cases)
        {
            using var face = SKTypeface.FromFamilyName(scene.Font);
            foreach (int dpi in new[] { 96, 120, 144, 216 })
            {
                if (face is null || !face.FamilyName.Equals(scene.Font, StringComparison.OrdinalIgnoreCase))
                {
                    rows.Add(new(scene.Name, dpi, "requested-font-unavailable", face?.FamilyName));
                    continue;
                }

                Measure(scene, face, dpi, context, output, rows);
            }
        }

        var identity = ReadGraphicsIdentity(device);
        File.WriteAllText(IOPath.Combine(output, "corpus.json"), JsonSerializer.Serialize(new
        {
            CorpusVersion = 1, Backend = backend, Graphics = identity, NativeSkia = SkiaSharpVersion.Native.ToString(),
            Runtime = RuntimeInformation.FrameworkDescription, Windows = RuntimeInformation.OSDescription,
            Assembly = typeof(TextQualityCorpus).Assembly
                .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
                .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().SingleOrDefault()?.InformationalVersion,
            ComparatorControlsPassed = true,
            Definitions = Cases.Select(scene => new
            {
                scene.Name, scene.Font, scene.Size, Ink = scene.Ink.ToString(), Backdrop = scene.Backdrop.ToString(),
                Style = scene.Style.ToString(), scene.Selection, scene.Wrapped, scene.Tight, scene.Ellipsis,
                scene.Fractional, scene.ExactOnly, scene.Profile
            }),
            Cases = rows
        }, JsonOptions));
        return 0;
    }

    private static void Measure(Case scene, SKTypeface face, int dpi, GRContext? context, string output, List<Result> rows)
    {
        int Scale(int value) => DpiHelper.LogicalToDeviceUnits(value, dpi);
        var label = new SKSizeI(Scale(scene.Tight ? 100 : 324), Scale(scene.Wrapped ? 105 : 67));
        var origin = new SKPoint(13 + (scene.Fractional ? 0.25f : 0), 11);
        var bounds = new Rectangle(Scale(5), Scale(5), label.Width - Scale(10), label.Height - Scale(10));
        var clip = new SKRect(origin.X + bounds.Left, origin.Y + bounds.Top, origin.X + bounds.Right, origin.Y + bounds.Bottom);
        int fontSize = Scale(scene.Size);
        using var colorSpace = scene.Profile switch
        {
            "srgb" => SKColorSpace.CreateSrgb(),
            "linear" => SKColorSpace.CreateSrgbLinear(),
            _ => null
        };
        var info = new SKImageInfo(label.Width + 28, label.Height + 25, SKColorType.Rgba8888, SKAlphaType.Premul, colorSpace);
        var panel = new SKImageInfo(label.Width, label.Height, SKImageInfo.PlatformColorType, SKAlphaType.Premul, colorSpace);
        var referenceLayout = CreateLayout(scene, face, fontSize, bounds.Size, scene.Ink);
        var candidateLayout = CreateLayout(scene, face, fontSize, bounds.Size, scene.Ink);
        var shape = DescribeLayout(referenceLayout, scene.Text);
        var candidateShape = DescribeLayout(candidateLayout, scene.Text);

        // The allowed edge set comes only from the raster path. It cannot grow in
        // response to a candidate's pixels. Exact-only rows receive no edge exemption.
        var coverage = Raster(scene with { Selection = false }, CreateLayout(scene, face, fontSize, bounds.Size, SKColors.White),
            info, panel, bounds, origin, context: null, coverage: true);
        var cold = CapturePair();
        var warm = CapturePair();
        var metrics = Compare(cold.Reference, cold.Direct, coverage, info.Width, clip, scene.ExactOnly);
        var warmMetrics = Compare(warm.Reference, warm.Direct, coverage, info.Width, clip, scene.ExactOnly);
        var landmark = scene.Name is "latin-small" or "arabic-rtl" or "decoration" or "fractional" or "linear-matched";
        string? sample = landmark && dpi == 144 ? scene.Name : null;
        if (sample is not null)
            SaveSamples(output, sample, cold.Reference, cold.Direct, coverage, info);
        if (scene.Fractional)
            MeasureFractionalPhases(scene, referenceLayout, candidateLayout,
                CreateLayout(scene, face, fontSize, bounds.Size, SKColors.White), info, panel, bounds, context, output, dpi);

        rows.Add(new(scene.Name, dpi, "measured", face.FamilyName, scene.Text, fontSize, scene.Profile, scene.ExactOnly,
            shape, candidateShape.Sha256, metrics, warmMetrics, Hash(cold.Reference), Hash(cold.Direct),
            cold.Reference.AsSpan().SequenceEqual(warm.Reference), cold.Direct.AsSpan().SequenceEqual(warm.Direct), sample));

        (byte[] Reference, byte[] Direct) CapturePair()
            => (Raster(scene, referenceLayout, info, panel, bounds, origin, context, coverage: false),
                Direct(scene, candidateLayout, info, label, bounds, origin, context));
    }

    private static TextBlock CreateLayout(Case scene, SKTypeface face, int fontSize, Size bounds, SKColor ink)
        => TextMeasurer.CreateTextBlock(scene.Text, face, fontSize, bounds, TextAlignment.Auto, ink,
            scene.Wrapped ? 3 : 1, scene.Ellipsis, scene.Style);

    private static Shape DescribeLayout(TextBlock layout, string text)
    {
        var lines = layout.Lines.Select(line => new
        {
            line.Start, line.Length, line.YCoord, line.BaseLine, line.Width,
            Runs = line.Runs.Select(run => new
            {
                run.Start, run.Length, Direction = run.Direction.ToString(), run.XCoord, run.Width,
                Face = run.Typeface.FamilyName, Weight = run.Typeface.FontWeight, Slant = run.Typeface.FontSlant.ToString(),
                Glyphs = run.Glyphs.ToArray(), Clusters = run.Clusters.ToArray(),
                Positions = run.GlyphPositions.ToArray().Select(point => new { point.X, point.Y }).ToArray(),
                Advances = run.RelativeCodePointXCoords.ToArray()
            }).ToArray()
        }).ToArray();
        var carets = Enumerable.Range(0, text.EnumerateRunes().Count() + 1).Select(index =>
        {
            var rect = layout.GetCaretInfo(new CaretPosition(index)).CaretRectangle;
            return new { rect.Left, rect.Top, rect.Right, rect.Bottom };
        }).ToArray();
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new { layout.MeasuredWidth, layout.MeasuredHeight, Lines = lines, Carets = carets });
        return new(Hash(bytes), layout.MeasuredWidth, layout.MeasuredHeight, lines.Length,
            lines.SelectMany(line => line.Runs).Select(run => run.Face).Distinct().ToArray(),
            lines.Sum(line => line.Runs.Sum(run => run.Glyphs.Length)),
            lines.Sum(line => line.Runs.Sum(run => run.Glyphs.Count(glyph => glyph == 0))));
    }

    private static void MeasureFractionalPhases(Case scene, TextBlock referenceLayout, TextBlock candidateLayout,
        TextBlock coverageLayout, SKImageInfo info, SKImageInfo panel, Rectangle bounds, GRContext? context, string output, int dpi)
    {
        var integerOrigin = new SKPoint(13, 11);
        byte[] integerRaster = Raster(scene, referenceLayout, info, panel, bounds, integerOrigin, context, coverage: false);
        byte[] integerDirect = Direct(scene, candidateLayout, info, new(panel.Width, panel.Height), bounds, integerOrigin, context);
        var rows = new List<object>();
        foreach (float phase in new[] { 0f, 0.125f, 0.25f, 0.375f })
        {
            var fractionalOrigin = new SKPoint(integerOrigin.X + phase, integerOrigin.Y);
            var clip = new SKRect(fractionalOrigin.X + bounds.Left, fractionalOrigin.Y + bounds.Top,
                fractionalOrigin.X + bounds.Right, fractionalOrigin.Y + bounds.Bottom);
            byte[] coverage = Raster(scene, coverageLayout, info, panel, bounds, fractionalOrigin, null, coverage: true);
            byte[] snappedRaster = Raster(scene, referenceLayout, info, panel, bounds, fractionalOrigin, context, coverage: false);
            byte[] matchedRaster = Raster(scene, referenceLayout, info, panel, bounds, integerOrigin, context, coverage: false, textPhase: phase);
            byte[] direct = Direct(scene, candidateLayout, info, new(panel.Width, panel.Height), bounds, fractionalOrigin, context);

            rows.Add(new
            {
                Phase = phase,
                NearestEqualsIntegerRaster = snappedRaster.AsSpan().SequenceEqual(integerRaster),
                DirectEqualsIntegerDirect = direct.AsSpan().SequenceEqual(integerDirect),
                SnapshotVsDirect = Compare(snappedRaster, direct, coverage, info.Width, clip, exactOnly: true),
                PhaseMatchedVsDirect = Compare(matchedRaster, direct, coverage, info.Width, clip, exactOnly: true)
            });
        }

        string path = IOPath.Combine(output, $"fractional-phase-controls-{dpi}.json");
        File.WriteAllText(path, JsonSerializer.Serialize(rows, JsonOptions));
    }

    private static byte[] Raster(Case scene, TextBlock layout, SKImageInfo info, SKImageInfo panel,
        Rectangle bounds, SKPoint origin, GRContext? context, bool coverage, float textPhase = 0)
    {
        using var bitmap = new SKBitmap(panel);
        using (var raster = new SKCanvas(bitmap))
        {
            raster.Clear(coverage ? SKColors.Transparent : scene.Backdrop);
            // The phase-matched control shifts glyph coverage before the bitmap is sampled.
            if (textPhase != 0)
                raster.Translate(textPhase, 0);
            PaintText(raster, scene, layout, bounds);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var target = CreateSurface(info, context);
        target.Canvas.Clear(coverage ? SKColors.Transparent : Outer);
        target.Canvas.DrawImage(image, origin.X, origin.Y, new SKSamplingOptions(SKFilterMode.Nearest));
        return Read(target, info, context);
    }

    private static byte[] Direct(Case scene, TextBlock layout, SKImageInfo info, SKSizeI panel,
        Rectangle bounds, SKPoint origin, GRContext? context)
    {
        using var target = CreateSurface(info, context);
        var canvas = target.Canvas;
        canvas.Clear(Outer);
        canvas.Translate(origin.X, origin.Y);
        var panelBounds = new SKRect(0, 0, panel.Width, panel.Height);
        canvas.ClipRect(panelBounds);
        using var paint = new SKPaint { Color = scene.Backdrop };
        canvas.DrawRect(panelBounds, paint);
        PaintText(canvas, scene, layout, bounds);
        return Read(target, info, context);
    }

    private static void PaintText(SKCanvas canvas, Case scene, TextBlock layout, Rectangle bounds)
    {
        var clip = new SKRect(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
        canvas.Save();
        canvas.ClipRect(clip);
        var selection = scene.Selection ? new TextSelection(1, 7, new SKColor(135, 205, 244)) : default;
        canvas.DrawTextBlock(layout, bounds.Location, selection);
        canvas.Restore();
    }

    private static SKSurface CreateSurface(SKImageInfo info, GRContext? context)
        => (context is null ? SKSurface.Create(info) : SKSurface.Create(context, true, info, 0))
            ?? throw new InvalidOperationException("The offscreen rendering target could not be allocated.");

    private static byte[] Read(SKSurface target, SKImageInfo info, GRContext? context)
    {
        if (context is not null)
        {
            context.Flush(target);
            context.Submit(true);
            if (context.IsAbandoned)
                throw new InvalidOperationException("The offscreen graphics context was abandoned.");
        }
        using var pixels = new SKBitmap(info);
        if (!target.ReadPixels(info, pixels.GetPixels(), pixels.RowBytes, 0, 0))
            throw new InvalidOperationException("The offscreen target could not be read.");
        return pixels.Bytes;
    }

    private static Metrics Compare(byte[] reference, byte[] direct, byte[] coverage, int width, SKRect clip, bool exactOnly)
    {
        int changed = 0, edges = 0, edgeChanged = 0, hard = 0, outsideClip = 0, solid = 0, maximum = 0;
        var edgeDeltaHistogram = new int[256];
        for (int i = 0; i < reference.Length; i += 4)
        {
            int alpha = coverage[i + 3];
            bool edge = alpha is > 0 and < 255;
            if (edge) edges++;
            if (alpha == 255) solid++;
            int delta = 0;
            for (int c = 0; c < 4; c++)
                delta = Math.Max(delta, Math.Abs(reference[i + c] - direct[i + c]));
            if (edge) edgeDeltaHistogram[delta]++;
            if (delta == 0) continue;

            changed++;
            maximum = Math.Max(maximum, delta);
            if (edge) edgeChanged++;
            int x = (i / 4) % width, y = (i / 4) / width;
            bool inClip = clip.Contains(x + 0.5f, y + 0.5f);
            if (!inClip) outsideClip++;
            if (exactOnly || !edge || !inClip) hard++;
        }

        int cumulative = 0, p95 = 0;
        while (p95 < 255 && (cumulative += edgeDeltaHistogram[p95]) * 100L < edges * 95L) p95++;
        return new(changed, edges, edgeChanged, solid, hard, outsideClip, maximum,
            Math.Max(0, Array.FindLastIndex(edgeDeltaHistogram, count => count > 0)),
            p95, edges == 0 ? null : 100d * edgeChanged / edges);
    }

    private static void CheckComparator()
    {
        byte[] reference = new byte[4 * 3];
        byte[] coverage = [0, 0, 0, 128, 0, 0, 0, 255, 0, 0, 0, 0];
        byte[] direct = (byte[])reference.Clone();
        direct[0] = 1;
        var clip = new SKRect(0, 0, 2, 1);
        if (Compare(reference, direct, coverage, 3, clip, false) is not { HardPixels: 0, ChangedEdgePixels: 1 } ||
            Compare(reference, direct, coverage, 3, clip, true).HardPixels != 1)
            throw new InvalidOperationException("The edge-only and exact-only comparator controls disagree.");
        direct[4] = 1;
        direct[8] = 1;
        if (Compare(reference, direct, coverage, 3, clip, false) is not { HardPixels: 2, OutsideClipPixels: 1 })
            throw new InvalidOperationException("The comparator accepted an interior or clip leak.");
    }

    private static void SaveSamples(string output, string sample, byte[] reference, byte[] direct, byte[] mask, SKImageInfo info)
    {
        // Keep only a fixed set of examples. Their raw RGBA bytes and geometry can reproduce
        // the comparison and edge masks without treating a compressed preview as a measurement.
        File.WriteAllBytes(IOPath.Combine(output, sample + "-raster.rgba"), reference);
        File.WriteAllBytes(IOPath.Combine(output, sample + "-direct.rgba"), direct);
        File.WriteAllBytes(IOPath.Combine(output, sample + "-coverage.rgba"), mask);
        File.WriteAllText(IOPath.Combine(output, sample + "-dimensions.json"),
            JsonSerializer.Serialize(new { info.Width, info.Height, Format = "RGBA8888 premultiplied" }));
    }

    private static object? ReadGraphicsIdentity(IQualificationGlContext? device)
    {
        if (device is null) return null;
        nint symbol = device.Resolve("glGetString");
        if (symbol == 0) return null;
        var query = Marshal.GetDelegateForFunctionPointer<GetGlString>(symbol);
        return new
        {
            Vendor = Marshal.PtrToStringAnsi(query(0x1F00)),
            Renderer = Marshal.PtrToStringAnsi(query(0x1F01)),
            Version = Marshal.PtrToStringAnsi(query(0x1F02))
        };
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint GetGlString(uint name);

    private sealed record Case(string Name, string Font, string Text, int Size, SKColor Ink, SKColor Backdrop,
        FontStyle Style = FontStyle.Regular, bool Selection = false, bool Wrapped = false, bool Tight = false,
        bool Ellipsis = false, bool Fractional = false, bool ExactOnly = false, string Profile = "untagged");
    private sealed record Result(string Name, int Dpi, string Status, string? ResolvedFont, string? Text = null,
        int? FontSizePixels = null, string? ColorProfile = null, bool? ExactOnly = null, Shape? RasterShape = null,
        string? DirectShapeSha256 = null, Metrics? Initial = null, Metrics? Repeat = null, string? RasterSha256 = null,
        string? DirectSha256 = null, bool? RasterStable = null, bool? DirectStable = null, string? Example = null);
    private sealed record Shape(string Sha256, float Width, float Height, int Lines, string[] ResolvedRunFonts,
        int GlyphCount, int MissingGlyphs);
    private sealed record Metrics(int ChangedPixels, int ReferenceEdgePixels, int ChangedEdgePixels, int ReferenceSolidPixels,
        int HardPixels, int OutsideClipPixels, int MaximumChannelDelta, int MaximumEdgeChannelDelta, int P95EdgePixelDelta,
        double? ChangedEdgePercent);
}
