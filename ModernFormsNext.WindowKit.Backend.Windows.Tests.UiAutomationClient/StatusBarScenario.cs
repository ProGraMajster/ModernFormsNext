using System.Windows.Automation;

internal static class StatusBarScenario
{
    internal static int Run(string handle)
    {
        var root = AutomationElement.FromHandle(new IntPtr(long.Parse(handle)));
        AutomationElement Find(string id) => root.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.AutomationIdProperty, id)) ?? throw new InvalidOperationException("Missing " + id);
        var state = Find("state");
        var zoom = Find("zoom");
        if (state.Current.Name != "Ready" || state.TryGetCurrentPattern(InvokePattern.Pattern, out _)
            || zoom.Current.Name != "100%" || zoom.Current.ControlType != ControlType.Button
            || state.Current.BoundingRectangle.IsEmpty || zoom.Current.BoundingRectangle.IsEmpty
            || state.Current.BoundingRectangle.Right > zoom.Current.BoundingRectangle.Left)
            throw new InvalidOperationException("Unexpected status item semantics or geometry.");
        ((InvokePattern)zoom.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        if (!SpinWait.SpinUntil(() => Find("zoom").Current.Name == "125%", TimeSpan.FromSeconds(3)))
            throw new InvalidOperationException("UIA activation did not update the Gallery.");
        Console.WriteLine("STATUS:PASS");
        return 0;
    }
}
