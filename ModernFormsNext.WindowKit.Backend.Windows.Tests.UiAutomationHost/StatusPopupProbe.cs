using System.Runtime.InteropServices;

// Limit observations to visible top-level windows on the isolated test host's UI thread.
// This process creates one form and at most one status popup, with no other visible UI.
internal static class StatusPopupProbe
{
    internal static bool IsOpen(nint form)
    {
        uint thread = GetWindowThreadProcessId(form, out uint process);
        if (thread == 0) throw new InvalidOperationException("Missing test window.");
        bool found = false;
        if (!EnumThreadWindows(thread, (window, _) => {
            if (window != form && GetWindowThreadProcessId(window, out uint owner) == thread &&
                process == owner && IsWindowVisible(window)) found = true;
            return true;
        }, 0)) throw new InvalidOperationException("Could not enumerate the test UI thread.");
        return found;
    }

    private delegate bool Callback(nint window, nint parameter);
    [DllImport("user32.dll")] private static extern bool EnumThreadWindows(uint thread, Callback callback, nint parameter);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint process);
}
