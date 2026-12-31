using System.Diagnostics;
using System.Runtime.InteropServices;
using ModernFormsNext;
using SkiaSharp;

internal static class WindowIconScenario
{
    internal static int Run(string mode)
    {
        using var process = Process.GetCurrentProcess();
        using var shared = new SKBitmap(32, 32);
        shared.Erase(SKColors.Red);
        using var owner = new Form { Text = "Window icon owner" };
        using var timer = new ModernFormsNext.Timer { Interval = 30 };
        Exception? failure = null;
        Form? dialog = null;
        Task<DialogResult>? completion = null;
        int completed = 0;

        // Separate show, close and sampling by message-loop turns. This also lets an
        // asynchronous backend install the icon before the modal is closed.
        owner.Shown += (_, _) => timer.Start();
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            try
            {
                if (mode == "--replace-icons")
                {
                    CheckReplacements(owner, shared);
                    Console.WriteLine("ICONS:verified");
                    owner.Close();
                    return;
                }

                if (dialog is null)
                {
                    // Five warmups followed by three independent ten-dialog intervals.
                    if (completed >= 5 && (completed - 5) % 10 == 0)
                    {
                        uint gdi = GetGuiResources(process.Handle, 0);
                        uint user = GetGuiResources(process.Handle, 1);
                        Require(gdi > 0 && user > 0, "GetGuiResources failed");
                        Console.WriteLine($"ICONS:{gdi},{user}");
                        if (completed == 35)
                        {
                            Require(shared.GetPixel(0, 0) == SKColors.Red, "Caller bitmap lost");
                            owner.Close();
                            return;
                        }
                    }

                    dialog = new Form { Text = "Icon lifetime", ClientSize = new(560, 390) };
                    if (mode == "--icons") dialog.Image = shared;
                    completion = dialog.ShowDialog(owner);
                }
                else
                {
                    nint hwnd = dialog.PlatformHandle.Handle;
                    Require(IsWindowVisible(hwnd) && GetWindow(hwnd, 4) == owner.PlatformHandle.Handle &&
                        !IsWindowEnabled(owner.PlatformHandle.Handle), "Expected an owned modal HWND");
                    if (mode == "--icons") CheckColor(Current(dialog), true);
                    dialog.Close();
                    Require(completion!.IsCompletedSuccessfully && !IsWindow(hwnd) &&
                        IsWindowEnabled(owner.PlatformHandle.Handle), "Incomplete modal teardown");
                    dialog.Dispose();
                    dialog = null;
                    completed++;
                }
                timer.Start();
            }
            catch (Exception error)
            {
                failure = error;
                dialog?.Dispose();
                owner.Close();
            }
        };
        Application.Run(owner);
        if (failure is null) return 0;
        Console.Error.WriteLine(failure);
        return 1;
    }

    private static void CheckReplacements(Form first, SKBitmap shared)
    {
        using var blue = new SKBitmap(32, 32);
        blue.Erase(SKColors.Blue);
        using var second = new Form { Image = shared };
        second.Show();
        first.Image = shared;
        CheckColor(Current(first), true);
        nint other = Current(second);
        Require(other != Current(first), "Windows must own separate icons");
        for (int i = 0; i < 8; i++)
        {
            first.Image = shared;
            CheckColor(Current(first), true);
            first.Image = blue;
            CheckColor(Current(first), false);
            first.Image = null;
            Require(Current(first) == 0, "Clear left a window icon installed");
            Require(Current(second) == other, "Sibling icon changed");
            CheckColor(other, true);
        }

        // The old icon returned by WM_SETICON can belong to a native caller.
        nint borrowed = CopyIcon(other);
        Require(borrowed != 0, "CopyIcon failed");
        try
        {
            first.Image = blue;
            SendMessage(first.PlatformHandle.Handle, 0x80, 1, borrowed);
            Require(Current(first) == borrowed, "External installation failed");
            first.Image = shared;
            CheckColor(borrowed, true);
            CheckColor(Current(first), true);
            SendMessage(second.PlatformHandle.Handle, 0x10, 0, 0);
            CheckColor(Current(first), true);
            Require(shared.GetPixel(0, 0) == SKColors.Red, "Shared source disposed");
        }
        finally { Require(DestroyIcon(borrowed), "Caller lost its icon"); }
    }

    private static nint Current(Form form) => SendMessage(form.PlatformHandle.Handle, 0x7f, 1, 0);

    // GetIconInfo makes two caller-owned copies. Inspect actual color pixels, independently
    // of handle identity or the framework's bitmap conversion, and free both copies.
    private static void CheckColor(nint icon, bool red)
    {
        Require(icon != 0, "No live installed icon");
        Require(GetIconInfo(icon, out IconInfo info), "GetIconInfo failed");
        try
        {
            using var bitmap = System.Drawing.Image.FromHbitmap(info.Color);
            var pixel = bitmap.GetPixel(bitmap.Width / 2, bitmap.Height / 2);
            Require(red ? pixel.R > 240 && pixel.B < 15 : pixel.B > 240 && pixel.R < 15,
                "Installed native icon has the wrong pixels");
        }
        finally
        {
            bool mask = info.Mask == 0 || DeleteObject(info.Mask);
            bool color = info.Color == 0 || DeleteObject(info.Color);
            Require(mask && color, "Failed to release copied icon data");
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IconInfo { public int Icon, X, Y; public nint Mask, Color; }

    [DllImport("user32.dll")] private static extern uint GetGuiResources(nint process, uint flags);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint hwnd, uint command);
    [DllImport("user32.dll")] private static extern bool IsWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")] private static extern bool IsWindowEnabled(nint hwnd);
    [DllImport("user32.dll")] private static extern nint SendMessage(nint hwnd, uint message, nint wParam, nint lParam);
    [DllImport("user32.dll")] private static extern nint CopyIcon(nint icon);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(nint icon);
    [DllImport("user32.dll")] private static extern bool GetIconInfo(nint icon, out IconInfo info);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint bitmap);
}
