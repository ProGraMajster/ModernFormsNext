using System.Diagnostics;
using System.Runtime.InteropServices;
using ModernFormsNext.WindowKit.Platform.Storage;
using Xunit;
using IOPath = System.IO.Path;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

[Collection(WindowsNativeProcessCollection.Name)]
public sealed class WindowsAppPrivateStorageTests
{
    private sealed class SyntheticProfile(string local) : IAppPrivateStorageProvider
    {
        public (string? Data, string? Cache) GetParents() => WindowsAppPrivateStorageProvider.Under(local);
    }

    [Fact]
    public void TwoSyntheticProfilesAndTwoIdentitiesHaveEightIndependentRoots()
    {
        var temporary = Directory.CreateTempSubdirectory();
        try
        {
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string profile in new[] { "first", "second" })
            {
                string local = IOPath.Combine(temporary.FullName, profile, "AppData", "Local");
                foreach (string id in new[] { "reader", "editor" })
                {
                    var roots = AppPrivateDirectories.Resolve(id, new SyntheticProfile(local));
                    Assert.True(roots.Data == IOPath.Combine(local, "ModernFormsNext", "Data", id));
                    Assert.True(roots.Cache == IOPath.Combine(local, "ModernFormsNext", "Cache", id));
                    Assert.True(paths.Add(roots.Data));
                    Assert.True(paths.Add(roots.Cache));
                }
            }
            Assert.Empty(temporary.EnumerateFileSystemInfos());
            Assert.Equal(8, paths.Count);
            foreach (string path in paths)
            {
                Directory.CreateDirectory(path);
                using var sentinel = File.Open(IOPath.Combine(path, "unique"), FileMode.CreateNew);
            }
        }
        finally { temporary.Delete(true); }
    }

    [Fact]
    public void DecomposedProfileSpellingIsPreservedForBothLocations()
    {
        var temporary = Directory.CreateTempSubdirectory();
        try
        {
            // The user folder already exists with this spelling. Composing the accent
            // could silently select a different profile on a matching-by-code-unit volume.
            string local = IOPath.Combine(temporary.FullName, "Jose\u0301", "AppData", "Local");
            string data = IOPath.Combine(local, "ModernFormsNext", "Data", "reader");
            string cache = IOPath.Combine(local, "ModernFormsNext", "Cache", "reader");
            Directory.CreateDirectory(data);
            File.WriteAllText(IOPath.Combine(data, "existing"), "witness");

            var roots = AppPrivateDirectories.Resolve("reader", new SyntheticProfile(local));
            Assert.True(string.Equals(data, roots.Data, StringComparison.Ordinal));
            Assert.True(string.Equals(cache, roots.Cache, StringComparison.Ordinal));
            Assert.Equal("witness", File.ReadAllText(IOPath.Combine(roots.Data, "existing")));
            Assert.False(Directory.Exists(cache));
        }
        finally { temporary.Delete(true); }
    }

    private sealed class WindowsFactAttribute : FactAttribute
    {
        public WindowsFactAttribute()
        {
            if (!OperatingSystem.IsWindows())
                Skip = "Requires native Windows known folders and backend startup.";
        }
    }

    [WindowsFact]
    public async Task TwoFreshProcessesMatchCurrentUsersNativeLocalAppData()
    {
        // FOLDERID_LocalAppData, KF_FLAG_DONT_VERIFY and the current user only.
        var folder = new Guid("F1B32785-6FBA-4FCF-9D55-7B8E7F157091");
        int result = SHGetKnownFolderPath(in folder, 0x4000, IntPtr.Zero, out IntPtr buffer);
        string? local;
        try
        {
            Marshal.ThrowExceptionForHR(result);
            local = Marshal.PtrToStringUni(buffer);
        }
        finally { Marshal.FreeCoTaskMem(buffer); }
        Assert.False(string.IsNullOrWhiteSpace(local));

        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(IOPath.Combine(directory.FullName, "ModernFormsNext.slnx")))
            directory = directory.Parent;
        Assert.NotNull(directory);
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        const string host = "ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationHost";
        var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, RedirectStandardInput = true };
        start.ArgumentList.Add(IOPath.Combine(directory.FullName, host, "bin", configuration, "net10.0-windows", host + ".dll"));
        start.ArgumentList.Add("--private-directories");
        for (int run = 0; run < 2; run++)
        {
            using var process = Process.Start(start)!;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            try
            {
                using (var writer = new BinaryWriter(process.StandardInput.BaseStream))
                {
                    foreach (string id in new[] { "r", new string('e', 64) })
                    {
                        writer.Write(IOPath.Combine(local, "ModernFormsNext", "Data", id));
                        writer.Write(IOPath.Combine(local, "ModernFormsNext", "Cache", id));
                    }
                    writer.Write(IOPath.Combine(local, "ModernFormsNext", "Data"));
                    writer.Write(IOPath.Combine(local, "ModernFormsNext", "Cache"));
                }
                await process.WaitForExitAsync(timeout.Token);
                Assert.Equal(0, process.ExitCode);
            }
            finally
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
        }
    }

    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern int SHGetKnownFolderPath(in Guid folder, uint flags, IntPtr token, out IntPtr path);
}
