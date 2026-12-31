using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;
using SkiaSharp;

internal static partial class HighDpiScenario
{
    internal static void RunColorPicker(double scale)
    {
        using var form = new Form { Text = "Color editor", ClientSize = new(880, 680), MaximumSize = new(4096, 4096) };
        form.TitleBar.Visible = false;
        var picker = form.Controls.Add(new ColorPicker { Bounds = new(0, 0, 840, 560), Value = SKColors.Blue });
        var status = form.Controls.Add(new Label { AccessibleAutomationId = "result", Bounds = new(240, 572, 440, 48) });
        var modal = form.Controls.Add(new Button { Text = "Open", AccessibleAutomationId = "open", Bounds = new(16, 572, 200, 48) });
        picker.Committed += (_, _) => status.AccessibleName = $"Red {picker.Value!.Value.Red}";
        modal.Click += async (_, _) =>
        {
            var dialog = new ColorDialog { Color = picker.Value!.Value };
            var result = await dialog.ShowDialog(form);
            status.AccessibleName = $"{result} {dialog.Color.Red}";
        };
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            nint hwnd = form.PlatformHandle.Handle;
            SetDpiAndClient(hwnd, scale, (int)(880 * scale), (int)(680 * scale));
            Require(form.Scaling == scale, "Color editor DPI transition failed.");
            Console.WriteLine($"HWND:{hwnd.ToInt64()}");
        });
        Application.Run(form);
    }
}
