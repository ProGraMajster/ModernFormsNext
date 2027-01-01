using System.Windows.Automation;

internal static class StatusBarScenario
{
    internal static int Run(string handle)
    {
        nint hwnd = new IntPtr(long.Parse(handle));
        var root = AutomationElement.FromHandle(hwnd);
        AutomationElement Find(string id) => root.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.AutomationIdProperty, id)) ?? throw new InvalidOperationException("Missing " + id);
        var state = Find("state");
        var zoom = Find("zoom");
        var activity = Find("activity");
        if (activity.Current.ControlType != ControlType.ProgressBar ||
            activity.TryGetCurrentPattern(InvokePattern.Pattern, out _) ||
            activity.GetCurrentPattern(RangeValuePattern.Pattern) is not RangeValuePattern range ||
            !range.Current.IsReadOnly || range.Current.Value != 55)
            throw new InvalidOperationException("Expected read-only activity at 55%.");
        if (state.Current.Name != "Ready" || state.TryGetCurrentPattern(InvokePattern.Pattern, out _)
            || zoom.Current.Name != "150%" || zoom.Current.ControlType != ControlType.Button
            || state.Current.BoundingRectangle.IsEmpty || zoom.Current.BoundingRectangle.IsEmpty
            || state.Current.BoundingRectangle.Right > zoom.Current.BoundingRectangle.Left)
            throw new InvalidOperationException("Unexpected status item semantics or geometry.");
        ((InvokePattern)zoom.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        if (!SpinWait.SpinUntil(() => Find("zoom").Current.Name == "175%" && range.Current.Value == 65, TimeSpan.FromSeconds(3)))
            throw new InvalidOperationException("UIA activation did not update the Gallery.");
        if (StatusPopupProbe.IsOpen(hwnd)) throw new InvalidOperationException("Unexpected pre-existing popup.");
        ((InvokePattern)Find("More").GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        if (!SpinWait.SpinUntil(() => StatusPopupProbe.IsOpen(hwnd), TimeSpan.FromSeconds(3)))
            throw new InvalidOperationException("External Invoke did not open overflow.");
        Console.WriteLine("STATUS:PASS");
        return 0;
    }
}
