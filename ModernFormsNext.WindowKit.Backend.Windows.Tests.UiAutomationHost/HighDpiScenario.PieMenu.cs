using ModernFormsNext.Diagnostics;
using ControlGallery;
using ControlGallery.Panels;
using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;

internal static partial class HighDpiScenario
{
    internal static void RunPieMenu(int dpi)
    {
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);
        using var form = new MainForm { MaximumSize = new(8192, 8192), ClientSize = new(940, 560) };
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            nint hwnd = form.PlatformHandle.Handle;
            double scale = dpi / 96d;
            SetDpiAndClient(hwnd, scale, (int)(940 * scale), (int)(560 * scale));
            var tree = form.Controls.OfType<TreeView>().Single();
            tree.SelectedItem = tree.Items.Single(i => i.Text == "PieMenu");
            var page = form.Controls.OfType<PieMenuPanel>().Single();
            var menu = page.Controls.OfType<PieMenu>().Single(m => m.AccessibleName == "Default ring");
            var arc = page.Controls.OfType<PieMenu>().Single(m => m.AccessibleName == "Weighted arc");
            var status = page.Controls.OfType<Label>().Single();
            Require(menu.DeviceDpi == dpi && menu.SweepAngle == 360 && arc.SweepAngle == 270, "Gallery DPI or view mismatch.");
            int clicks = 0;
            menu.Items[0].Click += (_, _) => clicks++;
            using var profiler = PerformanceProfiler.Start(new() { DetailedControls = true });
            menu.Invalidate();
            InvalidateRect(hwnd, 0, false);
            UpdateWindow(hwnd);
            Require(profiler.Capture().Controls.Any(c => c.ControlType == typeof(PieMenu).FullName && c.Work.ControlsRepainted > 0), "The mounted Gallery ring did not paint.");
            var location = menu.PointToScreen(new System.Drawing.Point(menu.LogicalToDeviceUnits(190), menu.LogicalToDeviceUnits(90)));
            var point = new NativePoint { X = location.X, Y = location.Y };
            Require(ScreenToClient(hwnd, ref point), "No HWND client point.");
            nint packed = (nint)((point.Y << 16) | (point.X & 0xffff));
            SendMessage(hwnd, 0x0201, 1, packed);
            Require(menu.PreviewItem == menu.Items[0] && clicks == 0, "Mouse down must preview Brush.");
            SendMessage(hwnd, 0x0202, 0, packed);
            Require(!menu.Visible && clicks == 1 && status.Text.Contains("Brush"), "Mouse release did not dispatch once.");
            menu.Open(new(140, 140));
            foreach (int key in new[] { 0x24, 0x0D })
            {
                SendMessage(hwnd, 0x0100, key, 1);
                SendMessage(hwnd, 0x0101, key, unchecked((nint)0xC0000001));
            }
            Require(clicks == 2 && !menu.Visible, "Home and Enter did not dispatch once.");
            menu.Open(new(140, 140));
            menu.Items[0].Click += (_, _) => form.Text = $"Brush {clicks} at {dpi}";
            Console.WriteLine($"HWND:{hwnd.ToInt64()}");
        });
        Application.Run(form);
    }
}
