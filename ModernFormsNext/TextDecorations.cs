using System.Text;
using ModernFormsNext.WindowKit;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;
using Topten.RichTextKit;

namespace ModernFormsNext;

// Immutable scalar values are resolved per paint, never stored on the document or shaped block.
internal struct TextDecorations
{
    internal SKColor? UnderlineColor;
    internal double? UnderlineThickness;
    internal SKColor? StrikethroughColor;
    internal double? StrikethroughThickness;

    private readonly bool Underline => UnderlineColor.HasValue || UnderlineThickness.HasValue;
    private readonly bool Strike => StrikethroughColor.HasValue || StrikethroughThickness.HasValue;

    internal static TextDecorations Resolve(Control? control, ControlStyle? style = null)
    {
        if (control is null || !control.Enabled) return default;
        var result = (style ?? control.CurrentStyle).ResolveDecorations();
        if (!result.Underline && !result.Strike) return default;
        if (AvaloniaGlobals.GetService<IPlatformSettings>()?.GetColorValues().ContrastPreference == ColorContrastPreference.High)
            return default;

        result.UnderlineThickness *= control.Scaling;
        result.StrikethroughThickness *= control.Scaling;
        return result;
    }

    internal readonly void Paint(TextBlock block, SKCanvas canvas, SKPoint origin, TextPaintOptions options,
        bool brushMask = false)
    {
        if (!Underline && !Strike)
        {
            block.Paint(canvas, origin, options);
            return;
        }

        // RichTextKit 0.6.175 shares one paint for glyphs and lines. Hide only the replaced
        // solid lines during this synchronous paint. Never mutate the source style or
        // invalidate the editor's shaped layout, selection geometry or cached text blobs.
        List<(FontRun Run, Style Original)>? changed = null;
        try
        {
            foreach (var line in block.Lines)
            foreach (var run in line.Runs)
            {
                if (run.RunKind != FontRunKind.Normal || run.Style is not Style original) continue;
                bool underline = Underline && original.Underline == UnderlineStyle.Solid;
                bool strike = Strike && original.StrikeThrough == StrikeThroughStyle.Solid;
                if (!underline && !strike) continue;

                (changed ??= []).Add((run, original));
                run.Style = original.Modify(underline: underline ? UnderlineStyle.None : null,
                    strikeThrough: strike ? StrikeThroughStyle.None : null);
            }
            block.Paint(canvas, origin, options);
        }
        finally
        {
            if (changed is not null)
                foreach (var item in changed) item.Run.Style = item.Original;
        }

        if (changed is not null)
            DrawLines(block, canvas, origin, options, brushMask ? false : null);
    }

    // Thickness-only lines participate in a foreground brush mask. Explicit colors must
    // be drawn after SrcIn compositing so that a gradient cannot recolor them.
    internal readonly void DrawLines(TextBlock block, SKCanvas canvas, SKPoint origin,
        TextPaintOptions options, bool? explicitColors)
    {
        bool underline = Underline && (explicitColors is null || UnderlineColor.HasValue == explicitColors);
        bool strike = Strike && (explicitColors is null || StrikethroughColor.HasValue == explicitColors);
        if (!underline && !strike) return;

        using var paint = new SKPaint { IsAntialias = true };
        foreach (var line in block.Lines)
        foreach (var run in line.Runs)
        {
            if (run.RunKind != FontRunKind.Normal || run.Style is not Style style ||
                run.Width <= 0 || run.Glyphs.Length == 0) continue;
            bool drawUnderline = underline && style.Underline == UnderlineStyle.Solid;
            bool drawStrike = strike && style.StrikeThrough == StrikeThroughStyle.Solid;
            if (!drawUnderline && !drawStrike) continue;

            // Unwrapped final lines can retain spaces inside a normal run. Trim only at
            // a line or authored span boundary, never at an internal font fallback split.
            // Use the shaper’s logical boundary so RTL trims from the correct visual side.
            float left = origin.X + run.XCoord;
            float right = left + run.Width;
            if (run.End == line.End || run.End == run.StyleRun.End)
            {
                int end = run.Length;
                var points = run.CodePoints;
                while (end > 0 && Rune.TryCreate(points[end - 1], out var point) && Rune.IsWhiteSpace(point)) end--;
                if (end == 0) continue;
                if (end != run.Length)
                {
                    float edge = origin.X + run.GetXCoordOfCodePointIndex(run.Start + end);
                    if (run.Direction == TextDirection.RTL) left = edge;
                    else right = edge;
                    if (left >= right) continue;
                }
            }

            // Use this run’s fallback face and match RichTextKit’s native metric defaults.
            using var font = new SKFont(run.Typeface, style.FontSize)
            {
                Hinting = options.Hinting, Edging = options.Edging, Subpixel = options.SubpixelPositioning
            };
            var metrics = font.Metrics;
            float baseline = origin.Y + line.YCoord + line.BaseLine;
            if (drawUnderline)
            {
                paint.Color = UnderlineColor ?? style.TextColor;
                paint.StrokeWidth = (float)(UnderlineThickness ?? Math.Max(1, metrics.UnderlineThickness ?? 1));
                float y = baseline + Math.Max(1, metrics.UnderlinePosition ?? 0);
                canvas.DrawLine(left, y, right, y, paint);
            }
            if (drawStrike)
            {
                paint.Color = StrikethroughColor ?? style.TextColor;
                paint.StrokeWidth = (float)(StrikethroughThickness ?? Math.Max(1, metrics.StrikeoutThickness ?? 1));
                float y = baseline + (metrics.StrikeoutPosition ?? 0);
                canvas.DrawLine(left, y, right, y, paint);
            }
        }
    }
}
