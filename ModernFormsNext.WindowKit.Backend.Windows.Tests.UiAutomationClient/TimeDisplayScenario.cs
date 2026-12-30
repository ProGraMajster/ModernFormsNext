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
                || !element.TryGetCurrentPattern(ValuePattern.Pattern, out var pattern)
                || pattern is not ValuePattern value || !value.Current.IsReadOnly) return 2;
        }
        static string Value(AutomationElement element) =>
            ((ValuePattern)element.GetCurrentPattern(ValuePattern.Pattern)).Current.Value;
        bool Labels() => clock.Current.Name == "Office time" && timer.Current.Name == "Break remaining";
        if (!Labels() || Value(clock) != "12:34" || Value(timer) != "00:00:30") return 3;
        ((InvokePattern)Find("advance").GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        return SpinWait.SpinUntil(() => Labels() && Value(clock) == "12:35" && Value(timer) == "00:00:00",
            TimeSpan.FromSeconds(5)) ? 0 : 4;
    }
}
