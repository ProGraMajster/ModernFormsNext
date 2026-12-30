using System.Diagnostics;
using System.Text.Json;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

public partial class WindowsUiaProviderTests
{
    [Fact]
    public async Task RealHwndTextRangesCrossProcessReadSelectScrollAndRespectPrivacy()
    {
        if (!OperatingSystem.IsWindows()) return;
        string output = await RunTextClient("--text");
        using var result = JsonDocument.Parse(output);
        foreach (string property in new[] {
            "FullText", "CloneMatches", "EndpointOrder", "EnclosingElement", "NoEmbeddedObjects",
            "MixedFormatting", "AttributeSearch", "VisibleGeometry", "PointRange", "Selection",
            "CharacterNavigation", "WordNavigation", "InitiallyScrolledOut", "ScrollRevealed",
            "SelectionPreserved", "FocusPreserved", "VisibleRanges", "ReadDidNotEdit",
            "RetainedRangeRebased", "ReadOnlyAttribute", "ReadOnlySelection", "PasswordFlag",
            "FreshTextUnavailable", "RetainedTextDenied", "RetainedGeometryDenied", "RemovedRangeDenied" })
            Assert.True(result.RootElement.GetProperty(property).GetBoolean(), property);
    }

    [Theory]
    [InlineData("--matrix100")]
    [InlineData("--matrix225")]
    public async Task RealHwndDotMatrixExposesPassiveUnclippedValueAcrossProcesses(string scenario)
    {
        if (!OperatingSystem.IsWindows()) return;
        await RunTextClient(scenario);
    }

    private static async Task<string> RunTextClient(string scenario)
    {
        string output;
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
        using Process host = StartTextProcess(hostPath, scenario);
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
            output = await outputTask;
            string error = await errorTask;
            Assert.True(client.ExitCode == 0, $"Native {scenario} client failed: {error}");
        }
        finally {
            if (hwnd != IntPtr.Zero) _ = PostMessage(hwnd, 0x0010, IntPtr.Zero, IntPtr.Zero);
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try { await host.WaitForExitAsync(cleanup.Token); }
            catch (OperationCanceledException) when (!host.HasExited) { host.Kill(entireProcessTree: true); await host.WaitForExitAsync(); }
        }
        Assert.True(host.ExitCode == 0, await hostErrors);
        return output;
    }

    private static Process StartTextProcess(string assembly, params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet") { CreateNoWindow = true, UseShellExecute = false,
            RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add(assembly);
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        return Process.Start(start) ?? throw new InvalidOperationException("Could not start native Text test process.");
    }
}
