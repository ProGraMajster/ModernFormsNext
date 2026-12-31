using System.Diagnostics;
using ModernFormsNext.WindowKit.Backend.Windows.Win32;
using ModernFormsNext.WindowKit.Platform.Accessibility;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

public sealed partial class WindowsUiaProviderTests
{
    [Fact]
    public void PipsPagerRetiresProvidersBeforeStructureAndSelectionNotifications()
    {
        using var source = new CarouselView { ItemsSource = Enumerable.Range(0, 10000).ToArray(), SelectedIndex = 5000 };
        using var pager = new PipsPager { Carousel = source, MaxVisibleIndicators = 5 };
        using var surface = new SkiaControlSurface(pager);
        surface.Resize(400, 44);
        var root = ((IPlatformAccessibilityHost)surface).AccessibilityRoot!;
        var sink = new RecordingEventSink();
        using var provider = WindowsUiaRootProvider.Create(new IntPtr(42), root, new InlineDispatcher(), sink);
        provider.AdviseEventAdded(WindowsUiaEventSubscriptions.StructureChangedEvent, null);
        provider.AdviseEventAdded(WindowsUiaIds.ElementSelectedEvent, null);
        var old = Assert.IsType<WindowsUiaProvider>(provider.Navigate(NavigateDirection.FirstChild));
        Assert.Equal(4999, old.GetPropertyValue(WindowsUiaIds.PositionInSetProperty));
        Assert.Equal(10000, old.GetPropertyValue(WindowsUiaIds.SizeOfSetProperty));
        // External UIA clients enumerate the fragment using first child and successive
        // sibling navigation, even when direct indexed access already works.
        WindowsUiaProvider cursor = old;
        for (int ordinal = 5000; ordinal <= 5003; ordinal++)
        {
            var next = Assert.IsType<WindowsUiaProvider>(cursor.Navigate(NavigateDirection.NextSibling));
            Assert.Same(cursor, next.Navigate(NavigateDirection.PreviousSibling));
            Assert.Equal(ordinal, next.GetPropertyValue(WindowsUiaIds.PositionInSetProperty));
            cursor = next;
        }
        Assert.Same(cursor, provider.Navigate(NavigateDirection.LastChild));
        Assert.Null(cursor.Navigate(NavigateDirection.NextSibling));
        Assert.Null(old.Navigate(NavigateDirection.PreviousSibling));
        var order = new List<string>();
        pager.AccessibilityObject.ClientNotification += (_, e) =>
        {
            // Relay the real surface notifications through the native mapper, just as the HWND does.
            int structures = sink.StructureEvents.Count, selections = sink.AutomationEvents.Count;
            provider.RaiseNotification(root, (int)e.EventId);
            if (sink.StructureEvents.Count > structures)
            {
                Assert.Throws<WindowsUiaElementNotAvailableException>(() => old.GetRuntimeId());
                order.Add("structure");
            }
            if (sink.AutomationEvents.Count > selections) order.Add("selection");
        };
        source.RefreshItems();
        Assert.True(order.Count >= 2);
        Assert.Equal("structure", order[0]);
        Assert.Equal("selection", order[1]);
        source.SelectedIndex = 5000;
        Assert.Throws<WindowsUiaElementNotAvailableException>(() => old.Navigate(NavigateDirection.NextSibling));
        Assert.Throws<WindowsUiaElementNotAvailableException>(() => ((IInvokeProvider)old).Invoke());
        Assert.Equal(5000, source.SelectedIndex);
        var current = Assert.IsType<WindowsUiaProvider>(provider.Navigate(NavigateDirection.FirstChild));
        Assert.NotSame(old, current);
        Assert.Equal(4999, current.GetPropertyValue(WindowsUiaIds.PositionInSetProperty));
    }

    internal static async Task RunPipsPagerProcesses(int percent)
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
        using Process host = StartScrollProcess(Tool("ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationHost"), "--pips", percent.ToString());
        IntPtr hwnd = IntPtr.Zero;
        try
        {
            string? line = await ReadLineStartingWithAsync(host, "HWND:", timeout.Token);
            Assert.NotNull(line);
            Assert.True(long.TryParse(line.AsSpan(5), out long raw));
            hwnd = new(raw);
            using Process client = StartScrollProcess(Tool("ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationClient"), "--pips", raw.ToString(), percent.ToString());
            var outputTask = client.StandardOutput.ReadToEndAsync(timeout.Token);
            var errorTask = client.StandardError.ReadToEndAsync(timeout.Token);
            try { await client.WaitForExitAsync(timeout.Token); }
            finally { if (!client.HasExited) client.Kill(entireProcessTree: true); }
            string output = await outputTask, error = await errorTask;
            Assert.True(client.ExitCode == 0, $"Native PipsPager client failed: {error}\n{output}");
            Assert.Equal("PIPS-PASS", output.Trim());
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

[Collection(WindowsNativeProcessCollection.Name)]
public sealed class PipsPagerProcessTests
{
    [Theory]
    [InlineData(100)]
    [InlineData(225)]
    public Task RealHwndPipsPagerReportsLogicalSetAndInvokesOnce(int percent)
        => WindowsUiaProviderTests.RunPipsPagerProcesses(percent);
}
