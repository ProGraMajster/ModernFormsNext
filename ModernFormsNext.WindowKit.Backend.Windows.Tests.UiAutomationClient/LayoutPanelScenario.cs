using System.Runtime.InteropServices;
using System.Windows.Automation;

internal static class LayoutPanelScenario
{
    internal static int Run(string handle)
    {
        if (!long.TryParse(handle, out long value) || value == 0) return 2;
        var hwnd = new IntPtr(value);
        var root = AutomationElement.FromHandle(hwnd);
        AutomationElement Find(string id) => root.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.AutomationIdProperty, id))
            ?? throw new InvalidOperationException("Missing " + id);
        void Invoke(string id) => ((InvokePattern)Find(id).GetCurrentPattern(InvokePattern.Pattern)).Invoke();

        var first = Find("layout.tile.0");
        var second = Find("layout.tile.1");
        var third = Find("layout.tile.2");
        var initial = first.Current.BoundingRectangle;
        if (initial.IsEmpty || first.Current.Name != "Featured")
            return Fail(3, "Initial accessible name or bounds");
        Invoke("layout.switch");
        if (first.Current.BoundingRectangle.Width <= initial.Width ||
            third.Current.BoundingRectangle.Left <= second.Current.BoundingRectangle.Left)
            return Fail(4, "Switch to featured layout");
        double left = third.Current.BoundingRectangle.Left;
        Invoke("layout.spacing");
        if (third.Current.BoundingRectangle.Left <= left) return Fail(5, "Increase spacing");
        second.SetFocus();
        if (!second.Current.HasKeyboardFocus) return Fail(6, "SetFocus on second tile");
        // Send Tab to this test's own HWND through the Windows backend, without global input.
        SendMessage(hwnd, 0x0100, 9, 1);
        // SendMessage bypasses TranslateMessage. ControlAdapter traverses on the
        // translated Tab character that the native queue delivers before key-up.
        SendMessage(hwnd, 0x0102, 9, 1);
        SendMessage(hwnd, 0x0101, 9, unchecked((nint)0xC0000001));
        if (!third.Current.HasKeyboardFocus) return Fail(7, "Tab from second to third tile");
        Invoke("layout.switch");
        if (first.Current.BoundingRectangle != initial || third.Current.IsOffscreen)
            return Fail(8, "Restore stack geometry and visibility");
        Console.WriteLine("LayoutPanel:PASS");
        return 0;

        int Fail(int code, string operation)
        {
            Console.Error.WriteLine($"{operation} failed. Initial={initial}, first={first.Current.BoundingRectangle}, " +
                $"second={second.Current.BoundingRectangle}, third={third.Current.BoundingRectangle}, " +
                $"second focused={second.Current.HasKeyboardFocus}, third focused={third.Current.HasKeyboardFocus}, " +
                $"third offscreen={third.Current.IsOffscreen}.");
            return code;
        }
    }

    [DllImport("user32.dll")]
    private static extern nint SendMessage(nint hwnd, uint message, nint key, nint flags);
}
