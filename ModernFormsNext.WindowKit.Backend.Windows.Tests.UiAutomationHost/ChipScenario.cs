using System.Drawing;
using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;

internal static partial class HighDpiScenario
{
    internal static void RunChip(double scale)
    {
        using var form = new Form { Text = "Chip accessibility", ClientSize = new(360, 160) };
        form.Style.Border.Width = 0;
        form.TitleBar.Visible = false;
        var chip = form.Controls.Add(new Chip
        {
            Text = "Assigned to me", Kind = ChipKind.Action, Removable = true,
            Bounds = new(12, 12, 230, 48), AccessibleAutomationId = "chip.body"
        });
        var observation = form.Controls.Add(new Label { Bounds = new(12, 80, 260, 42), AccessibleAutomationId = "chip.counts" });
        int actions = 0, closes = 0;
        void Report() => observation.AccessibleName = $"actions={actions} closes={closes}";
        chip.Command = new DelegateCommand(() => { actions++; Report(); });
        chip.RemovalRequested += (_, _) => { closes++; Report(); };
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            nint hwnd = form.PlatformHandle.Handle;
            SetDpiAndClient(hwnd, scale, (int)(360 * scale), (int)(160 * scale));
            InvalidateRect(hwnd, 0, false);
            UpdateWindow(hwnd);
            Require(Math.Abs(form.Scaling - scale) < .001, "Unexpected chip window scale.");
            void Click(int x)
            {
                var point = chip.PointToScreen(new Point((int)(x * scale), (int)(22 * scale)));
                var local = new NativePoint { X = point.X, Y = point.Y };
                ScreenToClient(hwnd, ref local);
                var position = (nint)((local.Y << 16) | (local.X & 0xffff));
                SendMessage(hwnd, 0x0200, 0, position);
                SendMessage(hwnd, 0x0201, 1, position);
                SendMessage(hwnd, 0x0202, 0, position);
            }
            void Press(int key)
            {
                SendMessage(hwnd, 0x0100, key, 1);
                SendMessage(hwnd, 0x0101, key, unchecked((nint)0xC0000001));
            }
            Click(50);
            Require((actions, closes) == (1, 0), "Body pointer did not invoke exactly once.");
            Press(0x20);
            Require((actions, closes) == (2, 0), "Body Space did not invoke exactly once.");
            Click(210);
            Require((actions, closes) == (2, 1), "Close pointer crossed into body.");
            Press(0x0D);
            Require((actions, closes) == (2, 2), "Close Enter crossed into body.");
            Console.WriteLine($"HWND:{hwnd.ToInt64()}");
        });
        Application.Run(form);
    }
}
