using System.Drawing;
using System.Runtime.InteropServices;
using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;

internal static class KnobScenario
{
    internal static void Run(int dpi)
    {
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);
        using var form = new ControlGallery.MainForm { ClientSize = new(720, 420) };
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            try
            {
                var hwnd = form.PlatformHandle.Handle;
                DpiChangedScenario.ApplyDpi(hwnd, dpi);
                form.ClientSize = new(720, 420);
                var tree = form.Controls.OfType<TreeView>().Single();
                tree.SelectedItem = tree.Items.Single(item => item.Text == "Knob");
                var panel = form.Controls.OfType<ControlGallery.Panels.KnobPanel>().Single();
                foreach (var style in new[] { KnobStyle.Arc, KnobStyle.Dial })
                {
                    var knob = panel.Controls.OfType<Knob>().Single(k => k.KnobStyle == style);
                    if (knob.DeviceDpi != dpi) throw new InvalidOperationException("Unexpected gallery DPI.");
                    int commits = 0;
                    knob.ValueCommitted += (_, _) => commits++;
                    void Mouse(uint message, int buttons, int x, int y)
                    {
                        var screen = knob.PointToScreen(new Point(knob.LogicalToDeviceUnits(x), knob.LogicalToDeviceUnits(y)));
                        if (!ScreenToClient(hwnd, ref screen)) throw new InvalidOperationException("Client mapping failed.");
                        SendMessage(hwnd, message, buttons, (screen.Y << 16) | (screen.X & 65535));
                    }
                    Mouse(0x201, 1, 129, 71);
                    if (!knob.Capture || knob.Value != 59) throw new InvalidOperationException("Press moved the knob.");
                    Mouse(0x200, 1, 129, 73);
                    Mouse(0x202, 0, 129, 73);
                    if (knob.Capture || commits != 1 || Math.Abs(knob.Value - 61) > .65m)
                        throw new InvalidOperationException($"Native {style} drag at {dpi} DPI produced {knob.Value} and {commits} commits.");
                    SendMessage(hwnd, 0x100, (int)Keys.Home, 1);
                    SendMessage(hwnd, 0x101, (int)Keys.Home, unchecked((nint)0xC0000001));
                    if (knob.Value != 0 || commits != 2) throw new InvalidOperationException("Native Home failed.");
                    knob.ReadOnly = style == KnobStyle.Dial;
                }
                Console.WriteLine($"HWND:{hwnd.ToInt64()}");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                Environment.ExitCode = 1;
                form.Close();
            }
        });
        Application.Run(form);
    }

    [DllImport("user32.dll")] private static extern nint SendMessage(nint hwnd, uint message, nint wParam, nint lParam);
    [DllImport("user32.dll")] private static extern bool ScreenToClient(nint hwnd, ref Point point);
}
