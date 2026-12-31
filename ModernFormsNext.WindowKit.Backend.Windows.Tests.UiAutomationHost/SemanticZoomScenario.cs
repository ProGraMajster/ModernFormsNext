using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;

internal static class SemanticZoomScenario
{
    internal static void Run(int dpi)
    {
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);
        using var form = new ControlGallery.MainForm { ClientSize = new(1040, 640) };
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            var tree = form.Controls.OfType<TreeView>().Single();
            tree.SelectedItem = tree.Items.Single(item => item.Text == "SemanticZoom");
            var panel = form.Controls.OfType<ControlGallery.Panels.SemanticZoomPanel>().Single();
            var hwnd = form.PlatformHandle.Handle;
            VirtualizationCertificationScenario.ApplyDpi(hwnd, dpi);
            form.ClientSize = new(1040, 640);
            Theme.SetBuiltInTheme(dpi == 96 ? BuiltInTheme.Light : BuiltInTheme.Dark);
            foreach (var zoom in panel.Controls.OfType<SemanticZoom>())
            {
                zoom.Font = new Font(Theme.UIFont.FamilyName, 20);
                zoom.PerformLayout();
                if (zoom.DeviceDpi != dpi || zoom.Detail.GetItemContainer(0) is null)
                    throw new InvalidOperationException("Gallery surface did not realize at the requested DPI.");
            }
            Console.WriteLine($"HWND:{hwnd.ToInt64()}");
        });
        Application.Run(form);
    }
}
