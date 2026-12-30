using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;

internal static partial class HighDpiScenario
{
    private sealed class PaintProbe : IDotMatrixGlyphProvider
    {
        public int Calls { get; private set; }
        public string? GetGlyph(string element, DotMatrixResolution resolution)
        {
            Calls++;
            return null;
        }
    }

    internal static void RunMatrix(double scale)
    {
        using var form = new Form { Text = "Matrix accessibility", ClientSize = new(380, 180) };
        form.TitleBar.Visible = false;
        var reading = form.Controls.Add(new DotMatrixDisplay {
            AccessibleAutomationId = "matrix.reading", Text = "-1.25 שלום 😀", FixedCells = 3,
            Bounds = new(10, 10, 120, 48), TextAlign = ContentAlignment.MiddleRight
        });
        var advance = form.Controls.Add(new Button {
            AccessibleAutomationId = "matrix.advance", Text = "Next", Bounds = new(10, 80, 120, 40)
        });
        advance.Click += (_, _) => reading.Text = "+2,50 ع";
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() => {
            nint hwnd = form.PlatformHandle.Handle;
            SetDpiAndClient(hwnd, scale, (int)(380 * scale), (int)(180 * scale));
            var probe = new PaintProbe();
            reading.GlyphProvider = probe;
            InvalidateRect(hwnd, 0, false);
            UpdateWindow(hwnd);
            Require(form.Scaling == scale && reading.MatrixBounds.Width == 67 * scale &&
                reading.MatrixBounds.Right == 120 * scale && reading.IsClipped && probe.Calls > 0,
                "Incorrect injected DPI, matrix alignment, clipping or native paint.");
            Console.WriteLine($"HWND:{hwnd.ToInt64()}");
        });
        Application.Run(form);
    }
}
