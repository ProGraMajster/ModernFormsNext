using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;

internal static class TimeRangeScenario
{
    internal static void Run(int dpi)
    {
        using var form = new Form { UseSystemDecorations = true, ClientSize = new(780, 640), Text = "Time range integration" };
        var picker = form.Controls.Add(new TimeRangePicker { Location = new(8, 8), AccessibleName = "Quiet hours",
            CultureName = "en-GB", Format = "HH:mm", StartPrompt = "From", EndPrompt = "Until",
            Value = new(new(22, 0), new(6, 0)) });
        var state = form.Controls.Add(new Label { AccessibleAutomationId = "range.state",
            AccessibleName = "unchanged", Bounds = new(8, 250, 292, 28) });
        int changes = 0;
        picker.ValueChanged += (_, _) => state.AccessibleName = $"{++changes} {picker.Start:HH':'mm}-{picker.End:HH':'mm}";
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            var handle = form.PlatformHandle.Handle;
            WglScenario.ApplyDpi(handle, dpi);
            if (form.Scaling != dpi / 96d) throw new InvalidOperationException("Incorrect native scale.");
            if (dpi == 216) picker.Size = new(312, 234);
            picker.PerformLayout();
            Console.WriteLine($"HWND:{handle.ToInt64()}");
        });
        Application.Run(form);
    }
}
