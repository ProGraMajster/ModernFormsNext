using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using HarfBuzzSharp;
using SkiaSharp;
using SkiaSharp.HarfBuzz;
using Topten.RichTextKit;

using var surface = SKSurface.Create(new SKImageInfo(144, 48)) ?? throw new InvalidOperationException("Raster surface missing.");
surface.Canvas.Clear(SKColors.Black);
using var font = new SKFont(SKTypeface.Default, 16);
using var paint = new SKPaint { Color = SKColors.White };
using var shaper = new SKShaper(SKTypeface.Default);
var shaped = shaper.Shape("Paired SkiaSharp", font);
if (shaped.Codepoints.Length == 0) throw new InvalidOperationException("SkiaSharp.HarfBuzz produced no glyphs.");
var block = new TextBlock();
block.AddText("RichTextKit and direct SkiaSharp", new Style { FontSize = 14, TextColor = SKColors.White });
block.Paint(surface.Canvas, new SKPoint(2, 2));
using var image = surface.Snapshot();
using var pixels = image.PeekPixels();
if (pixels.GetPixelColor(2, 2) != SKColors.Black || block.MeasuredWidth <= 0)
    throw new InvalidOperationException("The raster and RichTextKit probes did not complete.");

nint loaded = Native.GetModuleHandle("libSkiaSharp.dll");
if (loaded == 0) throw new InvalidOperationException("Skia native module was not loaded.");
var module = new char[2048];
uint length = Native.GetModuleFileName(loaded, module, (uint)module.Length);
string nativePath = new(module, 0, (int)length);
string? extractionRoot = Environment.GetEnvironmentVariable("DOTNET_BUNDLE_EXTRACT_BASE_DIR");
bool fromBundle = extractionRoot is not null && Path.GetFullPath(nativePath).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(extractionRoot)) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
if (length == 0 || (!fromBundle && !Path.GetFullPath(nativePath).Equals(Path.Combine(AppContext.BaseDirectory, "libSkiaSharp.dll"), StringComparison.OrdinalIgnoreCase)))
    throw new InvalidOperationException("The restored application did not load exactly its app-local Skia DLL.");
using var file = File.OpenRead(nativePath);
var receipt = new ConsumerReceipt(typeof(GRContext).Assembly.FullName,
    typeof(GRContext).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
    typeof(SKShaper).Assembly.FullName, typeof(Blob).Assembly.FullName, typeof(TextBlock).Assembly.FullName,
    nativePath, SkiaSharpVersion.Native.ToString(), Convert.ToHexString(SHA256.HashData(file)), RuntimeInformation.FrameworkDescription);
Console.WriteLine(JsonSerializer.Serialize(receipt, ConsumerJson.Default.ConsumerReceipt));

internal sealed record ConsumerReceipt(string? Skia, string? Source, string? SkiaHarfBuzz, string? HarfBuzz,
    string? RichText, string Module, string Native, string Hash, string Framework);

[JsonSerializable(typeof(ConsumerReceipt))]
internal sealed partial class ConsumerJson : JsonSerializerContext { }

static class Native
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    internal static extern nint GetModuleHandle(string moduleName);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    internal static extern uint GetModuleFileName(nint module, char[] fileName, uint size);
}
