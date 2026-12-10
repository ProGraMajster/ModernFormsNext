using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;

namespace ModernFormsNext.GpuQualification;

internal readonly record struct FrameworkFrameObservation(long Generation, int Width, int Height,
    double Scale, int ValidationErrors = 0);

internal sealed class FrameworkQualificationForm : Form
{
    private static readonly SKColor firstColor = new(238, 70, 32);
    private static readonly SKColor secondColor = new(38, 208, 120);
    private static readonly SKColor imageColor = new(44, 104, 237);
    private readonly SKBitmap image = new(32, 32);
    private readonly SKPaint marker = new();
    private readonly Timer timer = new() { Interval = 90 };
    private readonly Stopwatch time = new();
    private readonly List<FrameworkFrameObservation> frames;
    private readonly List<string> checks = [];
    private readonly GpuRenderingEngine engine;
    private readonly GpuTechnology technology;
    private readonly bool exerciseLifecycle;
    private readonly Action<FrameworkQualificationForm>? injectFault;
    private SKColor preFallbackMarker;
    private int framesWhileSuspended;
    private readonly bool expectInitialFallback;
    private readonly bool closeWhilePainting;
    private readonly bool rejectFallback;
    private readonly int resizePasses;
    private int completedResizes, framesBeforeFault;
    private bool closeOnPaint, resizeOnPaint;
    private readonly List<string> transitionFailures = [];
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
    private NativeRect extentBeforeZero;
    private FrameworkFrameObservation beforeResize;
    private ulong originalLabel, labelBeforeMove;
    private Point labelOldCorner;
    private SKBitmap? labelBackingBeforeMove;
    private SKColor markerColor = firstColor;

    internal bool Passed { get; private set; }
    internal bool ClosedNormally { get; private set; }
    internal Exception? Failure { get; private set; }
    internal string? Device { get; private set; }
    internal IReadOnlyList<string> Checks => checks;
    internal IReadOnlyList<string> TransitionFailures => transitionFailures;
    private nint Hwnd => PlatformHandle.Handle;

    internal FrameworkQualificationForm(IRenderingBackend backend, List<FrameworkFrameObservation> frames,
        GpuRenderingEngine engine, GpuTechnology technology, bool exerciseLifecycle = false,
        Action<FrameworkQualificationForm>? injectFault = null, bool expectInitialFallback = false,
        bool closeWhilePainting = false, bool rejectFallback = false, int resizePasses = 1)
        : base(backend)
    {
        this.frames = frames;
        this.engine = engine;
        this.technology = technology;
        this.exerciseLifecycle = exerciseLifecycle;
        this.injectFault = injectFault;
        this.expectInitialFallback = expectInitialFallback;
        this.closeWhilePainting = closeWhilePainting;
        this.rejectFallback = rejectFallback;
        this.resizePasses = resizePasses;
        Text = $"ModernFormsNext {engine} {technology} qualification";
        UseSystemDecorations = true;
        ClientSize = new(500, 368);
        StartPosition = FormStartPosition.Manual;
        Location = new(90, 90);
        image.Erase(imageColor);
        panel = Controls.Add(new Panel { Bounds = new(24, 24, 396, 98), BackColor = new(42, 48, 64) });
        button = panel.Controls.Add(new Button { Bounds = new(8, 8, 115, 32), Text = "Update" });
        label = panel.Controls.Add(new Label {
            Bounds = new(8, 52, 200, 30), Text = "Ready", ForeColor = SKColors.White,
            BackColor = new(65, 49, 89)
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
        if (resizeOnPaint) {
            resizeOnPaint = false;
            ClientSize = new(560, 410);
        }
        if (!closeOnPaint) return;
        closeOnPaint = false;
        checks.Add("Closed the native Form while its GPU frame lease was still active.");
        Complete();
    }

    private void Advance()
    {
        Require(time.Elapsed < TimeSpan.FromSeconds(16),
            $"Qualification timed out at step {phase}, frames {frames.Count}, diagnostics {ExperimentalRenderingDiagnostics}, image 0x{CenterPixel(picture):X8}.");
        if (expectInitialFallback || phase == 9) {
            ObserveSoftwareFallback();
            return;
        }

        if (ExperimentalRenderingDiagnostics is { FailureReason: not RenderingFailureReason.None } failure)
            throw new InvalidOperationException($"Experimental rendering failed: {failure}");

        if (phase == 11) {
            Require(frames.Count == framesWhileSuspended && GetClientRect(Hwnd, out var zero) &&
                (zero.Right == 0 || zero.Bottom == 0), "A frame was presented at zero native client extent.");
            Require(SetWindowPos(Hwnd, 0, 0, 0, extentBeforeZero.Right - extentBeforeZero.Left,
                extentBeforeZero.Bottom - extentBeforeZero.Top, 0x0016), "Could not restore the native client extent.");
            markerColor = firstColor;
            Invalidate();
            phase = 12;
            return;
        }
        if (phase is 5 or 7) {
            Require(frames.Count == framesWhileSuspended, "A GPU frame was presented while the window was suspended.");
            if (phase == 5) {
                Require(IsIconic(Hwnd), "The native Form did not minimize.");
                ShowWindow(Hwnd, 9); // SW_RESTORE
            } else {
                Require(!IsWindowVisible(Hwnd), "The native Form did not hide.");
                ShowWindow(Hwnd, 4); // SW_SHOWNOACTIVATE
            }
            markerColor = phase == 5 ? firstColor : secondColor;
            Invalidate();
            phase++;
            return;
        }
        if (frames.Count <= previousFrame || !OwnsScreenPoint(PointToScreen(new(8, 8)))) return;

        switch (phase) {
            case 0:
                if (!MarkerVisible(firstColor)) return;
                Require(ExperimentalRenderingDiagnostics is {
                    RequestedEngine: var requestedEngine, ActiveEngine: var activeEngine,
                    RequestedTechnology: var requestedTechnology, ActiveTechnology: var activeTechnology
                } && requestedEngine == engine && activeEngine == engine &&
                requestedTechnology == technology && activeTechnology == technology,
                "The window did not activate the requested experimental renderer.");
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
                labelBeforeMove = LabelPixels();
                labelOldCorner = label.PointToScreen(new(2, 2));
                labelBackingBeforeMove = label.GetBackBuffer();
                label.Left += 74;
                Require(!label.NeedsPaint, "A position-only stock Label move marked its pixels dirty.");
                previousFrame = frames.Count;
                phase = 13;
                break;
            case 13:
                DwmFlush();
                if (ReadPixel(labelOldCorner) != ColorValue(panel.BackColor) || LabelPixels() != labelBeforeMove) return;
                Require(ReferenceEquals(labelBackingBeforeMove, label.GetBackBuffer()),
                    "A position-only move replaced the Label bitmap.");
                checks.Add("The stock Label reused its bitmap, preserved its presented pixels and erased the vacated region.");
                animation.Left += 10;
                previousFrame = frames.Count;
                phase = 2;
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
                if (resizePasses > 1) {
                    resizeOnPaint = true;
                    Invalidate();
                } else {
                    ClientSize = new(560, 410);
                }
                previousFrame = frames.Count;
                phase++;
                break;
            case 3:
                if (frames[^1].Generation <= beforeResize.Generation || !MarkerVisible(secondColor)) return;
                Require(frames[^1].Width != beforeResize.Width && frames[^1].Height != beforeResize.Height,
                    "The GPU target did not present at the resized client extent.");
                if (++completedResizes < resizePasses) {
                    beforeResize = frames[^1];
                    ClientSize = new(560 + completedResizes * 10, 410 + completedResizes * 6);
                    previousFrame = frames.Count;
                    return;
                }
                checks.Add($"Actual native client resize recreated the swapchain {completedResizes} time(s).");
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
                Require(frames.All(f => f.ValidationErrors == 0), "Native GPU validation reported an error.");
                checks.Add("Native synthetic DPI transition presented the correct marker and PictureBox colors.");
                if (!exerciseLifecycle) {
                    Complete();
                    break;
                }
                framesWhileSuspended = previousFrame = frames.Count;
                ShowWindow(Hwnd, 6); // SW_MINIMIZE
                phase = 5;
                break;
            case 6:
                if (!MarkerVisible(firstColor) || CenterPixel(picture) != ColorValue(imageColor)) return;
                checks.Add("Native minimize and restore suspended presentation and replayed the visible UI.");
                framesWhileSuspended = previousFrame = frames.Count;
                ShowWindow(Hwnd, 0); // SW_HIDE
                phase = 7;
                break;
            case 8:
                if (!MarkerVisible(secondColor) || CenterPixel(picture) != ColorValue(imageColor)) return;
                checks.Add("Native hide and show suspended presentation and replayed the visible UI.");
                if (resizePasses > 1) {
                    Require(GetWindowRect(Hwnd, out extentBeforeZero), "Could not read the normal native extent.");
                    framesWhileSuspended = previousFrame = frames.Count;
                    phase = 11;
                    Require(SetWindowPos(Hwnd, 0, 0, 0, 0, 0, 0x0016), "Could not request an empty native drawable.");
                    break;
                }
                FinishLifecycle();
                break;
            case 12:
                if (!MarkerVisible(firstColor) || CenterPixel(picture) != ColorValue(imageColor)) return;
                checks.Add("A zero-sized native client did not present and the restored client replayed visible pixels.");
                FinishLifecycle();
                break;
        }
    }

    private void FinishLifecycle()
    {
        if (injectFault is null) {
            if (closeWhilePainting) {
                closeOnPaint = true;
                phase = 10;
                Invalidate();
            } else {
                Complete();
            }
            return;
        }

        preFallbackMarker = secondColor;
        markerColor = firstColor;
        phase = 9;
        framesBeforeFault = frames.Count;
        injectFault(this);
        Invalidate();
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

    private void ObserveSoftwareFallback()
    {
        if (ExperimentalRenderingDiagnostics is { FailureReason: not RenderingFailureReason.None } report &&
            report.FailureDetails is { } details && !transitionFailures.Contains(details))
            transitionFailures.Add(details);
        if (rejectFallback) {
            Require(RenderingDiagnostics.ActiveMode != RenderingMode.Software && frames.Count == framesBeforeFault,
                "The target presented after failure while Software fallback was disabled.");
            if (ExperimentalRenderingDiagnostics is not { ActiveEngine: null, ActiveTechnology: null,
                FailureReason: not RenderingFailureReason.None }) return;
            CheckRetainedState();
            checks.Add("The renderer deactivated without activating Software when fallback was disabled.");
            Complete();
            return;
        }

        if (RenderingDiagnostics.ActiveMode != RenderingMode.Software ||
            !OwnsScreenPoint(PointToScreen(new(8, 8))) || !MarkerVisible(markerColor) ||
            !OwnsScreenPoint(Center(picture)) || CenterPixel(picture) != ColorValue(imageColor)) return;
        CheckRetainedState();
        Require(ExperimentalRenderingDiagnostics is { ActiveEngine: null, ActiveTechnology: null,
            FailureReason: not RenderingFailureReason.None }, "The hardware target did not deactivate.");
        checks.Add(expectInitialFallback
            ? "Injected initialization failure selected Software and presented the same Form."
            : "Injected hardware failure switched the live Form to Software with distinct composed pixels.");
        Complete();
    }

    private void CheckRetainedState()
    {
        if (expectInitialFallback) return;
        Require(preFallbackMarker != markerColor && clicks == 1 && text.Focused && text.Text == "G" &&
            label.Text == "Updated after click" && entries[0] == "Updated after click",
            "The renderer transition did not preserve control data and framework focus.");
    }

    private void Complete()
    {
        Passed = true;
        Close();
    }
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint window, nint after,
        int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern bool ScreenToClient(nint window, ref Point point);
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint window, uint flags);
    [DllImport("user32.dll")] private static extern nint SendMessage(nint window, uint message, nint wParam, nint lParam);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint window, out NativeRect bounds);
    [DllImport("user32.dll")] private static extern bool GetClientRect(nint window, out NativeRect bounds);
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

    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint window, int command);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
}
