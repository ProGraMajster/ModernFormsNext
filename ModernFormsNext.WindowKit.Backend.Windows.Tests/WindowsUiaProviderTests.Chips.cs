using System.Diagnostics;
using System.Globalization;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

public sealed partial class WindowsUiaProviderTests
{
    [Theory]
    [InlineData("--100")]
    [InlineData("--225")]
    public async Task ChipOwnedWindowAndExternalClientKeepCloseIndependent(string scale)
    {
        if (!OperatingSystem.IsWindows()) return;
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        string Tool(string suffix)
        {
            string name = "ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomation" + suffix;
            return System.IO.Path.Combine(FindRepositoryRoot(), name, "bin", configuration, "net10.0-windows", name + ".dll");
        }
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(40));
        using Process host = StartGridProcess(Tool("Host"), "--chips", scale);
        var errors = host.StandardError.ReadToEndAsync();
        nint hwnd = 0;
        try
        {
            string? line = await ReadLineStartingWithAsync(host, "HWND:", timeout.Token);
            Assert.True(line is not null, host.HasExited ? await errors : "Native chip host did not start.");
            hwnd = new IntPtr(long.Parse(line.AsSpan(5), CultureInfo.InvariantCulture));
            using var client = StartGridProcess(Tool("Client"), "--chips", hwnd.ToInt64().ToString(CultureInfo.InvariantCulture));
            var output = client.StandardOutput.ReadToEndAsync(timeout.Token);
            var clientErrors = client.StandardError.ReadToEndAsync(timeout.Token);
            try { await client.WaitForExitAsync(timeout.Token); }
            finally { if (!client.HasExited) client.Kill(entireProcessTree: true); }
            Assert.True(client.ExitCode == 0, await clientErrors);
            Assert.Contains("CHIP_UIA_OK", await output);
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
