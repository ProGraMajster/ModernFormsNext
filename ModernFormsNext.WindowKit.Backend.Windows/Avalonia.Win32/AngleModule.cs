using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using ModernFormsNext.WindowKit.Platform;
using static ModernFormsNext.WindowKit.Backend.Windows.Win32.Interop.UnmanagedMethods;

namespace ModernFormsNext.WindowKit.Backend.Windows.Win32;

// Loads only the audited native-only package from the application deployment. The
// Windows renderer has no transitive dependency on ANGLE or any UI framework.
internal static class AngleModule
{
    internal const string PackageVersion = "2.1.27548.20260419";
    private const string Library = "av_libglesv2.dll";
    private const int SearchSystem32 = 0x800;

    internal static nint Load()
    {
        var (rid, hash) = RuntimeInformation.ProcessArchitecture switch {
            Architecture.X64 => ("win-x64", "53191A77FE783CD757CA7767077C2A64A662E7043777A5B4AB74980D4A0B73E3"),
            Architecture.X86 => ("win-x86", "1E4DF6AB43CC25CDAA5405048CB1088B5CA26660ADFDDAEAF88C8954464244A"),
            Architecture.Arm64 => ("win-arm64", "85E3B1103246320A4243D327D678E749A2831675FF24793CE0C0F6697150A6E7"),
            _ => throw Unavailable("This process architecture has no supported ANGLE asset.")
        };
        var paths = new[] {
            Path.Combine(AppContext.BaseDirectory, "runtimes", rid, "native", Library),
            Path.Combine(AppContext.BaseDirectory, Library)
        };
        if (GetModuleHandle(Library) != 0)
            throw Unavailable("Another component has already loaded an ANGLE module with the same name.");
        var path = paths.FirstOrDefault(File.Exists);
        if (path is null)
            throw Unavailable($"Install the optional Avalonia.Angle.Windows.Natives {PackageVersion} package for {rid}.");

        var loaded = new List<nint>(4);
        try {
            // Hold the deployment file open without write or deletion sharing through loading.
            using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (!string.Equals(Convert.ToHexString(SHA256.HashData(stream)), hash, StringComparison.Ordinal))
                throw Unavailable($"The deployed ANGLE asset does not match the approved {rid} package.");

            // This ANGLE build uses legacy name-only loads internally for these modules.
            // Keep the system copies resident so those calls reuse their trusted images.
            string system = Environment.Is64BitOperatingSystem && RuntimeInformation.ProcessArchitecture == Architecture.X86
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SysWOW64")
                : Environment.SystemDirectory;
            foreach (string name in new[] { "d3d11.dll", "dcomp.dll", "d3dcompiler_47.dll" }) {
                var existing = GetModuleHandle(name);
                var systemModule = LoadExact(Path.Combine(system, name), loaded);
                if (existing != 0 && existing != systemModule)
                    throw Unavailable($"A different {name} module is already loaded.");
            }
            return LoadExact(path, loaded);
        }
        catch (Exception error) {
            for (int i = loaded.Count - 1; i >= 0; i--) FreeLibrary(loaded[i]);
            if (error is IOException or UnauthorizedAccessException)
                throw Unavailable($"Could not verify the optional ANGLE deployment: {error.Message}", error);
            throw;
        }
    }

    private static nint LoadExact(string path, List<nint> loaded)
    {
        nint module = LoadLibraryEx(path, 0, SearchSystem32);
        if (module == 0) throw Unavailable($"Windows could not load {Path.GetFileName(path)} (Win32 error {Marshal.GetLastWin32Error()}).");
        loaded.Add(module);
        var actual = new StringBuilder(32768);
        uint count = GetModuleFileName(module, actual, actual.Capacity);
        if (count == 0 || count == actual.Capacity ||
            !string.Equals(Path.GetFullPath(actual.ToString()), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))
            throw Unavailable($"Windows resolved {Path.GetFileName(path)} outside the required location.");
        return module;
    }

    internal static GpuTargetException Unavailable(string message, Exception? inner = null) =>
        new(GpuTargetFailure.HardwareUnavailable, message, inner);

    [DllImport("kernel32.dll")] private static extern bool FreeLibrary(nint module);
    [DllImport("kernel32.dll", EntryPoint = "GetModuleFileNameW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint GetModuleFileName(nint module, StringBuilder path, int capacity);
}
