using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;

internal static class DecorationScenario
{
    internal static int Run(int dpi)
    {
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);
        using var gallery = new ControlGallery.MainForm();
        gallery.Shown += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            var hwnd = gallery.PlatformHandle.Handle;
            HighDpiScenario.SetDpiAndClient(hwnd, dpi / 96d, 1200, 700);
            var navigation = gallery.Controls.OfType<TreeView>().Single();
            navigation.SelectedItem = navigation.Items.Single(item => item.Text == "Decorations");
            var field = gallery.Controls.OfType<Panel>().SelectMany(panel => panel.Controls)
                .OfType<TextBox>().Single(control => control.AccessibleAutomationId == "alias");
            if (field.DeviceDpi != dpi || field.Adorners.Count != 3)
                throw new InvalidOperationException("Gallery decoration initialization or injected DPI failed.");
            if (field.Right > field.Parent!.Width || field.AccessibilityObject.GetChildCount() != 1)
                throw new InvalidOperationException($"Expected one visible action at {dpi} DPI. Field {field.Bounds}, panel {field.Parent.Bounds}, children {field.AccessibilityObject.GetChildCount()}.");
            Console.WriteLine("HWND:" + hwnd.ToInt64());
        });
        Application.Run(gallery);
        return 0;
    }
}
