using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using ModernFormsNext.GpuQualification;
using SkiaSharp;

if (RuntimeInformation.ProcessArchitecture != Architecture.X64 || args.Length is < 1 or > 2 ||
    (args.Length == 2 && args[1] != "--graphite"))
    throw new ArgumentException("Supply an unused results JSON path and optionally --graphite.");
using var file = new FileStream(args[0], FileMode.CreateNew);
string managed = typeof(GRContext).Assembly.Location;
string native = Path.Combine(AppContext.BaseDirectory, "libSkiaSharp.dll");
nint library = NativeLibrary.Load(native);
try {
    foreach (string export in new[] {
        "gr_direct_context_wait_vulkan_semaphore", "gr_direct_context_flush_surface_for_vulkan_present",
        "gr_backendrendertarget_try_get_vulkan_image_state", "gr_direct_context_flush_surface_to_vulkan_image_state"
    }) {
        if (!NativeLibrary.TryGetExport(library, export, out _))
            throw new InvalidOperationException($"The app-local candidate is missing {export}.");
    }

    using var window = new Win32PresentWindow();
    object result = args.Length == 2
        ? VulkanProbe.RunGraphitePresentation("VK_KHR_win32_surface", window.CreateSurface, 0,
            show: window.Show, resize: window.Resize, close: window.Dispose, verifyMarker: window.VerifyMarker)
        : VulkanProbe.RunGaneshPresentation("VK_KHR_win32_surface", window.CreateSurface, 0,
            window.Show, window.Resize, window.Dispose, window.VerifyMarker);

    using var process = Process.GetCurrentProcess();
    string loaded = process.Modules.Cast<ProcessModule>()
        .Single(module => module.ModuleName.Equals("libSkiaSharp.dll", StringComparison.OrdinalIgnoreCase)).FileName;
    if (!Path.GetFullPath(loaded).Equals(native, StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("Vulkan probe loaded a different native asset.");
    JsonSerializer.Serialize(file, new {
        Runtime = RuntimeInformation.FrameworkDescription, Skia = SkiaSharpVersion.Native,
        NativeSha256 = Hash(loaded), ManagedSha256 = Hash(managed), result
    }, new JsonSerializerOptions { WriteIndented = true });
}
finally {
    NativeLibrary.Free(library);
}

static string Hash(string path)
{
    using var file = File.OpenRead(path);
    return Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant();
}
