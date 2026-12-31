using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using ControlGallery.Panels;
using ModernFormsNext;
using ModernFormsNext.Renderers;
using ModernFormsNext.WindowKit.Threading;

internal static class CurveEditorScenario
{
    internal static int Run()
    {
        using var form = new Form { Text = "Gallery curve editor", ClientSize = new(340, 280), UseSystemDecorations = true };
        var panel = form.Controls.Add(new CurveEditorPanel { Dock = DockStyle.Fill });
        var editor = panel.Editor;
        Exception? failure = null;
        form.Shown += (_, _) => Dispatcher.UIThread.Post(async () =>
        {
            try
            {
                var hwnd = form.PlatformHandle.Handle;
                Check(GetWindowThreadProcessId(hwnd, out uint pid) != 0 && pid == Environment.ProcessId, "Foreign window");
                Check(SystemParametersInfo(0x30, 0, out var work, 0), "Missing work area");
                Check(SetWindowPos(hwnd, -1, work.Left + 8, work.Top + 8,
                    Math.Min(730, work.Right - work.Left - 16), Math.Min(560, work.Bottom - work.Top - 16), 0x0040), "Cannot expose window");
                int edits = 0, downs = 0;
                var counter = new CountingRenderer(RenderManager.GetRenderer<Renderer>(editor)!);
                RenderManager.SetRenderer<CurveEditor>(counter);
                editor.MouseDown += (_, _) => downs++;
                editor.CurveChanged += (_, _) => edits++;
                foreach (int dpi in new[] { 96, 216 })
                {
                    ApplyScale(hwnd, dpi);
                    int before = counter.Paints;
                    editor.Invalidate();
                    Check(editor.DeviceDpi == dpi && RedrawWindow(hwnd, 0, 0, 0x0101) && counter.Paints > before, "Gallery DPI or paint failed");
                    var center = editor.PointToScreen(new Point(editor.LogicalToDeviceUnits(138), editor.LogicalToDeviceUnits(84)));
                    var above = new Point(center.X, center.Y - editor.LogicalToDeviceUnits(28));
                    Check(editor.AccessibilityObject.HitTest(center.X, center.Y)?.AutomationId == "curve.point.3", "Unexpected point owner");
                    int presses = downs, previous = edits;
                    Pointer(hwnd, work, center, 0x201, 1);
                    Check(downs == presses + 1 && editor.Selected && editor.Capture, "Pointer route or focus failed");
                    Pointer(hwnd, work, above, 0x200, 1);
                    Key(hwnd, 0x1B);
                    Check(!editor.Capture && editor.Evaluate(.5) == .5 && edits == previous, "Escape did not cancel");
                    Pointer(hwnd, work, above, 0x202, 0);
                    Pointer(hwnd, work, center, 0x201, 1);
                    Pointer(hwnd, work, above, 0x200, 1);
                    Pointer(hwnd, work, above, 0x202, 0);
                    Check(!editor.Capture && Math.Abs(editor.Evaluate(.5) - .7) < 1e-9 && edits == previous + 1,
                        "Native drag did not commit one snapped change");
                    Key(hwnd, 0x28);
                    Check(Math.Abs(editor.Evaluate(.5) - .65) < 1e-9 && edits == previous + 2, "Keyboard nudge failed");
                    editor.Curve = editor.Curve.Move(3, .5, .5);
                    Console.WriteLine($"CurveEditor Gallery native paint, hit, capture, Escape, drag and keyboard passed at {dpi} DPI");
                }
                await ExternalClient(hwnd);
                Check(editor.Evaluate(.5) == .75 && edits == 7, "UIA edit did not reach the model exactly once");
                Console.WriteLine("CURVE_EDITOR:96:216:UIA:PASS");
            }
            catch (Exception ex) { failure = ex; }
            finally { Dispatcher.UIThread.Post(Application.Exit); }
        });
        Application.Run(form);
        if (failure == null) return 0;
        Console.Error.WriteLine(failure);
        return 1;
    }

    private sealed class CountingRenderer(Renderer inner) : Renderer<CurveEditor>
    {
        internal int Paints { get; private set; }
        protected override void Render(CurveEditor control, PaintEventArgs e)
        {
            inner.Render(control, e);
            Paints++;
        }
    }

    private static async Task ExternalClient(nint hwnd)
    {
        const string name = "ModernFormsNext.WindowKit.Backend.Windows.Tests.UiAutomationClient";
        var bin = new DirectoryInfo(AppContext.BaseDirectory);
        string client = System.IO.Path.Combine(bin.Parent!.Parent!.Parent!.Parent!.FullName, name, "bin", bin.Parent.Name, bin.Name, name + ".dll");
        var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true };
        start.ArgumentList.Add(client);
        start.ArgumentList.Add("--curve-editor");
        start.ArgumentList.Add(hwnd.ToString());
        using var process = Process.Start(start) ?? throw new InvalidOperationException("UIA client did not start");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        try { await process.WaitForExitAsync(timeout.Token); }
        finally { if (!process.HasExited) process.Kill(entireProcessTree: true); }
        Check(process.ExitCode == 0, $"UIA client failed with {process.ExitCode}");
    }

    private static unsafe void ApplyScale(nint hwnd, int dpi)
    {
        Check(GetWindowRect(hwnd, out var rectangle), "Missing window bounds");
        SendMessage(hwnd, 0x02E0, (dpi << 16) | dpi, (nint)(&rectangle));
    }

    private static void Key(nint hwnd, int key)
    {
        SendMessage(hwnd, 0x100, key, 1);
        SendMessage(hwnd, 0x101, key, unchecked((nint)0xC0000001));
    }

    private static void Pointer(nint hwnd, Rect work, Point screen, uint message, int buttons)
    {
        Check(work.Inside(screen) && WindowFromPoint(screen) == hwnd, "Target outside work area or obscured");
        Check(ScreenToClient(hwnd, ref screen) && GetClientRect(hwnd, out var client) && client.Inside(screen),
            "Target outside safe client area");
        SendMessage(hwnd, message, buttons, (screen.Y << 16) | (screen.X & 0xffff));
    }

    private static void Check(bool ok, string operation) { if (!ok) throw new InvalidOperationException(operation); }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        internal int Left, Top, Right, Bottom;
        internal readonly bool Inside(Point p) => p.X > Left + 8 && p.Y > Top + 8 && p.X < Right - 8 && p.Y < Bottom - 8;
    }

    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("user32.dll")] private static extern bool SystemParametersInfo(uint action, uint param, out Rect work, uint flags);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll")] private static extern bool RedrawWindow(nint hwnd, nint rect, nint region, uint flags);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint hwnd, out Rect bounds);
    [DllImport("user32.dll")] private static extern bool GetClientRect(nint hwnd, out Rect bounds);
    [DllImport("user32.dll")] private static extern bool ScreenToClient(nint hwnd, ref Point point);
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")] private static extern nint SendMessage(nint hwnd, uint msg, nint wParam, nint lParam);
}
