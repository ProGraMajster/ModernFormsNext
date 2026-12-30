using System.Windows.Automation;

internal static class ConstrainedBoxScenario
{
    internal static int Run(string handle, int dpi)
    {
        var root = AutomationElement.FromHandle(new IntPtr(long.Parse(handle)));
        AutomationElement Find(string id) => root.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.AutomationIdProperty, id)) ?? throw new InvalidOperationException(id);
        var button = Find("preview");
        var slot = Find("box").Current.BoundingRectangle;
        var bounds = button.Current.BoundingRectangle;
        double scale = dpi / 96d;
        if (bounds.Left != slot.Left + 16 * scale || bounds.Top != slot.Top ||
            bounds.Width != 128 * scale || bounds.Height != 72 * scale)
            throw new InvalidOperationException($"Unexpected UIA geometry {slot} {bounds} at {dpi} DPI.");
        button.SetFocus();
        if (!button.Current.HasKeyboardFocus) throw new InvalidOperationException("Button did not receive focus.");
        ((InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        if (!SpinWait.SpinUntil(() => button.Current.Name == "Activated", TimeSpan.FromSeconds(3)))
            throw new InvalidOperationException("Button did not receive Click.");
        Console.WriteLine($"PASS {dpi} {bounds}");
        return 0;
    }
}
