using ControlGallery.Panels;
using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;

internal static partial class HighDpiScenario
{
    internal static void RunDivider(int percent)
    {
        using var form = new Form { Text = "Divider gallery", ClientSize = new(380, 180) };
        form.TitleBar.Visible = false;
        form.Style.Border.Width = 0;
        form.Controls.Add(new DividerPanel { Dock = DockStyle.Fill });
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            nint hwnd = form.PlatformHandle.Handle;
            SetDpiAndClient(hwnd, percent / 100d, 380 * percent / 100, 180 * percent / 100);
            Require(form.Scaling == percent / 100d, "Unexpected divider DPI.");
            Console.WriteLine($"HWND:{hwnd}");
        });
        Application.Run(form);
    }
}
