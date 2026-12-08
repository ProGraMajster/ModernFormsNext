using Android.App;
using Android.OS;
using Android.Widget;
using SkiaSharp;
using SkiaSharp.HarfBuzz;
using Topten.RichTextKit;

namespace ModernFormsNext.DistributionQualification;

[Activity(MainLauncher = true, Exported = true)]
public sealed class PackageProbe : Activity
{
    protected override void OnCreate(Bundle? state)
    {
        base.OnCreate(state);
        using var rendered = SKSurface.Create(new SKImageInfo(192, 48))
            ?? throw new InvalidOperationException("The raster surface is unavailable.");
        using var font = new SKFont(SKTypeface.Default, 16);
        using var shaper = new SKShaper(SKTypeface.Default);
        var glyphs = shaper.Shape("Paired SkiaSharp", font);
        var block = new TextBlock();
        block.AddText("RichTextKit and direct SkiaSharp", new Style { FontSize = 14, TextColor = SKColors.White });
        block.Paint(rendered.Canvas, new SKPoint(2, 2));
        if (glyphs.Codepoints.Length == 0 || block.MeasuredWidth <= 0)
            throw new InvalidOperationException("The restored shaping libraries did not render text.");
        SetContentView(new TextView(this) { Text = $"SkiaSharp {SkiaSharpVersion.Native} and companion libraries rendered." });
    }
}
