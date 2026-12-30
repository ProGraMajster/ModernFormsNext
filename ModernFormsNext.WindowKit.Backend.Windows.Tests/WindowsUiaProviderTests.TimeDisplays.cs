using System.Diagnostics;
using ModernFormsNext.WindowKit.Backend.Windows.Win32;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

public sealed partial class WindowsUiaProviderTests
{
    private sealed partial class TestAccessibleObject
    {
        public bool HasReadOnlyTextValue { get; set; }
    }

    [Fact]
    public void ProtectedAncestorRetiresTimeValueEvenForARetainedProvider()
    {
        var root = Root("dashboard", 3);
        var child = root.AddChild(Root("timer", 5));
        child.HasReadOnlyTextValue = true;
        child.ValueReader = () => "00:15";
        using var provider = Create(root);
        var native = (WindowsUiaProvider)provider.Navigate(NavigateDirection.FirstChild)!;
        Assert.Same(native, native.GetPatternProvider(WindowsUiaIds.ValuePattern));
        var value = (IValueProvider)native;
        Assert.True(value.IsReadOnly);
        Assert.Equal("00:15", value.Value);
        root.State |= 0x20000000;
        child.ValueReader = () => throw new InvalidOperationException("Protected getter was called.");
        Assert.Null(native.GetPatternProvider(WindowsUiaIds.ValuePattern));
        Assert.Throws<WindowsUiaAccessDeniedException>(() => value.Value);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(225)]
    public async Task TimeDisplaysExposeLiveReadOnlyTextToExternalClientOnOwnedHwnd(int percent)
    {
        if (!OperatingSystem.IsWindows()) return;
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        string Tool(string name) => System.IO.Path.Combine(FindRepositoryRoot(), name, "bin", configuration, "net10.0-windows", name + ".dll");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(40));
        using Process host = StartGridProcess(Tool("ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationHost"), "--time-displays", $"--{percent}");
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
