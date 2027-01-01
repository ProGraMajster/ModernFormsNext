using System.Drawing;
using System.Runtime.InteropServices;
using ControlGallery.Panels;
using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;

internal static class WorkspaceScenario
{
    internal static int Run(int dpi)
    {
        using var form = new Form { UseSystemDecorations = true, ClientSize = new(300, 640) };
        var gallery = form.Controls.Add(new WorkspaceSelectorPanel { Dock = DockStyle.Fill });
        var selector = (WorkspaceSelector)gallery.Controls.OfType<PageHost>().Single().Page!;
        Exception? failure = null;
        bool activated = false;
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            try
            {
                nint hwnd = form.PlatformHandle.Handle;
                DpiChangedScenario.ApplyDpi(hwnd, dpi);
                form.ClientSize = new(180, 560);
                if (selector.DeviceDpi != dpi) throw new InvalidOperationException("Unexpected workspace DPI.");
                var toolbar = gallery.Controls.OfType<FlowLayoutPanel>().Single();
                Click(toolbar.Controls.OfType<Button>().Single(x => x.Text == "Two large"));
                if (selector.DisplayedShortcutCount != 2) throw new InvalidOperationException("Native resize action failed.");
                var strip = selector.AccessibilityObject.GetChild(1)!;
                var more = Enumerable.Range(0, strip.GetChildCount()).Select(strip.GetChild)
                    .Single(peer => peer?.AutomationId == "WorkspaceMore");
                Click(((Control.ControlAccessibleObject)more!).Owner!);
                if (!selector.IsOverflowOpen) throw new InvalidOperationException("Native menu action failed.");
                selector.WorkspaceActivated += (_, _) =>
                {
                    activated = selector.SelectedIndex == 5 && selector.SelectedPage?.IsPresented == true &&
                        !selector.IsOverflowOpen && selector.DeviceDpi == dpi;
                    Console.WriteLine($"WORKSPACE:{dpi}:{activated}");
                };
                Console.WriteLine($"HWND:{hwnd}");

                void Click(Control control)
                {
                    Point point = control.PointToScreen(new Point(control.LogicalToDeviceUnits(control.Width / 2),
                        control.LogicalToDeviceUnits(control.Height / 2)));
                    if (!ScreenToClient(hwnd, ref point)) throw new InvalidOperationException("Cannot map workspace pointer.");
                    nint coordinates = (point.Y << 16) | (point.X & 0xffff);
                    SendMessage(hwnd, 0x0201, 1, coordinates);
                    SendMessage(hwnd, 0x0202, 0, coordinates);
                }
            }
            catch (Exception error) { failure = error; form.Close(); }
        });
        Application.Run(form);
        if (failure is not null) Console.Error.WriteLine(failure);
        return failure is null && activated ? 0 : 1;
    }

    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool ScreenToClient(nint hwnd, ref Point point);
    [DllImport("user32.dll")] private static extern nint SendMessage(nint hwnd, uint message, nint wParam, nint lParam);
}
