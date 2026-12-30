using System.Runtime.InteropServices;
using System.Windows.Automation;

internal static class RulerScenario
{
    internal static int Run(string handle)
    {
        var hwnd = new IntPtr(long.Parse(handle));
        var root = AutomationElement.FromHandle(hwnd);
        AutomationElement Find(string id) => root.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.AutomationIdProperty, id)) ?? throw new InvalidOperationException(id);
        var passive = Find("ruler.passive");
        var editor = Find("ruler.edit");
        var read = (RangeValuePattern)passive.GetCurrentPattern(RangeValuePattern.Pattern);
        var edit = (RangeValuePattern)editor.GetCurrentPattern(RangeValuePattern.Pattern);
        if (!IsWindowVisible(hwnd) || passive.Current.IsOffscreen || editor.Current.IsOffscreen ||
            !read.Current.IsReadOnly || read.Current.Value != 25 || edit.Current.IsReadOnly ||
            edit.Current.Minimum != -10 || edit.Current.Maximum != 100 || edit.Current.SmallChange != .5)
            throw new InvalidOperationException("Unexpected ruler visibility or RangeValue metadata.");
        editor.SetFocus();
        edit.SetValue(12.5);
        if (edit.Current.Value != 12.5 || !editor.Current.HasKeyboardFocus)
            throw new InvalidOperationException("The focused ruler did not accept the UIA reading.");
        // Deliver a right arrow to this HWND without sending input to another foreground window.
        if (!PostMessage(hwnd, 0x100, 0x27, 0x014D0001) || !PostMessage(hwnd, 0x101, 0x27, unchecked((int)0xC14D0001)) ||
            !SpinWait.SpinUntil(() => edit.Current.Value == 13, TimeSpan.FromSeconds(4)))
            throw new InvalidOperationException("Right arrow did not increment the reading.");
        Console.WriteLine("Visible HWND, read-only range, writable range, focus and keyboard passed.");
        return 0;
    }

    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hwnd, uint message, nint key, nint data);
}
