using System.Drawing;
using System.Runtime.InteropServices;
using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;

internal static class StatusBarScenario
{
    internal static void Run(int dpi)
    {
        if (dpi is not (96 or 216) || !SystemParametersInfo(0x0030, 0, out var work, 0))
            throw new InvalidOperationException("No usable work area.");
        int width = Math.Min(720, work.Right - work.Left - 24);
        int height = Math.Min(360, work.Bottom - work.Top - 24);
        if (width < 480 || height < 240) throw new InvalidOperationException("Work area too small.");
        using var form = new Form {
            StartPosition = FormStartPosition.Manual, Size = new Size(300, 150),
            Location = new Point(work.Left + 8, work.Top + 8), Text = "Status bar qualification"
        };
        var panel = form.Controls.Add(new ControlGallery.Panels.StatusBarPanel { Dock = DockStyle.Fill });
        var bar = panel.Controls.OfType<StatusBar>().Single();
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() => {
            nint hwnd = form.PlatformHandle.Handle;
            if (GetWindowThreadProcessId(hwnd, out uint pid) != GetCurrentThreadId() || pid != Environment.ProcessId)
                throw new InvalidOperationException("Expected the test host's own UI thread.");
            // Script the real message path without modifying desktop DPI or moving other windows.
            var suggested = new NativeRect { Left = work.Left + 8, Top = work.Top + 8,
                Right = work.Left + 8 + width, Bottom = work.Top + 8 + height };
            _ = SendMessage(hwnd, 0x02E0, (dpi << 16) | dpi, ref suggested);
            if (bar.DeviceDpi != dpi || !GetWindowRect(hwnd, out var actual) || actual.Left < work.Left
                || actual.Top < work.Top || actual.Right > work.Right || actual.Bottom > work.Bottom)
                throw new InvalidOperationException("DPI or work-area qualification failed.");
            Console.WriteLine($"HWND:{hwnd.ToInt64()}");
        });
        Application.Run(form);
    }

    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool SystemParametersInfo(uint action, uint param, out NativeRect area, uint flags);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint hwnd, out NativeRect rect);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint process);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] private static extern nint SendMessage(nint hwnd, uint message, nint wParam, ref NativeRect bounds);
}
