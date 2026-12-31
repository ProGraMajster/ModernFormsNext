using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;

internal static partial class HighDpiScenario
{
    internal static void RunPips(int percent)
    {
        using var form = new Form { Text = "PipsPager UIA", ClientSize = new(420, 220) };
        var pager = form.Controls.Add(new PipsPager { Bounds = new(20, 20, 360, 60), PageCount = 10000,
            SelectedIndex = 4999, MaxVisibleIndicators = 5, AccessibleAutomationId = "pips" });
        var result = form.Controls.Add(new Label { Bounds = new(20, 100, 300, 44), AccessibleAutomationId = "result" });
        int changes = 0;
        pager.SelectedIndexChanged += (_, _) => result.AccessibleName = $"{pager.SelectedIndex}/{++changes}";
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            double scale = percent / 100d;
            var hwnd = form.PlatformHandle.Handle;
            SetDpiAndClient(hwnd, scale, (int)(420 * scale), (int)(220 * scale));
            if (form.Scaling != scale) throw new InvalidOperationException("DPI injection failed.");
            Theme.SetBuiltInTheme(percent == 225 ? BuiltInTheme.Dark : BuiltInTheme.Light);
            pager.Style.FontSize = 28;
            result.Style.FontSize = 24;
            pager.Select();
            Console.WriteLine($"HWND:{hwnd.ToInt64()}");
        });
        Application.Run(form);
    }
}
