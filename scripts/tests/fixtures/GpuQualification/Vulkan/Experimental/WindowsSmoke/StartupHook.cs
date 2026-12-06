using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;

// The runtime loads this hook into the isolated smoke process. It observes the actual
// loaded assets after the workload without substituting a resolver or driver.
internal static class StartupHook
{
    private static readonly HashSet<string> ModuleNames = new(StringComparer.OrdinalIgnoreCase) {
        "libSkiaSharp.dll", "opengl32.dll", "av_libglesv2.dll", "d3d11.dll", "d3d12.dll", "dxgi.dll", "vulkan-1.dll"
    };

    public static void Initialize()
    {
        if (Environment.GetEnvironmentVariable("MFN_SMOKE_MODULE_RECEIPT") is not { Length: > 0 } receipt) return;
        AppDomain.CurrentDomain.ProcessExit += (_, _) => SaveReceipt(receipt);
    }

    private static void SaveReceipt(string receipt)
    {
        using var process = Process.GetCurrentProcess();
        var skia = AppDomain.CurrentDomain.GetAssemblies().Single(assembly => assembly.GetName().Name == "SkiaSharp");
        var modules = process.Modules.Cast<ProcessModule>().Where(module => ModuleNames.Contains(module.ModuleName))
            .Select(module => new { Name = module.ModuleName, Path = module.FileName, Sha256 = Hash(module.FileName) }).ToArray();
        using var output = new FileStream(receipt, FileMode.CreateNew);
        JsonSerializer.Serialize(output, new { ManagedSha256 = Hash(skia.Location), Modules = modules },
            new JsonSerializerOptions { WriteIndented = true });
    }

    private static string Hash(string path)
    {
        using var file = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant();
    }
}
