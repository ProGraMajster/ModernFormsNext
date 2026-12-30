using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;

internal static class ConstrainedBoxScenario
{
    internal static void Run(int dpi)
    {
        using var form = new Form { ClientSize = new(640, 400), Text = "Constrained layout", UseSystemDecorations = true };
        var button = new Button { Margin = Padding.Empty, AccessibleAutomationId = "preview", Text = "Preview" };
        var box = form.Controls.Add(new ConstrainedBox { Bounds = new(16, 16, 160, 72),
            AccessibleAutomationId = "box", AspectRatio = new(16, 9), Content = button });
        button.Click += (_, _) => button.AccessibleName = "Activated";
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() => {
            nint hwnd = form.PlatformHandle.Handle;
            DpiChangedScenario.ApplyDpi(hwnd, dpi == 96 ? 216 : 96);
            DpiChangedScenario.ApplyDpi(hwnd, dpi);
            if (button.DeviceDpi != dpi || box.ContentRectangle != new System.Drawing.Rectangle(16, 0, 128, 72))
                throw new InvalidOperationException($"Unexpected DPI or bounds {button.DeviceDpi} {box.ContentRectangle}");
            Console.WriteLine($"HWND:{hwnd.ToInt64()}");
        });
        Application.Run(form);
    }
}
