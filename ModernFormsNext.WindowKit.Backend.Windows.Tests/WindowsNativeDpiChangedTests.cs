using System.Diagnostics;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

[Collection(WindowsNativeProcessCollection.Name)]
public sealed class WindowsNativeDpiChangedTests
{
    [Fact]
    public async Task DpiNotificationsFollowNativeMessagesOnRealHwnd()
    {
        if (!OperatingSystem.IsWindows()) return;
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(System.IO.Path.Combine(directory.FullName, "ModernFormsNext.slnx")))
            directory = directory.Parent;
        Assert.NotNull(directory);
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        string hostPath = System.IO.Path.Combine(directory.FullName,
            "ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationHost", "bin", configuration, "net10.0-windows",
            "ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationHost.dll");
        var start = new ProcessStartInfo("dotnet") {
            CreateNoWindow = true, UseShellExecute = false,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.ArgumentList.Add(hostPath);
        start.ArgumentList.Add("--dpi-changed");
        using Process host = Process.Start(start) ?? throw new InvalidOperationException("Cannot start native DPI host.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        Task<string> outputTask = host.StandardOutput.ReadToEndAsync(timeout.Token);
        Task<string> errorTask = host.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await host.WaitForExitAsync(timeout.Token);
            string output = await outputTask, errors = await errorTask;
            Assert.True(host.ExitCode == 0, $"Native DPI host exited with {host.ExitCode}: {errors}\n{output}");
            Assert.Contains("DPI_CHANGED:NATIVE:False", output);
            Assert.Contains("DPI_CHANGED:NATIVE:True", output);
            foreach (int dpi in new[] { 96, 120, 144, 168, 192, 216 })
                Assert.Contains($"DPI_CHANGED:ICON:{dpi}:{16 * dpi / 96}", output);
            Assert.Contains("DPI_CHANGED:UNDERLINE:96:", output);
            Assert.Contains("DPI_CHANGED:UNDERLINE:216:", output);
            Assert.Contains("DPI_CHANGED:REENTRANCY:True", output);
            Assert.Contains("DPI_CHANGED:RETIRE:False", output);
            Assert.Contains("DPI_CHANGED:RETIRE:True", output);
            Assert.Contains("DPI_CHANGED:PASS", output);
        }
        finally
        {
            if (!host.HasExited)
            {
                host.Kill(entireProcessTree: true);
                using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                await host.WaitForExitAsync(cleanup.Token);
            }
        }
    }
}
