using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;
using System.Runtime.InteropServices;

// Input and DPI messages target this process only. Activation uses a different real HWND.
internal static class VelocityScenario
{
    internal static int Run()
    {
        using var form = new Form { UseSystemDecorations = true, ClientSize = new(360, 180) };
        var slider = form.Controls.Add(new VelocitySlider
        {
            AccessibleAutomationId = "velocity", AccessibleName = "Preview rate", Bounds = new(28, 32, 240, 48),
            KeyboardStep = .25
        });
        Exception? failure = null;
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            try
            {
                nint hwnd = form.PlatformHandle.Handle;
                using var other = new Form { UseSystemDecorations = true };
                other.Show();
                nint second = other.PlatformHandle.Handle;
                if (second == 0 || second == hwnd) throw new InvalidOperationException("Missing second window.");
                int stops = 0, deactivated = 0;
                slider.Ended += (_, _) => stops++;
                form.Deactivated += (_, _) => deactivated++;
                foreach (int dpi in new[] { 96, 216 })
                {
                    _ = SetActiveWindow(hwnd);
                    DpiChangedScenario.ApplyDpi(hwnd, dpi);
                    slider.Select();
                    if (!form.IsActive || slider.DeviceDpi != dpi || !slider.Selected)
                        throw new InvalidOperationException($"Activation or scale failed at {dpi}.");
                    _ = SendMessage(hwnd, 0x0100, 0x27, 1);
                    if (slider.Rate != .25) throw new InvalidOperationException("Arrow down was not routed.");
                    _ = SendMessage(hwnd, 0x0101, 0x27, 1);
                    if (slider.Rate != 0) throw new InvalidOperationException("Arrow up left a rate.");
                    _ = SendMessage(hwnd, 0x0100, 0x23, 1);
                    if (slider.Rate != 1) throw new InvalidOperationException("End was not routed.");
                    int before = deactivated;
                    _ = SetActiveWindow(second);
                    if (form.IsActive || !other.IsActive || deactivated != before + 1 || slider.Rate != 0 || slider.Capture)
                        throw new InvalidOperationException("Native deactivation did not stop output.");
                }
                if (stops != 4) throw new InvalidOperationException("Unexpected end count.");
                other.Close();
                _ = SetActiveWindow(hwnd);
                slider.Select();
                Console.WriteLine($"HWND:{hwnd.ToInt64()}");
            }
            catch (Exception error) { failure = error; form.Close(); }
        });
        Application.Run(form);
        if (failure == null) return 0;
        Console.Error.WriteLine(failure);
        return 1;
    }

    [DllImport("user32.dll")] private static extern nint SetActiveWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern nint SendMessage(nint hwnd, uint message, nint wParam, nint lParam);
}
