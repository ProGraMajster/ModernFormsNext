#if UNIFIED_VULKAN_QUALIFICATION
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Android.App;
using Android.Runtime;
using SkiaSharp;

namespace ModernFormsNext.GpuQualification;

[Application]
public sealed class UnifiedVulkanQualificationApp(nint handle, JniHandleOwnership ownership) : global::Android.App.Application(handle, ownership)
{
    public override void OnCreate()
    {
        base.OnCreate();
        var assembly = typeof(GRContext).Assembly;
        string nativeVersion = SkiaSharpVersion.Native.ToString();
        nint library = NativeLibrary.Load("libSkiaSharp.so");
        try {
            nint symbol = NativeLibrary.GetExport(library, "gr_direct_context_wait_vulkan_semaphore");
            if (Dladdr(symbol, out var address) == 0)
                throw new InvalidOperationException("Could not identify the loaded Skia Vulkan module.");
            string path = Marshal.PtrToStringUTF8(address.FileName)
                ?? throw new InvalidOperationException("The loaded Skia Vulkan module has no pathname.");
            string nativeHash = HashModule(path);
            Android.Util.Log.Info("MfnUnifiedInput", JsonSerializer.Serialize(new {
                Managed = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
                Native = nativeVersion, Module = path, NativeSha256 = nativeHash
            }));
        }
        finally {
            NativeLibrary.Free(library);
        }
    }

    private static string HashModule(string path)
    {
        int entrySeparator = path.IndexOf("!/", StringComparison.Ordinal);
        if (entrySeparator < 0) {
            using var module = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(module)).ToLowerInvariant();
        }
        using var apk = ZipFile.OpenRead(path[..entrySeparator]);
        using var native = apk.GetEntry(path[(entrySeparator + 2)..])?.Open()
            ?? throw new InvalidOperationException("The loaded native module is absent from the APK.");
        return Convert.ToHexString(SHA256.HashData(native)).ToLowerInvariant();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DlInfo
    {
        internal nint FileName, BaseAddress, SymbolName, SymbolAddress;
    }

    [DllImport("libdl.so", EntryPoint = "dladdr")]
    private static extern int Dladdr(nint symbol, out DlInfo address);
}
#endif
