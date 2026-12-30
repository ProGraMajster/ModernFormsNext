using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;

internal static class WatermarkScenario
{
    internal static void Run()
    {
        using var form = new Form { Text = "Local annotation", ClientSize = new(400, 220) };
        var preview = form.Controls.Add(new Panel { Bounds = new(12, 12, 350, 105), AccessibleAutomationId = "preview" });
        var button = preview.Controls.Add(new Button {
            Bounds = new(30, 20, 180, 52), Text = "Action", AccessibleAutomationId = "action"
        });
        var toggle = form.Controls.Add(new Button {
            Bounds = new(12, 135, 180, 40), Text = "Attach", AccessibleAutomationId = "attach"
        });
        int clicks = 0;
        button.Click += (_, _) => form.Text = $"Count {++clicks}";
        toggle.Click += (_, _) => {
            preview.Watermark = new WatermarkLayer { SecondaryText = "LOCAL PREVIEW", Opacity = .6f };
            form.Text = "Attached";
        };
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() => {
            button.Select();
            Console.WriteLine($"HWND:{form.PlatformHandle.Handle.ToInt64()}");
        });
        Application.Run(form);
    }
}
