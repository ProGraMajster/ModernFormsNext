using System.Diagnostics;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

public sealed partial class WindowsUiaProviderTests
{
    [Fact]
    public async Task TimeDisplaysExposeLiveReadOnlyTextToExternalClientOnOwnedHwnd()
    {
        if (!OperatingSystem.IsWindows()) return;
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        string Tool(string name) => System.IO.Path.Combine(FindRepositoryRoot(), name, "bin", configuration, "net10.0-windows", name + ".dll");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(40));
        using Process host = StartGridProcess(Tool("ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationHost"), "--time-displays");
        var errors = host.StandardError.ReadToEndAsync();
        nint hwnd = 0;
        try
        {
            string? line = await ReadLineStartingWithAsync(host, "HWND:", timeout.Token);
            Assert.NotNull(line);
            hwnd = new nint(long.Parse(line[5..]));
            using Process client = StartGridProcess(Tool("ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationClient"),
                "--time-displays", hwnd.ToString());
            var clientErrors = client.StandardError.ReadToEndAsync();
            try { await client.WaitForExitAsync(timeout.Token); }
            finally { if (!client.HasExited) { client.Kill(entireProcessTree: true); await client.WaitForExitAsync(); } }
            Assert.True(client.ExitCode == 0, $"Time display client exit {client.ExitCode}. {await clientErrors}");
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
