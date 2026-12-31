using System.Windows.Automation;

internal static class PieMenuScenario
{
    internal static int Run(string handle, string dpi)
    {
        var root = AutomationElement.FromHandle(new IntPtr(long.Parse(handle)));
        var menu = root.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, "Default ring"));
        AutomationElement Find(string name) => menu.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.NameProperty, name));
        var brush = Find("Brush");
        if (brush.Current.ControlType != ControlType.MenuItem || brush.Current.BoundingRectangle.IsEmpty ||
            !brush.Current.IsEnabled || Find("Paste").Current.IsEnabled)
            throw new InvalidOperationException("Unexpected PieMenu UIA geometry, type or state.");
        ((InvokePattern)brush.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        if (!SpinWait.SpinUntil(() => root.Current.Name == $"Brush 3 at {dpi}", TimeSpan.FromSeconds(5)))
            throw new InvalidOperationException("The UIA action did not produce the third Brush click.");
        return 0;
    }
}
