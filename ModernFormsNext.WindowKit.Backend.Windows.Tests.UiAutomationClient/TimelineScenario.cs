using System.Windows.Automation;

internal static class TimelineScenario
{
    internal static int Run(string handle)
    {
        var root = AutomationElement.FromHandle(new IntPtr(long.Parse(handle)));
        var ruler = root.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, "timeline.seek"))
            ?? throw new InvalidOperationException("No timeline slider.");
        if (ruler.Current.ControlType != ControlType.Slider || !ruler.Current.HasKeyboardFocus) return 3;
        var range = (RangeValuePattern)ruler.GetCurrentPattern(RangeValuePattern.Pattern);
        if (range.Current.IsReadOnly || range.Current.Minimum != 0 || range.Current.Maximum != 1200000000
            || range.Current.Value != 100000000) return 4;
        range.SetValue(123456789);
        if (range.Current.Value != 123456789) return 5;
        Console.WriteLine("Timeline RangeValue PASS");
        return 0;
    }
}
