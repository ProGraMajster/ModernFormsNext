using System.Diagnostics;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

[Collection(WindowsNativeProcessCollection.Name)]
public sealed class WindowsNativeStoragePickerTests
{
    [Theory]
    [InlineData("folder")]
    [InlineData("open")]
    [InlineData("save")]
    public async Task ActivePickerCancelsBeforeNativeCompletion(string kind)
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
        var start = new ProcessStartInfo("dotnet") {
            CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.ArgumentList.Add(System.IO.Path.Combine(directory.FullName, "ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationHost",
            "bin", configuration, "net10.0-windows", "ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationHost.dll"));
        start.ArgumentList.Add("--storage-picker");
        start.ArgumentList.Add(kind);
        // The parent can still clean up the test files if the native host hangs.
        var sandbox = Directory.CreateTempSubdirectory();
        try {
            if (kind == "open") File.WriteAllText(System.IO.Path.Combine(sandbox.FullName, "open.txt"), "test");
            start.ArgumentList.Add(sandbox.FullName);
            await RunHost(start, kind);
        }
        finally { sandbox.Delete(true); }
    }

    private static async Task RunHost(ProcessStartInfo start, string kind)
    {
        using var host = Process.Start(start)!;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var output = host.StandardOutput.ReadToEndAsync(deadline.Token);
        var errors = host.StandardError.ReadToEndAsync(deadline.Token);
        try {
            await host.WaitForExitAsync(deadline.Token);
            var result = await output;
            Assert.True(host.ExitCode == 0, result + await errors);
            foreach (string step in new[] { "pre", "active", "success", "dismiss" })
                Assert.Contains($"PICKER:{kind}:{step}:PASS", result);
        }
        finally {
            if (!host.HasExited) { host.Kill(true); await host.WaitForExitAsync(); }
        }
    }
}
