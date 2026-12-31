using System.Text.Json;
using System.Windows.Automation;

internal static class TimeRangeScenario
{
    internal static int Run(string handle, bool stacked)
    {
        var root = AutomationElement.FromHandle(new IntPtr(long.Parse(handle)));
        AutomationElement Find(AutomationProperty property, object value) =>
            root.FindFirst(TreeScope.Descendants, new PropertyCondition(property, value))
                ?? throw new InvalidOperationException($"Missing {value}");
        string State() => Find(AutomationElement.AutomationIdProperty, "range.state").Current.Name;
        var fields = root.FindAll(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Spinner));
        var start = fields[0].Current;
        var end = fields[1].Current;
        var a = start.BoundingRectangle;
        var b = end.BoundingRectangle;
        bool geometry = a.Width > 0 && b.Height > 0 && (stacked ? a.Bottom <= b.Top : a.Right <= b.Left);
        bool names = fields.Count == 2 && start.Name == "From" && end.Name == "Until";
        ((ValuePattern)fields[1].GetCurrentPattern(ValuePattern.Pattern)).SetValue("00:00");
        bool pending = State() == "unchanged" && Find(AutomationElement.NameProperty, "Next day").Current.IsEnabled;
        ((InvokePattern)Find(AutomationElement.NameProperty, "Apply").GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        bool atomic = SpinWait.SpinUntil(() => State() == "1 22:00-00:00", TimeSpan.FromSeconds(3));
        Console.WriteLine(JsonSerializer.Serialize(new { Geometry = geometry, Names = names, Pending = pending, Atomic = atomic }));
        return 0;
    }
}
