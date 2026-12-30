using System.Windows.Automation;

internal static class TimeDisplayScenario
{
    internal static int Run(string handle)
    {
        var root = AutomationElement.FromHandle(new IntPtr(long.Parse(handle)));
        AutomationElement Find(string id) => root.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.AutomationIdProperty, id)) ?? throw new InvalidOperationException(id);
        var clock = Find("wall");
        var timer = Find("remaining");
        foreach (var element in new[] { clock, timer })
        {
            if (element.Current.ControlType != ControlType.Text || element.Current.IsKeyboardFocusable
                || element.Current.IsOffscreen || element.Current.BoundingRectangle.IsEmpty
                || element.TryGetCurrentPattern(ValuePattern.Pattern, out _)) return 2;
        }
        if (clock.Current.Name != "12:34" || timer.Current.Name != "00:00:30") return 3;
        ((InvokePattern)Find("advance").GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        return SpinWait.SpinUntil(() => clock.Current.Name == "12:35" && timer.Current.Name == "00:00:00",
            TimeSpan.FromSeconds(5)) ? 0 : 4;
    }
}
