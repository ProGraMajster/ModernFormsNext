using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.Json;
using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit.Backend.Windows;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;

namespace ModernFormsNext.GpuQualification;

internal static partial class Program
{
    private static int ProbeComposition(Stream output, JsonSerializerOptions json, bool intel)
    {
        var first = new Direct3D12Qualification(true, FaultPoint.None, false, intel);
        var second = new Direct3D12Qualification(true, FaultPoint.None, false, intel);
        var checks = new List<string>();
        string? failure = null;
        uint initialDpi = 0, peerDpi = 0;
        try {
            using var primary = Create("Direct3D 12 composition", new Point(45, 70), first);
            using var peer = Create("Direct3D 12 peer", new Point(560, 70), second);
            var native = primary.Controls.Add(new NativeViewHost {
                Bounds = new(65, 65, 105, 45), PeerFactory = new WhitePeer()
            });
            using var popup = new PopupWindow(primary) { Size = new(95, 55) };
            popup.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = new SKColor(44, 104, 237) });
            using var timer = new Timer { Interval = 60 };
            var clock = Stopwatch.StartNew();
            int phase = 0, beforeClose = 0;
            primary.Shown += (_, _) => { peer.Show(); timer.Start(); };
            timer.Tick += (_, _) => {
                try {
                    Require(clock.Elapsed < TimeSpan.FromSeconds(10), $"The composition test timed out in phase {phase}.");
                    if (first.Frames.Count == 0 || second.Frames.Count == 0) return;
                    var point = native.PointToScreen(new(24, 21));
                    switch (phase) {
                        case 0:
                            if (PixelAt(point) != 0x00FFFFFF) return;
                            initialDpi = GetDpiForWindow(primary.PlatformHandle.Handle);
                            peerDpi = GetDpiForWindow(peer.PlatformHandle.Handle);
                            checks.Add("Both Direct3D forms presented and the NativeViewHost composed above the parent drawable.");
                            popup.Show(native.PointToScreen(new(7, 5)));
                            break;
                        case 1:
                            if (PixelAt(point) != 0x00ED682C) return;
                            checks.Add("The framework popup covered the native peer at the sampled screen position.");
                            popup.Close();
                            primary.ClientSize = new(485, 338);
                            peer.ClientSize = new(469, 311);
                            break;
                        case 2:
                            if (first.Frames[^1].Generation < 2 || second.Frames[^1].Generation < 2 ||
                                PixelAt(point) != 0x00FFFFFF) return;
                            checks.Add("Both forms presented successor buffers and the native peer was visible again.");
                            beforeClose = first.Frames.Count;
                            peer.Close();
                            primary.Invalidate();
                            break;
                        case 3:
                            if (first.Frames.Count <= beforeClose) return;
                            Require(second.RetiredSessions == 1, "The peer did not retire independently.");
                            checks.Add("The primary Direct3D renderer presented after closing the peer.");
                            timer.Stop();
                            primary.Close();
                            break;
                    }
                    phase++;
                }
                catch (Exception error) {
                    failure = error.ToString();
                    timer.Stop();
                    peer.Close();
                    primary.Close();
                }
            };
            Application.Run(primary);
            Require(phase == 4 && first.RetiredSessions == 1 && second.RetiredSessions == 1 &&
                first.DebugErrors + second.DebugErrors == 0 && first.RetainedSessions + second.RetainedSessions == 0,
                failure ?? "The composition test did not retire both sessions cleanly.");
            VerifyLoadedNative();
        }
        catch (Exception error) {
            failure = error.ToString();
            Console.Error.WriteLine(error);
        }
        JsonSerializer.Serialize(output, new {
            Passed = failure is null, Failure = failure, Adapter = first.DeviceName, InitialDpi = initialDpi, PeerDpi = peerDpi,
            Checks = checks, Primary = first, Peer = second, PrimaryFrames = first.Frames, PeerFrames = second.Frames,
            RetiredSessions = first.RetiredSessions + second.RetiredSessions,
            DebugMessages = first.DebugMessages.Concat(second.DebugMessages).ToArray()
        }, json);
        return failure is null ? 0 : 1;

        static Form Create(string title, Point location, Direct3D12Qualification state)
        {
            var selection = new ExperimentalGpuSelection(GpuRenderingEngine.Ganesh, GpuTechnology.Direct3D12,
                window => Direct3D12Target.CreateProvider(window, state));
            var form = new Form(new GpuRenderingBackend(new RenderingSelection(RenderingMode.Hardware,
                FallbackPolicy: RenderingFallbackPolicy.Disabled), selection)) {
                Text = title, Location = location, ClientSize = new(450, 300),
                StartPosition = FormStartPosition.Manual, UseSystemDecorations = true
            };
            form.Controls.Add(new Panel { Bounds = new(25, 30, 240, 150), BackColor = new SKColor(160, 45, 95) });
            return form;
        }
    }

    private sealed class WhitePeer : INativeViewFactory
    {
        public INativeViewPeer CreatePeer(INativeViewSite site)
        {
            var windows = (WindowsNativeViewSite)site;
            // STATIC with SS_WHITERECT provides a stable composed pixel for the overlap check.
            nint handle = CreateWindowEx(0, "STATIC", "", 0x50000006, 0, 0, 1, 1, windows.ParentWindow, 0, 0, 0);
            if (handle == 0) throw new System.ComponentModel.Win32Exception();
            return new WindowsHwndViewPeer(windows, handle, ownsWindow: true);
        }
    }

    private static uint PixelAt(Point point)
    {
        DwmFlush();
        nint dc = GetDC(0);
        try { return GetPixel(dc, point.X, point.Y); }
        finally { ReleaseDC(0, dc); }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateWindowEx(uint exStyle, string type, string title, uint style, int x, int y, int width, int height,
        nint parent, nint menu, nint instance, nint parameter);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern nint GetDC(nint hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint hwnd, nint dc);
    [DllImport("gdi32.dll")] private static extern uint GetPixel(nint dc, int x, int y);
    [DllImport("dwmapi.dll")] private static extern int DwmFlush();
}
