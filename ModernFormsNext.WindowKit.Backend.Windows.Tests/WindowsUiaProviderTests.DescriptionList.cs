using System.Diagnostics;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

public sealed partial class WindowsUiaProviderTests
{
    [Theory]
    [InlineData("1")]
    [InlineData("2.25")]
    public async Task DescriptionListGalleryExposesOrderedFieldsAndInvokeOnRealHwnd(string scale)
    {
        if (!OperatingSystem.IsWindows()) return;
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        string rootPath = FindRepositoryRoot();
        string Tool(string name) => System.IO.Path.Combine(rootPath, name, "bin", configuration, "net10.0-windows", name + ".dll");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        using Process host = StartScrollProcess(Tool("ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationHost"), "--description-list", scale);
        IntPtr hwnd = IntPtr.Zero;
        try
        {
            string? line = await ReadLineStartingWithAsync(host, "HWND:", timeout.Token);
            Assert.NotNull(line);
            Assert.True(long.TryParse(line.AsSpan(5), out long raw));
            hwnd = new(raw);
            using Process client = StartScrollProcess(Tool("ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationClient"), "--description-list", raw.ToString());
            var outputTask = client.StandardOutput.ReadToEndAsync(timeout.Token);
            var errorTask = client.StandardError.ReadToEndAsync(timeout.Token);
            try { await client.WaitForExitAsync(timeout.Token); }
            finally { if (!client.HasExited) client.Kill(entireProcessTree: true); }
            string output = await outputTask, error = await errorTask;
            Assert.True(client.ExitCode == 0, $"DescriptionList client failed: {error}\n{output}");
            Assert.Contains("DescriptionList PASS", output);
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
