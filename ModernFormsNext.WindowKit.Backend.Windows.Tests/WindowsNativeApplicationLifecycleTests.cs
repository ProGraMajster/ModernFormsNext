using System.Diagnostics;
using System.Text.Json;
using Xunit;
using IOPath = System.IO.Path;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

[Collection(WindowsNativeProcessCollection.Name)]
public sealed class WindowsNativeApplicationLifecycleTests(Xunit.Abstractions.ITestOutputHelper log)
{
    [Fact]
    public async Task RealNativeMessagesDriveOneApplicationLoopAndItsRegisteredAnimationScheduler()
    {
        if (!OperatingSystem.IsWindows()) return;
        string output = await RunHost("--lifecycle", 20);
        string line = Assert.Single(output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries),
            item => item.StartsWith("LIFECYCLE:", StringComparison.Ordinal));
        using JsonDocument result = JsonDocument.Parse(line["LIFECYCLE:".Length..]);
        JsonElement root = result.RootElement;
        Assert.Equal(1, root.GetProperty("Activations").GetInt32());
        Assert.Equal(1, root.GetProperty("ExitCalls").GetInt32());
        Assert.True(root.GetProperty("TwoWindowsObserved").GetBoolean());
        Assert.True(root.GetProperty("WindowActivationObserved").GetBoolean());
        Assert.True(root.GetProperty("InactiveAnimationContinues").GetBoolean());
        Assert.True(root.GetProperty("SuspendPausesAnimation").GetBoolean());
        Assert.True(root.GetProperty("ResumeRestartsAnimation").GetBoolean());
        Assert.Equal(8, root.GetProperty("StressCycles").GetInt32());
        Assert.Equal(8, root.GetProperty("RetiredCompositionClients").GetInt32());
        Assert.True(root.GetProperty("DispatcherResumed").GetBoolean());
        Assert.Equal(new[] { "Uri", "Files", "Protocol" }, root.GetProperty("ExplicitActivations")
            .EnumerateArray().Select(item => item.GetString()));
        Assert.Equal("Exited", root.GetProperty("FinalPhase").GetString());
        Assert.Equal(new[] { "Phase:Exiting", "OnExit", "Phase:Exited" },
            root.GetProperty("ExitOrder").EnumerateArray().Select(item => item.GetString()));
    }

    [Fact]
    public async Task InstalledIconsSurviveReplacementClearAndSiblingClose()
    {
        if (!OperatingSystem.IsWindows()) return;
        Assert.Contains("ICONS:verified", await RunHost("--replace-icons", 30));
    }

    [Fact]
    public async Task OwnedModalIconResourcesPlateauAgainstFreshNoIconControl()
    {
        if (!OperatingSystem.IsWindows()) return;
        var control = await Measure("--no-icons");
        var icons = await Measure("--icons");
        string evidence = $"GDI/USER control {string.Join(" ", control)} icons {string.Join(" ", icons)}";
        log.WriteLine(evidence);
        // A leaked HICON alone costs one USER object per dialog. Allow small
        // cache steps, but reject a linear increase even if both lanes drift.
        for (int i = 1; i < icons.Length; i++)
        {
            int gdi = icons[i].Gdi - icons[0].Gdi;
            int user = icons[i].User - icons[0].User;
            Assert.True(gdi <= 9 && user <= 3 &&
                gdi - (control[i].Gdi - control[0].Gdi) <= 9 &&
                user - (control[i].User - control[0].User) <= 3, evidence);
        }

        static async Task<(int Gdi, int User)[]> Measure(string mode)
        {
            string output = await RunHost(mode, 60);
            var samples = output.Split('\n').Where(line => line.StartsWith("ICONS:", StringComparison.Ordinal))
                .Select(line => line[6..].Split(','))
                .Select(parts => (int.Parse(parts[0]), int.Parse(parts[1]))).ToArray();
            Assert.Equal(4, samples.Length);
            return samples;
        }
    }

    private static async Task<string> RunHost(string mode, int seconds)
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(IOPath.Combine(directory.FullName, "ModernFormsNext.slnx")))
            directory = directory.Parent;
        Assert.NotNull(directory);
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        string hostPath = IOPath.Combine(directory.FullName,
            "ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationHost", "bin", configuration, "net10.0-windows",
            "ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationHost.dll");
        Assert.True(File.Exists(hostPath), $"The native lifecycle host was not built: {hostPath}");
        var start = new ProcessStartInfo("dotnet")
        {
            CreateNoWindow = true, UseShellExecute = false,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.ArgumentList.Add(hostPath);
        start.ArgumentList.Add(mode);
        using Process host = Process.Start(start) ?? throw new InvalidOperationException("Cannot start native lifecycle host.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
        Task<string> outputTask = host.StandardOutput.ReadToEndAsync(timeout.Token);
        Task<string> errorTask = host.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await host.WaitForExitAsync(timeout.Token);
            string output = await outputTask;
            string errors = await errorTask;
            Assert.True(host.ExitCode == 0, $"Native lifecycle host exited with {host.ExitCode}: {errors}\n{output}");
            return output;
        }
        finally
        {
            if (!host.HasExited)
            {
                host.Kill(entireProcessTree: true);
                using var cleanupTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                await host.WaitForExitAsync(cleanupTimeout.Token);
            }
        }
    }
}
