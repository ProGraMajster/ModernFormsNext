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
        if (initial.IsEmpty || first.Current.Name != "Featured") return 3;
        Invoke("layout.switch");
        if (first.Current.BoundingRectangle.Width <= initial.Width ||
            third.Current.BoundingRectangle.Left <= second.Current.BoundingRectangle.Left) return 4;
        double left = third.Current.BoundingRectangle.Left;
        Invoke("layout.spacing");
        if (third.Current.BoundingRectangle.Left <= left) return 5;
        second.SetFocus();
        if (!second.Current.HasKeyboardFocus) return 6;
        // Send Tab to this test's own HWND through the Windows backend, without global input.
        SendMessage(hwnd, 0x0100, 9, 1);
        SendMessage(hwnd, 0x0101, 9, unchecked((nint)0xC0000001));
        if (!third.Current.HasKeyboardFocus) return 7;
        Invoke("layout.switch");
        if (first.Current.BoundingRectangle != initial || third.Current.IsOffscreen) return 8;
        Console.WriteLine("LayoutPanel:PASS");
        return 0;
    }

    [DllImport("user32.dll")]
    private static extern nint SendMessage(nint hwnd, uint message, nint key, nint flags);
}
