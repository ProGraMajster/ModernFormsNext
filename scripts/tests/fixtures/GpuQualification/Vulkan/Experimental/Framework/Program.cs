using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.Json;
using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;

namespace ModernFormsNext.GpuQualification;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length != 1) {
            Console.Error.WriteLine("Supply a local JSON evidence path.");
            return 2;
        }
        try {
            var frames = new List<WindowsGraphiteTarget.FrameObservation>();
            var selection = new ExperimentalGpuSelection(GpuRenderingEngine.Graphite, GpuTechnology.Vulkan,
                window => WindowsGraphiteTarget.CreateProvider(window, frames.Add));
            var backend = new GpuRenderingBackend(
                new RenderingSelection(RenderingMode.Hardware, FallbackPolicy: RenderingFallbackPolicy.Software), selection);
            using var form = new QualificationForm(backend, frames);
            Application.Run(form);
            if (form.Failure is not null) throw form.Failure;
            Require(form.Passed && form.ClosedNormally, "The fixture closed before completing the qualification.");
            Require(backend.Active.Mode is null, "The renderer still reports an active window after close.");
            File.WriteAllText(args[0], JsonSerializer.Serialize(new {
                Window = form.Text, form.Device, RequestedMode = "Hardware", RequestedEngine = "Graphite",
                RequestedTechnology = "Vulkan", ActiveEngine = "Graphite", ActiveTechnology = "Vulkan",
                Fallback = "Software", Frames = frames, form.Checks, form.ClosedNormally
            }, new JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }
        catch (Exception error) {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class QualificationForm : Form
    {
        private static readonly SKColor firstColor = new(238, 70, 32);
        private static readonly SKColor secondColor = new(38, 208, 120);
        private static readonly SKColor imageColor = new(44, 104, 237);
        private readonly SKBitmap image = new(32, 32);
        private readonly SKPaint marker = new();
        private readonly Timer timer = new() { Interval = 90 };
        private readonly Stopwatch time = new();
        private readonly List<WindowsGraphiteTarget.FrameObservation> frames;
        private readonly List<string> checks = [];
        private readonly ObservableCollection<string> entries = new(Enumerable.Range(0, 1000).Select(i => $"Entry {i:D4}"));
        private readonly Button button;
        private readonly Label label;
        private readonly TextBox text;
        private readonly PictureBox picture;
        private readonly CollectionView collection;
        private readonly Panel animation;
        private readonly Panel panel;
        private int phase, clicks, previousFrame, scrollStart, animationStart;
        private double expectedDpi;
        private WindowsGraphiteTarget.FrameObservation beforeResize;
        private ulong originalLabel;
        private SKColor markerColor = firstColor;

        internal bool Passed { get; private set; }
        internal bool ClosedNormally { get; private set; }
        internal Exception? Failure { get; private set; }
        internal string? Device { get; private set; }
        internal IReadOnlyList<string> Checks => checks;
        private nint Hwnd => PlatformHandle.Handle;

        internal QualificationForm(IRenderingBackend backend, List<WindowsGraphiteTarget.FrameObservation> frames)
            : base(backend)
        {
            this.frames = frames;
            Text = "ModernFormsNext Graphite Vulkan qualification";
            UseSystemDecorations = true;
            ClientSize = new(500, 368);
            StartPosition = FormStartPosition.Manual;
            Location = new(90, 90);
            image.Erase(imageColor);
            panel = Controls.Add(new Panel { Bounds = new(24, 24, 396, 98), BackColor = new(42, 48, 64) });
            button = panel.Controls.Add(new Button { Bounds = new(8, 8, 115, 32), Text = "Update" });
            label = panel.Controls.Add(new Label {
                Bounds = new(8, 52, 200, 30), Text = "Ready", ForeColor = SKColors.White
            });
            text = panel.Controls.Add(new TextBox { Bounds = new(132, 8, 150, 32) });
            picture = panel.Controls.Add(new PictureBox {
                Bounds = new(304, 8, 40, 40), Image = image, SizeMode = PictureBoxSizeMode.StretchImage
            });
            animation = panel.Controls.Add(new Panel { Bounds = new(310, 63, 24, 22), BackColor = secondColor });
            collection = Controls.Add(new CollectionView {
                Bounds = new(24, 130, 396, 180), ItemSize = new(360, 28), ItemsSource = entries
            });

            button.Click += (_, _) => {
                clicks++;
                entries[0] = "Updated after click";
                label.Text = "Updated after click";
                markerColor = secondColor;
                Invalidate();
            };
            Shown += (_, _) => {
                Require(SetWindowPos(Hwnd, -1, 0, 0, 0, 0, 0x0013), "Could not make the fixture visible above other windows.");
                time.Start();
                timer.Start();
            };
            Closed += (_, _) => { timer.Stop(); ClosedNormally = Passed; };
            timer.Tick += (_, _) => {
                try { Advance(); }
                catch (Exception error) { Failure = error; timer.Stop(); Close(); }
            };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            marker.Color = markerColor;
            e.Canvas.DrawRect(e.LogicalToDeviceUnits(4), e.LogicalToDeviceUnits(4),
                e.LogicalToDeviceUnits(12), e.LogicalToDeviceUnits(12), marker);
            base.OnPaint(e);
        }

        private void Advance()
        {
            Require(time.Elapsed < TimeSpan.FromSeconds(16),
                $"Qualification timed out at step {phase}, frames {frames.Count}, diagnostics {ExperimentalRenderingDiagnostics}, image 0x{CenterPixel(picture):X8}.");
            if (ExperimentalRenderingDiagnostics is { FailureReason: not RenderingFailureReason.None } failure)
                throw new InvalidOperationException($"Graphite activation failed: {failure}");
            if (frames.Count <= previousFrame || !OwnsScreenPoint(PointToScreen(new(8, 8)))) return;

            switch (phase) {
                case 0:
                    if (!MarkerVisible(firstColor)) return;
                    Require(ExperimentalRenderingDiagnostics is {
                        RequestedEngine: GpuRenderingEngine.Graphite, ActiveEngine: GpuRenderingEngine.Graphite,
                        RequestedTechnology: GpuTechnology.Vulkan, ActiveTechnology: GpuTechnology.Vulkan
                    }, "The window did not activate Graphite Vulkan.");
                    Device = RenderingDiagnostics.DeviceName;
                    if (!OwnsScreenPoint(Center(picture)) || CenterPixel(picture) != ColorValue(imageColor)) return;
                    if (ReadPixel(panel.PointToScreen(new(panel.ScaledWidth - 6, 12))) != ColorValue(panel.BackColor)) return;
                    originalLabel = LabelPixels();
                    scrollStart = collection.RealizedRange.StartIndex;
                    Require(collection.RealizedRange.Count > 0 && collection.RealizedRange.Count < entries.Count,
                        "The CollectionView did not realize a bounded viewport.");
                    checks.Add("Stock Form, Panel, Label, PictureBox and bounded CollectionView rendered.");
                    Click(button);
                    Click(text);
                    SendMessage(Hwnd, 0x0102, 'G', 1); // WM_CHAR
                    collection.ScrollToItem(80);
                    animationStart = animation.Left;
                    previousFrame = frames.Count;
                    phase++;
                    break;
                case 1:
                    if (!MarkerVisible(secondColor)) return;
                    Require(clicks == 1 && text.Focused && text.Text == "G", "Native input did not invoke the button and focus/edit the TextBox.");
                    Require(entries[0] == "Updated after click" && LabelPixels() != originalLabel, "Updated content did not present.");
                    Require(collection.RealizedRange.StartIndex > scrollStart, "The canonical CollectionView scroll did not move the realized range.");
                    checks.Add("Native click, focus, text entry, content invalidation and CollectionView scrolling presented.");
                    animation.Left += 10;
                    previousFrame = frames.Count;
                    phase++;
                    break;
                case 2:
                    if (CenterPixel(animation) != ColorValue(secondColor)) return;
                    if (animation.Left < animationStart + 30) {
                        animation.Left += 10;
                        previousFrame = frames.Count;
                        return;
                    }
                    checks.Add("Three animation steps invalidated and presented at new positions.");
                    beforeResize = frames[^1];
                    ClientSize = new(560, 410);
                    previousFrame = frames.Count;
                    phase++;
                    break;
                case 3:
                    if (frames[^1].Generation <= beforeResize.Generation || !MarkerVisible(secondColor)) return;
                    Require(frames[^1].Width != beforeResize.Width && frames[^1].Height != beforeResize.Height,
                        "Graphite did not present at the resized client extent.");
                    checks.Add("Actual native client resize recreated the swapchain.");
                    beforeResize = frames[^1];
                    int dpi = beforeResize.Scale == 1.5 ? 192 : 144;
                    expectedDpi = dpi / 96.0;
                    ApplyDpi(dpi);
                    previousFrame = frames.Count;
                    phase++;
                    break;
                case 4:
                    if (frames[^1].Generation <= beforeResize.Generation || !MarkerVisible(secondColor)) return;
                    Require(frames[^1].Scale == expectedDpi, "The synthetic DPI scale was not applied.");
                    if (!OwnsScreenPoint(Center(picture)) || CenterPixel(picture) != ColorValue(imageColor)) return;
                    Require(frames.All(f => f.ValidationErrors == 0), "Vulkan synchronization validation reported an error.");
                    checks.Add("Native synthetic DPI transition presented the correct marker and PictureBox colors.");
                    Passed = true;
                    Close();
                    break;
            }
        }

        private void Click(Control control)
        {
            var point = Center(control);
            Require(ScreenToClient(Hwnd, ref point), "Could not convert the input point.");
            int packed = (point.Y << 16) | (point.X & 0xffff);
            SendMessage(Hwnd, 0x0200, 0, packed); // WM_MOUSEMOVE
            SendMessage(Hwnd, 0x0201, 1, packed); // WM_LBUTTONDOWN
            SendMessage(Hwnd, 0x0202, 0, packed); // WM_LBUTTONUP
        }

        private unsafe void ApplyDpi(int dpi)
        {
            Require(GetWindowRect(Hwnd, out var bounds), "Could not read the native window rectangle.");
            SendMessage(Hwnd, 0x02E0, (dpi << 16) | dpi, (nint)(&bounds)); // WM_DPICHANGED
        }

        private bool MarkerVisible(SKColor color)
        {
            DwmFlush();
            var point = PointToScreen(new(8, 8));
            return ReadPixel(point) == ColorValue(color);
        }

        private unsafe ulong LabelPixels()
        {
            // One composed desktop copy avoids synchronizing the compositor for every pixel.
            Point origin = label.PointToScreen(Point.Empty);
            int width = label.ScaledWidth;
            int height = label.ScaledHeight;
            var bitmapInfo = new BitmapInfo {
                Size = 40, Width = width, Height = -height, Planes = 1, Bits = 32
            };
            nint screen = GetDC(0);
            nint buffer = CreateCompatibleDC(screen);
            nint bitmap = CreateDIBSection(buffer, ref bitmapInfo, 0, out var bits, 0, 0);
            nint previous = 0;
            try {
                Require(screen != 0 && buffer != 0 && bitmap != 0 && bits != 0, "Could not capture the composed Label region.");
                previous = SelectObject(buffer, bitmap);
                Require(previous != 0 && previous != -1
                    && BitBlt(buffer, 0, 0, width, height, screen, origin.X, origin.Y, 0x00CC0020),
                    "Could not copy the composed Label region.");
                ulong hash = 14695981039346656037;
                foreach (uint pixel in new ReadOnlySpan<uint>((void*)bits, width * height))
                    hash = unchecked((hash ^ (pixel & 0x00ffffff)) * 1099511628211);
                return hash;
            }
            finally {
                if (previous != 0 && previous != -1) SelectObject(buffer, previous);
                if (bitmap != 0) DeleteObject(bitmap);
                if (buffer != 0) DeleteDC(buffer);
                if (screen != 0) ReleaseDC(0, screen);
            }
        }

        private static Point Center(Control control) =>
            control.PointToScreen(new(control.ScaledWidth / 2, control.ScaledHeight / 2));
        private static uint CenterPixel(Control control) => ReadPixel(Center(control));
        private bool OwnsScreenPoint(Point point) => GetAncestor(WindowFromPoint(point), 2) == Hwnd;
        private static uint ColorValue(SKColor color) => (uint)(color.Red | color.Green << 8 | color.Blue << 16);

        private static uint ReadPixel(Point point)
        {
            nint dc = GetDC(0);
            try { return GetPixel(dc, point.X, point.Y); }
            finally { ReleaseDC(0, dc); }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) { timer.Dispose(); marker.Dispose(); image.Dispose(); }
        }
    }

    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint window, nint after,
        int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern bool ScreenToClient(nint window, ref Point point);
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint window, uint flags);
    [DllImport("user32.dll")] private static extern nint SendMessage(nint window, uint message, nint wParam, nint lParam);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint window, out WindowsGraphiteTarget.NativeRect bounds);
    [DllImport("user32.dll")] private static extern nint GetDC(nint window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint window, nint dc);
    [DllImport("gdi32.dll")] private static extern uint GetPixel(nint dc, int x, int y);
    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        internal uint Size;
        internal int Width, Height;
        internal ushort Planes, Bits;
        internal uint Compression, ImageSize;
        internal int PixelsPerMeterX, PixelsPerMeterY;
        internal uint ColorsUsed, ImportantColors;
    }
    [DllImport("gdi32.dll")] private static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] private static extern nint CreateDIBSection(nint dc, ref BitmapInfo info, uint colors,
        out nint bits, nint section, uint offset);
    [DllImport("gdi32.dll")] private static extern nint SelectObject(nint dc, nint value);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint value);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] private static extern bool BitBlt(nint target, int x, int y, int width, int height,
        nint source, int sourceX, int sourceY, uint operation);
    [DllImport("dwmapi.dll")] private static extern int DwmFlush();
}
