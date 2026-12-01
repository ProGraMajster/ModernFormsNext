using System.Diagnostics;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

[Collection(WindowsNativeProcessCollection.Name)]
public sealed class WindowsNativeWglTests
{
    [Theory]
    [InlineData("--wgl-rendering", "WGL:PASS:")]
    [InlineData("--angle-rendering", "ANGLE:PASS:")]
    public async Task NativeWindowUsesAnIsolatedDrawableOrReportsSoftwareFallback(string scenario, string expected)
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(System.IO.Path.Combine(directory.FullName, "ModernFormsNext.slnx")))
            directory = directory.Parent;
        Assert.NotNull(directory);
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        const string hostProject = "ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationHost";
        string hostPath = System.IO.Path.Combine(directory.FullName, hostProject, "bin", configuration, "net10.0-windows", hostProject + ".dll");
        Assert.True(File.Exists(hostPath), $"The native scenario host was not built: {hostPath}");
        var start = new ProcessStartInfo("dotnet") {
            CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.ArgumentList.Add(hostPath);
        start.ArgumentList.Add(scenario);
        using var host = Process.Start(start) ?? throw new InvalidOperationException("Cannot start the native graphics host.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        Task<string> stdout = host.StandardOutput.ReadToEndAsync(timeout.Token);
        Task<string> stderr = host.StandardError.ReadToEndAsync(timeout.Token);
        try {
            await host.WaitForExitAsync(timeout.Token);
            string output = await stdout;
            Assert.True(host.ExitCode == 0, $"Native graphics host exited with {host.ExitCode}: {await stderr}\n{output}");
            Assert.Contains(expected, output);
        }
        finally {
            if (!host.HasExited) {
                host.Kill(entireProcessTree: true);
                using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                await host.WaitForExitAsync(cleanup.Token);
            }
        }
    }
}
