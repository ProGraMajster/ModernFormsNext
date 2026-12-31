using System.Drawing;
using System.Runtime.InteropServices;
using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;

internal static class KnobScenario
{
    internal static void Run(int dpi)
    {
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);
        uint thread = GetCurrentThreadId();
        string checkpoint = "Creating gallery";
        // The parent enforces a 45-second process deadline. Sample native UI
        // state independently if a synchronous message stops returning.
        using var watchdog = new System.Threading.Timer(_ =>
        {
            var info = new GuiThreadInfo { Size = Marshal.SizeOf<GuiThreadInfo>() };
            bool known = GetGUIThreadInfo(thread, ref info);
            Console.Error.WriteLine($"Watchdog: {Volatile.Read(ref checkpoint)}; GUI state={known}, " +
                $"move/size={(info.Flags & 2) != 0}, capture={info.Capture != 0}, focus={info.Focus != 0}");
        }, null, 30000, Timeout.Infinite);
        void Trace(string stage)
        {
            Volatile.Write(ref checkpoint, stage);
            Console.Error.WriteLine(stage);
        }

        Trace("Creating gallery");
        using var form = new ControlGallery.MainForm {
            UseSystemDecorations = true, StartPosition = FormStartPosition.Manual,
            ClientSize = new(532 * dpi / 96, 288 * dpi / 96)
        };
        var tree = form.Controls.OfType<TreeView>().Single();
        tree.Width = 136;
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            try
            {
                var hwnd = form.PlatformHandle.Handle;
                Trace("Selecting knobs");
                tree.SelectedItem = tree.Items.Single(item => item.Text == "Knob");
                var panel = form.Controls.OfType<ControlGallery.Panels.KnobPanel>().Single();
                if (!SystemParametersInfoW(0x30, 0, out var work, 0) || !GetWindowRect(hwnd, out var window))
                    throw new InvalidOperationException("Cannot measure the native work area.");
                // WM_DPICHANGED preserves this physical rectangle. A hosted desktop
                // can clamp its width well below the requested 1197 device pixels.
                Trace($"Applying {dpi} DPI, work={work.Bounds}, window={window.Bounds}");
                if (!SetWindowPos(hwnd, 0, work.Left, work.Top, Math.Min(work.Bounds.Width, window.Bounds.Width),
                    Math.Min(work.Bounds.Height, window.Bounds.Height), 0x14))
                    throw new InvalidOperationException("Cannot fit gallery in the work area.");
                DpiChangedScenario.ApplyDpi(hwnd, dpi);
                if (!GetClientRect(hwnd, out var client)) throw new InvalidOperationException("Cannot measure client.");
                var knobs = panel.Controls.OfType<Knob>().ToArray();
                var dial = knobs.Single(k => k.KnobStyle == KnobStyle.Dial);
                Point Map(Knob target, int y, out Point screen)
                {
                    screen = target.PointToScreen(new Point(target.LogicalToDeviceUnits(129), target.LogicalToDeviceUnits(y)));
                    var point = screen;
                    if (!ScreenToClient(hwnd, ref point)) throw new InvalidOperationException("Client mapping failed.");
                    return point;
                }
                var original = Map(dial, 71, out var originalScreen);
                Trace($"Client={client.Bounds}, scaled={form.ScaledSize}, original Dial={original}, screen={originalScreen}");
                // Form.HandleMouseDown interprets points beyond the right edge
                // as a resize. DefWindowProc then waits for a real button release.
                // Preserve the two 144-unit knobs and narrow only the navigation.
                tree.Width = Math.Clamp(form.ClientSize.Width - 380, 1, 136);
                var safe = Rectangle.Inflate(client.Bounds, -5, -5);
                string owner = "none";
                foreach (var target in knobs)
                {
                    target.MouseDown += (_, e) => {
                        owner = target.KnobStyle.ToString();
                        Trace($"MouseDown owner={owner}, local={e.Location}");
                    };
                    target.GotFocus += (_, _) => Trace($"Focus entered {target.KnobStyle}");
                    target.LostFocus += (_, _) => Trace($"Focus left {target.KnobStyle}");
                }
                foreach (var style in new[] { KnobStyle.Arc, KnobStyle.Dial })
                {
                    var knob = knobs.Single(k => k.KnobStyle == style);
                    if (knob.DeviceDpi != dpi) throw new InvalidOperationException("Unexpected gallery DPI.");
                    int commits = 0;
                    knob.ValueCommitted += (_, _) => commits++;
                    void Stage(string phase) => Trace($"{style} {phase}, selected={knob.Focused}, capture={knob.Capture}, " +
                        $"native focus={GetFocus() == hwnd}, native capture={GetCapture() == hwnd}, value={knob.Value}, commits={commits}");
                    void Mouse(string name, uint message, int buttons, int y)
                    {
                        var point = Map(knob, y, out var screen);
                        bool hit = ReferenceEquals(panel.AccessibilityObject.HitTest(screen.X, screen.Y), knob.AccessibilityObject);
                        Stage($"before {name} client={point}, screen={screen}, semantic hit={hit}");
                        if (!safe.Contains(point) || !work.Bounds.Contains(screen) ||
                            point.X >= form.ScaledSize.Width - 4 || point.Y >= form.ScaledSize.Height - 4)
                            throw new InvalidOperationException("Native pointer outside the usable gallery client.");
                        SendMessage(hwnd, message, buttons, (point.Y << 16) | (point.X & 65535));
                        Stage($"after {name}");
                    }
                    owner = "none";
                    Mouse("down", 0x201, 1, 71);
                    if (owner != style.ToString() || !knob.Focused || !knob.Capture || knob.Value != 59)
                        throw new InvalidOperationException("Unexpected press owner, focus, capture or initial value.");
                    Mouse("move", 0x200, 1, 73);
                    Mouse("up", 0x202, 0, 73);
                    if (knob.Capture || commits != 1 || Math.Abs(knob.Value - 61) > .65m)
                        throw new InvalidOperationException($"Native {style} drag at {dpi} DPI produced {knob.Value} and {commits} commits.");
                    Stage("before Home down");
                    SendMessage(hwnd, 0x100, (int)Keys.Home, 1);
                    Stage("after Home down, before Home up");
                    SendMessage(hwnd, 0x101, (int)Keys.Home, unchecked((nint)0xC0000001));
                    Stage("after Home up");
                    if (knob.Value != 0 || commits != 2) throw new InvalidOperationException("Native Home failed.");
                    Stage("before ReadOnly");
                    knob.ReadOnly = style == KnobStyle.Dial;
                    Stage($"after ReadOnly={knob.ReadOnly}");
                }
                Trace("Ready for UI Automation");
                Console.WriteLine($"HWND:{hwnd.ToInt64()}");
            }
            catch (Exception ex)
            {
                // Avoid source paths and user data in the process diagnostics.
                Trace($"Failure {ex.GetType().Name} at {checkpoint}: {new System.Diagnostics.StackTrace(ex, false)}");
                Environment.ExitCode = 1;
                Trace("Closing failed gallery");
                form.Close();
                Trace("Closed failed gallery");
            }
        });
        Application.Run(form);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
        public readonly Rectangle Bounds => Rectangle.FromLTRB(Left, Top, Right, Bottom);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GuiThreadInfo
    {
        public int Size, Flags;
        public nint Active, Focus, Capture, MenuOwner, MoveSize, Caret;
        public Rect CaretBounds;
    }

    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] private static extern bool GetGUIThreadInfo(uint id, ref GuiThreadInfo info);
    [DllImport("user32.dll")] private static extern nint GetFocus();
    [DllImport("user32.dll")] private static extern nint GetCapture();
    [DllImport("user32.dll")] private static extern bool GetClientRect(nint hwnd, out Rect rect);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint hwnd, out Rect rect);
    [DllImport("user32.dll")] private static extern bool SystemParametersInfoW(uint action, uint param, out Rect rect, uint flags);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern nint SendMessage(nint hwnd, uint message, nint wParam, nint lParam);
    [DllImport("user32.dll")] private static extern bool ScreenToClient(nint hwnd, ref Point point);
}
