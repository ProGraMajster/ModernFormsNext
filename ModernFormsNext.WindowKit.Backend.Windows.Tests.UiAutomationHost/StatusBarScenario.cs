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
        if (width < 620 || height < 240) throw new InvalidOperationException("Work area too small.");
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
            panel.Dock = DockStyle.None;
            panel.Bounds = new Rectangle(0, 0, 250, Math.Min(110, form.ClientSize.Height));
            if (panel.Width > form.ClientSize.Width || bar.AccessibilityObject.GetChildCount() != 4)
                throw new InvalidOperationException("Expected Ready, activity, zoom and overflow.");
            var bounds = bar.AccessibilityObject.GetChild(2)!.Bounds;
            var point = new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
            if (!ScreenToClient(hwnd, ref point))
                throw new InvalidOperationException("Unable to locate the zoom button.");
            nint location = (point.Y << 16) | (point.X & 0xffff);
            void Mouse(bool cancel)
            {
                SendMessage(hwnd, 0x0200, 0, location);
                SendMessage(hwnd, 0x0201, 1, location);
                if (cancel) SendMessage(hwnd, 0x001F, 0, 0);
                SendMessage(hwnd, 0x0202, 0, location);
            }
            void Key(int key)
            {
                SendMessage(hwnd, 0x0100, key, 1);
                SendMessage(hwnd, 0x0101, key, unchecked((int)0xc0000001));
            }
            Mouse(true);
            if (bar.Items[4].Text != "100%") throw new InvalidOperationException("Cancelled zoom ran.");
            Mouse(false);
            if (bar.Items[4].Text != "125%" || !bar.Focused) throw new InvalidOperationException("Mouse zoom failed.");
            SendMessage(hwnd, 0x0200, 0, (10 << 16) | 10);
            Key(0x0d);
            if (bar.Items[4].Text != "150%") throw new InvalidOperationException("Keyboard zoom failed.");
            panel.Width = 170;
            Key(0x23);
            Key(0x20);
            if (!StatusPopupProbe.IsOpen(hwnd)) throw new InvalidOperationException("Keyboard overflow did not open.");
            Key(0x1b);
            if (StatusPopupProbe.IsOpen(hwnd)) throw new InvalidOperationException("Escape did not dismiss overflow.");
            panel.Width = 250;
            if (!bar.Focused || bar.AccessibilityObject.GetChild(3)?.State.HasFlag(ModernFormsNext.Accessibility.AccessibleStates.Focused) != true)
                throw new InvalidOperationException("Overflow lost keyboard focus across resize.");
            Console.WriteLine($"HWND:{hwnd.ToInt64()}");
        });
        Application.Run(form);
    }

    [DllImport("user32.dll")] private static extern nint SendMessage(nint hwnd, uint message, nint wParam, nint lParam);
    [DllImport("user32.dll")] private static extern bool ScreenToClient(nint hwnd, ref Point point);
    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool SystemParametersInfo(uint action, uint param, out NativeRect area, uint flags);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint hwnd, out NativeRect rect);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint process);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] private static extern nint SendMessage(nint hwnd, uint message, nint wParam, ref NativeRect bounds);
}
