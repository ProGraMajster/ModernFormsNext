using System.Diagnostics;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

public partial class WindowsUiaProviderTests
{
    [Theory]
    [InlineData(96, false)]
    [InlineData(216, false)]
    [InlineData(216, true)]
    public async Task GallerySemanticZoomSwitchesBothCollectionsViaExternalUia(int dpi, bool localized)
    {
        if (!OperatingSystem.IsWindows()) return;
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        string rootPath = FindRepositoryRoot();
        string Tool(string name) => System.IO.Path.Combine(rootPath, name, "bin", configuration, "net10.0-windows", name + ".dll");
        string hostPath = Tool("ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationHost");
        string clientPath = Tool("ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationClient");
        Assert.True(File.Exists(hostPath)); Assert.True(File.Exists(clientPath));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        string scenario = localized ? "--semantic-zoom-pl" : "--semantic-zoom";
        using Process host = StartTextProcess(hostPath, scenario, dpi.ToString());
        var hostErrors = host.StandardError.ReadToEndAsync();
        IntPtr hwnd = IntPtr.Zero;
        try {
            string? line = await ReadLineStartingWithAsync(host, "HWND:", timeout.Token);
            Assert.NotNull(line);
            Assert.True(long.TryParse(line.AsSpan(5), out long raw));
            hwnd = new(raw);
            using Process client = StartTextProcess(clientPath, scenario, raw.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var outputTask = client.StandardOutput.ReadToEndAsync(timeout.Token);
            var errorTask = client.StandardError.ReadToEndAsync(timeout.Token);
            try { await client.WaitForExitAsync(timeout.Token); }
            finally { if (!client.HasExited) { client.Kill(entireProcessTree: true); await client.WaitForExitAsync(); } }
            string output = await outputTask, error = await errorTask;
            Assert.True(client.ExitCode == 0, $"Gallery UIA client failed: {error}");
            Assert.Contains("PASS contacts and archive", output);
        }
        finally {
            if (hwnd != IntPtr.Zero) _ = PostMessage(hwnd, 0x0010, IntPtr.Zero, IntPtr.Zero);
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try { await host.WaitForExitAsync(cleanup.Token); }
            catch (OperationCanceledException) when (!host.HasExited) { host.Kill(entireProcessTree: true); await host.WaitForExitAsync(); }
        }
        Assert.True(host.ExitCode == 0, await hostErrors);
    }
}
