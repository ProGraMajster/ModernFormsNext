using System.Runtime.InteropServices;
using System.Windows.Automation;

internal static class DividerScenario
{
    internal static int Run(string handle)
    {
        nint hwnd = new(long.Parse(handle));
        var root = AutomationElement.FromHandle(hwnd);
        AutomationElement? Find(string id) => root.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.AutomationIdProperty, id));
        if (Find("divider.plain") != null) return 1;
        var heading = Find("divider.heading") ?? throw new InvalidOperationException("Missing heading.");
        if (heading.Current.Name != "Network" || heading.Current.ControlType != ControlType.Header ||
            heading.Current.IsKeyboardFocusable || heading.Current.BoundingRectangle.IsEmpty) return 2;
        var button = Find("divider.toggle") ?? throw new InvalidOperationException("Missing action.");
        if (button.Current.Name != "Mirror heading") return 3;
        button.SetFocus();
        if (!SpinWait.SpinUntil(() => button.Current.HasKeyboardFocus, 3000)) return 4;
        // Route Space through the owned HWND, without sending global desktop input.
        if (!PostMessage(hwnd, 0x100, 0x20, 0x390001) ||
            !PostMessage(hwnd, 0x101, 0x20, unchecked((int)0xC0390001))) return 5;
        if (!SpinWait.SpinUntil(() => button.Current.Name == "Restore heading", 3000)) return 6;
        ((InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        return SpinWait.SpinUntil(() => button.Current.Name == "Mirror heading", 3000) ? 0 : 7;
    }

    [DllImport("user32.dll")]
    private static extern bool PostMessage(nint hwnd, uint message, nint wParam, nint lParam);
}
