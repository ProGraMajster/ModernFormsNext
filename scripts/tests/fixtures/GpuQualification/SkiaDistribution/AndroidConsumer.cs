using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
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
        using var snapshot = rendered.Snapshot();
        using var pixels = SKBitmap.FromImage(snapshot);
        int inkPixels = 0;
        for (int y = 0; y < pixels.Height; y++)
            for (int x = 0; x < pixels.Width; x++)
                if (pixels.GetPixel(x, y).Alpha > 32) inkPixels++;
        if (inkPixels < 20)
            throw new InvalidOperationException("The raster surface contains no shaped text.");

        var native = new[] {
            ReadLoadedLibrary("libSkiaSharp.so", "sk_version_get_milestone"),
            ReadLoadedLibrary("libHarfBuzzSharp.so", "hb_version_string"),
        };
        global::Android.Util.Log.Info("MfnSkiaRestore", $"Rendered {inkPixels} ink pixels with Skia {SkiaSharpVersion.Native}.");
        foreach (var library in native)
            global::Android.Util.Log.Info("MfnSkiaRestore", $"{library.Library} {library.Asset} {library.Sha256}");
        SetContentView(new TextView(this) { Text = $"SkiaSharp {SkiaSharpVersion.Native} and companion libraries rendered." });
    }

    // NOLOAD checks the modules already used by the smoke. The symbol address
    // identifies the loaded object even when Android mapped it directly from APK.
    private static LibraryReceipt ReadLoadedLibrary(string name, string symbol)
    {
        const int loadNow = 2;
        const int noLoad = 4;
        nint module = Dlopen(name, loadNow | noLoad);
        if (module == 0)
            throw new InvalidOperationException($"The runtime did not load {name}.");
        try {
            nint address = Dlsym(module, symbol);
            if (address == 0 || Dladdr(address, out var information) == 0)
                throw new InvalidOperationException($"Cannot identify the loaded export {symbol}.");
            string path = Marshal.PtrToStringUTF8(information.FileName)
                ?? throw new InvalidOperationException($"The export {symbol} has no library path.");
            int separator = path.IndexOf("!/", StringComparison.Ordinal);
            if (separator < 0) {
                using var extracted = File.OpenRead(path);
                return new(name, Path.GetFileName(path), Convert.ToHexStringLower(SHA256.HashData(extracted)));
            }

            using var apk = ZipFile.OpenRead(path[..separator]);
            string entryName = path[(separator + 2)..];
            var entry = apk.GetEntry(entryName)
                ?? throw new InvalidOperationException($"The runtime APK is missing {entryName}.");
            using var packaged = entry.Open();
            return new(name, entryName, Convert.ToHexStringLower(SHA256.HashData(packaged)));
        }
        finally {
            Dlclose(module);
        }
    }

    private sealed record LibraryReceipt(string Library, string Asset, string Sha256);

    [StructLayout(LayoutKind.Sequential)]
    private struct DlInfo
    {
        public nint FileName, BaseAddress, SymbolName, SymbolAddress;
    }

    [DllImport("libdl.so", EntryPoint = "dlopen")]
    private static extern nint Dlopen([MarshalAs(UnmanagedType.LPUTF8Str)] string name, int flags);

    [DllImport("libdl.so", EntryPoint = "dlsym")]
    private static extern nint Dlsym(nint module, [MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [DllImport("libdl.so", EntryPoint = "dladdr")]
    private static extern int Dladdr(nint address, out DlInfo information);

    [DllImport("libdl.so", EntryPoint = "dlclose")]
    private static extern int Dlclose(nint module);
}
