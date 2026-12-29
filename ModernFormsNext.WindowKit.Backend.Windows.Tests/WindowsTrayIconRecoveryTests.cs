using System.ComponentModel;
using System.Runtime.InteropServices;
using ModernFormsNext.WindowKit.Backend.Windows.Win32.Interop;
using ModernFormsNext.WindowKit.Platform.Services;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

[Collection(WindowsUiCollection.Name)]
public sealed class WindowsTrayIconRecoveryTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void FailedRestartKeepsRequestAndNextBroadcastRestoresOnce(int error)
    {
        var shell = new Shell();
        using var scope = AvaloniaGlobals.PushServiceForTesting<IPlatformTrayManager>(shell);
        using var bitmap = new SKBitmap(16, 16);
        using var icon = new NotifyIcon { Icon = bitmap, Visible = true };
        var window = shell.Window;
        var handle = shell.Handle;
        Assert.True(UnmanagedMethods.IsWindow(window));
        Assert.NotEqual(0, handle);
        Assert.NotEqual(0u, shell.Restart);

        // Check the callback directly first so a regression fails the test before an
        // exception can cross user32's unmanaged boundary and terminate the test host.
        shell.Error = error;
        shell.Tray.WndProc(window, shell.Restart, 0, 0);
        Assert.True(icon.Visible);
        Assert.True(shell.Tray.Visible);
        Assert.Equal(new[] { NIM.ADD, NIM.ADD }, shell.Calls);

        shell.SendTaskbarCreated();
        icon.ShowBalloonTip(1000, "Status", "Offline", NotifyIconBalloonIcon.Info);
        Assert.True(icon.Visible);
        Assert.Equal(new[] { NIM.ADD, NIM.ADD, NIM.ADD }, shell.Calls);
        shell.Error = null;
        shell.SendTaskbarCreated();
        Assert.Equal(window, shell.Window);
        Assert.Equal(handle, shell.Handle);
        icon.Text = "Ready";
        icon.Visible = false;
        Assert.Equal(new[] { NIM.ADD, NIM.ADD, NIM.ADD, NIM.ADD, NIM.MODIFY, NIM.DELETE }, shell.Calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AbsentRegistrationIsNotDeletedOrRestoredAfterHideOrDispose(bool hide)
    {
        var shell = new Shell();
        using var scope = AvaloniaGlobals.PushServiceForTesting<IPlatformTrayManager>(shell);
        using var bitmap = new SKBitmap(16, 16);
        using var icon = new NotifyIcon { Icon = bitmap, Visible = true };
        shell.Error = 5;
        shell.Tray.WndProc(shell.Window, shell.Restart, 0, 0);
        shell.Error = null;
        if (hide)
        {
            icon.Visible = false;
            shell.SendTaskbarCreated();
            Assert.False(shell.Tray.Visible);
        }

        icon.Dispose();
        Assert.False(UnmanagedMethods.IsWindow(shell.Window));
        Assert.Equal(new[] { NIM.ADD, NIM.ADD }, shell.Calls);
    }

    [Fact]
    public void ExplicitUpdatesRetryAbsentRegistrationAndReportShellErrors()
    {
        var shell = new Shell { Error = 0 };
        using var scope = AvaloniaGlobals.PushServiceForTesting<IPlatformTrayManager>(shell);
        using var bitmap = new SKBitmap(16, 16);
        using var icon = new NotifyIcon { Icon = bitmap };
        Assert.Throws<InvalidOperationException>(() => icon.Visible = true);
        Assert.False(icon.Visible);
        shell.Error = null;
        icon.Visible = true;
        shell.Error = 5;
        shell.Tray.WndProc(shell.Window, shell.Restart, 0, 0);
        Assert.Equal(5, Assert.Throws<Win32Exception>(() => icon.Text = "Retry").NativeErrorCode);
        shell.Error = null;
        icon.Text = "Recovered";
        shell.Error = 0;
        Assert.Throws<InvalidOperationException>(() => icon.Text = "Update");
        Assert.Equal(new[] { NIM.ADD, NIM.ADD, NIM.ADD, NIM.ADD, NIM.ADD, NIM.MODIFY }, shell.Calls);
    }

    [Fact]
    public void RestartWithoutAnIconWaitsForAValidManagedReplacement()
    {
        var shell = new Shell();
        using var scope = AvaloniaGlobals.PushServiceForTesting<IPlatformTrayManager>(shell);
        using var bitmap = new SKBitmap(16, 16);
        using var icon = new NotifyIcon { Icon = bitmap, Visible = true };
        icon.Icon = null;
        shell.Tray.WndProc(shell.Window, shell.Restart, 0, 0);
        shell.SendTaskbarCreated();
        Assert.True(icon.Visible);
        Assert.Throws<InvalidOperationException>(() => icon.Text = "Missing icon");
        Assert.Equal(new[] { NIM.ADD, NIM.MODIFY }, shell.Calls);
        icon.Icon = bitmap;
        Assert.NotEqual(0, shell.Handle);
        Assert.Equal(new[] { NIM.ADD, NIM.MODIFY, NIM.ADD }, shell.Calls);
    }

    [Fact]
    public void SuccessfulRestartUsesTheOwnedNotificationHandleAndPreservesBalloonUpdates()
    {
        var shell = new Shell();
        using var tray = new WindowsTrayIcon(shell.Notify);
        var handle = CopyIcon(LoadIconW(0, 32512)); // IDI_APPLICATION is shared.
        Assert.NotEqual(0, handle);
        tray.AdoptNotificationIcon(handle);
        tray.Visible = true;
        shell.SendTaskbarCreated();
        Assert.Equal(handle, shell.Handle);
        tray.ShowSystemBalloon("Title", "Body", NIIF.INFO, 0, false);
        tray.Dispose();
        Assert.Equal(new[] { NIM.ADD, NIM.ADD, NIM.MODIFY, NIM.DELETE }, shell.Calls);
        Assert.False(UnmanagedMethods.IsWindow(shell.Window));
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint LoadIconW(nint instance, nint resource);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint CopyIcon(nint icon);

    private sealed class Shell : IPlatformTrayManager
    {
        internal readonly uint Restart = UnmanagedMethods.RegisterWindowMessage("TaskbarCreated");
        internal readonly List<NIM> Calls = [];
        internal WindowsTrayIcon Tray { get; private set; } = null!;
        internal nint Window, Handle;
        internal int? Error;

        public IPlatformTrayIcon CreateTrayIcon() => Tray = new WindowsTrayIcon(Notify);

        internal int Notify(NIM operation, NOTIFYICONDATA data)
        {
            Calls.Add(operation);
            Window = data.hWnd;
            Handle = data.hIcon;
            Marshal.SetLastPInvokeError(Error ?? 0);
            return Error.HasValue ? 0 : 1;
        }

        internal void SendTaskbarCreated() => SendMessageW(Window, Restart, 0, 0);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern nint SendMessageW(nint hwnd, uint message, nint wParam, nint lParam);
    }
}
