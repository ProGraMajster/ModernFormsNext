using System.Drawing;
using System.Runtime.InteropServices;
using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;

// A separate process owns the real UI thread. Observe the HWND's first show messages;
// checking only Form.Visible would not detect premature native display during Load.
internal static class FormLoadScenario
{
    internal static int Run()
    {
        try
        {
            using var main = new Form { Text = "Form.Load native regression", ClientSize = new Size(320, 200) };
            List<string> order = [];
            using var observation = new ShowObservation(main, () => order.Add("NativeShow"));
            int loads = 0;
            Exception? failure = null;
            main.VisibleChanged += (_, _) => order.Add("Visible:" + main.Visible);
            main.Load += (_, _) => {
                loads++;
                Require(!main.Visible && !IsWindowVisible(main.PlatformHandle.Handle), "Load ran after native visibility.");
                Require(!observation.Observed, "The HWND received a show request before Load.");
                main.Show();
                Require(!observation.Observed, "Reentrant Show reached the HWND during Load.");
                main.Controls.Add(new Label { Text = "Loaded", Dock = DockStyle.Fill });
                main.Size = new Size(400, 260);
                order.Add("Load");
            };
            main.Shown += (_, _) => {
                try
                {
                    order.Add("Shown");
                    Require(order.SequenceEqual(["Load", "Visible:True", "NativeShow", "Shown"]), "Unexpected first-show order: " + string.Join(",", order));
                    Require(IsWindowVisible(main.PlatformHandle.Handle), "Shown has no visible HWND.");
                    Require(main.Size == new Size(400, 260), "Load size was not applied before showing.");
                    Console.WriteLine("FORM_LOAD:Load>Visible:True>NativeShow>Shown");
                }
                catch (Exception error) { failure = error; }
                Dispatcher.UIThread.Post(() => {
                    try
                    {
                        if (failure is not null) return;
                        main.Hide();
                        Require(order[^1] == "Visible:False", "Hide did not publish committed false visibility.");
                        Require(!IsWindowVisible(main.PlatformHandle.Handle), "Hide left the real HWND visible.");
                        main.Show();
                        Require(loads == 1, "Hide/Show repeated Load.");
                        Require(order[^1] == "Visible:True", "A second display did not publish true visibility.");
                        OpenForms(main);
                        Dialog(main);
                        NativeClose(main);
                        CanceledDisplay(main);
                        FailedLoad(main);
                    }
                    catch (Exception error) { failure = error; }
                    finally { main.Close(); }
                });
            };
            Application.Run(main);
            if (failure is not null) throw failure;
            Console.WriteLine("FORM_LOAD:PASS");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static void OpenForms(Form main)
    {
        using var owner = new Form { Name = "owner" };
        using var other = new Form { Name = "other" };
        using var dialog = new Form { Name = "dialog" };
        var forms = Application.OpenForms;
        List<string> changes = [];
        uint thread = GetCurrentThreadId();
        void Observe(object? sender, FormMembershipChangedEventArgs e)
        {
            Require(GetCurrentThreadId() == thread, "Membership changed off the owning thread.");
            bool added = e.Change == FormMembershipChange.Added;
            Require(forms.Contains(e.Form) == added, "Membership was not committed.");
            if (added) Require(IsWindowVisible(e.Form.PlatformHandle.Handle), "No visible HWND at registration.");
            changes.Add($"{e.Change} {e.Form.Name}");
        }

        forms.MembershipChanged += Observe;
        try
        {
            owner.Show();
            other.Show();
            other.Hide();
            other.Show();
            using var popup = new PopupWindow(owner) { Size = new Size(120, 80) };
            popup.Show(0, 0);
            popup.Close();
            bool cancel = true;
            dialog.Closing += (_, args) => args.Cancel = cancel;
            var result = dialog.ShowDialog(owner);
            dialog.Close();
            Require(!result.IsCompleted && !IsWindowEnabled(owner.PlatformHandle.Handle), "Canceled modal lost ownership.");
            cancel = false;
            nint handle = dialog.PlatformHandle.Handle;
            _ = SendMessage(handle, 0x0010, 0, 0);
            Require(!IsWindow(handle) && result.IsCompletedSuccessfully && IsWindowEnabled(owner.PlatformHandle.Handle),
                "Native modal close did not release ownership.");
            other.Close();
            owner.Close();
            Require(forms.Count == 1 && forms[0] == main, "Unexpected surviving forms.");
            Require(changes.SequenceEqual(["Added owner", "Added other", "Added dialog",
                "Removed dialog", "Removed other", "Removed owner"]), string.Join(", ", changes));
            Console.WriteLine("OPEN_FORMS:PASS");
        }
        finally { forms.MembershipChanged -= Observe; }
    }

    private static void Dialog(Form owner)
    {
        using var dialog = new Form { StartPosition = FormStartPosition.CenterParent };
        List<string> order = [];
        using var observation = new ShowObservation(dialog, () => order.Add("NativeShow"));
        dialog.VisibleChanged += (_, _) => order.Add("Visible:" + dialog.Visible);
        dialog.Load += (_, _) => {
            Require(!observation.Observed && !IsWindowVisible(dialog.PlatformHandle.Handle), "Modal Load ran after native show.");
            Require(IsWindowEnabled(owner.PlatformHandle.Handle), "The owner was disabled before Load completed.");
            dialog.Size = new Size(220, 140);
            order.Add("Load");
        };
        dialog.Shown += (_, _) => {
            order.Add("Shown");
            Require(!IsWindowEnabled(owner.PlatformHandle.Handle), "Modal show did not disable its owner.");
            dialog.DialogResult = DialogResult.OK;
        };
        var result = dialog.ShowDialog(owner);
        Require(result.IsCompletedSuccessfully, "Shown did not complete the modal task.");
        Require(order.SequenceEqual(["Load", "Visible:True", "NativeShow", "Shown", "Visible:False"]), "Modal lifecycle diverged from modeless Load/visibility.");
        Require(IsWindowEnabled(owner.PlatformHandle.Handle), "The dialog left its owner disabled.");
        Console.WriteLine("FORM_LOAD:MODAL");
    }

    private static void NativeClose(Form owner)
    {
        using var dialog = new Form();
        List<string> order = [];
        dialog.VisibleChanged += (_, _) => order.Add("Visible:" + dialog.Visible);
        dialog.Closed += (_, _) => {
            Require(!dialog.Visible, "Closed observed stale visible state.");
            order.Add("Closed");
        };
        var result = dialog.ShowDialog(owner);
        nint handle = dialog.PlatformHandle.Handle;
        uint thread = GetWindowThreadProcessId(handle, out uint process);
        Require(process == Environment.ProcessId && thread == GetCurrentThreadId(), "Native close must target this process's UI-thread window.");
        // Exercise the actual backend WM_CLOSE/WM_DESTROY path, not Form.Close or its hook.
        _ = SendMessage(handle, 0x0010, 0, 0);
        Require(result.IsCompletedSuccessfully, "Native close left the modal task pending.");
        Require(order.SequenceEqual(["Visible:True", "Visible:False", "Closed"]), "Native close did not publish visibility before Closed.");
        Require(!IsWindow(handle), "Native close retained its HWND.");
        Require(IsWindowEnabled(owner.PlatformHandle.Handle), "Native close did not restore the modal owner.");
        Require(!Application.OpenForms.Contains(dialog), "Native close left a stale OpenForms entry.");
        Console.WriteLine("WINDOW_VISIBILITY:NATIVE_CLOSE");
    }

    private static void CanceledDisplay(Form owner)
    {
        using var dialog = new Form();
        int loads = 0;
        using var observation = new ShowObservation(dialog, () => { });
        dialog.Load += (_, _) => { loads++; dialog.Hide(); };
        var result = dialog.ShowDialog(owner);
        Require(result.IsCompletedSuccessfully && !observation.Observed, "Hide in Load did not cancel native modal display.");
        Require(IsWindowEnabled(owner.PlatformHandle.Handle), "Hide in Load blocked the owner.");
        dialog.Show();
        Require(loads == 1 && observation.Observed, "A hidden initialized instance cannot be shown without reloading.");
        dialog.Close();
        Console.WriteLine("FORM_LOAD:HIDE");
    }

    private static void FailedLoad(Form owner)
    {
        using var dialog = new Form();
        using var observation = new ShowObservation(dialog, () => { });
        var expected = new InvalidOperationException("native Load failure");
        dialog.Load += (_, _) => throw expected;
        try { _ = dialog.ShowDialog(owner); throw new InvalidOperationException("Load failure was swallowed."); }
        catch (InvalidOperationException error) when (ReferenceEquals(error, expected)) { }
        Require(!observation.Observed && !dialog.Visible, "Failed Load displayed the native dialog.");
        Require(IsWindowEnabled(owner.PlatformHandle.Handle), "Failed Load left the owner disabled.");
        Require(!Application.OpenForms.Contains(dialog), "Failed Load registered an open form.");
        dialog.Close();
        Console.WriteLine("FORM_LOAD:FAILURE_ROLLBACK");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class ShowObservation : IDisposable
    {
        private readonly nint handle;
        private readonly SubclassProc callback;
        internal bool Observed { get; private set; }

        internal ShowObservation(Form form, Action onShow)
        {
            handle = form.PlatformHandle.Handle;
            callback = (hwnd, message, wParam, lParam, id, data) => {
                // WM_SHOWWINDOW is sent before visibility changes. WM_WINDOWPOSCHANGING
                // also catches a show performed through SetWindowPos with SWP_SHOWWINDOW.
                bool showing = message == 0x0018 && wParam != 0;
                if (message == 0x0046 && lParam != 0)
                    showing |= (Marshal.PtrToStructure<WindowPosition>(lParam).Flags & 0x0040) != 0;
                if (showing && !Observed) { Observed = true; onShow(); }
                return DefSubclassProc(hwnd, message, wParam, lParam);
            };
            Require(SetWindowSubclass(handle, callback, 1, 0), "Cannot observe the native Form window.");
        }

        public void Dispose()
        {
            if (IsWindow(handle)) RemoveWindowSubclass(handle, callback, 1);
            GC.KeepAlive(callback);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowPosition
    {
        public nint Hwnd, InsertAfter;
        public int X, Y, Width, Height;
        public uint Flags;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint SubclassProc(nint hwnd, uint message, nuint wParam, nint lParam, nuint id, nuint data);

    [DllImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(nint hwnd, SubclassProc callback, nuint id, nuint data);
    [DllImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(nint hwnd, SubclassProc callback, nuint id);
    [DllImport("comctl32.dll")]
    private static extern nint DefSubclassProc(nint hwnd, uint message, nuint wParam, nint lParam);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowEnabled(nint hwnd);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(nint hwnd);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);
    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint SendMessage(nint hwnd, uint message, nint wParam, nint lParam);
}
