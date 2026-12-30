using System.Diagnostics;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

public sealed partial class WindowsUiaProviderTests
{
    [Fact]
    public async Task VisibleRulerSupportsExternalRangeValueAndNativeKeyboard()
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
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        using var host = StartScrollProcess(Tool("Host"), "--ruler");
        IntPtr hwnd = IntPtr.Zero;
        try
        {
            string? line = await ReadLineStartingWithAsync(host, "HWND:", timeout.Token);
            Assert.NotNull(line);
            hwnd = new IntPtr(long.Parse(line.AsSpan(5)));
            using var client = StartScrollProcess(Tool("Client"), "--ruler", line[5..]);
            var error = client.StandardError.ReadToEndAsync(timeout.Token);
            var output = client.StandardOutput.ReadToEndAsync(timeout.Token);
            try { await client.WaitForExitAsync(timeout.Token); }
            finally { if (!client.HasExited) client.Kill(entireProcessTree: true); }
            Assert.True(client.ExitCode == 0, await error);
            Assert.Contains("focus and keyboard passed", await output);
        }
        finally
        {
            if (hwnd != IntPtr.Zero) _ = PostMessage(hwnd, 0x0010, IntPtr.Zero, IntPtr.Zero);
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try { await host.WaitForExitAsync(cleanup.Token); }
            catch (OperationCanceledException) when (!host.HasExited) { host.Kill(entireProcessTree: true); await host.WaitForExitAsync(); }
        }
        Assert.Equal(0, host.ExitCode);
    }
}
