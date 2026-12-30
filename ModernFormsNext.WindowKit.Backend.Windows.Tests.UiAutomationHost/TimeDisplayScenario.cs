using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;

internal static class TimeDisplayScenario
{
    internal static void Run(double scale)
    {
        using var form = new Form { ClientSize = new(440, 240), Text = "Time displays" };
        var source = new Source();
        var clock = form.Controls.Add(new ClockView(source)
        {
            AccessibleAutomationId = "wall", AccessibleName = "Office time", TimeZone = TimeZoneInfo.Utc, Separator = ":",
            Bounds = new(20, 20, 360, 52), Presentation = TimePresentation.Flip
        });
        var countdown = form.Controls.Add(new CountdownView(source)
        {
            AccessibleAutomationId = "remaining", AccessibleName = "Break remaining", ShowSeconds = true, Separator = ":",
            Bounds = new(20, 80, 360, 52), Presentation = TimePresentation.Segmented
        });
        countdown.Start(TimeSpan.FromSeconds(30));
        var button = form.Controls.Add(new Button
        {
            AccessibleAutomationId = "advance", Text = "Advance", Bounds = new(20, 150, 160, 40)
        });
        button.Click += (_, _) =>
        {
            source.Advanced = true;
            clock.RefreshTime();
            countdown.RefreshTime();
        };
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            var hwnd = form.PlatformHandle.Handle;
            HighDpiScenario.SetDpiAndClient(hwnd, scale, (int)(440 * scale), (int)(240 * scale));
            if (form.Scaling != scale || clock.Scaling != scale || countdown.Scaling != scale)
            {
                Console.Error.WriteLine("Time display DPI transition did not commit.");
                form.Close();
                return;
            }
            Console.WriteLine($"HWND:{hwnd.ToInt64()}");
        });
        Application.Run(form);
    }

    private sealed class Source : TimeProvider
    {
        internal bool Advanced;
        public override long TimestampFrequency => 1;
        public override long GetTimestamp() => Advanced ? 40 : 0;
        public override DateTimeOffset GetUtcNow() => new(2026, 1, 1, 12, Advanced ? 35 : 34, 0, TimeSpan.Zero);
    }
}
