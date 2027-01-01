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
        form.Resizeable = false;
        form.Style.Border.Width = 0;
        var panel = form.Controls.Add(new TimelineScrubberPanel { Dock = DockStyle.Fill });
        var ruler = panel.Controls.OfType<TimelineScrubber>().Single();
        int seeks = 0, cancellations = 0;
        TimeSpan preview = default;
        ruler.PositionChanging += (_, e) => preview = e.Time;
        ruler.DragEnded += (_, e) => { if (e.Canceled) cancellations++; };
        ruler.SeekRequested += (_, _) => seeks++;
        Exception? failure = null;
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            try
            {
                nint hwnd = form.PlatformHandle.Handle;
                Require(SystemParametersInfoW(0x0030, 0, out var work, 0), "No work area.");
                // Keep synthetic DPI changes on the same monitor. Never send a button down to
                // nonclient chrome, a clipping boundary or another process's window.
                var suggested = new NativeRect { Left = work.Left + 16, Top = work.Top + 16,
                    Right = Math.Min(work.Right - 16, work.Left + 1016), Bottom = Math.Min(work.Bottom - 16, work.Top + 496) };
                ApplySuggestedDpi(hwnd, dpi / 96d, suggested);
                Require(GetWindowRect(hwnd, out var bounds) && bounds.Left >= work.Left && bounds.Top >= work.Top
                    && bounds.Right <= work.Right && bounds.Bottom <= work.Bottom, "Timeline HWND outside work area.");
                Require(ruler.DeviceDpi == dpi, "Timeline DPI mismatch.");
                ruler.Width = Math.Min(400, panel.ClientSize.Width - 24);
                Require(ruler.Width > 180, "Timeline cannot fit in the confirmed client.");
                UpdateWindow(hwnd);
                nint PointAt(int quarter)
                {
                    var screen = ruler.PointToScreen(new(ruler.ScaledWidth * quarter / 4, ruler.ScaledHeight / 2));
                    var p = new NativePoint { X = screen.X, Y = screen.Y };
                    Require(p.X >= work.Left && p.X < work.Right && p.Y >= work.Top && p.Y < work.Bottom,
                        "Timeline point outside work area.");
                    Require(WindowFromPoint(p) == hwnd, "Timeline window is not the hit owner.");
                    Require(ScreenToClient(hwnd, ref p) && GetClientRect(hwnd, out var client)
                        && p.X >= 16 && p.X < client.Right - 16 && p.Y >= 16 && p.Y < client.Bottom - 16,
                        "Timeline point outside safe client interior.");
                    return (p.Y << 16) | p.X;
                }
                SendMessage(hwnd, 0x0200, 0, PointAt(1));
                SendMessage(hwnd, 0x0201, 1, PointAt(1));
                Require(ruler.Focused && ruler.Capture && GetCapture() == hwnd && seeks == 0, "Expected focused timeline preview with capture.");
                SendMessage(hwnd, 0x0200, 1, PointAt(2));
                Require(Math.Abs(preview.TotalSeconds - 60) < 1 && ruler.Position == TimeSpan.Zero, "Native preview did not move.");
                SendMessage(hwnd, 0x001F, 0, 0);
                Require(!ruler.Capture && GetCapture() != hwnd && seeks == 0 && cancellations == 1, "Native cancellation failed.");
                SendMessage(hwnd, 0x0201, 1, PointAt(1));
                SendMessage(hwnd, 0x0200, 1, PointAt(2));
                SendMessage(hwnd, 0x0202, 0, PointAt(2));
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

    [DllImport("user32.dll")] private static extern nint GetCapture();
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(NativePoint point);
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool SystemParametersInfoW(uint action, uint parameter, out NativeRect value, uint flags);
}
