using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

public sealed partial class WindowsUiaProviderTests
{
    [Theory]
    [InlineData(96)]
    [InlineData(216)]
    public async Task TimelineScrubberOwnedHwndAndExternalRangeValue(int dpi)
    {
        if (!OperatingSystem.IsWindows()) return;
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        string Tool(string name) => System.IO.Path.Combine(FindRepositoryRoot(), name, "bin", configuration, "net10.0-windows", name + ".dll");
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(40));
        using var host = StartScrollProcess(Tool("ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationHost"), "--timeline", dpi.ToString());
        nint hwnd = 0;
        try
        {
            var line = await ReadLineStartingWithAsync(host, "HWND:", deadline.Token);
            Assert.NotNull(line);
            hwnd = new IntPtr(long.Parse(line.AsSpan(5)));
            if (hwnd == 0) Assert.Fail(await host.StandardError.ReadToEndAsync(deadline.Token));
            using var client = StartScrollProcess(Tool("ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationClient"), "--timeline", hwnd.ToString());
            var output = client.StandardOutput.ReadToEndAsync(deadline.Token);
            var error = client.StandardError.ReadToEndAsync(deadline.Token);
            try { await client.WaitForExitAsync(deadline.Token); }
            finally { if (!client.HasExited) client.Kill(entireProcessTree: true); }
            Assert.True(client.ExitCode == 0, $"RangeValue client exit {client.ExitCode}: {await error}");
            Assert.Contains("Timeline RangeValue PASS", await output);
        }
        finally
        {
            if (hwnd != 0 && !host.HasExited) _ = PostMessage(hwnd, 0x0010, 0, 0);
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try { await host.WaitForExitAsync(cleanup.Token); }
            catch (OperationCanceledException) when (!host.HasExited) { host.Kill(entireProcessTree: true); }
        }
        Assert.True(host.HasExited && host.ExitCode == 0);
    }
}
