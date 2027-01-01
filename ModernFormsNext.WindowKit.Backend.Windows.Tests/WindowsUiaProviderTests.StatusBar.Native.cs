using System.Diagnostics;
using System.Runtime.InteropServices;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

public sealed partial class WindowsUiaProviderTests
{
    [Theory]
    [InlineData(96)]
    [InlineData(216)]
    public async Task StatusBarGalleryRoutesExternalInvokeOnOwnedHwnd(int dpi)
    {
        if (!OperatingSystem.IsWindows()) return;
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        string Tool(string name) => System.IO.Path.Combine(FindRepositoryRoot(), name, "bin", configuration, "net10.0-windows", name + ".dll");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(40));
        using var host = StartScrollProcess(Tool("ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationHost"), "--status-bar", dpi.ToString());
        var errors = host.StandardError.ReadToEndAsync();
        nint hwnd = 0;
        try {
            string? line = await ReadLineStartingWithAsync(host, "HWND:", timeout.Token);
            Assert.True(line != null, host.HasExited ? await errors : "No HWND published.");
            hwnd = new IntPtr(long.Parse(line[5..]));
            Assert.True(GetStatusOwner(hwnd, out uint pid) != 0 && pid == host.Id);
            using var client = StartScrollProcess(Tool("ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationClient"),
                "--status-bar", hwnd.ToInt64().ToString());
            var output = client.StandardOutput.ReadToEndAsync(timeout.Token);
            var error = client.StandardError.ReadToEndAsync(timeout.Token);
            try { await client.WaitForExitAsync(timeout.Token); }
            finally { if (!client.HasExited) client.Kill(entireProcessTree: true); }
            Assert.True(client.ExitCode == 0, await error);
            Assert.Contains("STATUS:PASS", await output);
        } finally {
            if (!host.HasExited && hwnd != 0 && GetStatusOwner(hwnd, out uint owner) != 0 && owner == host.Id)
                _ = PostMessage(hwnd, 0x0010, 0, 0);
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try { await host.WaitForExitAsync(cleanup.Token); }
            catch (OperationCanceledException) when (!host.HasExited) { host.Kill(entireProcessTree: true); await host.WaitForExitAsync(); }
        }
        Assert.True(host.ExitCode == 0, await errors);
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowThreadProcessId")]
    private static extern uint GetStatusOwner(nint hwnd, out uint process);
}
