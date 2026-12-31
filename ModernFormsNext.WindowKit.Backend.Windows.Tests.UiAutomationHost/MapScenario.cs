using ControlGallery.Panels;
using ModernFormsNext;
using ModernFormsNext.Animations;
using ModernFormsNext.WindowKit.Threading;

internal static class MapScenario
{
    internal static void Run(int dpi)
    {
        using var form = new Form { ClientSize = new(560, 400), Text = "Offline places" };
        var gallery = form.Controls.Add(new MapViewPanel { Dock = DockStyle.Fill });
        var map = gallery.Controls.OfType<MapView>().Single();
        var source = new DelayedMapProvider();
        map.Zoom = 0;
        map.Provider = source;
        form.Shown += (_, _) => Dispatcher.UIThread.Post(async () =>
        {
            nint hwnd = form.PlatformHandle.Handle;
            var token = await source.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            map.Provider = new SchematicMapProvider();
            if (!token.IsCancellationRequested) throw new InvalidOperationException("Source remained active.");
            var late = source.Finish();
            if (!await Task.Run(() => SpinWait.SpinUntil(() => late.Handle == IntPtr.Zero, 5000)))
                throw new InvalidOperationException("Late image survived.");
            map.Zoom = 7;
            DpiChangedScenario.ApplyDpi(hwnd, dpi);
            form.ClientSize = new(560, 400);
            map.Style.FontSize = 20;
            var settings = new ThemeApplyOptions { Transition = new ThemeTransitionOptions { Enabled = false } };
            if (!ThemeManager.Current.Apply(dpi == 96 ? BuiltInThemes.Light : BuiltInThemes.Dark, settings).Success
                || map.DeviceDpi != dpi || map.SelectedMarkerId != "dock")
                throw new InvalidOperationException("Gallery initialization failed.");
            Console.WriteLine($"HWND:{hwnd.ToInt64()}");
        });
        Application.Run(form);
    }
}
