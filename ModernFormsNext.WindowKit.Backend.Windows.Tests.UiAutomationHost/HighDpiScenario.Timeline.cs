using System.Runtime.InteropServices;
using ControlGallery.Panels;
using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;

internal static partial class HighDpiScenario
{
    internal static void RunTimeline(int dpi)
    {
        using var form = new Form { Text = "Timeline qualification", ClientSize = new(490, 290) };
        form.TitleBar.Visible = false;
        var panel = form.Controls.Add(new TimelineScrubberPanel { Dock = DockStyle.Fill });
        var ruler = panel.Controls.OfType<TimelineScrubber>().Single();
        int seeks = 0;
        ruler.SeekRequested += (_, _) => seeks++;
        Exception? failure = null;
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            try
            {
                nint hwnd = form.PlatformHandle.Handle;
                SetDpiAndClient(hwnd, dpi / 96d, 620, 380);
                UpdateWindow(hwnd);
                Require(ruler.DeviceDpi == dpi, "Timeline DPI mismatch.");
                var screen = ruler.PointToScreen(new(ruler.ScaledWidth / 2, ruler.ScaledHeight / 2));
                var p = new NativePoint { X = screen.X, Y = screen.Y };
                Require(SystemParametersInfoW(0x0030, 0, out var work, 0) && p.X >= work.Left && p.X < work.Right
                    && p.Y >= work.Top && p.Y < work.Bottom, "Timeline point outside work area.");
                Require(WindowFromPoint(p) == hwnd, "Timeline window is not the hit owner.");
                Require(ScreenToClient(hwnd, ref p) && GetClientRect(hwnd, out var client)
                    && p.X >= 0 && p.X < client.Right && p.Y >= 0 && p.Y < client.Bottom, "Timeline point outside client.");
                nint packed = (p.Y << 16) | p.X;
                SendMessage(hwnd, 0x0200, 0, packed);
                SendMessage(hwnd, 0x0201, 1, packed);
                Require(ruler.Focused && ruler.Capture && seeks == 0, "Expected focused timeline preview with capture.");
                SendMessage(hwnd, 0x0202, 0, packed);
                Require(!ruler.Capture && seeks == 1 && Math.Abs(ruler.Position.TotalSeconds - 60) < 1, "Pointer seek failed.");
                SendMessage(hwnd, 0x0100, (int)Keys.Home, 0);
                SendMessage(hwnd, 0x0101, (int)Keys.Home, 0);
                Require(ruler.Position == TimeSpan.Zero && seeks == 2, "Keyboard seek failed.");
                panel.Advance();
                Require(ruler.Position == TimeSpan.FromSeconds(10) && seeks == 2, "Mock clock feedback.");
                Console.WriteLine($"HWND:{hwnd.ToInt64()}");
            }
            catch (Exception error)
            {
                failure = error;
                Console.WriteLine("HWND:0");
                form.Close();
            }
        });
        Application.Run(form);
        if (failure != null) throw new InvalidOperationException("Timeline HWND scenario failed.", failure);
    }

    [DllImport("user32.dll")] private static extern nint WindowFromPoint(NativePoint point);
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool SystemParametersInfoW(uint action, uint parameter, out NativeRect value, uint flags);
}
