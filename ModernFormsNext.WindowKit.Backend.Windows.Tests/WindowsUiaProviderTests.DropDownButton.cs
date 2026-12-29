using System.Diagnostics;
using System.Globalization;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

public sealed partial class WindowsUiaProviderTests
{
    [Fact]
    public async Task DropDownButtonGallerySupportsExpandCollapseThroughRealHwnd()
    {
        if (!OperatingSystem.IsWindows()) return;
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        string root = FindRepositoryRoot();
        string gallery = System.IO.Path.Combine(root, "samples", "ControlGallery", "bin", configuration, "net10.0-windows");
        string tool = System.IO.Path.Combine(root, "ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationClient",
            "bin", configuration, "net10.0-windows", "ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationClient.dll");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        using var host = Process.Start(new ProcessStartInfo("dotnet", "ControlGallery.dll --software") {
            WorkingDirectory = gallery, UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true
        }) ?? throw new InvalidOperationException("Could not start ControlGallery.");
        var hostErrors = host.StandardError.ReadToEndAsync();
        try
        {
            while (!host.HasExited && host.MainWindowHandle == IntPtr.Zero)
            {
                await Task.Delay(100, timeout.Token);
                host.Refresh();
            }
            if (host.HasExited) Assert.Fail(await hostErrors);
            using var client = StartGridProcess(tool, "--dropdown-button", host.MainWindowHandle.ToString(CultureInfo.InvariantCulture));
            var output = client.StandardOutput.ReadToEndAsync();
            var errors = client.StandardError.ReadToEndAsync();
            try { await client.WaitForExitAsync(timeout.Token); }
            finally { if (!client.HasExited) { client.Kill(entireProcessTree: true); await client.WaitForExitAsync(); } }
            Assert.True(client.ExitCode == 0, await errors);
            Assert.Contains("Gallery expansion passed", await output);
        }
        finally
        {
            if (!host.HasExited) host.CloseMainWindow();
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try { await host.WaitForExitAsync(cleanup.Token); }
            catch (OperationCanceledException) when (!host.HasExited) { host.Kill(entireProcessTree: true); await host.WaitForExitAsync(); }
        }
        Assert.True(host.ExitCode == 0, await hostErrors);
    }
}
