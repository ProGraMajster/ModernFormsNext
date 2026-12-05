using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using ModernFormsNext.GpuQualification;
using SkiaSharp;

if (args.Length is < 1 or > 2 || File.Exists(args[0]) || (args.Length == 2 && args[1] != "--preflight"))
    throw new ArgumentException("Supply an unused results JSON path.");
var assembly = typeof(SKGraphiteContext).Assembly;
var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
if (!version.EndsWith("+58b5ae4d17cc995b35a4596d8e99bd920baeb41c", StringComparison.Ordinal))
    throw new InvalidOperationException($"Unexpected Graphite assembly: {version}.");
using var window = new Win32PresentWindow();
var result = VulkanProbe.RunGraphitePresentation("VK_KHR_win32_surface", window.CreateSurface, 0, args.Length == 2,
    window.Show, window.Resize, window.Dispose, window.VerifyMarker);
string sha(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
File.WriteAllText(args[0], JsonSerializer.Serialize(new {
    version, managedSha256 = sha(assembly.Location),
    nativeSha256 = sha(Path.Combine(AppContext.BaseDirectory, "libSkiaSharp.dll")),
    result
}, new JsonSerializerOptions { WriteIndented = true }));
