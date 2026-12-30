using ControlGallery.Panels;
using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;

internal static class LayoutPanelScenario
{
    internal static void Run()
    {
        using var form = new Form { ClientSize = new(600, 500), Text = "LayoutPanel Gallery" };
        form.Controls.Add(new LayoutPanelPanel { Dock = DockStyle.Fill });
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            var manager = ThemeManager.Current;
            if (!manager.Apply(BuiltInThemes.Light).Success ||
                !manager.Apply(BuiltInThemes.Dark, new ThemeApplyOptions { TextScale = 1.5 }).Success ||
                manager.ActiveSnapshot?.TextScale != 1.5 || manager.ActiveSnapshot.Id != BuiltInThemes.DarkThemeId)
                throw new InvalidOperationException("Could not activate scaled dark theme.");
            Console.WriteLine($"HWND:{form.PlatformHandle.Handle.ToInt64()}");
        });
        Application.Run(form);
    }
}
