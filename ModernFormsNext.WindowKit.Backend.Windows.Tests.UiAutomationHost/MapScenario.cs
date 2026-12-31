using System.Drawing;
using System.Runtime.InteropServices;
using ControlGallery.Panels;
using ModernFormsNext;
using ModernFormsNext.Animations;
using ModernFormsNext.WindowKit.Threading;

internal static class MapScenario
{
    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint hwnd, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern bool ScreenToClient(nint hwnd, ref Point point);

    [DllImport("user32.dll")]
    private static extern nint GetCapture();

    [DllImport("user32.dll")]
    private static extern bool IsWindow(nint hwnd);

    internal static void Run(int dpi)
    {
        using var form = new Form { ClientSize = new(560, 400), Text = "Offline places" };
        var gallery = form.Controls.Add(new MapViewPanel { Dock = DockStyle.Fill });
        var map = gallery.Controls.OfType<MapView>().Single();
        var source = new DelayedMapProvider();
        map.Zoom = 0;
        map.Provider = source;
        nint owned = 0;
        form.Shown += (_, _) => Dispatcher.UIThread.Post(async () =>
        {
            nint hwnd = owned = form.PlatformHandle.Handle;
            var token = await source.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            map.Provider = new SchematicMapProvider();
            if (!token.IsCancellationRequested) throw new InvalidOperationException("Source remained active.");
            var late = source.Finish();
            if (!await Task.Run(() => SpinWait.SpinUntil(() => late.Handle == IntPtr.Zero, 5000)))
                throw new InvalidOperationException("Late image survived.");
            map.Zoom = 7;
            DpiChangedScenario.ApplyDpi(hwnd, dpi);
            form.ClientSize = new(560, 400);
            map.Style.FontSize = 20;
            var settings = new ThemeApplyOptions { Transition = new ThemeTransitionOptions { Enabled = false } };
            if (!ThemeManager.Current.Apply(dpi == 96 ? BuiltInThemes.Light : BuiltInThemes.Dark, settings).Success
                || map.DeviceDpi != dpi || map.SelectedMarkerId != "dock")
                throw new InvalidOperationException("Gallery initialization failed.");
            var zoom = gallery.Controls.OfType<Panel>().SelectMany(panel => panel.Controls.OfType<Button>())
                .Single(button => button.Text == "Zoom in");
            int releases = 0;
            zoom.MouseUp += (_, _) => releases++;
            CheckRelease(false);
            CheckRelease(true);
            map.Select();
            if (!map.Focused) throw new InvalidOperationException("Map did not receive focus.");
            CheckKey(0x22, "bay");
            CheckKey(0x21, "dock");
            Console.WriteLine($"HWND:{hwnd.ToInt64()}");

            void CheckRelease(bool hide)
            {
                var dock = map.Markers["dock"];
                var target = ClientPoint(zoom);
                SendMessage(hwnd, 0x0201, 1, ClientPoint(map));
                if (!map.Capture) throw new InvalidOperationException("Map missed the initial press.");
                if (hide) map.Visible = false;
                else map.Markers.Remove(dock);
                if (map.Capture) throw new InvalidOperationException("Map retained a retired press.");
                SendMessage(hwnd, 0x0202, 0, target);
                if (releases != 0 || map.Zoom != 7 || GetCapture() == hwnd)
                    throw new InvalidOperationException("Stale release reached the zoom command or retained capture.");
                SendMessage(hwnd, 0x0201, 1, target);
                SendMessage(hwnd, 0x0202, 0, target);
                if (releases != 1 || map.Zoom != 8 || GetCapture() == hwnd)
                    throw new InvalidOperationException("Fresh zoom command failed.");
                releases = 0;
                map.Zoom = 7;
                if (hide) map.Visible = true;
                else map.Markers.Insert(0, dock);
                map.SelectedMarkerId = "dock";
            }

            nint ClientPoint(Control control)
            {
                var point = control.PointToScreen(new Point(control.ScaledWidth / 2, control.ScaledHeight / 2));
                if (!ScreenToClient(hwnd, ref point)) throw new InvalidOperationException("Cannot map pointer.");
                return (point.Y << 16) | (point.X & 0xffff);
            }

            void CheckKey(int key, string expected)
            {
                SendMessage(hwnd, 0x0100, key, 1);
                SendMessage(hwnd, 0x0101, key, unchecked((nint)0xC0000001));
                if (map.SelectedMarkerId != expected) throw new InvalidOperationException("Native pin navigation failed.");
            }
        });
        Application.Run(form);
        if (IsWindow(owned)) throw new InvalidOperationException("Map host survived shutdown.");
    }
}
