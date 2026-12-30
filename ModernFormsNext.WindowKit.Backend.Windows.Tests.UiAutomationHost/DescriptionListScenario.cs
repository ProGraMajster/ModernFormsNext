using System.Globalization;
using ControlGallery.Panels;
using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;

internal static partial class HighDpiScenario
{
    internal static void RunDescriptionList(double scale)
    {
        using var form = new Form { ClientSize = new(720, 600), MaximumSize = new(4096, 4096), Text = "Media archive" };
        form.Style.Border.Width = 0;
        form.TitleBar.Visible = false;
        var gallery = form.Controls.Add(new DescriptionListPanel { Dock = DockStyle.Fill });
        var details = gallery.Details;
        details.Culture = CultureInfo.InvariantCulture;
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            nint hwnd = form.PlatformHandle.Handle;
            void Resize(int logicalWidth) => SetDpiAndClient(hwnd, scale, (int)(logicalWidth * scale), (int)(600 * scale));
            Resize(720);
            var fields = details.GetFields();
            var action = details.Controls.OfType<Button>().Single(button => button.Text == "Update");
            action.Select();
            Require(details.DeviceDpi == (int)(96 * scale), "Unexpected DPI.");
            Require(fields[0].Label.Top == fields[1].Label.Top, "Expected two columns.");
            Resize(324);
            Require(action.Focused && fields[0].Label.Top < fields[1].Label.Top, "Compact reflow lost focus or order.");
            Resize(720);
            Require(action.Focused && fields[0].Label.Top == fields[1].Label.Top, "Wide reflow lost focus or order.");
            Console.WriteLine($"HWND:{hwnd.ToInt64()}");
        });
        Application.Run(form);
    }
}
