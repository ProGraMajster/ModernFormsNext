using System.Diagnostics;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

public sealed partial class WindowsUiaProviderTests
{
    [Theory]
    [InlineData(96)]
    [InlineData(216)]
    public async Task KnobGalleryOwnedHwndAndExternalRangeValue(int dpi)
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
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        using var host = StartScrollProcess(Tool("Host"), "--knob", dpi.ToString());
        var errors = host.StandardError.ReadToEndAsync();
        nint hwnd = 0;
        try
        {
            var line = await ReadLineStartingWithAsync(host, "HWND:", timeout.Token);
            Assert.True(line != null, line == null ? await errors.WaitAsync(timeout.Token) : "");
            hwnd = new IntPtr(long.Parse(line![5..]));
            using Process client = StartScrollProcess(Tool("Client"), "--knob", hwnd.ToString());
            var diagnostics = client.StandardError.ReadToEndAsync();
            try { await client.WaitForExitAsync(timeout.Token); }
            finally { if (!client.HasExited) client.Kill(entireProcessTree: true); }
            Assert.True(client.ExitCode == 0, $"RangeValue client exit {client.ExitCode}: {await diagnostics}");
        }
        catch (OperationCanceledException ex) when (timeout.IsCancellationRequested)
        {
            if (!host.HasExited) host.Kill(entireProcessTree: true);
            throw new TimeoutException($"Knob qualification at {dpi} DPI timed out. Host progress: {await errors}", ex);
        }
        finally
        {
            if (hwnd != 0 && !host.HasExited) PostMessage(hwnd, 0x10, 0, 0);
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try { await host.WaitForExitAsync(cleanup.Token); }
            catch (OperationCanceledException) when (!host.HasExited) { host.Kill(entireProcessTree: true); await host.WaitForExitAsync(); }
        }
        Assert.True(host.ExitCode == 0, await errors);
    }
}
