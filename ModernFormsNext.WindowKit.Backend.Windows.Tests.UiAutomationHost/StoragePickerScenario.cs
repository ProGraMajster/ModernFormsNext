using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;
using IOPath = System.IO.Path;

internal static class StoragePickerScenario
{
    internal static int Run(string kind, string directory)
    {
        using var owner = new Form { Text = "Picker test owner" };
        int status = 1;
        owner.Shown += (_, _) => Dispatcher.UIThread.Post(async () => {
            try {
                foreach (var step in new[] { "pre", "active", "success", "dismiss" }) {
                    await Exercise(owner, kind, step, directory);
                    Console.WriteLine($"PICKER:{kind}:{step}:PASS");
                }
                status = 0;
            }
            catch (Exception error) { Console.Error.WriteLine(error); }
            finally { owner.Close(); }
        });
        Application.Run(owner);
        return status;
    }

    private static async Task Exercise(Form owner, string kind, string step, string directory)
    {
        using var source = new CancellationTokenSource();
        string title = $"Picker {Guid.NewGuid():N}";
        string path = kind == "folder" ? directory : IOPath.Combine(directory, kind + ".txt");
        FileSystemDialog dialog = kind switch {
            "folder" => new FolderBrowserDialog(),
            "open" => new OpenFileDialog(),
            "save" => new SaveFileDialog { FileName = path },
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        dialog.Title = title;
        dialog.InitialDirectory = directory;
        dialog.CancellationToken = source.Token;
        nint ownerHandle = owner.PlatformHandle.Handle;
        if (step == "pre") source.Cancel();
        Task<DialogResult> task = dialog switch {
            FolderBrowserDialog folder => folder.ShowDialog(owner),
            OpenFileDialog open => open.ShowDialog(owner),
            SaveFileDialog save => save.ShowDialog(owner),
            _ => throw new InvalidOperationException()
        };
        try {
            if (step == "pre") {
                Require(task.IsCanceled && Find(ownerHandle, title) == 0, "Pre-canceled picker launched.");
                await ExpectCanceled(task, source.Token);
                return;
            }
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            nint hwnd;
            while ((hwnd = Find(ownerHandle, title)) == 0 || !IsWindowEnabled(GetDlgItem(hwnd, 2))) {
                if (task.IsCompleted) throw new InvalidOperationException("Picker ended before it was visible.", task.Exception);
                await Task.Delay(25, timeout.Token);
            }
            uint thread = GetWindowThreadProcessId(hwnd, out _);
            using var worker = OpenThread(0x00100000, false, thread); // SYNCHRONIZE
            Require(!worker.IsInvalid && !task.IsCompleted, "Missing pending picker worker.");
            Console.WriteLine($"PICKER:{kind}:{step}:VISIBLE");
            if (step == "active") {
                source.Cancel();
                await ExpectCanceled(task, source.Token);
                Require(Find(ownerHandle, title) == hwnd, "Native picker closed during cancellation.");
            }

            // Fill only this common dialog's file name edit, without changing global input.
            if (kind == "open" && step != "dismiss") {
                nint edit = 0;
                while (edit == 0) {
                    EnumChildWindows(hwnd, (child, _) => {
                        if (IsWindowVisible(child) && Class(child) == "Edit" && Class(GetParent(child)) == "ComboBox")
                            edit = child;
                        return edit == 0;
                    }, 0);
                    if (edit == 0) await Task.Delay(25, timeout.Token);
                }
                Require(Find(ownerHandle, title) == hwnd && IsChild(hwnd, edit) && SetWindowTextW(edit, path), "Could not set file name.");
            }
            int id = step == "dismiss" ? 2 : 1;
            while (!IsWindowEnabled(GetDlgItem(hwnd, id))) await Task.Delay(25, timeout.Token);
            Require(Find(ownerHandle, title) == hwnd && PostMessageW(hwnd, 0x0111, id, GetDlgItem(hwnd, id)),
                "Could not invoke picker button.");
            while (WaitForSingleObject(worker, 0) == 258) await Task.Delay(25, timeout.Token);
            Require(WaitForSingleObject(worker, 0) == 0 && Find(ownerHandle, title) == 0 && IsWindowEnabled(ownerHandle),
                "Picker thread or modal owner leaked.");
            if (step == "active") {
                await ExpectCanceled(task, source.Token);
                Require(dialog is FileDialog f ? f.SelectedFiles.Count == 0 : ((FolderBrowserDialog)dialog).SelectedFolder == null,
                    "Late selection escaped cancellation.");
                return;
            }
            var result = await task.WaitAsync(timeout.Token);
            source.Cancel();
            string? selection = dialog is FileDialog file ? file.FileName : ((FolderBrowserDialog)dialog).SelectedPath;
            if (step == "dismiss") Require(result == DialogResult.Cancel && selection == null, "Dismissal returned a selection.");
            else Require(result == DialogResult.OK && string.Equals(path, selection, StringComparison.OrdinalIgnoreCase),
                "Unexpected selection.");
        }
        finally {
            nint remaining = Find(ownerHandle, title);
            if (remaining != 0) {
                PostMessageW(remaining, 0x0010, 0, 0); // WM_CLOSE, limited to our test window
                for (int i = 0; i < 80 && Find(ownerHandle, title) == remaining; i++)
                    await Task.Delay(25);
            }
            if (dialog is FileDialog files)
                foreach (var item in files.SelectedFiles) item.Dispose();
            if (dialog is FolderBrowserDialog picker) picker.SelectedFolder?.Dispose();
        }
    }

    private static async Task ExpectCanceled(Task task, CancellationToken token)
    {
        try { await task.WaitAsync(TimeSpan.FromSeconds(2)); }
        catch (OperationCanceledException error) when (task.IsCanceled && error.CancellationToken == token) { return; }
        catch (TimeoutException) { throw new TimeoutException("Caller still pending two seconds after cancellation with picker visible."); }
        throw new InvalidOperationException("Caller did not receive cancellation.");
    }

    private static nint Find(nint owner, string title)
    {
        nint found = 0;
        EnumWindows((hwnd, _) => {
            GetWindowThreadProcessId(hwnd, out uint process);
            if (process == Environment.ProcessId && GetWindow(hwnd, 4) == owner && IsWindowVisible(hwnd) && Class(hwnd) == "#32770") {
                var text = new StringBuilder(100);
                GetWindowTextW(hwnd, text, text.Capacity);
                if (text.ToString() == title) found = hwnd;
            }
            return found == 0;
        }, 0);
        return found;
    }

    private static string Class(nint hwnd)
    {
        var name = new StringBuilder(64);
        GetClassNameW(hwnd, name, name.Capacity);
        return name.ToString();
    }

    [DllImport("kernel32.dll")] private static extern SafeWaitHandle OpenThread(uint access, bool inherit, uint id);
    [DllImport("kernel32.dll")] private static extern uint WaitForSingleObject(SafeWaitHandle handle, uint milliseconds);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(nint hwnd, EnumProc callback, nint parameter);
    [DllImport("user32.dll")] private static extern bool IsChild(nint parent, nint child);
    [DllImport("user32.dll")] private static extern nint GetParent(nint hwnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool SetWindowTextW(nint hwnd, string text);
    private static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private delegate bool EnumProc(nint hwnd, nint parameter);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, nint parameter);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint process);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextW(nint hwnd, StringBuilder text, int count);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(nint hwnd, StringBuilder text, int count);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint hwnd, uint command);
    [DllImport("user32.dll")] private static extern nint GetDlgItem(nint hwnd, int id);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")] private static extern bool IsWindowEnabled(nint hwnd);
    [DllImport("user32.dll")] private static extern bool PostMessageW(nint hwnd, uint message, nint wParam, nint lParam);
}
