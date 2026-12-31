using System.Runtime.InteropServices;
using ControlGallery.Panels;
using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;

internal static partial class HighDpiScenario
{
    internal static int Heatmap(int dpi)
    {
        using var form = new Form { ClientSize = new(520, 380), Text = "CalendarHeatmap Gallery" };
        form.TitleBar.Visible = false;
        var gallery = form.Controls.Add(new CalendarHeatmapPanel { Dock = DockStyle.Fill });
        var map = gallery.Controls.OfType<CalendarHeatmap>().Single();
        Exception? failure = null;
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            try
            {
                nint hwnd = form.PlatformHandle.Handle;
                double scale = dpi / 96d;
                SetDpiAndClient(hwnd, scale, (int)(520 * scale), (int)(380 * scale));
                Require(SetWindowPos(hwnd, -1, 0, 0, 0, 0, 0x0003), "Cannot expose the test window.");
                InvalidateRect(hwnd, 0, false);
                UpdateWindow(hwnd);
                Require(Math.Abs(form.Scaling - scale) < .0001, $"Expected {dpi}, got {form.Scaling * 96}.");
                var date = new DateOnly(2024, 1, 2);
                var cell = map.GetDayBounds(date);
                Require(!cell.IsEmpty, "January 2 not visible.");
                var point = map.PointToScreen(new(cell.Left + cell.Width / 2, cell.Top + cell.Height / 2));
                var screen = new NativePoint { X = point.X, Y = point.Y };
                var local = screen;
                Require(ScreenToClient(hwnd, ref local) && GetClientRect(hwnd, out _), "Missing client coordinates.");
                GetClientRect(hwnd, out var client);
                Require(SystemParametersInfo(0x0030, 0, out var work, 0), "Missing work area.");
                map.Select();
                SetFocus(hwnd);
                string context = $"dpi={dpi} native={GetDpiForWindow(hwnd)} point={screen.X},{screen.Y} client={local.X},{local.Y} " +
                    $"size={client.Right}x{client.Bottom} work={work.Left},{work.Top},{work.Right},{work.Bottom} " +
                    $"owner={WindowFromPoint(screen) == hwnd} focus={GetFocus() == hwnd} capture={GetCapture() == hwnd}";
                Require(screen.X >= work.Left && screen.X < work.Right && screen.Y >= work.Top && screen.Y < work.Bottom
                    && local.X >= 12 && local.X < client.Right - 12 && local.Y >= 12 && local.Y < client.Bottom - 12
                    && WindowFromPoint(screen) == hwnd && map.Focused && GetFocus() == hwnd && GetCapture() == 0, context);
                nint location = (local.Y << 16) | local.X;
                SendMessage(hwnd, 0x0200, 0, location);
                Require(map.HoveredDate == date, "Pointer miss " + context);
                SendMessage(hwnd, 0x0201, 1, location);
                bool captured = GetCapture() == hwnd && map.Capture && map.Focused && GetFocus() == hwnd;
                SendMessage(hwnd, 0x0202, 0, location);
                Require(captured && GetCapture() == 0 && !map.Capture && map.SelectedDate == date,
                    $"Click failed captured={captured} selected={map.SelectedDate} " + context);
                SendMessage(hwnd, 0x0100, 0x27, 1);
                SendMessage(hwnd, 0x0101, 0x27, unchecked((int)0xc0000001));
                Require(map.FocusedDate == new DateOnly(2024, 1, 9), "Keyboard miss " + context);
                Console.WriteLine($"HEATMAP:{hwnd.ToInt64()}|{context} captured={captured}");
            }
            catch (Exception ex) { failure = ex; Application.Exit(); }
        });
        Application.Run(form);
        if (failure is not null) { Console.Error.WriteLine(failure); return 1; }
        return map.SelectedDate == new DateOnly(2024, 1, 3) ? 0 : 2;
    }

    [DllImport("user32.dll")] private static extern nint WindowFromPoint(NativePoint point);
    [DllImport("user32.dll")] private static extern nint GetCapture();
    [DllImport("user32.dll")] private static extern nint GetFocus();
    [DllImport("user32.dll")] private static extern nint SetFocus(nint hwnd);
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    private static extern bool SystemParametersInfo(uint action, uint param, out NativeRect rectangle, uint flags);
}
