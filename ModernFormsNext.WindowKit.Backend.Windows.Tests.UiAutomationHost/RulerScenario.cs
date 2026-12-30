using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;

internal static class RulerScenario
{
    internal static void Run()
    {
        using var form = new Form { ClientSize = new(360, 160), Text = "Ruler accessibility" };
        form.Controls.Add(new Ruler { Bounds = new(12, 8, 320, 48), AccessibleAutomationId = "ruler.passive",
            AccessibleName = "Readout", Value = 25 });
        var editor = form.Controls.Add(new Ruler { Bounds = new(12, 68, 320, 48), AccessibleAutomationId = "ruler.edit",
            AccessibleName = "Coordinate", Editable = true, Minimum = -10, Zoom = 3, MinorInterval = .5 });
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() => {
            editor.Select();
            Console.WriteLine($"HWND:{form.PlatformHandle.Handle.ToInt64()}");
        });
        Application.Run(form);
    }
}
