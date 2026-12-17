using System.ComponentModel;
using System.Runtime.InteropServices;

namespace ModernFormsNext.PerformanceLab;

// Observes a specific message on a lab-owned window without replacing its WndProc.
internal sealed class NativeMessageBoundary : IDisposable
{
    private readonly nint hwnd;
    private readonly SubclassProc callback;

    internal NativeMessageBoundary(nint hwnd, uint message, nuint parameter, Action enter, Action? exit = null)
    {
        this.hwnd = hwnd;
        callback = (window, id, wp, lp, _, _) =>
        {
            bool observed = id == message && (parameter == 0 || wp == parameter);
            if (observed) enter();
            nint result = DefSubclassProc(window, id, wp, lp);
            if (observed) exit?.Invoke();
            return result;
        };
        if (!SetWindowSubclass(hwnd, callback, 1, 0))
            throw new Win32Exception("Could not attach the lab window message probe.");
    }

    public void Dispose() => RemoveWindowSubclass(hwnd, callback, 1);

    private delegate nint SubclassProc(nint window, uint message, nuint wparam, nint lparam, nuint id, nuint context);

    [DllImport("comctl32.dll", ExactSpelling = true)]
    private static extern bool SetWindowSubclass(nint window, SubclassProc callback, nuint id, nuint context);
    [DllImport("comctl32.dll", ExactSpelling = true)]
    private static extern bool RemoveWindowSubclass(nint window, SubclassProc callback, nuint id);
    [DllImport("comctl32.dll", ExactSpelling = true)]
    private static extern nint DefSubclassProc(nint window, uint message, nuint wparam, nint lparam);
}
