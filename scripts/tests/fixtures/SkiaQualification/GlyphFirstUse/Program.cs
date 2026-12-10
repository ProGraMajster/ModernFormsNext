using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using SkiaSharp;

if (!OperatingSystem.IsWindows() || args is not [var path]) return 2;
using var output = new FileStream(path, FileMode.CreateNew);
var cold = GlyphProbe.Measure();
var warm = GlyphProbe.Measure();
using var process = Process.GetCurrentProcess();
string native = process.Modules.Cast<ProcessModule>()
    .Single(module => module.ModuleName.Equals("libSkiaSharp.dll", StringComparison.OrdinalIgnoreCase)).FileName;
string managed = typeof(SKCanvas).Assembly.Location;
if (!Path.GetFullPath(native).Equals(Path.Combine(AppContext.BaseDirectory, "libSkiaSharp.dll"), StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("The probe loaded Skia from an unexpected directory.");
JsonSerializer.Serialize(output, new {
    Workload = "skia-first-glyph-segoe-ui-emoji-v1",
    Runtime = RuntimeInformation.FrameworkDescription,
    Architecture = RuntimeInformation.ProcessArchitecture.ToString(),
    ManagedVersion = typeof(SKCanvas).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
    NativeVersion = SkiaSharpVersion.Native.ToString(),
    ManagedSha256 = Hash(managed), NativeSha256 = Hash(native), Cold = cold, Warm = warm
}, new JsonSerializerOptions { WriteIndented = true });
return 0;

static string Hash(string file) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))).ToLowerInvariant();

internal static class GlyphProbe
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static object Measure()
    {
        long start = Stopwatch.GetTimestamp();
        var (surface, setupDone, managerDone, fontDone, blobDone, drawDone, family) = Draw();
        using (surface) {
            using var bitmap = new SKBitmap(360, 42, SKColorType.Bgra8888, SKAlphaType.Premul);
            if (!surface.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0))
                throw new InvalidOperationException("The text readback failed.");
            var pixels = bitmap.Pixels;
            int ink = pixels.Count(pixel => pixel != SKColors.White);
            if (ink == 0) throw new InvalidOperationException("The glyph run was not rendered.");
            return new {
                Family = family, InkPixels = ink,
                PixelSha256 = Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes(pixels.AsSpan()))).ToLowerInvariant(),
                SetupMs = Stopwatch.GetElapsedTime(start, setupDone).TotalMilliseconds,
                FontManagerMs = Stopwatch.GetElapsedTime(setupDone, managerDone).TotalMilliseconds,
                TypefaceAndFontMs = Stopwatch.GetElapsedTime(managerDone, fontDone).TotalMilliseconds,
                BlobMs = Stopwatch.GetElapsedTime(fontDone, blobDone).TotalMilliseconds,
                DrawFlushMs = Stopwatch.GetElapsedTime(blobDone, drawDone).TotalMilliseconds,
                TotalMs = Stopwatch.GetElapsedTime(start, drawDone).TotalMilliseconds
            };
        }
    }

    // Start the full interval before this first-use JIT, allocation and native call.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (SKSurface Surface, long Setup, long Manager, long Font, long Blob, long Draw, string Family) Draw()
    {
        var surface = SKSurface.Create(new SKImageInfo(360, 42, SKColorType.Bgra8888, SKAlphaType.Premul));
        try {
            var canvas = surface.Canvas;
            canvas.Clear(SKColors.White);
            long setup = Stopwatch.GetTimestamp();
            var manager = SKFontManager.Default;
            long managerReady = Stopwatch.GetTimestamp();
            using var typeface = manager.MatchFamily("Segoe UI Emoji", SKFontStyle.Normal);
            using var font = new SKFont(typeface, 14) { Edging = SKFontEdging.SubpixelAntialias };
            long fontReady = Stopwatch.GetTimestamp();
            using var blob = SKTextBlob.Create("ModernFormsNext PerformanceLab — startup", font);
            long blobReady = Stopwatch.GetTimestamp();
            using var paint = new SKPaint { Color = SKColors.Black };
            canvas.DrawText(blob, 0, 20, paint);
            canvas.Flush();
            return (surface, setup, managerReady, fontReady, blobReady, Stopwatch.GetTimestamp(), typeface.FamilyName);
        }
        catch {
            surface.Dispose();
            throw;
        }
    }
}
