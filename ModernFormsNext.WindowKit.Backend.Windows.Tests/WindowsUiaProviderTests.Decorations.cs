using System.Diagnostics;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

public sealed partial class WindowsUiaProviderTests
{
    [Theory]
    [InlineData(96)]
    [InlineData(216)]
    public async Task GalleryDecorationsExposeOneActionAtInjectedDpi(int dpi)
    {
        if (!OperatingSystem.IsWindows()) return;
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        string root = FindRepositoryRoot();
        string Tool(string name) => System.IO.Path.Combine(root, name, "bin", configuration, "net10.0-windows", name + ".dll");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        using var host = StartScrollProcess(Tool("ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationHost"),
            "--decorations", dpi.ToString());
        var errors = host.StandardError.ReadToEndAsync();
        nint hwnd = 0;
        try
        {
            string? line = await ReadLineStartingWithAsync(host, "HWND:", timeout.Token);
            Assert.True(line != null, host.HasExited ? await errors : "Gallery did not report its HWND.");
            hwnd = new nint(long.Parse(line[5..]));
            using var client = StartScrollProcess(Tool("ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationClient"),
                "--decorations", hwnd.ToString(), dpi.ToString());
            var output = client.StandardOutput.ReadToEndAsync();
            var diagnostics = client.StandardError.ReadToEndAsync();
            try { await client.WaitForExitAsync(timeout.Token); }
            finally { if (!client.HasExited) client.Kill(entireProcessTree: true); }
            Assert.True(client.ExitCode == 0, await diagnostics);
            Assert.Contains($"Gallery decorations passed at {dpi} DPI", await output);
        }
        finally
        {
            if (hwnd != 0) _ = PostMessage(hwnd, 0x0010, 0, 0);
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try { await host.WaitForExitAsync(cleanup.Token); }
            catch (OperationCanceledException) when (!host.HasExited) { host.Kill(entireProcessTree: true); await host.WaitForExitAsync(); }
        }
        Assert.True(host.ExitCode == 0, await errors);
    }
}
