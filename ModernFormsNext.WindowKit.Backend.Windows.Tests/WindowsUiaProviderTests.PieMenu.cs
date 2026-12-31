using System.Diagnostics;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

public sealed partial class WindowsUiaProviderTests
{
    [Theory]
    [InlineData("96")]
    [InlineData("216")]
    public async Task PieMenuGalleryHwndMouseKeyboardAndExternalUia(string dpi)
    {
        if (!OperatingSystem.IsWindows()) return;
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        string Tool(string name) => System.IO.Path.Combine(FindRepositoryRoot(), name, "bin", configuration,
            "net10.0-windows", name + ".dll");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        using var host = StartGridProcess(Tool("ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationHost"), "--pie-menu", dpi);
        var errors = host.StandardError.ReadToEndAsync();
        nint hwnd = 0;
        try
        {
            var line = await ReadLineStartingWithAsync(host, "HWND:", timeout.Token);
            Assert.True(line != null, host.HasExited ? await errors : "Gallery failed to report its HWND.");
            hwnd = new nint(long.Parse(line[5..]));
            using var client = StartGridProcess(Tool("ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationClient"),
                "--pie-menu", hwnd.ToString(), dpi);
            var clientErrors = client.StandardError.ReadToEndAsync();
            try { await client.WaitForExitAsync(timeout.Token); }
            finally { if (!client.HasExited) { client.Kill(true); await client.WaitForExitAsync(); } }
            Assert.True(client.ExitCode == 0, await clientErrors);
        }
        finally
        {
            if (hwnd != 0) _ = PostMessage(hwnd, 0x0010, 0, 0);
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try { await host.WaitForExitAsync(cleanup.Token); }
            catch (OperationCanceledException) when (!host.HasExited) { host.Kill(true); await host.WaitForExitAsync(); }
        }
        Assert.True(host.ExitCode == 0, await errors);
    }
}
